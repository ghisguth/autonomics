namespace Autonomics.Analytics.Rollups;

/// <summary>The coarse kind of an activity as the summary and weekly rollups count it.</summary>
public enum ActivityKind
{
	/// <summary>Anything that is not one of the others (walks, hikes, cycling, no type at all).</summary>
	Other,

	/// <summary>A run: the run classification gave it a workout type.</summary>
	Run,

	/// <summary>A strength session.</summary>
	Strength,

	/// <summary>A swim.</summary>
	Swim,
}
