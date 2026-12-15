using Autonomics.Garmin.Fit;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

/// <summary>The SDK exercise names as the extractor serves them: the category constant name and the words of the subcategory, else of the category.</summary>
public sealed class ExerciseNamesTests
{
	[Theory]
	[InlineData((ushort)28, (ushort)0, "Squat", "Leg Press")]
	[InlineData((ushort)15, (ushort)1, "LegCurl", "Weighted Leg Curl")]
	[InlineData((ushort)6, (ushort)34, "Crunch", "Weighted Leg Extensions")]
	[InlineData((ushort)2, (ushort)65535, "Cardio", "Cardio")]
	[InlineData((ushort)34, (ushort)0, "CardioSensors", "Cardio Sensors")]
	[InlineData((ushort)28, (ushort)60000, "Squat", "Squat")]
	[InlineData((ushort)65534, (ushort)0, "Unknown", "Unknown")]
	[InlineData((ushort)65535, (ushort)65535, null, "Unknown")]
	[InlineData((ushort)9999, null, null, "Unknown")]
	[InlineData(null, null, null, "Unknown")]
	public void OfShouldNameTheCategoryAndTheExercise(ushort? category, ushort? subCategory, string? expectedCategory, string expectedExercise)
	{
		// Act
		var (categoryName, exercise) = ExerciseNames.Of(category, subCategory);

		// Assert
		categoryName.ShouldBe(expectedCategory);
		exercise.ShouldBe(expectedExercise);
	}

	[Theory]
	[InlineData("LegPress", "Leg Press")]
	[InlineData("_3WayCalfRaise", "3 Way Calf Raise")]
	[InlineData("UBoat", "U Boat")]
	[InlineData("TBarRow", "T Bar Row")]
	[InlineData("Stretch90_90", "Stretch 90 90")]
	[InlineData("45DegreePlank", "45 Degree Plank")]
	public void WordsShouldSplitTheConstantNameIntoWords(string constantName, string expected)
	{
		// Act
		var words = ExerciseNames.Words(constantName);

		// Assert
		words.ShouldBe(expected);
	}
}
