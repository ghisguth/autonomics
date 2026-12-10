namespace Autonomics.Garmin.Connect;

/// <summary>The data, verbatim.</summary>
/// <typeparam name="T">The payload type.</typeparam>
/// <param name="Value">The payload.</param>
public sealed record GarminFetched<T>(T Value) : GarminFetch<T>
{
	public sealed override string ToString() => GarminSizes.Describe("Fetched", Value);
}
