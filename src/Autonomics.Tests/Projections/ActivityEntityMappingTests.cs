using Autonomics.Analytics.Projections;
using Autonomics.Projections;
using Autonomics.Storage.Entities;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Projections;

/// <summary>Locks the copy from a projected activity or strength set to its entity: a column added to one side and forgotten on the other fails here.</summary>
public sealed class ActivityEntityMappingTests
{
	private static readonly DateTimeOffset ProjectedAt = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

	[Fact]
	public void ToEntityShouldCopyEveryPropertyOfAnActivityRow()
	{
		// Arrange
		var row = new ActivityRow
		{
			ActivityId = 5_000_000_001L,
			StartTimeLocal = new DateTime(2026, 3, 1, 7, 10, 5, DateTimeKind.Unspecified),
			Date = new DateOnly(2026, 3, 1),
			HrSource = "strap",
			ProjectorVersion = 7,
			Sets = [],
		};
		var next = 1;
		foreach (var property in typeof(ActivityRow).GetProperties().Where(p => p.CanWrite && p.GetValue(row) is null))
		{
			var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
			property.SetValue(row, type == typeof(string) ? $"text{next++}" : Convert.ChangeType(1000 + next++, type, System.Globalization.CultureInfo.InvariantCulture));
		}

		// Act
		var entity = ActivityProjection.ToEntity(row, ProjectedAt);

		// Assert
		var rowProperties = typeof(ActivityRow).GetProperties().Where(p => p.Name is not (nameof(ActivityRow.Sets) or "EqualityContract")).ToList();
		var entityProperties = typeof(ActivityEntity).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
		entityProperties.ShouldBe([.. rowProperties.Select(p => p.Name).Append(nameof(ActivityEntity.ProjectedAt)).Order(StringComparer.Ordinal)]);
		foreach (var property in rowProperties)
		{
			var copied = typeof(ActivityEntity).GetProperty(property.Name)!.GetValue(entity);
			copied.ShouldBe(property.GetValue(row), property.Name);
			copied.ShouldNotBeNull(property.Name);
		}

		entity.ProjectedAt.ShouldBe(ProjectedAt);
	}

	[Fact]
	public void ToEntityShouldCopyEveryPropertyOfAStrengthSetRow()
	{
		// Arrange
		var row = new StrengthSetRow
		{
			Ordinal = 3,
			Category = "SQUAT",
			SubCategory = "BELT_SQUAT",
			Exercise = "Belt Squat",
			Sets = 4,
			Reps = 12,
			MaxWeightKg = 62.5m,
			VolumeKg = 3000.25m,
			ProjectorVersion = 7,
		};

		// Act
		var entity = ActivityProjection.ToEntity(5_000_000_001L, row, ProjectedAt);

		// Assert
		var rowProperties = typeof(StrengthSetRow).GetProperties().Where(p => p.Name != "EqualityContract").ToList();
		var entityProperties = typeof(StrengthSetEntity).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
		entityProperties.ShouldBe([.. rowProperties.Select(p => p.Name).Append(nameof(StrengthSetEntity.ActivityId)).Append(nameof(StrengthSetEntity.ProjectedAt)).Order(StringComparer.Ordinal)]);
		foreach (var property in rowProperties)
		{
			var copied = typeof(StrengthSetEntity).GetProperty(property.Name)!.GetValue(entity);
			copied.ShouldBe(property.GetValue(row), property.Name);
			copied.ShouldNotBeNull(property.Name);
		}

		entity.ActivityId.ShouldBe(5_000_000_001L);
		entity.ProjectedAt.ShouldBe(ProjectedAt);
	}
}
