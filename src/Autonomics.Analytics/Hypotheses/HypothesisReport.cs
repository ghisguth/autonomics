using System;
using System.Collections.Generic;

namespace Autonomics.Analytics.Hypotheses;

/// <summary>The hypothesis engine's output over one run of weeks (docs/architecture/ANALYTICS.md §12).</summary>
/// <param name="Weeks">The number of weeks.</param>
/// <param name="FirstWeek">The first week, null without weeks.</param>
/// <param name="LastWeek">The last week, null without weeks.</param>
/// <param name="FamilySize">The tests that entered the Benjamini-Hochberg family.</param>
/// <param name="Tests">The 14 tests in definition order.</param>
/// <param name="AerobicHighLagScan">The H4 lag scan, lags 1 to <c>MaxScanLag</c>.</param>
public sealed record HypothesisReport(int Weeks, DateOnly? FirstWeek, DateOnly? LastWeek, int FamilySize, IReadOnlyList<HypothesisResult> Tests, IReadOnlyList<HypothesisLagScanRow> AerobicHighLagScan);
