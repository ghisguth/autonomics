using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Analytics.Rollups;
using Autonomics.Models;

namespace Autonomics.Analytics;

/// <summary>The goal and cut tracker verdict of a cut (docs/architecture/ANALYTICS.md §11): the weight against the target band with its rate and ETA, and the fat-free mass against the lean-mass floor.</summary>
public static class BodyGoal
{
	/// <summary>The days of readings the weekly rate fits.</summary>
	public const int WindowDays = 28;

	/// <summary>The least readings the weekly rate needs.</summary>
	public const int MinimumObservations = 4;

	/// <summary>The least days those readings must span.</summary>
	public const int MinimumSpanDays = 14;

	/// <summary>The weight loss per week that counts as a cut.</summary>
	public const decimal CutRateKgPerWeek = -0.25m;

	/// <summary>The fat-free share of the loss that warns of lean loss.</summary>
	public const decimal LeanShareLimit = 0.50m;

	/// <summary>The weeks of floor margin that warn of a near floor.</summary>
	public const int FloorHorizonWeeks = 8;

	/// <summary>The most days an ETA may project; beyond it there is no ETA.</summary>
	private const int MaxEtaDays = 3650;

	/// <summary>Evaluates the verdict as of one date over the stored scale readings.</summary>
	/// <param name="date">The date the verdict is as of; readings dated after it are ignored.</param>
	/// <param name="readings">Scale readings with a weight, any order; readings that share an instant are averaged for the rate.</param>
	/// <param name="targets">The effective target settings.</param>
	/// <returns>The verdict.</returns>
	public static BodyGoalDto Evaluate(DateOnly date, IEnumerable<BodyGoalReading> readings, TargetSettings targets)
	{
		ArgumentNullException.ThrowIfNull(readings);
		ArgumentNullException.ThrowIfNull(targets);
		var kept = readings.Where(r => DateOnly.FromDateTime(r.MeasuredLocal) <= date).ToList();
		if (kept.Count == 0)
		{
			return new BodyGoalDto { Date = date, WindowDays = WindowDays, Targets = targets, BandPosition = WeightBandPosition.Unknown, LeanStatus = LeanMassStatus.Unknown };
		}

		var last = kept.Max(r => r.MeasuredLocal);
		var lastReadingDate = DateOnly.FromDateTime(last);
		var min = (decimal?)targets.WeightMinKg;
		var max = (decimal?)targets.WeightMaxKg;
		var floor = (decimal?)targets.LeanMassFloorKg;
		var weightTrendKg = WeightTrend.Calculate(kept.Select(r => new WeightReading { MeasuredLocal = r.MeasuredLocal, WeightKg = r.WeightKg }))[last];
		var fatFree = kept.Where(r => r.FatFreeKg is not null).Select(r => (r.MeasuredLocal, FatFree: r.FatFreeKg!.Value)).ToList();
		var fatFreeTrendKg = fatFree.Count == 0 ? (decimal?)null : WeightTrend.Calculate(fatFree.Select(f => new WeightReading { MeasuredLocal = f.MeasuredLocal, WeightKg = f.FatFree }))[fatFree.Max(f => f.MeasuredLocal)];
		var weightRate = Rate(kept.Select(r => (r.MeasuredLocal, r.WeightKg)), last);
		var fatFreeRate = Rate(fatFree.Select(f => (f.MeasuredLocal, f.FatFree)), last);

		var bandPosition = WeightBandPosition.Unknown;
		decimal? bandDistance = null;
		if (max is not null && weightTrendKg > max)
		{
			bandPosition = WeightBandPosition.Above;
			bandDistance = weightTrendKg - max.Value;
		}
		else if (min is not null && weightTrendKg < min)
		{
			bandPosition = WeightBandPosition.Below;
			bandDistance = min.Value - weightTrendKg;
		}
		else if (min is not null || max is not null)
		{
			bandPosition = WeightBandPosition.InBand;
			bandDistance = 0m;
		}

		// The ETA projects from the unrounded distance (ANALYTICS.md §11.7); only the reported distance is rounded.
		var bandDistanceKg = Round(bandDistance);

		DateOnly? bandEta = null;
		if (bandPosition == WeightBandPosition.Above && weightRate is < 0)
		{
			bandEta = ProjectEta(lastReadingDate, bandDistance!.Value, -weightRate.Value);
		}
		else if (bandPosition == WeightBandPosition.Below && weightRate is > 0)
		{
			bandEta = ProjectEta(lastReadingDate, bandDistance!.Value, weightRate.Value);
		}

		decimal? leanShare = null;
		if (weightRate is <= CutRateKgPerWeek && fatFreeRate is not null)
		{
			leanShare = fatFreeRate / weightRate;
		}

		var floorMarginKg = fatFreeTrendKg is not null && floor is not null ? fatFreeTrendKg.Value - floor.Value : (decimal?)null;
		var leanStatus = LeanStatus(fatFreeTrendKg, floor, fatFreeRate, floorMarginKg, leanShare);
		return new BodyGoalDto
		{
			Date = date,
			LastReadingDate = lastReadingDate,
			WindowDays = WindowDays,
			Targets = targets,
			WeightTrendKg = weightTrendKg,
			WeightRateKgPerWeek = Round(weightRate),
			BandPosition = bandPosition,
			BandDistanceKg = bandDistanceKg,
			BandEta = bandEta,
			FatFreeTrendKg = fatFreeTrendKg,
			FatFreeRateKgPerWeek = Round(fatFreeRate),
			FloorMarginKg = floorMarginKg is null ? null : Rounding.Round(floorMarginKg.Value, 2),
			LeanShare = leanShare is null ? null : Rounding.Round(leanShare.Value, 2),
			LeanStatus = leanStatus,
		};
	}

