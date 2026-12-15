using Autonomics.Models;
using Autonomics.Storage;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Storage;

public sealed class WireValuesTests
{
	[Theory]
	[InlineData(SyncRunStatus.Running, "running")]
	[InlineData(SyncRunStatus.Succeeded, "succeeded")]
	[InlineData(SyncRunStatus.Partial, "partial")]
	[InlineData(SyncRunStatus.Failed, "failed")]
	[InlineData(SyncRunStatus.Skipped, "skipped")]
	[InlineData(SyncRunStatus.Stub, "stub")]
	public void SyncRunStatusShouldMapToTheTextTheMigrationAllows(SyncRunStatus status, string text)
	{
		// Arrange / Act
		var stored = WireValues.ToText(status);
		var parsed = WireValues.ParseStatus(text);

		// Assert
		stored.ShouldBe(text);
		parsed.ShouldBe(status);
	}

	[Theory]
	[InlineData(HrZoneMethod.PercentMax, "percent_max")]
	[InlineData(HrZoneMethod.Hrr, "hrr")]
	[InlineData(HrZoneMethod.Garmin, "garmin")]
	public void HrZoneMethodShouldMapToTheTextTheMigrationAllows(HrZoneMethod method, string text)
	{
		// Arrange / Act
		var stored = WireValues.ToText(method);
		var parsed = WireValues.ParseHrZoneMethod(text);

		// Assert
		stored.ShouldBe(text);
		parsed.ShouldBe(method);
	}

	[Fact]
	public void UnknownHrZoneMethodTextShouldThrow()
	{
		// Arrange / Act / Assert
		Should.Throw<InvalidOperationException>(() => WireValues.ParseHrZoneMethod("percentMax"));
	}

	[Theory]
	[InlineData(FitIndexKind.Scale, "scale")]
	[InlineData(FitIndexKind.Tape, "tape")]
	public void FitIndexKindShouldMapToTheTextTheMigrationAllows(FitIndexKind kind, string text)
	{
		// Arrange / Act
		var stored = WireValues.ToText(kind);
		var parsed = WireValues.ParseFitIndexKind(text);

		// Assert
		stored.ShouldBe(text);
		parsed.ShouldBe(kind);
	}

	[Fact]
	public void UnknownFitIndexKindTextShouldThrow()
	{
		// Arrange / Act / Assert
		Should.Throw<InvalidOperationException>(() => WireValues.ParseFitIndexKind("Scale"));
	}

	[Theory]
	[InlineData(DayTag.Illness, "illness")]
	[InlineData(DayTag.Travel, "travel")]
	[InlineData(DayTag.Alcohol, "alcohol")]
	[InlineData(DayTag.Injury, "injury")]
	[InlineData(DayTag.Race, "race")]
	[InlineData(DayTag.Fast, "fast")]
	public void DayTagShouldMapToTheTextTheMigrationAllows(DayTag tag, string text)
	{
		// Arrange / Act
		var stored = WireValues.ToText(tag);
		var parsed = WireValues.ParseDayTag(text);

		// Assert
		stored.ShouldBe(text);
		parsed.ShouldBe(tag);
	}
}
