using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The hypothesis engine's run over the whole history (<c>GET /api/hypotheses</c>): the 14 POC tests with their verdicts and the H4 lag scan.</summary>
public sealed class HypothesesResponse
{
	/// <summary>Gets the number of dense Monday-Sunday weeks the history spans.</summary>
	public required int Weeks { get; init; }

	/// <summary>Gets the first week's Monday, <see langword="null"/> without any reading.</summary>
	public DateOnly? FirstWeek { get; init; }

	/// <summary>Gets the last week's Monday, <see langword="null"/> without any reading.</summary>
	public DateOnly? LastWeek { get; init; }

	/// <summary>Gets the tests that entered the Benjamini-Hochberg family.</summary>
	public required int FamilySize { get; init; }

	/// <summary>Gets the 14 tests in definition order.</summary>
	public required IReadOnlyList<HypothesisDto> Tests { get; init; }

	/// <summary>Gets the H4 lag scan, lags 1 to 10, oldest lag first.</summary>
	public required IReadOnlyList<HypothesisLagDto> AerobicHighLagScan { get; init; }
}
