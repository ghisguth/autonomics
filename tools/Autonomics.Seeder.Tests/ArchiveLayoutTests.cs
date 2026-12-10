using Autonomics.Seeder.Data;
using Autonomics.Seeder.Seeding;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.Tests;

public sealed class ArchiveLayoutTests : IDisposable
{
	private readonly string _root = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"layout-{Guid.NewGuid():N}");

	[Theory]
	[InlineData("2026-01-31.json", true)]
	[InlineData("2026-02-30.json", false)]
	[InlineData("2026-1-3.json", false)]
	[InlineData("not-a-date.json", false)]
	[InlineData("2026-01-31.csv", false)]
	[InlineData("2026-01-31", false)]
	public void DailyNamesShouldParseOnlyIsoDatesWithAJsonExtension(string name, bool valid)
	{
		// Act / Assert
		ArchiveLayout.TryParseDailyName(name, out _).ShouldBe(valid);
	}

	[Theory]
	[InlineData("42_meta.json", true, 42L)]
	[InlineData("10010928391_meta.json", true, 10010928391L)]
	[InlineData("_meta.json", false, 0L)]
	[InlineData("-4_meta.json", false, 0L)]
	[InlineData("abc_meta.json", false, 0L)]
	[InlineData("42.json", false, 0L)]
	[InlineData("042_meta.json", false, 0L)]
	[InlineData("+42_meta.json", false, 0L)]
	public void ActivityMetaNamesShouldParseTheIdBeforeTheSuffix(string name, bool valid, long expectedId)
	{
		// Act
		var parsed = ArchiveLayout.TryParseActivityMetaName(name, out var id);

		// Assert
		parsed.ShouldBe(valid);
		id.ShouldBe(expectedId);
	}

	[Fact]
	public void BuiltPathsShouldParseBackToTheirParts()
	{
		// Arrange
		var layout = new ArchiveLayout(_root);

		// Act / Assert
		ArchiveLayout.TryParseDailyName(Path.GetFileName(layout.DailyPath("sleep", new DateOnly(2026, 1, 5))), out var date).ShouldBeTrue();
		date.ShouldBe(new DateOnly(2026, 1, 5));
		layout.DailyPath("sleep", date).ShouldBe(Path.Combine(_root, "garmin", "metrics", "sleep", "2026-01-05.json"));
		ArchiveLayout.TryParseActivityMetaName(Path.GetFileName(layout.ActivityMetaPath(42)), out var id).ShouldBeTrue();
		id.ShouldBe(42);
		layout.ActivityZipPath(42).ShouldBe(Path.Combine(_root, "garmin", "activities", "42.zip"));
		layout.ProfilePath("devices").ShouldBe(Path.Combine(_root, "garmin", "metrics", "devices.json"));
		layout.AppSettingsPath.ShouldBe(Path.Combine(_root, "settings", "app_settings.json"));
		layout.HrZoneProfilePath(new DateOnly(2026, 1, 5)).ShouldBe(Path.Combine(_root, "settings", "hr_zone_profiles", "2026-01-05.json"));
		layout.FitIndexPath("scale-0123456789ab.csv").ShouldBe(Path.Combine(_root, "fitindex", "scale-0123456789ab.csv"));
	}

	[Theory]
	[InlineData("Time of Measurement,Weight(kg),BMI", "scale")]
	[InlineData("﻿Time of Measurement,Weight(kg),BMI", "scale")]
	[InlineData("﻿Time of Measurement,Neck(cm),Shoulder(cm)", "tape")]
	[InlineData("Time of Measurement,Weight(kg),Neck(cm)", null)]
	[InlineData("Time of Measurement", null)]
	[InlineData("", null)]
	public void FitIndexKindShouldComeFromTheHeaderColumns(string header, string? expected)
	{
		// Act / Assert
		ArchiveLayout.DetectFitIndexKind(header).ShouldBe(expected);
	}

	[Fact]
	public void TheStoredFitIndexNameShouldBeTheKindAndTheFirstTwelveHexOfTheHash()
	{
		// Arrange
		var sha = Sha256Hex.Of("abc"u8);

		// Act
		var name = FitIndexTable.NeutralFileName("scale", sha);

		// Assert
		sha.ShouldBe("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
		name.ShouldBe("scale-ba7816bf8f01.csv");
	}

	[Fact]
	public void StartTimeLocalShouldParseAsAWallClockWithoutAZone()
	{
		// Act
		var parsed = ArchiveLayout.TryParseStartTime("2022-11-20 11:53:20", out var start);

		// Assert
		parsed.ShouldBeTrue();
		start.ShouldBe(new DateTime(2022, 11, 20, 11, 53, 20, DateTimeKind.Unspecified));
		start.Kind.ShouldBe(DateTimeKind.Unspecified);
		ArchiveLayout.TryParseStartTime("2022-11-20T11:53:20", out _).ShouldBeFalse();
		ArchiveLayout.TryParseStartTime(null, out _).ShouldBeFalse();
	}

	[Fact]
	public void ListShouldReportEveryUnknownNameAndNeverAFitIndexFileName()
	{
		// Arrange
		Write("garmin/metrics/bogus/2026-01-01.json", "{}");
		Write("garmin/metrics/sleep/2026-01-01.json", "{}");
		Write("garmin/metrics/sleep/oops.json", "{}");
		Write("garmin/metrics/notes.json", "{}");
		Write("garmin/metrics/gear.json", "{}");
		Write("garmin/activities/x_meta.json", "{}");
		Write("garmin/activities/7_meta.json", "{}");
		Write("fitindex/invented-name.csv", "Nope,Header\n");
		Write("fitindex/invented-scale.csv", "Time of Measurement,Weight(kg)\n");

		// Act
		var listing = new ArchiveLayout(_root).List();

		// Assert
		listing.Problems.ShouldBe(["garmin/metrics/bogus", "garmin/metrics/sleep/oops.json", "garmin/metrics/notes.json", "garmin/activities/x_meta.json", "fitindex/(name withheld)"], ignoreOrder: true);
		listing.Daily.Select(d => $"{d.Endpoint} {d.Date:yyyy-MM-dd}").ShouldBe(["sleep 2026-01-01"]);
		listing.Profiles.Select(p => p.Kind).ShouldBe(["gear"]);
		listing.Activities.Select(a => (a.Id, a.ZipPath)).ShouldBe([(7L, null)]);
		listing.FitIndex.Select(f => f.Kind).ShouldBe(["scale"]);
	}

	[Fact]
	public void ListShouldFindTheSettingsFilesAndReportEveryOtherNameUnderSettings()
	{
		// Arrange
		Write("settings/app_settings.json", "{}");
		Write("settings/hr_zone_profiles/2026-06-01.json", "{}");
		Write("settings/hr_zone_profiles/2026-01-01.json", "{}");
		Write("settings/hr_zone_profiles/latest.json", "{}");
		Write("settings/hr_zone_profiles/2026-02-30.json", "{}");
		Write("settings/hr_zone_profiles/nested/2026-03-01.json", "{}");
		Write("settings/other.json", "{}");
		Write("settings/stray/2026-01-01.json", "{}");

		// Act
		var listing = new ArchiveLayout(_root).List();

		// Assert
		listing.AppSettings.ShouldBe(Path.Combine(_root, "settings", "app_settings.json"));
		listing.HrZoneProfiles.Select(p => p.ValidFrom).ShouldBe([new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 1)]);
		listing.HrZoneProfiles.Select(p => p.Path).ShouldBe([Path.Combine(_root, "settings", "hr_zone_profiles", "2026-01-01.json"), Path.Combine(_root, "settings", "hr_zone_profiles", "2026-06-01.json")]);
		listing.Problems.ShouldBe(
			[
				"settings/hr_zone_profiles/latest.json",
				"settings/hr_zone_profiles/2026-02-30.json",
				"settings/hr_zone_profiles/nested",
				"settings/other.json",
				"settings/stray",
			],
			ignoreOrder: true);
	}

	[Fact]
	public void ListShouldHaveNoSettingsForAnArchiveWithoutThem()
	{
		// Arrange
		Write("garmin/metrics/sleep/2026-01-01.json", "{}");

		// Act
		var listing = new ArchiveLayout(_root).List();

		// Assert
		listing.AppSettings.ShouldBeNull();
		listing.HrZoneProfiles.ShouldBeEmpty();
		listing.Problems.ShouldBeEmpty();
	}

	public void Dispose()
	{
		if (Directory.Exists(_root))
		{
			Directory.Delete(_root, recursive: true);
		}
	}

	private void Write(string relativePath, string content)
	{
		var path = Path.Combine(_root, relativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}
}
