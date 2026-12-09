namespace Autonomics.Garmin.Fit;

/// <summary>Where an activity's heart rate came from.</summary>
public enum HrSource
{
	/// <summary>The file has no heart rate.</summary>
	Unknown,

	/// <summary>The wrist sensor.</summary>
	Optical,

	/// <summary>A chest strap (a <c>device_info</c> with <c>device_type</c> 120).</summary>
	Strap,
}
