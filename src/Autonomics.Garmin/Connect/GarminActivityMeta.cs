using System.Globalization;

namespace Autonomics.Garmin.Connect;

/// <summary>One element of the activity list, verbatim.</summary>
/// <param name="ActivityId">The activity id.</param>
/// <param name="Json">The element's raw JSON text.</param>
public sealed record GarminActivityMeta(long ActivityId, string Json)
{
	public sealed override string ToString() => $"GarminActivityMeta({ActivityId.ToString(CultureInfo.InvariantCulture)}, {Json.Length.ToString(CultureInfo.InvariantCulture)} chars)";
}
