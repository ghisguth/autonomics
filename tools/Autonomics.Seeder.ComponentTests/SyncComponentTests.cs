using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.ComponentTests;

public sealed partial class SyncComponentTests(PostgresFixture postgres) : IDisposable
{
	private readonly ArchiveBuilder _archive = new();
	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
	private readonly List<string> _targets = [];

	[Fact]
	public async Task SyncShouldWriteAFixedPointThatSeedsBackToTheSameFilesAsync()
	{
		// Arrange: archive A with the awkward content, loaded into the first pair of databases.
		AddRoundTripContent();
		var treeA = Tree(_archive.Root);
		treeA.Count.ShouldBe(19);
		var (main1, blobs1) = await NewDatabasesAsync();
		(await SeedRun.ExecuteCommandAsync("seed", main1, _archive.Root, _time)).ExitCode.ShouldBe(0);
		(await SeedRun.ExecuteCommandAsync("blobs-seed", blobs1, _archive.Root, _time)).ExitCode.ShouldBe(0);

		// Act: sync into empty B, seed B into new databases, sync into empty C.
		var b = NewTarget();
		var syncB = await SyncAsync("sync", main1, b);
		var blobSyncB = await SyncAsync("blobs-sync", blobs1, b);
		var (main2, blobs2) = await NewDatabasesAsync();
		(await SeedRun.ExecuteCommandAsync("seed", main2, b, _time)).ExitCode.ShouldBe(0);
		(await SeedRun.ExecuteCommandAsync("blobs-seed", blobs2, b, _time)).ExitCode.ShouldBe(0);
		var c = NewTarget();
		await SyncAsync("sync", main2, c);
		await SyncAsync("blobs-sync", blobs2, c);
		var again = await SyncAsync("sync", main2, c);
		var blobAgain = await SyncAsync("blobs-sync", blobs2, c);

		// Assert: both trees are non-empty and byte-identical; nothing is rewritten.
		syncB.ExitCode.ShouldBe(0, syncB.Output);
		blobSyncB.ExitCode.ShouldBe(0, blobSyncB.Output);
		syncB.Row("garmin_daily_raw").ShouldBe([5, 5, 0, 0]);
		syncB.Row("garmin_activity_raw").ShouldBe([3, 3, 0, 0]);
		syncB.Row("garmin_profile_raw").ShouldBe([2, 2, 0, 0]);
		syncB.Row("fitindex_uploads").ShouldBe([4, 4, 0, 0]);
		syncB.Row("app_settings").ShouldBe([1, 1, 0, 0]);
		syncB.Row("hr_zone_profiles").ShouldBe([2, 2, 0, 0]);
		blobSyncB.Row("activity_fit_blobs").ShouldBe([2, 2, 0, 0]);
		var treeB = Tree(b);
		treeB.Count.ShouldBe(19);
		treeB.Keys.ShouldContain("settings/app_settings.json");
		treeB.Keys.ShouldContain("settings/hr_zone_profiles/2026-01-01.json");
		treeB.Keys.ShouldContain("settings/hr_zone_profiles/2026-06-01.json");
		var treeC = Tree(c);
		treeC.Keys.Order(StringComparer.Ordinal).ShouldBe(treeB.Keys.Order(StringComparer.Ordinal));
		foreach (var (path, bytes) in treeB)
		{
			treeC[path].ShouldBe(bytes, path);
		}

		again.Row("garmin_daily_raw").ShouldBe([5, 0, 5, 0]);
		again.Row("fitindex_uploads").ShouldBe([4, 0, 4, 0]);
		again.Row("app_settings").ShouldBe([1, 0, 1, 0]);
		again.Row("hr_zone_profiles").ShouldBe([2, 0, 2, 0]);
		blobAgain.Row("activity_fit_blobs").ShouldBe([2, 0, 2, 0]);
		foreach (var zip in treeA.Where(t => t.Key.EndsWith(".zip", StringComparison.Ordinal)))
		{
			treeB[zip.Key].ShouldBe(zip.Value, zip.Key);
		}

		var csvA = treeA.Where(t => t.Key.StartsWith("fitindex/", StringComparison.Ordinal)).Select(t => Convert.ToHexString(t.Value)).Order(StringComparer.Ordinal);
		var csvB = treeB.Where(t => t.Key.StartsWith("fitindex/", StringComparison.Ordinal)).Select(t => Convert.ToHexString(t.Value)).Order(StringComparer.Ordinal);
		csvB.ShouldBe(csvA);
	}

