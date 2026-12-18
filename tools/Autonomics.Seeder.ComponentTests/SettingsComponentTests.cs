using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.ComponentTests;

public sealed class SettingsComponentTests(PostgresFixture postgres) : IDisposable
{
	private const string Unchanged = "select count(*), count(updated_at), string_agg(throttle::text || run_classification::text || targets::text || strength::text || training_calendar::text, '') from app_settings";

	private readonly ArchiveBuilder _archive = new();
	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
	private readonly List<string> _targets = [];

	[Fact]
	public async Task SeedShouldRestoreTheSettingsAndEveryProfileFromTheArchiveAsync()
	{
		// Arrange
		_archive.WithValidContent().WithSettings();
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		var again = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("app_settings").ShouldBe([1, 0, 1, 0, 0, 1]);
		run.Row("hr_zone_profiles").ShouldBe([0, 2, 0, 0, 0, 2]);
		run.Output.ShouldNotContain("invented note");
		run.Output.ShouldNotContain("82.50");
		var settings = (await QueryAsync(connection, "select throttle::text, run_classification::text, targets::text, strength::text, training_calendar::text, updated_at from app_settings"))[0];
		JsonNode.DeepEquals(JsonNode.Parse((string)settings[0]!), JsonNode.Parse("""{"zeta": 1, "a": 2}""")).ShouldBeTrue();
		JsonNode.DeepEquals(JsonNode.Parse((string)settings[1]!), JsonNode.Parse("""{"rules": [{"name": "easy", "maxHr": 150}, {"name": "tempo", "maxHr": 170}]}""")).ShouldBeTrue();
		((string)settings[2]!).ShouldContain("82.50");
		JsonNode.DeepEquals(JsonNode.Parse((string)settings[3]!), JsonNode.Parse("""{"exercises": [{"exercise": "Squat", "minReps": 5, "maxReps": 8, "incrementKg": 2.5}]}""")).ShouldBeTrue();
		JsonNode.DeepEquals(JsonNode.Parse((string)settings[4]!), JsonNode.Parse("""{"blocks": [{"name": "Base", "startDate": "2026-03-02", "endDate": "2026-04-26"}]}""")).ShouldBeTrue();
		((DateTime)settings[5]!).ShouldBe(new DateTime(2026, 3, 1, 8, 30, 0, DateTimeKind.Utc).AddTicks(1_234_560));
		var profiles = await QueryAsync(connection, "select valid_from::text, max_hr_bpm, resting_hr_bpm, z1_floor, z5_floor, method, note from hr_zone_profiles order by id");
		profiles.Select(r => $"{r[0]} {r[1]} {r[2]} {r[3]} {r[4]} {r[5]} {(r[6] is DBNull ? "<null>" : r[6])}").ShouldBe(["2026-01-01 190 50 100 175 percent_max <null>", "2026-06-01 188 52 100 175 hrr invented note"]);
		again.ExitCode.ShouldBe(0, again.Output);
		again.Row("app_settings").ShouldBe([1, 0, 0, 0, 1, 1]);
		again.Row("hr_zone_profiles").ShouldBe([2, 0, 0, 0, 2, 2]);
	}

	[Fact]
	public async Task SeedDryRunShouldReportTheSettingsAndChangeNothingAsync()
	{
		// Arrange
		_archive.WithSettings();
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("app_settings").ShouldBe([1, 0, 1, 0, 0, 1]);
		run.Row("hr_zone_profiles").ShouldBe([0, 2, 0, 0, 0, 2]);
		await AssertUntouchedAsync(connection);
	}

