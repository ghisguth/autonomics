using Autonomics.Analytics.Projections;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class BodyMeasurementProjectorTests
{
	[Fact]
	public void VersionShouldBeTwo()
	{
		// Arrange / Act / Assert
		BodyMeasurementProjector.Version.ShouldBe(2);
	}

	[Fact]
	public void ProjectShouldCopyTheReadingAndSetKeyDateUploadAndVersion()
	{
		// Arrange
		var reading = Scale(At(3, 1, 7, 10), 82m, 21.5m);

		// Act
		var row = BodyMeasurementProjector.Project([Upload(7, "07", FitIndexKind.Scale, reading)]).ShouldHaveSingleItem();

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
	public void ProjectShouldRankByLastReadingThenSha256NeverByIdInsideItsSpan()
	{
		// Arrange: the ids are the reverse of the ranks; the files that end on 3/3 beat the one that ends on 3/2, and of those the greater sha256 wins.
		var older = Upload(1, "ff", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 80m));
		var newer = Upload(9, "00", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 81m), Scale(At(3, 3, 7, 0), 81m));
		var tieLow = Upload(8, "01", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 82m), Scale(At(3, 3, 7, 0), 82m));
		var tieHigh = Upload(2, "02", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 83m), Scale(At(3, 3, 7, 0), 83m));

		// Act
		var rows = BodyMeasurementProjector.Project([older, tieHigh, newer, tieLow]);

		// Assert: 3/2 lies inside the winners' span and is absent from them, so it is dropped.
		rows.Select(r => (r.WeightKg, r.UploadId)).ShouldBe([(83m, 2L), (83m, 2L)]);
		BodyMeasurementProjector.Project([older, newer]).Select(r => r.UploadId).ShouldBe([9L, 9L]);
	}

	[Fact]
	public void ProjectShouldGiveTheSameRowsWhateverTheOrderAndTheIdsOfTheInput()
	{
		// Arrange
		var first = new[]
		{
			("aa", Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 81m), Scale(At(3, 3, 7, 0), 82m)),
			("bb", Scale(At(3, 1, 7, 0), 80.5m), Scale(At(3, 3, 7, 0), 82.5m), Scale(At(3, 4, 7, 0), 83m)),
			("cc", Scale(At(3, 3, 7, 0), 82.7m), Scale(At(3, 4, 7, 0), 83.2m), Scale(At(3, 5, 7, 0), 84m)),
		};
		var ascending = first.Select((f, i) => Upload(i + 1, f.Item1, FitIndexKind.Scale, f.Item2, f.Item3, f.Item4)).ToList();
		var renumbered = first.Reverse().Select((f, i) => Upload((i + 1) * 100, f.Item1, FitIndexKind.Scale, f.Item2, f.Item3, f.Item4)).ToList();

		// Act
		var one = BodyMeasurementProjector.Project(ascending);
		var other = BodyMeasurementProjector.Project(renumbered);

		// Assert
		other.Select(r => r with { UploadId = 0 }).ShouldBe(one.Select(r => r with { UploadId = 0 }));
		one.Count.ShouldBe(4);
	}

	[Fact]
	public void ProjectShouldDropAReadingTheNewestUploadLacksInsideItsSpan()
	{
		// Arrange
		var older = Upload(1, "01", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 81m), Scale(At(3, 3, 7, 0), 82m));
		var newer = Upload(2, "02", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80.5m), Scale(At(3, 3, 7, 0), 82.5m), Scale(At(3, 4, 7, 0), 83.5m));

		// Act
		var rows = BodyMeasurementProjector.Project([older, newer]);

		// Assert
		rows.Select(r => (r.MeasuredLocal.Day, r.WeightKg, r.UploadId)).ShouldBe([(1, 80.5m, 2L), (3, 82.5m, 2L), (4, 83.5m, 2L)]);
	}

	[Fact]
	public void ProjectShouldKeepAnOlderReadingOutsideAPartialUploadsSpan()
	{
		// Arrange: the partial export ends after the older one.
		var older = Upload(1, "01", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 81m), Scale(At(3, 3, 7, 0), 82m));
		var partial = Upload(2, "02", FitIndexKind.Scale, Scale(At(3, 3, 7, 0), 82.5m), Scale(At(3, 4, 7, 0), 83m));

		// Act
		var rows = BodyMeasurementProjector.Project([partial, older]);

		// Assert
		rows.Select(r => (r.MeasuredLocal.Day, r.WeightKg, r.UploadId)).ShouldBe([(1, 80m, 1L), (2, 81m, 1L), (3, 82.5m, 2L), (4, 83m, 2L)]);
	}

	[Fact]
	public void ProjectShouldKeepAReadingOneMicrosecondOutsideASpan()
	{
		// Arrange
		var edge = At(3, 3, 7, 0);
		var older = Upload(1, "01", FitIndexKind.Scale, Scale(edge.AddTicks(-10), 80m));
		var newer = Upload(2, "02", FitIndexKind.Scale, Scale(edge, 81m), Scale(At(3, 4, 7, 0), 82m));

		// Act
		var rows = BodyMeasurementProjector.Project([older, newer]);

		// Assert
		rows.Select(r => (r.WeightKg, r.UploadId)).ShouldBe([(80m, 1L), (81m, 2L), (82m, 2L)]);
	}

	[Fact]
	public void ProjectShouldProjectTheSameRowsFromOnlyTheFilesThePlannerNeeds()
	{
		// Arrange: 1 and 2 lie inside the spans of 3 and 4; 5 holds a reading in the gap between them, so it and both of them are needed.
		var uploads = new[]
		{
			Upload(1, "01", FitIndexKind.Scale, Scale(At(3, 1, 12, 0), 80m), Scale(At(3, 2, 12, 0), 80m)),
			Upload(2, "02", FitIndexKind.Scale, Scale(At(3, 3, 12, 0), 81m), Scale(At(3, 4, 12, 0), 81m)),
			Upload(3, "03", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 82m), Scale(At(3, 3, 7, 0), 82m)),
			Upload(4, "04", FitIndexKind.Scale, Scale(At(3, 3, 8, 0), 83m), Scale(At(3, 5, 7, 0), 83m)),
			Upload(5, "05", FitIndexKind.Scale, Scale(At(3, 3, 7, 30), 84m)),
		};
		var spans = uploads.Select(u => new FitIndexUploadSpan(u.Id, u.Kind, u.Sha256, FitIndexSpan.Of(u.Readings))).ToList();

		// Act
		var needed = FitIndexSpanPlanner.NeededIds(spans);

		// Assert
		BodyMeasurementProjector.Project(uploads.Where(u => needed.Contains(u.Id)).ToList()).ShouldBe(BodyMeasurementProjector.Project(uploads));
		needed.ShouldBe([3L, 4L, 5L]);
	}

	[Fact]
	public void ProjectShouldDecideTheSpanPerKind()
	{
		// Arrange: a newer tape upload must not cover scale readings.
		var scale = Upload(1, "01", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m), Scale(At(3, 2, 7, 0), 81m));
		var tape = Upload(2, "02", FitIndexKind.Tape, Tape(At(3, 1, 7, 0), 38m), Tape(At(3, 3, 7, 0), 38.5m));

		// Act
		var rows = BodyMeasurementProjector.Project([tape, scale]);

		// Assert
		rows.Select(r => (r.Kind, r.MeasuredLocal.Day, r.UploadId)).ShouldBe([(FitIndexKind.Scale, 1, 1L), (FitIndexKind.Scale, 2, 1L), (FitIndexKind.Tape, 1, 2L), (FitIndexKind.Tape, 3, 2L)]);
	}

	[Fact]
	public void ProjectShouldWinWholeRowsWithoutMergingCells()
	{
		// Arrange
		var older = Upload(1, "01", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m, 20m));
		var newer = Upload(2, "02", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 81m, null));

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
		var rows = BodyMeasurementProjector.Project([Upload(1, "01", FitIndexKind.Scale, other, b, a, a)]);

		// Assert
		rows.Select(r => (r.MeasuredLocal.Hour, r.Seq, r.WeightKg)).ShouldBe([(7, 0, 81.5m), (7, 1, 82m), (18, 0, 80m)]);
	}

	[Fact]
	public void ProjectShouldSortByKindThenTimeThenSeqAndSetTheDateFromTheLocalTimestamp()
	{
		// Arrange
		var upload = Upload(1, "01", FitIndexKind.Scale, Scale(At(3, 2, 23, 59), 80m), Scale(At(3, 1, 0, 1), 81m));
		var tape = Upload(2, "02", FitIndexKind.Tape, Tape(At(3, 1, 7, 0), 38m));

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
		var older = Upload(1, "01", FitIndexKind.Scale, Scale(At(3, 1, 7, 0), 80m));
		var empty = Upload(2, "02", FitIndexKind.Scale);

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

	private static FitIndexUploadInput Upload(long id, string sha, FitIndexKind kind, params FitIndexReading[] readings) => new(id, sha, kind, readings);

	private static FitIndexReading Scale(DateTime time, decimal weight, decimal? bodyFat = 21m) => new() { Kind = FitIndexKind.Scale, MeasuredLocal = time, WeightKg = weight, BodyFatPercent = bodyFat };

	private static FitIndexReading Tape(DateTime time, decimal neck) => new() { Kind = FitIndexKind.Tape, MeasuredLocal = time, NeckCm = neck };
}