	[Fact]
	public async Task SyncThenSeedAfterAReplacedProfileShouldLeaveItUnchangedAsync()
	{
		// Arrange: a database seeded from the archive, then a profile replaced in place (the API's PUT is an UPDATE keeping the id).
		_archive.WithValidContent().WithSettings();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		(await SyncAsync("sync", main, _archive.Root)).ExitCode.ShouldBe(0);
		await using (var source = NpgsqlDataSource.Create(main))
		{
			await using var command = source.CreateCommand("UPDATE hr_zone_profiles SET max_hr_bpm = 191, note = 'corrected' WHERE valid_from = '2026-01-01'");
			await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
		}

		// Act: the stale archive refuses, db-sync rewrites the file, db-seed then finds nothing to do.
		var stale = await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var sync = await SyncAsync("sync", main, _archive.Root);
		var seed = await SeedRun.ExecuteAsync(main, _archive.Root, _time);

		// Assert
		stale.ExitCode.ShouldBe(1, stale.Output);
		stale.Output.ShouldContain("settings/hr_zone_profiles/2026-01-01.json");
		stale.Output.ShouldContain("make db-sync");
		stale.Output.ShouldContain("Nothing was written.");
		sync.ExitCode.ShouldBe(0, sync.Output);
		sync.Row("hr_zone_profiles").ShouldBe([2, 1, 1, 0]);
		seed.ExitCode.ShouldBe(0, seed.Output);
		seed.Row("hr_zone_profiles").ShouldBe([2, 0, 0, 0, 2, 2]);
	}

	[Fact]
	public async Task DeletedProfileFileShouldBeRemovedOnSyncAsync()
	{
		// Arrange: two profiles in the database, synced into an archive whose folder also holds a stray file; one profile is then deleted by SQL, standing in for the API delete (the seeder only sees the table).
		_archive.WithValidContent().WithSettings();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		var target = NewTarget();
		(await SyncAsync("sync", main, target)).Row("hr_zone_profiles").ShouldBe([2, 2, 0, 0]);
		var stale = Path.Combine(target, "settings", "hr_zone_profiles", "2026-06-01.json");
		var stray = Path.Combine(target, "settings", "hr_zone_profiles", "stray.json");
		await File.WriteAllTextAsync(stray, "{}", TestContext.Current.CancellationToken);
		await TestSql.ExecuteAsync(main, "delete from hr_zone_profiles where valid_from = '2026-06-01'");

		// Act and assert, in order: the dry run counts the removal and deletes nothing, then the real sync removes the file of the row the database no longer holds.
		var dry = await SyncAsync("sync", main, target, "--dry-run");
		dry.ExitCode.ShouldBe(0, dry.Output);
		dry.Row("hr_zone_profiles").ShouldBe([1, 0, 1, 1]);
		File.Exists(stale).ShouldBeTrue();

		var run = await SyncAsync("sync", main, target);
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("hr_zone_profiles").ShouldBe([1, 0, 1, 1]);
		File.Exists(stale).ShouldBeFalse();
		File.Exists(Path.Combine(target, "settings", "hr_zone_profiles", "2026-01-01.json")).ShouldBeTrue();
		File.Exists(stray).ShouldBeTrue();
	}

