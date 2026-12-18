using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The strength progression of a range (<c>GET /api/strength</c>): cadence, total tonnage and one table per routine.</summary>
public sealed class StrengthResponse
{
	/// <summary>Gets the first day of the range.</summary>
	public required DateOnly From { get; init; }

	/// <summary>Gets the last day of the range (inclusive).</summary>
	public required DateOnly To { get; init; }

	/// <summary>Gets the strength sessions of the range, every routine together.</summary>
	public required int Sessions { get; init; }

	/// <summary>Gets the days from the first to the last session, both counted; 0 without a session.</summary>
	public required int SpanDays { get; init; }

	/// <summary>Gets the sessions per week over <see cref="SpanDays"/> (1 decimal); <see langword="null"/> without a session.</summary>
	public decimal? SessionsPerWeek { get; init; }

	/// <summary>Gets the tonnage of all sessions in kilograms (1 decimal), summed unrounded; <see langword="null"/> when no session has a positive volume.</summary>
	public decimal? TotalTonnageKg { get; init; }

	/// <summary>Gets the sets per week over the requested range (1 decimal); <see langword="null"/> when no session has a set count.</summary>
	public decimal? SetsPerWeek { get; init; }

	/// <summary>Gets the work minutes (moving time) per week over the requested range (1 decimal); <see langword="null"/> when no session has moving time.</summary>
	public decimal? WorkMinutesPerWeek { get; init; }

	/// <summary>Gets the planned strength sessions per week the range is judged against.</summary>
	public required int PlannedSessionsPerWeek { get; init; }

	/// <summary>Gets the sessions the plan asked for over the range (1 decimal): weeks times <see cref="PlannedSessionsPerWeek"/>.</summary>
	public required decimal PlannedSessions { get; init; }

	/// <summary>Gets done against planned as a percentage (1 decimal); <see langword="null"/> when no sessions are planned.</summary>
	public decimal? CompliancePercent { get; init; }

	/// <summary>Gets the routines sorted ordinally by name.</summary>
	public required IReadOnlyList<StrengthRoutineDto> Routines { get; init; }
}
