using Autonomics.Garmin.Fit;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

/// <summary>The FIT set messages of the committed strength sample, decoded through the public extractor.</summary>
public sealed class FitStrengthSetExtractorTests
{
	[Fact]
	public void StrengthSampleShouldGiveTheActiveSetsInFileOrder()
	{
		// Act
		var sets = FitStrengthSetExtractor.Extract(ReadZip("90000000011")).ShouldNotBeNull();

		// Assert
		sets.Select(s => s.Category).ShouldBe(["Cardio", "Squat", "Squat", "Squat", "LegCurl", "LegCurl", "LegCurl", "Crunch", "Crunch", "Crunch"]);
		sets.Select(s => s.Exercise).ShouldBe(["Cardio", "Leg Press", "Leg Press", "Leg Press", "Weighted Leg Curl", "Weighted Leg Curl", "Weighted Leg Curl", "Weighted Leg Extensions", "Weighted Leg Extensions", "Weighted Leg Extensions"]);
		sets.Select(s => s.Reps).ShouldBe([null, 12, 12, 12, 20, 20, 20, 20, 20, 20]);
		sets.Select(s => s.WeightKg).ShouldBe([null, 267m, 267m, 267m, 36.5m, 36.5m, 36.5m, 36.5m, 36.5m, 36.5m]);
		sets.Select(s => s.DurationS).ShouldBe([247.49m, 35.857m, 23.968m, 28.31m, 37.326m, 41.568m, 157.583m, 31.304m, 35.246m, 82.719m]);
	}

	[Fact]
	public void RunSampleShouldGiveAnEmptyList()
	{
		// Act
		var sets = FitStrengthSetExtractor.Extract(ReadZip("90000000010"));

		// Assert
		sets.ShouldNotBeNull().ShouldBeEmpty();
	}

	[Fact]
	public void GpxZipShouldGiveNull()
	{
		// Act
		var sets = FitStrengthSetExtractor.Extract(FitZipBuilder.GpxZip());

		// Assert
		sets.ShouldBeNull();
	}

	private static byte[] ReadZip(string id) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", $"{id}.zip"));
}