	[Fact]
	public async Task SyncShouldRefuseToRemoveTheWholeProfileArchiveWhenTheTableIsEmptyAsync()
	{
		// Arrange: two profiles synced into a target, then the rows deleted by SQL, standing in for an empty or wrong database.
		_archive.WithValidContent().WithSettings();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		var target = NewTarget();
		(await SyncAsync("sync", main, target)).Row("hr_zone_profiles").ShouldBe([2, 2, 0, 0]);
		await TestSql.ExecuteAsync(main, "delete from hr_zone_profiles");
		var first = Path.Combine(target, "settings", "hr_zone_profiles", "2026-01-01.json");
		var second = Path.Combine(target, "settings", "hr_zone_profiles", "2026-06-01.json");

		// Act and assert, in order: the dry run and the real run each refuse the wipe with a warning and keep both files, and the explicit override removes them.
		var dry = await SyncAsync("sync", main, target, "--dry-run");
		dry.ExitCode.ShouldBe(0, dry.Output);
		dry.Row("hr_zone_profiles").ShouldBe([0, 0, 0, 0]);
		dry.Output.ShouldContain("WARNING");
		dry.Output.ShouldContain("hr_zone_profiles");
		dry.Output.ShouldContain("--force-empty-removal");
		File.Exists(first).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();

		var run = await SyncAsync("sync", main, target);
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("hr_zone_profiles").ShouldBe([0, 0, 0, 0]);
		run.Output.ShouldContain("WARNING");
		File.Exists(first).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();

		var forced = await SyncAsync("sync", main, target, "--force-empty-removal");
		forced.ExitCode.ShouldBe(0, forced.Output);
		forced.Row("hr_zone_profiles").ShouldBe([0, 0, 0, 2]);
		forced.Output.ShouldContain("removed 2 file(s)");
		File.Exists(first).ShouldBeFalse();
		File.Exists(second).ShouldBeFalse();
	}

