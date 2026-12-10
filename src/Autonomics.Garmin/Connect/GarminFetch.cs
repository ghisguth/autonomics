using System.Collections.Generic;
using System.Globalization;

using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>The result of one Connect call: data, no data, or a failure. <c>ToString</c> shows sizes only, never a body.</summary>
/// <typeparam name="T">The payload: the body text, the activity metas or the file bytes.</typeparam>
public abstract record GarminFetch<T>
{
	private GarminFetch()
	{
	}

	/// <summary>The data, verbatim.</summary>
	/// <param name="Value">The payload.</param>
	public sealed record Fetched(T Value) : GarminFetch<T>
	{
		public sealed override string ToString() => Value switch
		{
			string text => $"Fetched({text.Length.ToString(CultureInfo.InvariantCulture)} chars)",
			byte[] bytes => $"Fetched({bytes.Length.ToString(CultureInfo.InvariantCulture)} bytes)",
			IReadOnlyCollection<GarminActivityMeta> list => $"Fetched({list.Count.ToString(CultureInfo.InvariantCulture)} activities)",
			_ => "Fetched",
		};
	}

	/// <summary>Garmin has nothing for this call (an empty body, or no file).</summary>
	public sealed record NoData : GarminFetch<T>;

	/// <summary>The call failed.</summary>
	/// <param name="Failure">Why.</param>
	/// <param name="Step">The printable facts of the request, null when no request was sent.</param>
	public sealed record Failed(GarminFetchFailure Failure, StepResult? Step) : GarminFetch<T>;
}
