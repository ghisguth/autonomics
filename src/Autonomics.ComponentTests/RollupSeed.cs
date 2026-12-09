using Autonomics.Storage;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>Inserts invented projection rows (and the raw parents their foreign keys need) for the summary and weekly route tests.</summary>
internal static class RollupSeed
{
	private static readonly DateTimeOffset ProjectedAt = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

	private static long ActivityIdCounter = 91000000000;

	public static async Task AddWellnessAsync(AutonomicsWebApplicationFactory factory, params DailyWellnessEntity[] rows)
	{
		await using var context = await CreateContextAsync(factory);
		await context.DailyWellness.AddRangeAsync(rows, TestContext.Current.CancellationToken);
		await context.SaveChangesAsync(TestContext.Current.CancellationToken);
	}

	public static async Task AddActivitiesAsync(AutonomicsWebApplicationFactory factory, params ActivityEntity[] rows)
	{
		await using var context = await CreateContextAsync(factory);
		foreach (var row in rows)
		{
			context.GarminActivityRaw.Add(new GarminActivityRawEntity { ActivityId = row.ActivityId, Meta = "{}", StartTimeLocal = row.StartTimeLocal, FetchedAt = ProjectedAt, Source = "sync" });
		}

		await context.SaveChangesAsync(TestContext.Current.CancellationToken);
		await context.Activities.AddRangeAsync(rows, TestContext.Current.CancellationToken);
		await context.SaveChangesAsync(TestContext.Current.CancellationToken);
	}

	public static async Task AddStrengthSetsAsync(AutonomicsWebApplicationFactory factory, params StrengthSetEntity[] rows)
	{
		await using var context = await CreateContextAsync(factory);
		await context.StrengthSets.AddRangeAsync(rows, TestContext.Current.CancellationToken);
		await context.SaveChangesAsync(TestContext.Current.CancellationToken);
	}

	public static StrengthSetEntity StrengthSet(ActivityEntity activity, int ordinal, string exercise, decimal? maxWeightKg, decimal? volumeKg, int? sets = null, int? reps = null, string? category = "SQUAT") => new()
	{
		ActivityId = activity.ActivityId,
		Ordinal = ordinal,
		Exercise = exercise,
		Category = category,
		MaxWeightKg = maxWeightKg,
		VolumeKg = volumeKg,
		Sets = sets,
		Reps = reps,
		ProjectorVersion = 3,
		ProjectedAt = ProjectedAt,
	};

	public static async Task AddBodyAsync(AutonomicsWebApplicationFactory factory, params BodyMeasurementEntity[] rows)
	{
		await using var context = await CreateContextAsync(factory);
		var upload = new FitIndexUploadEntity { Kind = "scale", Filename = "invented.csv", RawCsv = "invented", Sha256 = "00", UploadedAt = ProjectedAt };
		context.FitIndexUploads.Add(upload);
		await context.SaveChangesAsync(TestContext.Current.CancellationToken);
		foreach (var row in rows)
		{
			row.UploadId = upload.Id;
		}

		await context.BodyMeasurements.AddRangeAsync(rows, TestContext.Current.CancellationToken);
		await context.SaveChangesAsync(TestContext.Current.CancellationToken);
	}

	public static DailyWellnessEntity Day(DateOnly date) => new() { Date = date, SourceEndpoints = [], ProjectorVersion = 1, ProjectedAt = ProjectedAt };

	public static ActivityEntity Activity(DateOnly date, string typeKey, string? workoutType = null) => new()
	{
		ActivityId = Interlocked.Increment(ref ActivityIdCounter),
		StartTimeLocal = date.ToDateTime(new TimeOnly(7, 30)),
		Date = date,
		TypeKey = typeKey,
		WorkoutType = workoutType,
		HrSource = "unknown",
		ProjectorVersion = 3,
		ProjectedAt = ProjectedAt,
	};

	public static BodyMeasurementEntity Body(DateOnly date, int hour, int seq, string kind = "scale") => new()
	{
		Kind = kind,
		MeasuredLocal = date.ToDateTime(new TimeOnly(hour, 0)),
		Seq = seq,
		Date = date,
		ProjectorVersion = 1,
		ProjectedAt = ProjectedAt,
	};

	private static Task<AutonomicsDbContext> CreateContextAsync(AutonomicsWebApplicationFactory factory) =>
		factory.Services.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken);
}