	[Fact]
	public async Task SyncShouldRoundTripAWorkoutTypeOverrideAsync()
	{
		// Arrange: database 1 holds one override, written by SQL exactly as the API's PUT writes it (no file, no PUT: the seeder only sees the table).
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await TestSql.ExecuteAsync(main, "insert into activity_workout_overrides (activity_id, workout_type, updated_at) values (42, 'threshold', '2026-03-01T08:30:00.123456Z')");
		var b = NewTarget();

		// Act: sync into B, seed B into database 2, sync database 2 back into B again.
		var sync = await SyncAsync("sync", main, b);
		var main2 = await postgres.CreateDatabaseAsync();
		var seed = await SeedRun.ExecuteAsync(main2, b, _time);
		var again = await SyncAsync("sync", main2, b);

		// Assert: B's file is the canonical bytes, database 2 holds the same row, and the second sync leaves it Unchanged.
		sync.ExitCode.ShouldBe(0, sync.Output);
		sync.Row("activity_workout_overrides").ShouldBe([1, 1, 0, 0]);
		var file = Path.Combine(b, "settings", "activity_workout_overrides", "42.json");
		(await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken))
			.ShouldBe("{\n    \"updated_at\": \"2026-03-01T08:30:00.123456Z\",\n    \"workout_type\": \"threshold\"\n}\n");
		seed.ExitCode.ShouldBe(0, seed.Output);
		seed.Row("activity_workout_overrides").ShouldBe([0, 1, 0, 0, 0, 1]);
		const string query = "select activity_id, workout_type, updated_at from activity_workout_overrides order by activity_id";
		(await QueryAsync(main2, query)).ShouldBe(await QueryAsync(main, query));
		again.ExitCode.ShouldBe(0, again.Output);
		again.Row("activity_workout_overrides").ShouldBe([1, 0, 1, 0]);
	}

	[Fact]
	public async Task DeletedOverrideFileShouldBeRemovedOnSyncAsync()
	{
		// Arrange: two overrides in the database, synced into an archive whose folder also holds a stray file; one override is then reset by SQL, standing in for the API's DELETE (the seeder only sees the table).
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await TestSql.ExecuteAsync(main, "insert into activity_workout_overrides (activity_id, workout_type, updated_at) values (42, 'threshold', '2026-03-01T08:30:00.123456Z'), (43, 'sprint', '2026-03-02T09:00:00Z')");
		var target = NewTarget();
		(await SyncAsync("sync", main, target)).Row("activity_workout_overrides").ShouldBe([2, 2, 0, 0]);
		var stale = Path.Combine(target, "settings", "activity_workout_overrides", "42.json");
		var stray = Path.Combine(target, "settings", "activity_workout_overrides", "latest.json");
		await File.WriteAllTextAsync(stray, "{}", TestContext.Current.CancellationToken);
		await TestSql.ExecuteAsync(main, "delete from activity_workout_overrides where activity_id = 42");

		// Act and assert, in order: the dry run counts the removal and deletes nothing, then the real sync removes the file of the row the database no longer holds; the stray id-named file is not this table's, so it stays.
		var dry = await SyncAsync("sync", main, target, "--dry-run");
		dry.ExitCode.ShouldBe(0, dry.Output);
		dry.Row("activity_workout_overrides").ShouldBe([1, 0, 1, 1]);
		File.Exists(stale).ShouldBeTrue();

		var run = await SyncAsync("sync", main, target);
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_workout_overrides").ShouldBe([1, 0, 1, 1]);
		File.Exists(stale).ShouldBeFalse();
		File.Exists(Path.Combine(target, "settings", "activity_workout_overrides", "43.json")).ShouldBeTrue();
		File.Exists(stray).ShouldBeTrue();
	}

	[Fact]
	public async Task SyncShouldRefuseToRemoveTheWholeOverrideArchiveWhenTheTableIsEmptyAsync()
	{
		// Arrange: two overrides synced into a target, then the rows deleted by SQL, standing in for an empty or wrong database.
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await TestSql.ExecuteAsync(main, "insert into activity_workout_overrides (activity_id, workout_type, updated_at) values (42, 'threshold', '2026-03-01T08:30:00.123456Z'), (43, 'sprint', '2026-03-02T09:00:00Z')");
		var target = NewTarget();
		(await SyncAsync("sync", main, target)).Row("activity_workout_overrides").ShouldBe([2, 2, 0, 0]);
		await TestSql.ExecuteAsync(main, "delete from activity_workout_overrides");
		var first = Path.Combine(target, "settings", "activity_workout_overrides", "42.json");
		var second = Path.Combine(target, "settings", "activity_workout_overrides", "43.json");

		// Act and assert, in order: the dry run and the real run each refuse the wipe with a warning and keep both files, and the explicit override removes them.
		var dry = await SyncAsync("sync", main, target, "--dry-run");
		dry.ExitCode.ShouldBe(0, dry.Output);
		dry.Row("activity_workout_overrides").ShouldBe([0, 0, 0, 0]);
		dry.Output.ShouldContain("WARNING");
		dry.Output.ShouldContain("activity_workout_overrides");
		dry.Output.ShouldContain("--force-empty-removal");
		File.Exists(first).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();

		var run = await SyncAsync("sync", main, target);
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_workout_overrides").ShouldBe([0, 0, 0, 0]);
		run.Output.ShouldContain("WARNING");
		File.Exists(first).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();

		var forced = await SyncAsync("sync", main, target, "--force-empty-removal");
		forced.ExitCode.ShouldBe(0, forced.Output);
		forced.Row("activity_workout_overrides").ShouldBe([0, 0, 0, 2]);
		forced.Output.ShouldContain("removed 2 file(s)");
		File.Exists(first).ShouldBeFalse();
		File.Exists(second).ShouldBeFalse();
	}

	[Fact]
	public async Task SyncShouldNotWriteAnOverrideWhoseActivityTheDatabaseHoldsOnlyAsMockAsync()
	{
		// Arrange: one activity is mock-only, one is archive; both carry an override.
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await TestSql.ExecuteAsync(main, "update garmin_activity_raw set source = 'mock' where activity_id = 42");
		await TestSql.ExecuteAsync(main, "insert into activity_workout_overrides (activity_id, workout_type, updated_at) values (42, 'threshold', '2026-03-01T08:30:00.123456Z'), (43, 'sprint', '2026-03-02T09:00:00Z'), (44, 'baseRecovery', '2026-03-03T09:00:00Z')");
		var target = NewTarget();

		// Act: the first sync writes the real activity's override and the one on an activity the raw table no longer holds (44 has no raw row, so it is never mock); the mock activity's is skipped.
		var run = await SyncAsync("sync", main, target);

		// Assert: the mock activity's override is skipped in the counts and gets no file.
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_workout_overrides").ShouldBe([2, 2, 0, 0]);
		File.Exists(Path.Combine(target, "settings", "activity_workout_overrides", "42.json")).ShouldBeFalse();
		File.Exists(Path.Combine(target, "settings", "activity_workout_overrides", "43.json")).ShouldBeTrue();
		File.Exists(Path.Combine(target, "settings", "activity_workout_overrides", "44.json")).ShouldBeTrue();

		// Act: 43 turns mock after its file was written, so the held-file rule no longer holds it (44 keeps the table off the empty-table refusal).
		await TestSql.ExecuteAsync(main, "update garmin_activity_raw set source = 'mock' where activity_id = 43");
		var again = await SyncAsync("sync", main, target);

		// Assert: the stale file of the now-mock activity is removed, the mock activity's still has none, and 44's stays.
		again.ExitCode.ShouldBe(0, again.Output);
		again.Row("activity_workout_overrides").ShouldBe([1, 0, 1, 1]);
		File.Exists(Path.Combine(target, "settings", "activity_workout_overrides", "43.json")).ShouldBeFalse();
		File.Exists(Path.Combine(target, "settings", "activity_workout_overrides", "42.json")).ShouldBeFalse();
		File.Exists(Path.Combine(target, "settings", "activity_workout_overrides", "44.json")).ShouldBeTrue();
	}

	[Fact]
	public async Task SyncShouldRoundTripDayTagsAsync()
	{
		// Arrange: database 1 holds two days with tags inserted out of ordinal order (the seeder only sees the table).
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await TestSql.ExecuteAsync(main, "insert into day_tags (date, tag) values ('2026-11-20', 'illness'), ('2026-11-20', 'alcohol'), ('2026-11-21', 'travel')");
		var b = NewTarget();

		// Act: sync into B, seed B into database 2, sync database 2 back into B again.
		var sync = await SyncAsync("sync", main, b);
		var main2 = await postgres.CreateDatabaseAsync();
		var seed = await SeedRun.ExecuteAsync(main2, b, _time);
		var again = await SyncAsync("sync", main2, b);

		// Assert: B's files are canonical and sorted ordinally, database 2 holds the same rows, and the second sync is Unchanged.
		sync.ExitCode.ShouldBe(0, sync.Output);
		sync.Row("day_tags").ShouldBe([2, 2, 0, 0]);
		var file = Path.Combine(b, "settings", "day_tags", "2026-11-20.json");
		(await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken))
			.ShouldBe("{\n    \"tags\": [\n        \"alcohol\",\n        \"illness\"\n    ]\n}\n");
		seed.ExitCode.ShouldBe(0, seed.Output);
		seed.Row("day_tags").ShouldBe([0, 3, 0, 0, 0, 3]);
		const string query = "select date::text, tag from day_tags order by date, tag";
		(await QueryAsync(main2, query)).ShouldBe(await QueryAsync(main, query));
		again.ExitCode.ShouldBe(0, again.Output);
		again.Row("day_tags").ShouldBe([2, 0, 2, 0]);
	}

	[Fact]
	public async Task ClearedDayTagsFileShouldBeRemovedOnSyncAsync()
	{
		// Arrange: two tagged days synced into a target that also holds a stray file; one day is cleared by SQL, standing in for PUT [].
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await TestSql.ExecuteAsync(main, "insert into day_tags (date, tag) values ('2026-11-20', 'alcohol'), ('2026-11-20', 'illness'), ('2026-11-21', 'travel')");
		var target = NewTarget();
		(await SyncAsync("sync", main, target)).Row("day_tags").ShouldBe([2, 2, 0, 0]);
		var stale = Path.Combine(target, "settings", "day_tags", "2026-11-20.json");
		var stray = Path.Combine(target, "settings", "day_tags", "latest.json");
		await File.WriteAllTextAsync(stray, "{}", TestContext.Current.CancellationToken);
		await TestSql.ExecuteAsync(main, "delete from day_tags where date = '2026-11-20'");

		// Act and assert: dry run counts the removal without deleting; real sync removes the cleared day and keeps the other day and stray file.
		var dry = await SyncAsync("sync", main, target, "--dry-run");
		dry.ExitCode.ShouldBe(0, dry.Output);
		dry.Row("day_tags").ShouldBe([1, 0, 1, 1]);
		File.Exists(stale).ShouldBeTrue();

		var run = await SyncAsync("sync", main, target);
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("day_tags").ShouldBe([1, 0, 1, 1]);
		File.Exists(stale).ShouldBeFalse();
		File.Exists(Path.Combine(target, "settings", "day_tags", "2026-11-21.json")).ShouldBeTrue();
		File.Exists(stray).ShouldBeTrue();
	}

	[Fact]
	public async Task SyncShouldRefuseToRemoveTheWholeDayTagsArchiveWhenTheTableIsEmptyAsync()
	{
		// Arrange: two tagged days synced into a target, then all rows deleted by SQL, standing in for an empty or wrong database.
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await TestSql.ExecuteAsync(main, "insert into day_tags (date, tag) values ('2026-11-20', 'alcohol'), ('2026-11-21', 'travel')");
		var target = NewTarget();
		(await SyncAsync("sync", main, target)).Row("day_tags").ShouldBe([2, 2, 0, 0]);
		await TestSql.ExecuteAsync(main, "delete from day_tags");
		var first = Path.Combine(target, "settings", "day_tags", "2026-11-20.json");
		var second = Path.Combine(target, "settings", "day_tags", "2026-11-21.json");

		// Act and assert: dry run and real run warn and keep both files; --force-empty-removal removes both files.
		var dry = await SyncAsync("sync", main, target, "--dry-run");
		dry.ExitCode.ShouldBe(0, dry.Output);
		dry.Row("day_tags").ShouldBe([0, 0, 0, 0]);
		dry.Output.ShouldContain("WARNING");
		dry.Output.ShouldContain("day_tags");
		dry.Output.ShouldContain("--force-empty-removal");
		File.Exists(first).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();

		var run = await SyncAsync("sync", main, target);
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("day_tags").ShouldBe([0, 0, 0, 0]);
		run.Output.ShouldContain("WARNING");
		File.Exists(first).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();

		var forced = await SyncAsync("sync", main, target, "--force-empty-removal");
		forced.ExitCode.ShouldBe(0, forced.Output);
		forced.Row("day_tags").ShouldBe([0, 0, 0, 2]);
		forced.Output.ShouldContain("removed 2 file(s)");
		File.Exists(first).ShouldBeFalse();
		File.Exists(second).ShouldBeFalse();
	}

	[Fact]
	public async Task SyncShouldWriteTheCanonicalJsonFormatAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var target = NewTarget();

		// Act
		var run = await SyncAsync("sync", main, target);

		// Assert: the exact bytes, so a changed indent, key order or newline fails here.
		run.ExitCode.ShouldBe(0, run.Output);
		(await File.ReadAllTextAsync(Path.Combine(target, "garmin", "metrics", "sleep", "2026-01-01.json"), TestContext.Current.CancellationToken))
			.ShouldBe("{\n    \"score\": 80,\n    \"stages\": [\n        1,\n        2,\n        3\n    ]\n}\n");
	}

	[Fact]
	public async Task SeedShouldTreatAnExportedSyncRowAsAFixedPointAsync()
	{
		// Arrange: a sync row exported to a data tree.
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		await using (var source = new NpgsqlConnection(main))
		{
			await source.OpenAsync(TestContext.Current.CancellationToken);
			await using var update = new NpgsqlCommand("update garmin_daily_raw set source = 'sync', fetched_at = '2026-12-08T08:00:00Z' where endpoint = 'sleep' and date = '2026-01-01'", source);
			await update.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
		}

		var target = NewTarget();
		(await SyncAsync("sync", main, target)).ExitCode.ShouldBe(0);

		// Act
		var run = await SeedRun.ExecuteAsync(main, target, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([3, 0, 0, 0, 3, 3]);
		await using var check = new NpgsqlConnection(main);
		await check.OpenAsync(TestContext.Current.CancellationToken);
		await using var query = new NpgsqlCommand("select source from garmin_daily_raw where endpoint = 'sleep' and date = '2026-01-01'", check);
		(await query.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBe("sync");
	}

	[Fact]
	public async Task SyncShouldRewriteAFileWhoseBytesDifferAndLeaveNoTemporaryFileAsync()
	{
		// Arrange: a synced archive, then one file in the old formatting and one with a same-length change.
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var target = NewTarget();
		await SyncAsync("sync", main, target);
		var old = Path.Combine(target, "garmin", "metrics", "sleep", "2026-01-01.json");
		var canonical = await File.ReadAllBytesAsync(old, TestContext.Current.CancellationToken);
		await File.WriteAllTextAsync(old, "{\"score\": 80, \"stages\": [1, 2, 3]}", TestContext.Current.CancellationToken);
		var same = Path.Combine(target, "garmin", "metrics", "hrv", "2026-01-02.json");
		var hrv = await File.ReadAllBytesAsync(same, TestContext.Current.CancellationToken);
		var changed = (byte[])hrv.Clone();
		changed[^3] ^= 1;
		await File.WriteAllBytesAsync(same, changed, TestContext.Current.CancellationToken);

		// Act
		var run = await SyncAsync("sync", main, target);

		// Assert
		run.Row("garmin_daily_raw").ShouldBe([3, 2, 1, 0]);
		(await File.ReadAllBytesAsync(old, TestContext.Current.CancellationToken)).ShouldBe(canonical);
		(await File.ReadAllBytesAsync(same, TestContext.Current.CancellationToken)).ShouldBe(hrv);
		Tree(target).Keys.ShouldNotContain(k => k.EndsWith(".tmp", StringComparison.Ordinal));
	}

	[Fact]
	public async Task SyncShouldNotWriteAFitIndexFileWhoseBytesTheArchiveAlreadyHoldsAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var before = Tree(_archive.Root).Keys.Order(StringComparer.Ordinal).ToList();
		var empty = NewTarget();

		// Act
		var back = await SyncAsync("sync", main, _archive.Root);
		var fresh = await SyncAsync("sync", main, empty);

		// Assert: the originals keep their names in A; an empty directory gets the neutral names.
		back.ExitCode.ShouldBe(0, back.Output);
		back.Row("fitindex_uploads").ShouldBe([2, 0, 2, 0]);
		Tree(_archive.Root).Keys.Order(StringComparer.Ordinal).ToList().Where(k => k.StartsWith("fitindex/", StringComparison.Ordinal))
			.ShouldBe(before.Where(k => k.StartsWith("fitindex/", StringComparison.Ordinal)));
		Directory.GetFiles(Path.Combine(_archive.Root, "fitindex"), "scale-*.csv").ShouldBeEmpty();
		fresh.Row("fitindex_uploads").ShouldBe([2, 2, 0, 0]);
		Directory.GetFiles(Path.Combine(empty, "fitindex")).Select(Path.GetFileName)
			.ShouldAllBe(n => NeutralName().IsMatch(n!));
		Directory.GetFiles(Path.Combine(empty, "fitindex")).Length.ShouldBe(2);
	}

	[Fact]
	public async Task SyncDryRunShouldReportTheCountsAndCreateNothingAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var target = NewTarget();
		Directory.Delete(target);

		// Act
		var run = await SyncAsync("sync", main, target, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([3, 3, 0, 0]);
		run.Output.ShouldContain("Nothing was written.");
		Directory.Exists(target).ShouldBeFalse();
	}

	[Fact]
	public async Task SyncShouldRefuseARowWhoseFileWouldNotSeedBackAndWriteNothingAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		await TestSql.ExecuteAsync(main, "insert into garmin_activity_raw (activity_id, meta, start_time_local, fetched_at, source) values (-5, '{}', '2026-01-01', now(), 'sync')");
		var target = NewTarget();

		// Act
		var run = await SyncAsync("sync", main, target);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain("-5");
		run.Output.ShouldContain("Nothing was written.");
		Directory.GetFileSystemEntries(target).ShouldBeEmpty();
	}

	[Fact]
	public async Task BlobsSyncShouldRefuseANegativeActivityIdAndWriteNothingAsync()
	{
		// Arrange
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await TestSql.ExecuteAsync(blobs, "insert into activity_fit_blobs (activity_id, sha256, zip_bytes) values (-7, 'abc', '\\x504b'::bytea), (7, 'def', '\\x504b01'::bytea)");
		var target = NewTarget();

		// Act
		var run = await SyncAsync("blobs-sync", blobs, target);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain("-7");
		Directory.GetFileSystemEntries(target).ShouldBeEmpty();
	}

	[Fact]
	public async Task SyncShouldCreateTheArchiveRootWhenItIsMissingAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var target = NewTarget();
		Directory.Delete(target);

		// Act
		var run = await SyncAsync("sync", main, target);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		Tree(target).Count.ShouldBe(9);
	}

	[Fact]
	public async Task SyncShouldFailWithAConnectionErrorWhenThereIsNoDatabaseAsync()
	{
		// passes-at-base: the stub also exits 1; this pins the contract of the real command against an unreachable database.
		// Act
		var run = await SyncAsync("sync", "Host=localhost;Port=1;Timeout=2", NewTarget());

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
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

	private static Dictionary<string, byte[]> Tree(string root) =>
		Directory.Exists(root)
			? Directory.GetFiles(root, "*", SearchOption.AllDirectories)
				.ToDictionary(p => Path.GetRelativePath(root, p).Replace('\\', '/'), File.ReadAllBytes, StringComparer.Ordinal)
			: [];

	[GeneratedRegex(@"^(scale|tape)-[0-9a-f]{12}\.csv$")]
	private static partial Regex NeutralName();

	private async Task<(string Main, string Blobs)> NewDatabasesAsync() => (await postgres.CreateDatabaseAsync(), await postgres.CreateBlobDatabaseAsync());

	private string NewTarget()
	{
		var path = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"sync-{Guid.NewGuid():N}");
		Directory.CreateDirectory(path);
		_targets.Add(path);
		return path;
	}

	private Task<SeedRun> SyncAsync(string command, string connection, string target, params string[] extra) =>
		SeedRun.ExecuteCommandAsync(command, connection, target, _time, extra);

	/// <summary>Adds the content jsonb and the byte-exact tables have to round-trip, on top of the small valid archive.</summary>
	private void AddRoundTripContent()
	{
		_archive.WithValidContent().WithSettings();
		var steps = "{\"zeta\": 1, \"a\": 2, \"a_rather_longer_key_name\": {\"price\": 1.50, \"e\": 1e2, \"n\": -0, \"p\": 0.1, \"big\": 123456789012345678},"
			+ " \"s\": \"é 😀 \\\" \\t <&>\", \"o\": {}, \"l\": []}";
		_archive.Write("garmin/metrics/steps/2026-01-03.json", steps);
		_archive.Write("garmin/metrics/stress/2026-01-03.json", "[1, [], {}, \"x\"]");
		AddZip(41, "first");
		_archive.WriteBytes("fitindex/invented-scale-crlf.csv", [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes($"{ArchiveBuilder.ScaleHeader}\r\n01/06/2026, 07:00:00,81.5,24.0,12.5\r\n")]);
		_archive.WriteBytes("fitindex/invented-tape-nobom.csv", Encoding.UTF8.GetBytes($"{ArchiveBuilder.TapeHeader}\r\n01/06/2026, 07:00:00,38.5,121.0,101.0\r\n"));
	}

	private void AddZip(long id, string content)
	{
		using var stream = new MemoryStream();
		using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			var entry = zip.CreateEntry($"{id}.fit");
			using var writer = new StreamWriter(entry.Open());
			writer.Write(content);
		}

		_archive.WriteBytes($"garmin/activities/{id}.zip", stream.ToArray());
		_archive.Write($"garmin/activities/{id}_meta.json", $$"""{"activityId": {{id}}, "startTimeLocal": "2026-01-07 06:00:00"}""");
	}
}
