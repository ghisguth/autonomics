namespace Autonomics.Garmin.Connect;

/// <summary>The result of one Connect call: <see cref="GarminFetched{T}"/>, <see cref="GarminNoData{T}"/> or <see cref="GarminFetchFailed{T}"/>. The union is closed (the constructor is internal). <c>ToString</c> shows sizes only, never a body.</summary>
/// <typeparam name="T">The payload: the body text, the activity metas or the file bytes.</typeparam>
public abstract record GarminFetch<T>
{
	internal GarminFetch()
	{
	}
}
