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

	// passes-at-base: locks the existing prod CronJob manifest list and that nothing outside resources (patches, replacements, images) names a CronJob; the M2.28 and M2.29 falsifier mutations of the kustomization are its red proof
	[Fact]
	public void ProdKustomizationShouldListEachCronJobOnceAndNoOther()
	{
		// Arrange
		var text = File.ReadAllText(Path.Combine(FindRepoRoot(), "deploy/kustomize/prod/kustomization.yaml"));
		var start = text.IndexOf("\nresources:", StringComparison.Ordinal);
		start.ShouldBeGreaterThanOrEqualTo(0, "deploy/kustomize/prod/kustomization.yaml needs a resources list; " + Together);
		var block = text[(start + "\nresources:".Length)..];
		var next = Regex.Match(block, @"^\S", RegexOptions.Multiline);
		var outside = text[..start] + (next.Success ? block[next.Index..] : string.Empty);
		var resources = (next.Success ? block[..next.Index] : block).Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l[2..].Trim()).ToList();

		// Act
		var listed = resources.Where(r => r.Contains("cronjob", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToList();

		// Assert
		List<string> expected = [.. SyncSchedule.Jobs.Select(j => $"../../manifests/autonomics/{j.CronJobName}-cronjob.yaml").Order(StringComparer.Ordinal)];
		listed.ShouldBe(expected, "deploy/kustomize/prod/kustomization.yaml must list each CronJob exactly once and no other; " + Together);
		outside.ShouldNotContain("cronjob", Case.Insensitive, "deploy/kustomize/prod/kustomization.yaml patches or replaces a CronJob outside resources; " + Together);
		foreach (var job in SyncSchedule.Jobs)
		{
			outside.ShouldNotContain(job.CronJobName, Case.Insensitive, $"{job.CronJobName} is named outside resources in deploy/kustomize/prod/kustomization.yaml; " + Together);
		}
	}

	// passes-at-base: locks the existing prod profile patches of deploy/skaffold-autonomics.yaml; the M2.28 falsifier's mutations of the profile are its red proof. Extended by M4.83 for the remove patch of the default namespace, by M5.30 for the prod-local profile, which only repoints the kustomize paths at kustomize/prod-local, and by M4.76 for the before-deploy context-guard mode patch.
	[Fact]
	public void SkaffoldProdProfilesShouldHoldOnlyTheKustomizeSwapPatches()
	{
		// Arrange
		var text = File.ReadAllText(Path.Combine(FindRepoRoot(), "deploy/skaffold-autonomics.yaml"));
		var profiles = text[text.IndexOf("\nprofiles:", StringComparison.Ordinal)..];

		// Act
		var ops = Regex.Matches(profiles, @"^\s*- op:\s*(\S+)\s*$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
		var paths = Regex.Matches(profiles, @"^\s*path:\s*(\S+)\s*$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
		var kustomizeDirs = Regex.Match(profiles, @"^\s*paths:\s*\n((?:\s*- \S+\s*\n)+)", RegexOptions.Multiline).Groups[1].Value
			.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l[2..]).ToList();
		var values = Regex.Matches(profiles, @"^\s*value:(.*)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value.Trim()).ToList();

		// Assert
		var because = "deploy/skaffold-autonomics.yaml prod profiles may only swap rawYaml for kustomize/prod, switch the before-deploy context guard to prod, drop the kubectl default namespace (the observability ConfigMap would be refused), and repoint kustomize paths for kustomize/prod-local; " + Together;
		ops.ShouldBe(["replace", "add", "replace", "remove", "replace"], because);
		paths.ShouldBe(["/manifests/rawYaml", "/manifests/kustomize", "/deploy/kubectl/hooks/before/0/host/command/2", "/deploy/kubectl/defaultNamespace", "/manifests/kustomize/paths"], because);
		kustomizeDirs.ShouldBe(["kustomize/prod"], because);
		values.ShouldBe(["[]", string.Empty, "\"prod\"", "[\"kustomize/prod-local\"]"], because);
		Regex.Count(profiles, @"^\s*- name:\s*\S+\s*$", RegexOptions.Multiline).ShouldBe(2, because);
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