	[Fact]
	public async Task SeedShouldLeaveTheSavedSettingsAloneWhenTheArchiveHasNoFileAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		await TestSql.ExecuteAsync(connection, "update app_settings set targets = '{\"kept\": true}', updated_at = '2026-02-01T00:00:00Z'");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("app_settings").ShouldBe([1, 0, 0, 0, 0, 1]);
		(await QueryAsync(connection, "select targets::text from app_settings"))[0][0].ShouldBe("""{"kept": true}""");
	}

	[Theory]
	[InlineData("2026-04-01T00:00:00Z", false)]
	[InlineData("2026-03-01T08:30:00.123456Z", false)]
	[InlineData("2026-04-01T00:00:00Z", true)]
	public async Task SeedShouldKeepSettingsTheDatabaseSavedAtOrAfterTheFileAsync(string savedAt, bool dryRun)
	{
		// Arrange
		_archive.WithValidContent().WithSettings();
		var connection = await postgres.CreateDatabaseAsync();
		await TestSql.ExecuteAsync(connection, $"update app_settings set targets = '{{\"kept\": true}}', updated_at = '{savedAt}'");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, dryRun ? ["--dry-run"] : []);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("app_settings").ShouldBe([1, 0, 0, 1, 0, 1]);
		run.Output.ShouldContain("app_settings: database is newer");
		run.Output.ShouldContain("Kept");
		run.Output.ShouldNotContain("Kept sync");
		(await QueryAsync(connection, "select targets::text from app_settings"))[0][0].ShouldBe("""{"kept": true}""");
	}

	[Fact]
	public async Task SeedShouldUpdateSettingsTheDatabaseSavedBeforeTheFileAsync()
	{
		// Arrange
		_archive.WithValidContent().WithSettings();
		var connection = await postgres.CreateDatabaseAsync();
		await TestSql.ExecuteAsync(connection, "update app_settings set targets = '{\"old\": true}', updated_at = '2026-02-01T00:00:00Z'");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("app_settings").ShouldBe([1, 0, 1, 0, 0, 1]);
		run.Output.ShouldNotContain("database is newer");
		((string)(await QueryAsync(connection, "select targets::text from app_settings"))[0][0]!).ShouldContain("82.50");
	}

	[Fact]
	public async Task SeedShouldRestoreTheWorkoutTypeOverridesFromTheArchiveAsync()
	{
		// Arrange
		_archive.WithValidContent().WithSettings().WithActivityWorkoutOverrides();
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		var again = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_workout_overrides").ShouldBe([0, 1, 0, 0, 0, 1]);
		var rows = await QueryAsync(connection, "select activity_id, workout_type, updated_at from activity_workout_overrides order by activity_id");
		rows.ShouldHaveSingleItem().ShouldBe([42L, "threshold", new DateTime(2026, 3, 1, 8, 30, 0, DateTimeKind.Utc).AddTicks(1_234_560)]);
		again.ExitCode.ShouldBe(0, again.Output);
		again.Row("activity_workout_overrides").ShouldBe([1, 0, 0, 0, 1, 1]);
	}

	[Fact]
	public async Task SeedShouldKeepAnOverrideTheDatabaseSavedAtOrAfterTheFileAsync()
	{
		// Arrange: the database holds another type saved after the file's instant, as the SPA would after a later db-sync.
		_archive.WithValidContent().WithSettings().WithActivityWorkoutOverrides();
		var connection = await postgres.CreateDatabaseAsync();
		await TestSql.ExecuteAsync(connection, "insert into activity_workout_overrides (activity_id, workout_type, updated_at) values (42, 'intervals', '2026-04-01T00:00:00Z')");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_workout_overrides").ShouldBe([1, 0, 0, 1, 0, 1]);
		run.Output.ShouldContain("activity_workout_overrides: database is newer");
		(await QueryAsync(connection, "select workout_type, updated_at from activity_workout_overrides"))[0]
			.ShouldBe(["intervals", new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc)]);
	}

	[Fact]
	public async Task SeedShouldUpdateAnOverrideTheDatabaseSavedBeforeTheFileAsync()
	{
		// Arrange: the database holds another type saved before the file's instant.
		_archive.WithValidContent().WithSettings().WithActivityWorkoutOverrides();
		var connection = await postgres.CreateDatabaseAsync();
		await TestSql.ExecuteAsync(connection, "insert into activity_workout_overrides (activity_id, workout_type, updated_at) values (42, 'intervals', '2026-02-01T00:00:00Z')");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_workout_overrides").ShouldBe([1, 0, 1, 0, 0, 1]);
		run.Output.ShouldNotContain("database is newer");
		(await QueryAsync(connection, "select workout_type, updated_at from activity_workout_overrides"))[0]
			.ShouldBe(["threshold", new DateTime(2026, 3, 1, 8, 30, 0, DateTimeKind.Utc).AddTicks(1_234_560)]);
	}

	[Fact]
	public async Task SeedDryRunShouldReportTheOverridesAndChangeNothingAsync()
	{
		// Arrange
		_archive.WithValidContent().WithSettings().WithActivityWorkoutOverrides();
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_workout_overrides").ShouldBe([0, 1, 0, 0, 0, 1]);
		(await QueryAsync(connection, "select count(*) from activity_workout_overrides"))[0][0].ShouldBe(0L);
		await AssertUntouchedAsync(connection);
	}

	[Fact]
	public async Task SeedShouldRestoreTheDayTagsFromTheArchiveAsync()
	{
		// Arrange
		_archive.WithValidContent().WithSettings().WithDayTags();
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		var again = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("day_tags").ShouldBe([0, 2, 0, 0, 0, 2]);
		var rows = await QueryAsync(connection, "select date::text, tag from day_tags order by date, tag");
		rows.Select(r => $"{r[0]} {r[1]}").ShouldBe(["2026-11-20 alcohol", "2026-11-20 illness"]);
		again.ExitCode.ShouldBe(0, again.Output);
		again.Row("day_tags").ShouldBe([2, 0, 0, 0, 2, 2]);
	}

	[Fact]
	public async Task SeedDryRunShouldReportTheDayTagsAndChangeNothingAsync()
	{
		// Arrange
		_archive.WithValidContent().WithSettings().WithDayTags();
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("day_tags").ShouldBe([0, 2, 0, 0, 0, 2]);
		(await QueryAsync(connection, "select count(*) from day_tags"))[0][0].ShouldBe(0L);
		await AssertUntouchedAsync(connection);
	}

	[Theory]
	[InlineData("insert into day_tags (date, tag) values ('2026-11-20', 'alcohol')", new[] { "2026-11-20 alcohol" })]
	[InlineData("insert into day_tags (date, tag) values ('2026-11-20', 'alcohol'), ('2026-11-20', 'illness'), ('2026-11-20', 'travel')", new[] { "2026-11-20 alcohol", "2026-11-20 illness", "2026-11-20 travel" })]
	[InlineData("insert into day_tags (date, tag) values ('2026-11-20', 'alcohol'), ('2026-11-20', 'race')", new[] { "2026-11-20 alcohol", "2026-11-20 race" })]
	public async Task SeedShouldRefuseADayTagsFileWhoseDateTheDatabaseHoldsWithOtherTagsAsync(string insertSql, string[] expected)
	{
		// Arrange: the database already holds a different tag set for 2026-11-20 (missing, extra, or swapped tag).
		_archive.WithValidContent().WithSettings().WithDayTags();
		var connection = await postgres.CreateDatabaseAsync();
		await TestSql.ExecuteAsync(connection, insertSql);

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain("settings/day_tags/2026-11-20.json");
		run.Output.ShouldContain("make db-sync");
		run.Output.ShouldContain("Nothing was written.");
		var rows = await QueryAsync(connection, "select date::text, tag from day_tags order by date, tag");
		rows.Select(r => $"{r[0]} {r[1]}").ShouldBe(expected);
		await AssertNothingElseWrittenAsync(connection);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SeedShouldRefuseADayTagsFileThatBreaksTheTagCheckAsync(bool dryRun)
	{
		// Arrange
		_archive.WithValidContent().WithSettings();
		_archive.Write("settings/day_tags/2026-11-20.json", """{"tags": ["flu"]}""");
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, dryRun ? ["--dry-run"] : []);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain("settings/day_tags/2026-11-20.json");
		run.Output.ShouldContain("Nothing was written.");
		await AssertNothingWrittenAsync(connection);
	}

	[Fact]
	public async Task SeedShouldRefuseAProfileWhoseDateTheDatabaseHoldsWithOtherValuesAsync()
	{
		// Arrange
		_archive.WithValidContent().WithSettings();
		var connection = await postgres.CreateDatabaseAsync();
		await TestSql.ExecuteAsync(connection, "insert into hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) values ('2026-01-01', 190, 50, 99, 120, 140, 160, 175, 'percent_max')");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain("settings/hr_zone_profiles/2026-01-01.json");
		run.Output.ShouldContain("Nothing was written.");
		(await QueryAsync(connection, "select count(*), min(z1_floor) from hr_zone_profiles"))[0].ShouldBe([1L, 99]);
		await AssertNothingElseWrittenAsync(connection);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SeedShouldRefuseAProfileThatBreaksTheFloorsCheckAsync(bool dryRun)
	{
		// Arrange
		_archive.WithValidContent().WithSettings();
		_archive.Write("settings/hr_zone_profiles/2026-09-01.json", ArchiveBuilder.ProfileJson(190, 50, "percent_max", "null").Replace("\"z2_floor\": 120", "\"z2_floor\": 90", StringComparison.Ordinal));
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, dryRun ? ["--dry-run"] : []);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain("settings/hr_zone_profiles/2026-09-01.json");
		run.Output.ShouldContain("Nothing was written.");
		await AssertNothingWrittenAsync(connection);
	}

	[Theory]
	[InlineData("settings/hr_zone_profiles/2026-09-01.json", """{"max_hr_bpm": 190, "resting_hr_bpm": 50, "z1_floor": 100, "z2_floor": 120, "z3_floor": 140, "z4_floor": 160, "z5_floor": 175, "method": "hrr", "note": null, "extra": 1}""")]
	[InlineData("settings/hr_zone_profiles/2026-09-01.json", """{"max_hr_bpm": 190, "resting_hr_bpm": 50, "z1_floor": 100, "z2_floor": 120, "z3_floor": 140, "z4_floor": 160, "z5_floor": 175, "method": "hrr"}""")]
	[InlineData("settings/hr_zone_profiles/2026-09-01.json", """{"max_hr_bpm": 190, "resting_hr_bpm": 50, "z1_floor": 100.5, "z2_floor": 120, "z3_floor": 140, "z4_floor": 160, "z5_floor": 175, "method": "hrr", "note": null}""")]
	[InlineData("settings/hr_zone_profiles/2026-09-01.json", """{"max_hr_bpm": 190, "resting_hr_bpm": 50, "z1_floor": 100, "z2_floor": 120, "z3_floor": 140, "z4_floor": 160, "z5_floor": 175, "method": "bogus", "note": null}""")]
	[InlineData("settings/hr_zone_profiles/2026-09-01.json", """{"max_hr_bpm": 190, "resting_hr_bpm": 50, "z1_floor": 100, "z2_floor": 120, "z3_floor": 140, "z4_floor": 160, "z5_floor": 175, "method": "hrr", "note": 5}""")]
	[InlineData("settings/hr_zone_profiles/2026-09-01.json", """{"valid_from": "2026-09-01", "max_hr_bpm": 190, "resting_hr_bpm": 50, "z1_floor": 100, "z2_floor": 120, "z3_floor": 140, "z4_floor": 160, "z5_floor": 175, "method": "hrr", "note": null}""")]
	[InlineData("settings/hr_zone_profiles/2026-09-01.json", """[1]""")]
	[InlineData("settings/app_settings.json", """{"updated_at": "2026-03-01T08:30:00Z", "run_classification": {}, "targets": {}, "strength": {}, "training_calendar": {}, "throttle": {}, "extra": {}}""")]
	[InlineData("settings/app_settings.json", """{"updated_at": "2026-03-01T08:30:00Z", "run_classification": {}, "targets": {}, "strength": {}, "training_calendar": {}, "throttle": null}""")]
	[InlineData("settings/app_settings.json", """{"updated_at": "2026-03-01T08:30:00Z", "run_classification": {}, "targets": [], "strength": {}, "training_calendar": {}, "throttle": {}}""")]
	[InlineData("settings/app_settings.json", """{"updated_at": "2026-03-01T08:30:00Z", "run_classification": {}, "targets": {}, "strength": [], "training_calendar": {}}""")]
	[InlineData("settings/app_settings.json", """{"updated_at": "2026-03-01T08:30:00Z", "run_classification": {}, "targets": {}}""")]
	[InlineData("settings/app_settings.json", """{"updated_at": null, "run_classification": {}, "targets": {}, "strength": {}, "training_calendar": {}, "throttle": {}}""")]
	[InlineData("settings/app_settings.json", """{"updated_at": "2026-03-01T08:30:00", "run_classification": {}, "targets": {}, "strength": {}, "training_calendar": {}, "throttle": {}}""")]
	[InlineData("settings/app_settings.json", """{"updated_at": "yesterday", "run_classification": {}, "targets": {}, "strength": {}, "training_calendar": {}, "throttle": {}}""")]
	[InlineData("settings/other.json", """{}""")]
	[InlineData("settings/hr_zone_profiles/latest.json", """{}""")]
	[InlineData("settings/activity_workout_overrides/42.json", """{"updated_at": "2026-03-01T08:30:00.123456Z", "workout_type": "threshold", "extra": 1}""")]
	[InlineData("settings/activity_workout_overrides/42.json", """{"updated_at": "2026-03-01T08:30:00.123456Z"}""")]
	[InlineData("settings/activity_workout_overrides/42.json", """{"updated_at": "2026-03-01T08:30:00.123456Z", "workout_type": 5}""")]
	[InlineData("settings/activity_workout_overrides/42.json", """{"updated_at": "2026-03-01T08:30:00.123456Z", "workout_type": "bogus"}""")]
	[InlineData("settings/activity_workout_overrides/42.json", """{"updated_at": "2026-03-01T08:30:00", "workout_type": "threshold"}""")]
	[InlineData("settings/activity_workout_overrides/42.json", """{"updated_at": "2026-02-30T00:00:00Z", "workout_type": "threshold"}""")]
	[InlineData("settings/activity_workout_overrides/latest.json", """{}""")]
	[InlineData("settings/day_tags/2026-11-20.json", """{"tags": ["illness"], "extra": 1}""")]
	[InlineData("settings/day_tags/2026-11-20.json", """{}""")]
	[InlineData("settings/day_tags/2026-11-20.json", """[]""")]
	[InlineData("settings/day_tags/2026-11-20.json", """{"tags": "illness"}""")]
	[InlineData("settings/day_tags/2026-11-20.json", """{"tags": []}""")]
	[InlineData("settings/day_tags/2026-11-20.json", """{"tags": [5]}""")]
	[InlineData("settings/day_tags/2026-11-20.json", """{"tags": ["illness", "illness"]}""")]
	[InlineData("settings/day_tags/2026-11-20.json", """{"tags": ["flu"]}""")]
	[InlineData("settings/day_tags/latest.json", """{}""")]
	public async Task SeedShouldRefuseAnInvalidSettingsFileNamingItAndWriteNothingAsync(string badFile, string content)
	{
		// Arrange
		_archive.WithValidContent().WithSettings();
		_archive.Write(badFile, content);
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain(badFile);
		run.Output.ShouldContain("Nothing was written.");
		await AssertNothingWrittenAsync(connection);
	}

	[Fact]
	public async Task SyncShouldWriteNoSettingsPathForAnUntouchedDatabaseAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var target = NewTarget();

		// Act
		var run = await SeedRun.ExecuteCommandAsync("sync", main, target, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("app_settings").ShouldBe([0, 0, 0, 0]);
		run.Row("hr_zone_profiles").ShouldBe([0, 0, 0, 0]);
		run.Row("day_tags").ShouldBe([0, 0, 0, 0]);
		Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length.ShouldBe(9);
		Directory.Exists(Path.Combine(target, "settings")).ShouldBeFalse();
	}

	[Fact]
	public async Task SyncShouldWriteTheSameBytesUnderANonUtcSessionTimeZoneAsync()
	{
		// Arrange
		_archive.WithSettings().WithActivityWorkoutOverrides();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var tokyo = new NpgsqlConnectionStringBuilder(main) { Timezone = "Asia/Tokyo" }.ConnectionString;
		var utc = NewTarget();
		var shifted = NewTarget();

		// Act
		var first = await SeedRun.ExecuteCommandAsync("sync", main, utc, _time);
		var second = await SeedRun.ExecuteCommandAsync("sync", tokyo, shifted, _time);

		// Assert
		first.ExitCode.ShouldBe(0, first.Output);
		second.ExitCode.ShouldBe(0, second.Output);
		var path = Path.Combine("settings", "app_settings.json");
		var text = await File.ReadAllTextAsync(Path.Combine(shifted, path), TestContext.Current.CancellationToken);
		text.ShouldContain("\"updated_at\": \"2026-03-01T08:30:00.123456Z\"");
		(await File.ReadAllBytesAsync(Path.Combine(shifted, path), TestContext.Current.CancellationToken)).ShouldBe(await File.ReadAllBytesAsync(Path.Combine(utc, path), TestContext.Current.CancellationToken));
		(await File.ReadAllBytesAsync(Path.Combine(shifted, "settings", "hr_zone_profiles", "2026-06-01.json"), TestContext.Current.CancellationToken))
			.ShouldBe(await File.ReadAllBytesAsync(Path.Combine(utc, "settings", "hr_zone_profiles", "2026-06-01.json"), TestContext.Current.CancellationToken));
		(await File.ReadAllBytesAsync(Path.Combine(shifted, "settings", "activity_workout_overrides", "42.json"), TestContext.Current.CancellationToken))
			.ShouldBe(await File.ReadAllBytesAsync(Path.Combine(utc, "settings", "activity_workout_overrides", "42.json"), TestContext.Current.CancellationToken));
	}

	public void Dispose()
	{
		_archive.Dispose();
		foreach (var target in _targets.Where(Directory.Exists))
		{
			Directory.Delete(target, recursive: true);
		}
	}

	private static async Task<List<object?[]>> QueryAsync(string connection, string sql)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(sql, source);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var rows = new List<object?[]>();
		while (await reader.ReadAsync(TestContext.Current.CancellationToken))
		{
			var row = new object?[reader.FieldCount];
			reader.GetValues(row!);
			rows.Add(row);
		}

		return rows;
	}

	private static async Task AssertUntouchedAsync(string connection)
	{
		(await QueryAsync(connection, "select count(*) from hr_zone_profiles"))[0][0].ShouldBe(0L);
		var settings = (await QueryAsync(connection, Unchanged))[0];
		settings[0].ShouldBe(1L);
		settings[1].ShouldBe(0L);
		settings[2].ShouldBe("{}{}{}{}{}");
	}

	private static async Task AssertNothingElseWrittenAsync(string connection)
	{
		(await QueryAsync(connection, "select (select count(*) from garmin_daily_raw) + (select count(*) from garmin_activity_raw) + (select count(*) from garmin_profile_raw) + (select count(*) from fitindex_uploads)"))[0][0].ShouldBe(0L);
		var settings = (await QueryAsync(connection, Unchanged))[0];
		settings[1].ShouldBe(0L);
		settings[2].ShouldBe("{}{}{}{}{}");
	}

	private static async Task AssertNothingWrittenAsync(string connection)
	{
		(await QueryAsync(connection, "select count(*) from hr_zone_profiles"))[0][0].ShouldBe(0L);
		(await QueryAsync(connection, "select count(*) from activity_workout_overrides"))[0][0].ShouldBe(0L);
		(await QueryAsync(connection, "select count(*) from day_tags"))[0][0].ShouldBe(0L);
		await AssertNothingElseWrittenAsync(connection);
	}

	private string NewTarget()
	{
		var path = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"settings-{Guid.NewGuid():N}");
		Directory.CreateDirectory(path);
		_targets.Add(path);
		return path;
	}
}
