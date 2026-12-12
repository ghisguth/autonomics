using System.Text.RegularExpressions;

using Autonomics.ReadModels;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.ReadModels;

public sealed partial class SyncScheduleTests
{
	private const string Together = "change src/Autonomics/ReadModels/SyncSchedule.cs and the manifest together";
	private const string Manifests = "deploy/manifests/autonomics";

	public static TheoryData<string, string, string> NextAfterCases() => new()
	{
		{ "America/Los_Angeles", "2026-12-11T17:30:00Z", "2026-12-11T20:00:00Z" },
		{ "America/Los_Angeles", "2026-12-11T17:00:00Z", "2026-12-11T20:00:00Z" },
		{ "America/Los_Angeles", "2026-12-12T03:40:51Z", "2026-12-12T05:00:00Z" },
		{ "America/Los_Angeles", "2026-12-12T07:30:00Z", "2026-12-12T13:30:00Z" },
		{ "America/Los_Angeles", "2027-03-14T08:00:00Z", "2027-03-14T12:30:00Z" },
		{ "America/Los_Angeles", "2027-11-07T07:00:00Z", "2027-11-07T13:30:00Z" },
		{ "Europe/Berlin", "2026-12-09T23:30:00Z", "2026-12-10T04:30:00Z" },
	};

	[Fact]
	public void JobsShouldMatchTheScheduleOfEachCronJobManifest()
	{
		// Arrange
		var root = FindRepoRoot();

		foreach (var job in SyncSchedule.Jobs)
		{
			// Act
			var text = File.ReadAllText(Path.Combine(root, Manifests, $"{job.CronJobName}-cronjob.yaml"));

			// Assert
			var schedule = ScheduleLine().Matches(text);
			schedule.Count.ShouldBe(1, $"{job.CronJobName} needs exactly one schedule line; {Together}");
			schedule[0].Groups[1].Value.ShouldBe(job.Cron, $"{job.CronJobName}: {Together}");
		}
	}

	[Fact]
	public void JobsShouldRunInTheZoneOfTheConfigMap()
	{
		// Arrange
		var root = FindRepoRoot();
		var configured = ConfigMapZone().Matches(File.ReadAllText(Path.Combine(root, Manifests, "config-map.yaml")));
		configured.Count.ShouldBe(1, "config-map.yaml needs exactly one Calendar TimeZone");

		foreach (var job in SyncSchedule.Jobs)
		{
			// Act
			var zone = ManifestZone().Matches(File.ReadAllText(Path.Combine(root, Manifests, $"{job.CronJobName}-cronjob.yaml")));

			// Assert
			zone.Count.ShouldBe(1, $"{job.CronJobName} needs exactly one timeZone line; {Together}");
			zone[0].Groups[1].Value.ShouldBe(configured[0].Groups[1].Value, $"{job.CronJobName}: {Together}");
		}
	}

	[Fact]
	public void CronJobManifestsShouldBeExactlyTheJobs()
	{
		// Arrange
		var root = FindRepoRoot();

		// Act
		var files = Directory.GetFiles(Path.Combine(root, Manifests), "garmin-sync-*-cronjob.yaml").Select(f => new FileInfo(f).Name).Order(StringComparer.Ordinal).ToList();

		// Assert
		List<string> expected = [.. SyncSchedule.Jobs.Select(j => $"{j.CronJobName}-cronjob.yaml").Order(StringComparer.Ordinal)];
		files.ShouldBe(expected, Together);
	}

	[Fact]
	public void SkaffoldShouldListEachCronJobOnceAndNeverPatchOne()
	{
		// Arrange
		var text = File.ReadAllText(Path.Combine(FindRepoRoot(), "deploy/skaffold-autonomics.yaml"));
		var profiles = text[text.IndexOf("\nprofiles:", StringComparison.Ordinal)..];

		foreach (var job in SyncSchedule.Jobs)
		{
			// Act
			var listed = Regex.Count(text, $@"^\s*- manifests/autonomics/{Regex.Escape(job.CronJobName)}-cronjob\.yaml\s*$", RegexOptions.Multiline);

			// Assert
			listed.ShouldBe(1, $"{job.CronJobName}: {Together}");
		}

		profiles.ShouldNotContain("cronjob", Case.Insensitive, "a profile swaps a CronJob manifest; " + Together);
	}

	[Theory]
	[MemberData(nameof(NextAfterCases))]
	public void NextAfterShouldReturnTheFirstTickStrictlyAfterTheInstant(string zoneId, string instant, string expected)
	{
		// Arrange
		var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);

		// Act
		var next = SyncSchedule.NextAfter(DateTimeOffset.Parse(instant, System.Globalization.CultureInfo.InvariantCulture), zone);

		// Assert
		next.ShouldBe(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
		next.Offset.ShouldBe(TimeSpan.Zero);
	}

	[Fact]
	public void NextAfterShouldSkipALocalTimeThatDoesNotExist()
	{
		// Arrange: 02:30 does not exist on 2027-03-14 in Los Angeles.
		var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
		var jobs = new[] { new ScheduledSyncJob("synthetic", 30, [2]) };

		// Act
		var next = SyncSchedule.NextAfter(jobs, new DateTimeOffset(2027, 3, 14, 9, 0, 0, TimeSpan.Zero), zone);

		// Assert
		next.ShouldBe(new DateTimeOffset(2027, 3, 15, 9, 30, 0, TimeSpan.Zero));
	}

	[Fact]
	public void NextAfterShouldTakeTheEarlierOfTwoInstantsForARepeatedLocalTime()
	{
		// Arrange: 01:30 happens twice on 2027-11-07 in Los Angeles (08:30Z and 09:30Z).
		var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
		var jobs = new[] { new ScheduledSyncJob("synthetic", 30, [1]) };

		// Act
		var next = SyncSchedule.NextAfter(jobs, new DateTimeOffset(2027, 11, 7, 7, 0, 0, TimeSpan.Zero), zone);

		// Assert
		next.ShouldBe(new DateTimeOffset(2027, 11, 7, 8, 30, 0, TimeSpan.Zero));
	}

	[Fact]
	public void NextAfterWithoutJobsShouldThrow()
	{
		// Arrange
		var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

		// Act and assert
		Should.Throw<InvalidOperationException>(() => _ = SyncSchedule.NextAfter([], DateTimeOffset.UnixEpoch, zone));
	}

	[GeneratedRegex(@"^\s*schedule:\s*""([^""]+)""\s*$", RegexOptions.Multiline)]
	private static partial Regex ScheduleLine();

	[GeneratedRegex(@"^\s*timeZone:\s*(\S+)\s*$", RegexOptions.Multiline)]
	private static partial Regex ManifestZone();

	[GeneratedRegex(@"""TimeZone"":\s*""([^""]+)""")]
	private static partial Regex ConfigMapZone();

	private static string FindRepoRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Autonomics.slnx")))
		{
			dir = dir.Parent;
		}

		return dir?.FullName ?? throw new InvalidOperationException("Could not locate repository root containing Autonomics.slnx.");
	}
}
