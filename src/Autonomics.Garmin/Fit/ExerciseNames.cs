using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

using Dynastream.Fit;

namespace Autonomics.Garmin.Fit;

/// <summary>Names FIT set categories and subcategories with the SDK's own constants, read once by reflection.</summary>
internal static class ExerciseNames
{
	private const string Unknown = "Unknown";
	private const string Invalid = "Invalid";
	private const string ExerciseNameSuffix = "ExerciseName";

	private static readonly Dictionary<ushort, string> Categories = BuildCategories();
	private static readonly Dictionary<string, Dictionary<ushort, string>> SubCategories = BuildSubCategories();

	/// <summary>Names a category and its subcategory.</summary>
	/// <param name="category">The category number, or <see langword="null"/>.</param>
	/// <param name="subCategory">The subcategory number, or <see langword="null"/>.</param>
	/// <returns>The category constant name (or <see langword="null"/> for missing, invalid or undefined), and the words of the subcategory constant, else of the category, else <c>Unknown</c>.</returns>
	public static (string? Category, string Exercise) Of(ushort? category, ushort? subCategory)
	{
		var categoryName = category is { } value && Categories.TryGetValue(value, out var name) && !IsInvalid(name) ? name : null;
		var exercise = subCategory is { } sub && categoryName is not null && SubCategories.TryGetValue(categoryName, out var table) && table.TryGetValue(sub, out var subName) && !IsInvalid(subName)
			? Words(subName)
			: categoryName is not null
				? Words(categoryName)
				: Unknown;
		return (categoryName, exercise);
	}

	/// <summary>Turns a constant name into words: a leading <c>_</c> is dropped, every other <c>_</c> becomes a space, and a space goes before each upper-case letter not at the start and at every letter/digit boundary.</summary>
	/// <param name="constantName">The SDK constant name.</param>
	/// <returns>The words, never with a double space.</returns>
	public static string Words(string constantName)
	{
		ArgumentNullException.ThrowIfNull(constantName);
		var text = constantName.TrimStart('_');
		var words = new StringBuilder(text.Length + 4);
		for (var i = 0; i < text.Length; i++)
		{
			if (i > 0 && NeedsSpace(text, i) && words.Length > 0 && words[^1] != ' ')
			{
				words.Append(' ');
			}

			if (text[i] != '_')
			{
				words.Append(text[i]);
			}
		}

		return words.ToString();
	}

	private static bool NeedsSpace(string text, int i)
	{
		var c = text[i];
		var p = text[i - 1];
		return c == '_' || char.IsUpper(c) || (char.IsLetter(p) && char.IsDigit(c)) || (char.IsDigit(p) && char.IsLetter(c));
	}

	private static bool IsInvalid(string name) => string.Equals(name, Invalid, StringComparison.Ordinal);

	private static Dictionary<ushort, string> BuildCategories() =>
		typeof(ExerciseCategory).GetFields(BindingFlags.Public | BindingFlags.Static).ToDictionary(f => (ushort)f.GetValue(null)!, f => f.Name);

	private static Dictionary<string, Dictionary<ushort, string>> BuildSubCategories() =>
		typeof(ExerciseCategory).Assembly.GetTypes()
			.Where(t => t.Name.EndsWith(ExerciseNameSuffix, StringComparison.Ordinal))
			.ToDictionary(t => t.Name[..^ExerciseNameSuffix.Length], t => t.GetFields(BindingFlags.Public | BindingFlags.Static).ToDictionary(f => (ushort)f.GetValue(null)!, f => f.Name), StringComparer.Ordinal);
}
