using System.Collections.Generic;
using System.Globalization;

namespace Autonomics.Garmin.Connect;

/// <summary>Prints the size of a payload, never its content.</summary>
internal static class GarminSizes
{
	public static string Describe<T>(string name, T value) => value switch
	{
		string text => $"{name}({text.Length.ToString(CultureInfo.InvariantCulture)} chars)",
		byte[] bytes => $"{name}({bytes.Length.ToString(CultureInfo.InvariantCulture)} bytes)",
		IReadOnlyCollection<GarminActivityMeta> list => $"{name}({list.Count.ToString(CultureInfo.InvariantCulture)} activities)",
		_ => name,
	};
}
