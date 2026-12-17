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
	// The statistics' rounding, named once: r 3 decimals, coefficient and standard error 5, t 3, R² 4.
	private const int PearsonRDecimals = 3;
	private const int CoefficientDecimals = 5;
	private const int StandardErrorDecimals = 5;
	private const int TStatisticDecimals = 3;
	private const int RSquaredDecimals = 4;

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

	private static HypothesisDto MapTest(HypothesisResult result)
	{
		var definition = result.Definition;
		var fit = result.Fit;
		return new HypothesisDto
		{
			Key = definition.Key,
			Predictor = definition.Predictor,
			Outcome = definition.Outcome,
			LagWeeks = fit.LagWeeks,
			N = fit.N,
			EffectiveN = fit.EffectiveN,
			WindowStart = fit.WindowStart,
			WindowEnd = fit.WindowEnd,
			PearsonR = Round(fit.PearsonR, PearsonRDecimals),
			Coefficient = Round(fit.Coefficient, CoefficientDecimals),
			StandardError = Round(fit.StandardError, StandardErrorDecimals),
			TStatistic = Round(fit.TStatistic, TStatisticDecimals),
			PRaw = fit.PRaw,
			RSquared = Round(fit.RSquared, RSquaredDecimals),
			Failure = fit.Failure,
			PAdjusted = result.PAdjusted,
			Verdict = result.Verdict,
			SignAsExpected = result.SignAsExpected,
		};
	}

	private static HypothesisLagDto MapLag(HypothesisLagScanRow row)
	{
		var fit = row.Fit;
		return new HypothesisLagDto
		{
			LagWeeks = fit.LagWeeks,
			N = fit.N,
			EffectiveN = fit.EffectiveN,
			WindowStart = fit.WindowStart,
			WindowEnd = fit.WindowEnd,
			PearsonR = Round(fit.PearsonR, PearsonRDecimals),
			Coefficient = Round(fit.Coefficient, CoefficientDecimals),
			StandardError = Round(fit.StandardError, StandardErrorDecimals),
			TStatistic = Round(fit.TStatistic, TStatisticDecimals),
			PRaw = fit.PRaw,
			RSquared = Round(fit.RSquared, RSquaredDecimals),
			Failure = fit.Failure,
			IsBest = row.IsBest,
		};
	}

	private static double? Round(double? value, int decimals) =>
		value.HasValue ? Math.Round(value.Value, decimals, MidpointRounding.AwayFromZero) : null;

	private ObjectResult NoDatabase() => Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
