namespace Autonomics.Garmin.Connect;

/// <summary>Garmin has nothing for this call (an empty body, or no file).</summary>
/// <typeparam name="T">The payload type.</typeparam>
public sealed record GarminNoData<T> : GarminFetch<T>;
