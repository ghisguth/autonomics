using Autonomics.Analytics.Projections;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class BodyMeasurementProjectorTests
{
	private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

	[Fact]
	public void VersionShouldBeOne()
	{
		// Arrange / Act / Assert
		BodyMeasurementProjector.Version.ShouldBe(1);
	}

	[Fact]
	public void ProjectShouldCopyTheReadingAndSetKeyDateUploadAndVersion()
	{
		// Arrange
		var reading = Scale(At(3, 1, 7, 10), 82m, 21.5m);

		// Act
		var row = BodyMeasurementProjector.Project([Upload(7, Day1, FitIndexKind.Scale, reading)]).ShouldHaveSingleItem();

		// Assert
		row.Kind.ShouldBe(FitIndexKind.Scale);
		row.MeasuredLocal.ShouldBe(At(3, 1, 7, 10));
		row.Date.ShouldBe(new DateOnly(2026, 3, 1));
		row.Seq.ShouldBe(0);
		row.UploadId.ShouldBe(7);
		row.ProjectorVersion.ShouldBe(BodyMeasurementProjector.Version);
		row.WeightKg.ShouldBe(82m);
		row.BodyFatPercent.ShouldBe(21.5m);
	}

	[Fact]
	public void ProjectShouldTakeTheNewestUploadByUploadedAtThenIdInsideItsSpan()
	{
		// Arrange: ids are the reverse of the upload times, then two uploads share one time and the higher id is newer.
		var older = Upload(9, Day1, FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 80m));
		var newer = Upload(1, Day1.AddDays(1), FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 81m), Scale(At(3, 2, 7, 0), 81m));
		var tieLow = Upload(2, Day1.AddDays(2), FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 82m), Scale(At(3, 2, 7, 0), 82m));
		var tieHigh = Upload(3, Day1.AddDays(2), FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 83m), Scale(At(3, 2, 7, 0), 83m));

		// Act
		var rows = BodyMeasurementProjector.Project([older, tieHigh, newer, tieLow]);

		// Assert
		rows.Select(r => (r.WeightKg, r.UploadId)).ShouldBe([(83m, 3L), (83m, 3L)]);
		BodyMeasurementProjector.Project([older, newer]).Select(r => r.UploadId).ShouldBe([1L, 1L]);
	}

	[Fact]
	public void ProjectShouldDropAReadingTheNewestUploadLacksInsideItsSpan()
	{
		// Arrange
		var older = Upload(1, Day1, FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 81m), Scale(At(3, 3, 7, 0), 82m));
		var newer = Upload(2, Day1.AddDays(1), FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80.5m), Scale(At(3, 3, 7, 0), 82.5m));

		// Act
		var rows = BodyMeasurementProjector.Project([older, newer]);

		// Assert
		rows.Select(r => (r.MeasuredLocal.Day, r.WeightKg, r.UploadId)).ShouldBe([(1, 80.5m, 2L), (3, 82.5m, 2L)]);
	}

	[Fact]
	public void ProjectShouldKeepAnOlderReadingOutsideAPartialUploadsSpan()
	{
		// Arrange
		var older = Upload(1, Day1, FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 81m), Scale(At(3, 3, 7, 0), 82m), Scale(At(3, 4, 7, 0), 83m));
		var partial = Upload(2, Day1.AddDays(1), FitIndexKind.Scale, Scale(At(3, 2, 7, 0), 81.5m), Scale(At(3, 3, 7, 0), 82.5m));

		// Act
		var rows = BodyMeasurementProjector.Project([partial, older]);

		// Assert
		rows.Select(r => (r.MeasuredLocal.Day, r.WeightKg, r.UploadId)).ShouldBe([(1, 80m, 1L), (2, 81.5m, 2L), (3, 82.5m, 2L), (4, 83m, 1L)]);
	}

	[Fact]
	public void ProjectShouldDecideTheSpanPerKind()
	{
		// Arrange: a newer tape upload must not cover scale readings.
		var scale = Upload(1, Day1, FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 81m));
		var tape = Upload(2, Day1.AddDays(1), FitIndexKind.Tape, Tape(At(3, 1, 7, 0), 38m), Tape(At(3, 3, 7, 0), 38.5m));

		// Act
		var rows = BodyMeasurementProjector.Project([tape, scale]);

		// Assert
		rows.Select(r => (r.Kind, r.MeasuredLocal.Day, r.UploadId)).ShouldBe([(FitIndexKind.Scale, 1, 1L), (FitIndexKind.Scale, 2, 1L), (FitIndexKind.Tape, 1, 2L), (FitIndexKind.Tape, 3, 2L)]);
	}

	[Fact]
	public void ProjectShouldWinWholeRowsWithoutMergingCells()
	{
		// Arrange
		var older = Upload(1, Day1, FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m, 20m));
		var newer = Upload(2, Day1.AddDays(1), FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 81m, null));

		// Act
		var row = BodyMeasurementProjector.Project([older, newer]).ShouldHaveSingleItem();

		// Assert
		row.WeightKg.ShouldBe(81m);
		row.BodyFatPercent.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldCollapseIdenticalRowsAndNumberDifferentOnesOfOneSecondInFileOrder()
	{
		// Arrange: A, B, A at one second is two readings; the file is newest first so B stays before the second distinct A only by file order.
		var a = Scale(At(3, 1, 7, 0), 82m);
		var b = Scale(At(3, 1, 7, 0), 81.5m);
		var other = Scale(At(3, 1, 18, 0), 80m);

		// Act
		var rows = BodyMeasurementProjector.Project([Upload(1, Day1, FitIndexKind.Scale, other, b, a, a)]);

		// Assert
		rows.Select(r => (r.MeasuredLocal.Hour, r.Seq, r.WeightKg)).ShouldBe([(7, 0, 81.5m), (7, 1, 82m), (18, 0, 80m)]);
	}

	[Fact]
	public void ProjectShouldSortByKindThenTimeThenSeqAndSetTheDateFromTheLocalTimestamp()
	{
		// Arrange
		var upload = Upload(1, Day1, FitIndexKind.Scale, Scale(At(3, 2, 23, 59), 80m), Scale(At(3, 1, 0, 1), 81m));
		var tape = Upload(2, Day1, FitIndexKind.Tape, Tape(At(3, 1, 7, 0), 38m));

		// Act
		var rows = BodyMeasurementProjector.Project([tape, upload]);

		// Assert
		rows.Select(r => (r.Kind, r.MeasuredLocal)).ShouldBe([(FitIndexKind.Scale, At(3, 1, 0, 1)), (FitIndexKind.Scale, At(3, 2, 23, 59)), (FitIndexKind.Tape, At(3, 1, 7, 0))]);
		rows.Select(r => r.Date).ShouldBe([new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 1)]);
	}

	[Fact]
	public void ProjectShouldIgnoreAnUploadWithNoReadings()
	{
		// Arrange
		var older = Upload(1, Day1, FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m));
		var empty = Upload(2, Day1.AddDays(1), FitIndexKind.Scale);

		// Act
		var rows = BodyMeasurementProjector.Project([older, empty]);

		// Assert
		rows.ShouldHaveSingleItem().UploadId.ShouldBe(1);
	}

	[Fact]
	public void CollapseShouldKeepTheFirstOfIdenticalRowsInOrder()
	{
		// Arrange
		var a = Scale(At(3, 1, 7, 0), 80m);
		var b = Scale(At(3, 1, 7, 0), 81m);

		// Act
		var rows = BodyMeasurementProjector.Collapse([b, a, b, a]);

		// Assert
		rows.ShouldBe([b, a]);
	}

	private static DateTime At(int month, int day, int hour, int minute) => new(2026, month, day, hour, minute, 0, DateTimeKind.Unspecified);

	private static FitIndexUploadInput Upload(long id, DateTimeOffset uploadedAt, FitIndexKind kind, params FitIndexReading[] readings) => new(id, uploadedAt, kind, readings);

	private static FitIndexReading Scale(DateTime time, decimal weight, decimal? bodyFat = 21m) => new() { Kind = FitIndexKind.Scale, MeasuredLocal = time, WeightKg = weight, BodyFatPercent = bodyFat };

	private static FitIndexReading Tape(DateTime time, decimal neck) => new() { Kind = FitIndexKind.Tape, MeasuredLocal = time, NeckCm = neck };
}
