namespace Autonomics.Options;

/// <summary>The calendar the user lives by: one IANA time zone, required, with no default (a silent UTC default would shift every day boundary).</summary>
internal sealed class CalendarOptions
{
	/// <summary>The configuration section (<c>Calendar:TimeZone</c>).</summary>
	public const string Section = "Calendar";

	/// <summary>Gets or sets the IANA id of the time zone days are counted in, for example <c>America/Los_Angeles</c>.</summary>
	public string? TimeZone { get; set; }
}
