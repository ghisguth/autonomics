using Autonomics.Analytics.Projections;
using Autonomics.Projections;
using Autonomics.Storage.Entities;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Projections;

/// <summary>Locks the copy from a projected row to its entity: a column added to one side and forgotten on the other fails here.</summary>
public sealed class DailyWellnessEntityMappingTests
{
	private static readonly DateTimeOffset ProjectedAt = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

	[Fact]
	public void ToEntityShouldCopyEveryPropertyOfTheRow()
	{
		// Arrange
		var row = new DailyWellnessRow { Date = new DateOnly(2026, 3, 1), SourceEndpoints = ["hrv", "sleep"], ProjectorVersion = 7 };
		var next = 1;
		foreach (var property in typeof(DailyWellnessRow).GetProperties().Where(p => p.Name is not (nameof(DailyWellnessRow.Date) or nameof(DailyWellnessRow.SourceEndpoints) or nameof(DailyWellnessRow.ProjectorVersion))))
		{
			property.SetValue(row, DistinctValue(property.PropertyType, next++));
		}

		// Act
		var entity = DailyWellnessProjection.ToEntity(row, ProjectedAt);

		// Assert
		var rowProperties = typeof(DailyWellnessRow).GetProperties().Where(p => p.Name != nameof(DailyWellnessRow.SourceEndpoints)).ToList();
		var entityProperties = typeof(DailyWellnessEntity).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
		entityProperties.ShouldBe([.. rowProperties.Select(p => p.Name).Append(nameof(DailyWellnessEntity.SourceEndpoints)).Append(nameof(DailyWellnessEntity.ProjectedAt)).Order(StringComparer.Ordinal)]);
		foreach (var property in rowProperties)
		{
			var copied = typeof(DailyWellnessEntity).GetProperty(property.Name)!.GetValue(entity);
			copied.ShouldBe(property.GetValue(row), property.Name);
			if (property.Name is not (nameof(DailyWellnessRow.Date) or nameof(DailyWellnessRow.ProjectorVersion)))
			{
				copied.ShouldNotBeNull(property.Name);
			}
		}

		entity.SourceEndpoints.ShouldBe(["hrv", "sleep"]);
		entity.ProjectedAt.ShouldBe(ProjectedAt);
	}

	private static object DistinctValue(Type type, int seed)
	{
		var underlying = Nullable.GetUnderlyingType(type) ?? type;
		object? value = null;
		if (underlying == typeof(int))
		{
			value = 1000 + seed;
		}
		else if (underlying == typeof(long))
		{
			value = 5_000_000_000L + seed;
		}
		else if (underlying == typeof(decimal))
		{
			value = 2000m + seed + 0.5m;
		}
		else if (underlying == typeof(string))
		{
			value = $"text-{seed}";
		}

		return value ?? throw new NotSupportedException($"No distinct value for {type}.");
	}
}
