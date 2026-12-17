using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>How the floors of an HR zone profile were made (<c>hr_zone_profiles.method</c>); consumers use only the floors.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum HrZoneMethod
{
	/// <summary>Floors at 50, 60, 70, 80 and 90 percent of the maximum heart rate.</summary>
	[JsonStringEnumMemberName("percentMax")]
	PercentMax,

	/// <summary>Floors at the same fractions of the heart rate reserve above the resting heart rate.</summary>
	[JsonStringEnumMemberName("hrr")]
	Hrr,

	/// <summary>Floors taken as given from the watch.</summary>
	[JsonStringEnumMemberName("garmin")]
	Garmin,
}
