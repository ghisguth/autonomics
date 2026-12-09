using System;
using System.Text.Json;

namespace Autonomics.Analytics.Projections;

/// <summary>
/// Reads values out of a Garmin payload by path. A segment is a property name, or <c>[0]</c> for "the first element when
/// the payload is a list" that is skipped when it is an object: Garmin returns either shape for several endpoints
/// (ANALYTICS.md §1). Anything missing or of another kind is <see langword="null"/>, never an exception.
/// </summary>
internal static class JsonPath
{
	/// <summary>The path segment that takes a list's first element and passes an object through.</summary>
	public const string First = "[0]";

	/// <summary>Follows <paramref name="path"/> from <paramref name="root"/>.</summary>
	/// <param name="root">The payload, or <see langword="null"/> when the endpoint has no row.</param>
	/// <param name="path">The segments.</param>
	/// <returns>The element found, or <see langword="null"/>.</returns>
	public static JsonElement? Find(JsonElement? root, params string[] path)
	{
		ArgumentNullException.ThrowIfNull(path);
		var current = root;
		foreach (var segment in path)
		{
			if (current is not { } element)
			{
				return null;
			}

			current = Step(element, segment);
		}

		return current;
	}

	/// <summary>Returns the value as a decimal.</summary>
	/// <param name="element">The element.</param>
	/// <returns>The number, or <see langword="null"/> for any other kind or a number decimal cannot hold.</returns>
	public static decimal? Number(JsonElement? element) =>
		element is { ValueKind: JsonValueKind.Number } number && number.TryGetDecimal(out var value) ? value : null;

	/// <summary>Returns the value as an integer, rounding midpoints away from zero.</summary>
	/// <param name="element">The element.</param>
	/// <returns>The rounded number, or <see langword="null"/> for any other kind or a number an integer cannot hold.</returns>
	public static int? Integer(JsonElement? element)
	{
		var value = Number(element);
		if (value is not { } number)
		{
			return null;
		}

		var rounded = Math.Round(number, MidpointRounding.AwayFromZero);
		return rounded is >= int.MinValue and <= int.MaxValue ? (int)rounded : null;
	}

	/// <summary>Returns the value as text.</summary>
	/// <param name="element">The element.</param>
	/// <returns>The string, or <see langword="null"/> for any other kind.</returns>
	public static string? Text(JsonElement? element) =>
		element is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

	private static JsonElement? Step(JsonElement element, string segment)
	{
		if (segment == First)
		{
			if (element.ValueKind == JsonValueKind.Array)
			{
				return element.GetArrayLength() > 0 ? element[0] : null;
			}

			return element.ValueKind == JsonValueKind.Object ? element : null;
		}

		return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(segment, out var child) ? child : null;
	}
}
