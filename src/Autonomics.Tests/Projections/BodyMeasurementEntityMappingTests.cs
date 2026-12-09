using Autonomics.Analytics.Projections;
using Autonomics.Models;
using Autonomics.Projections;
using Autonomics.Storage.Entities;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Projections;

/// <summary>Locks the copy from a projected row to its entity: a column added to one side and forgotten on the other fails here.</summary>
public sealed class BodyMeasurementEntityMappingTests
{
	private static readonly DateTimeOffset ProjectedAt = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

	[Fact]
	public void ToEntityShouldCopyEveryPropertyOfTheRow()
	{
		// Arrange
		var reading = new FitIndexReading { Kind = FitIndexKind.Tape, MeasuredLocal = new DateTime(2026, 3, 1, 7, 10, 5, DateTimeKind.Unspecified) };
		var row = new BodyMeasurementRow(reading) { Seq = 3, Date = new DateOnly(2026, 3, 1), UploadId = 5_000_000_001L, ProjectorVersion = 7 };
		var next = 1;
		var keys = new[] { nameof(FitIndexReading.Kind), nameof(FitIndexReading.MeasuredLocal), nameof(BodyMeasurementRow.Seq), nameof(BodyMeasurementRow.Date), nameof(BodyMeasurementRow.UploadId), nameof(BodyMeasurementRow.ProjectorVersion) };
		foreach (var property in typeof(BodyMeasurementRow).GetProperties().Where(p => !keys.Contains(p.Name)))
		{
			property.SetValue(row, 1000m + next++ + 0.5m);
		}

		// Act
		var entity = BodyMeasurementProjection.ToEntity(row, ProjectedAt);

		// Assert
		var rowProperties = typeof(BodyMeasurementRow).GetProperties().Where(p => p.Name != "EqualityContract").ToList();
		var entityProperties = typeof(BodyMeasurementEntity).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
		entityProperties.ShouldBe([.. rowProperties.Select(p => p.Name).Append(nameof(BodyMeasurementEntity.ProjectedAt)).Order(StringComparer.Ordinal)]);
		foreach (var property in rowProperties.Where(p => p.Name != nameof(FitIndexReading.Kind)))
		{
			var copied = typeof(BodyMeasurementEntity).GetProperty(property.Name)!.GetValue(entity);
			copied.ShouldBe(property.GetValue(row), property.Name);
			copied.ShouldNotBeNull(property.Name);
		}

		entity.Kind.ShouldBe("tape");
		entity.ProjectedAt.ShouldBe(ProjectedAt);
	}
}