	// The first match in the order of ANALYTICS.md §11: below floor > near floor > losing lean > ok.
	private static LeanMassStatus LeanStatus(decimal? fatFreeTrendKg, decimal? floor, decimal? fatFreeRate, decimal? floorMarginKg, decimal? leanShare)
	{
		if (fatFreeTrendKg is null)
		{
			return LeanMassStatus.Unknown;
		}

		if (floor is not null && fatFreeTrendKg < floor)
		{
			return LeanMassStatus.BelowFloor;
		}

		if (floor is not null && fatFreeRate is < 0 && floorMarginKg!.Value / -fatFreeRate.Value <= FloorHorizonWeeks)
		{
			return LeanMassStatus.NearFloor;
		}

		if (leanShare is >= LeanShareLimit)
		{
			return LeanMassStatus.LosingLean;
		}

		if (floor is null && leanShare is null)
		{
			return LeanMassStatus.Unknown;
		}

		return LeanMassStatus.Ok;
	}

	// The least-squares slope of the raw readings in the 28-day window before the last reading, per week, in decimal; null below the minimum count or span.
	private static decimal? Rate(IEnumerable<(DateTime Instant, decimal Value)> observations, DateTime last)
	{
		var window = observations
			.GroupBy(o => o.Instant)
			.Select(g => (Instant: g.Key, Value: g.Average(o => o.Value)))
			.Where(o => o.Instant >= last.AddDays(-WindowDays) && o.Instant <= last)
			.OrderBy(o => o.Instant)
			.ToList();
		if (window.Count < MinimumObservations)
		{
			return null;
		}

		var span = (decimal)(window[^1].Instant - window[0].Instant).TotalDays;
		if (span < MinimumSpanDays)
		{
			return null;
		}

		var xs = window.Select(o => (decimal)(o.Instant - last).TotalDays).ToList();
		var ys = window.Select(o => o.Value).ToList();
		var meanX = xs.Sum() / xs.Count;
		var meanY = ys.Sum() / ys.Count;
		var numerator = xs.Zip(ys, (x, y) => (x - meanX) * (y - meanY)).Sum();
		var denominator = xs.Sum(x => (x - meanX) * (x - meanX));
		return numerator / denominator * 7;
	}

	private static DateOnly? ProjectEta(DateOnly from, decimal distanceKg, decimal ratePerWeek)
	{
		var days = Math.Ceiling(distanceKg / ratePerWeek * 7);
		return days > MaxEtaDays ? null : from.AddDays((int)days);
	}

	private static decimal? Round(decimal? value) => value is null ? null : Rounding.Round(value.Value, 2);
}
