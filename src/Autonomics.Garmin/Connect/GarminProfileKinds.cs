using System.Collections.Generic;

namespace Autonomics.Garmin.Connect;

/// <summary>The four profile payload kinds, as in the <c>garmin_profile_raw.kind</c> check constraint.</summary>
public static class GarminProfileKinds
{
	public const string Gear = "gear";

	public static IReadOnlyList<string> All { get; } = ["user_profile", "devices", Gear, "personal_records"];
}
