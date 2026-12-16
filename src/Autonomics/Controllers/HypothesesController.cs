using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Hypotheses;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The M4.3 hypothesis engine run over the whole history of daily wellness and body measurements (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api")]
public sealed class HypothesesController : ControllerBase
{
	private readonly IRollupStore? _store;

	/// <summary>Initializes a new instance of the <see cref="HypothesesController"/> class.</summary>
	/// <param name="store">The rollup store, or <see langword="null"/> when no database is configured.</param>
	public HypothesesController(IRollupStore? store = null)
	{
		_store = store;
	}

	/// <summary>Runs the 14 POC tests over every Monday-Sunday week the whole history spans; nothing is stored.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The tests with their verdicts, the BH-adjusted p values and the H4 lag scan, <c>503</c> without a database.</returns>
	[HttpGet("hypotheses")]
	[ProducesResponseType<HypothesesResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetHypothesesAsync(CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return NoDatabase();
		}

		var wellness = await _store.GetWellnessAsync(DateOnly.MinValue, DateOnly.MaxValue, cancellationToken).ConfigureAwait(false);
		var body = await _store.GetBodyAsync(DateOnly.MinValue, DateOnly.MaxValue, cancellationToken).ConfigureAwait(false);
		var weeks = HypothesisWeeks.Build(wellness, body);
		var report = HypothesisEngine.Run(weeks);
		return Ok(Map(report));
	}

	// The wire mapping: every field of the fit crosses, the statistics rounded away from zero (r 3, coefficient
	// and standard error 5, t 3, R² 4) and the p values left unrounded — a decimal cannot hold them.
	internal static HypothesesResponse Map(HypothesisReport report) => new()
	{
		Weeks = report.Weeks,
		FirstWeek = report.FirstWeek,
		LastWeek = report.LastWeek,
		FamilySize = report.FamilySize,
		Tests = [.. report.Tests.Select(MapTest)],
		AerobicHighLagScan = [.. report.AerobicHighLagScan.Select(MapLag)],
	};

	// The twelve fields both wire shapes carry: the fit's lag, counts and window, and the statistics rounded away
	// from zero (r 3, coefficient and standard error 5, t 3, R² 4); the p values stay unrounded.
	private static (int lagWeeks, int n, int effectiveN, DateOnly? windowStart, DateOnly? windowEnd, double? pearsonR, double? coefficient, double? standardError, double? tStatistic, double? pRaw, double? rSquared, HypothesisFitFailure failure) MapFit(HypothesisFit fit) =>
		(fit.LagWeeks, fit.N, fit.EffectiveN, fit.WindowStart, fit.WindowEnd, Round(fit.PearsonR, 3), Round(fit.Coefficient, 5), Round(fit.StandardError, 5), Round(fit.TStatistic, 3), fit.PRaw, Round(fit.RSquared, 4), fit.Failure);

	private static HypothesisDto MapTest(HypothesisResult result)
	{
		var definition = result.Definition;
		var (lagWeeks, n, effectiveN, windowStart, windowEnd, pearsonR, coefficient, standardError, tStatistic, pRaw, rSquared, failure) = MapFit(result.Fit);
		return new HypothesisDto
		{
			Key = definition.Key,
			Predictor = definition.Predictor,
			Outcome = definition.Outcome,
			LagWeeks = lagWeeks,
			N = n,
			EffectiveN = effectiveN,
			WindowStart = windowStart,
			WindowEnd = windowEnd,
			PearsonR = pearsonR,
			Coefficient = coefficient,
			StandardError = standardError,
			TStatistic = tStatistic,
			PRaw = pRaw,
			RSquared = rSquared,
			Failure = failure,
			PAdjusted = result.PAdjusted,
			Verdict = result.Verdict,
			SignAsExpected = result.SignAsExpected,
		};
	}

	private static HypothesisLagDto MapLag(HypothesisLagScanRow row)
	{
		var (lagWeeks, n, effectiveN, windowStart, windowEnd, pearsonR, coefficient, standardError, tStatistic, pRaw, rSquared, failure) = MapFit(row.Fit);
		return new HypothesisLagDto
		{
			LagWeeks = lagWeeks,
			N = n,
			EffectiveN = effectiveN,
			WindowStart = windowStart,
			WindowEnd = windowEnd,
			PearsonR = pearsonR,
			Coefficient = coefficient,
			StandardError = standardError,
			TStatistic = tStatistic,
			PRaw = pRaw,
			RSquared = rSquared,
			Failure = failure,
			IsBest = row.IsBest,
		};
	}

	private static double? Round(double? value, int decimals) =>
		value.HasValue ? Math.Round(value.Value, decimals, MidpointRounding.AwayFromZero) : null;

	private ObjectResult NoDatabase() => Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
