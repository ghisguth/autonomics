using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Autonomics.Seeder.Data;

/// <summary>
/// The one place that knows the archive's paths and file names (docs/infra/DATA.md): it lists and validates a data
/// root for seeding and builds the same paths for writing it back.
/// </summary>
public sealed class ArchiveLayout
{
	/// <summary>The FitIndex kind of a weight-scale export.</summary>
	public const string ScaleKind = "scale";

	/// <summary>The FitIndex kind of a tape-measure export.</summary>
	public const string TapeKind = "tape";

	/// <summary>What the listing shows instead of a FitIndex file name, which carries a real name.</summary>
	public const string WithheldFitIndexName = "fitindex/(name withheld)";

	private const string AppSettingsFileName = "app_settings.json";
	private const string HrZoneProfilesDirectoryName = "hr_zone_profiles";
	private const string ActivityWorkoutOverridesDirectoryName = "activity_workout_overrides";
	private const string DayTagsDirectoryName = "day_tags";
	private const string DateFormat = "yyyy-MM-dd";
	private const string StartTimeFormat = "yyyy-MM-dd HH:mm:ss";
	private const string MetaSuffix = "_meta.json";
	private const string ZipSuffix = ".zip";

	private readonly string _root;

	/// <summary>Initializes a new instance of the <see cref="ArchiveLayout"/> class.</summary>
	/// <param name="root">The archive root (<c>data/</c>).</param>
	public ArchiveLayout(string root)
	{
		_root = root;
	}

	/// <summary>The Garmin daily endpoints, named as the <c>garmin_daily_raw</c> CHECK constraint.</summary>
	public static IReadOnlyList<string> Endpoints { get; } =
	[
		"summary", "sleep", "heart_rate", "steps", "training_status", "stress", "body_battery", "blood_pressure", "hydration", "respiration",
		"spo2", "hrv", "training_readiness", "max_metrics", "floors", "weigh_ins", "intensity_minutes", "stats_and_body", "rhr_day", "fitnessage",
	];

	/// <summary>The profile payload kinds, named as the <c>garmin_profile_raw</c> CHECK constraint.</summary>
	public static IReadOnlyList<string> ProfileKinds { get; } = ["user_profile", "devices", "gear", "personal_records"];

	/// <summary>Gets the directory of the daily payloads and profile payloads.</summary>
	public string MetricsDirectory => Path.Combine(_root, "garmin", "metrics");

	/// <summary>Gets the directory of the activity summaries and FIT archives.</summary>
	public string ActivitiesDirectory => Path.Combine(_root, "garmin", "activities");

	/// <summary>Gets the directory of the FitIndex CSV exports.</summary>
	public string FitIndexDirectory => Path.Combine(_root, "fitindex");

	/// <summary>Gets the directory of the saved settings and HR zone profiles.</summary>
	public string SettingsDirectory => Path.Combine(_root, "settings");

	/// <summary>Gets the path of the saved settings row.</summary>
	public string AppSettingsPath => Path.Combine(SettingsDirectory, AppSettingsFileName);

	/// <summary>Gets the directory of the HR zone profiles, one file per <c>valid_from</c>.</summary>
	public string HrZoneProfilesDirectory => Path.Combine(SettingsDirectory, HrZoneProfilesDirectoryName);

	/// <summary>Gets the directory of the workout-type overrides, one file per activity id.</summary>
	public string ActivityWorkoutOverridesDirectory => Path.Combine(SettingsDirectory, ActivityWorkoutOverridesDirectoryName);

	/// <summary>Gets the directory of the day tags, one file per day.</summary>
	public string DayTagsDirectory => Path.Combine(SettingsDirectory, DayTagsDirectoryName);

	/// <summary>Parses a daily payload's file name (<c>YYYY-MM-DD.json</c>).</summary>
	/// <param name="fileName">The file name.</param>
	/// <param name="date">The day.</param>
	/// <returns>Whether the name is a daily payload name.</returns>
	public static bool TryParseDailyName(string fileName, out DateOnly date)
	{
		ArgumentNullException.ThrowIfNull(fileName);
		date = default;
		return fileName.EndsWith(".json", StringComparison.Ordinal)
			&& DateOnly.TryParseExact(fileName[..^".json".Length], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
	}

	/// <summary>Parses an activity summary's file name (<c>&lt;id&gt;_meta.json</c>).</summary>
	/// <param name="fileName">The file name.</param>
	/// <param name="activityId">The activity id.</param>
	/// <returns>Whether the name is an activity summary name.</returns>
	public static bool TryParseActivityMetaName(string fileName, out long activityId)
	{
		ArgumentNullException.ThrowIfNull(fileName);
		return TryParseCanonicalId(fileName.EndsWith(MetaSuffix, StringComparison.Ordinal) ? fileName[..^MetaSuffix.Length] : string.Empty, out activityId);
	}

	/// <summary>Parses an override's file name (<c>&lt;canonical id&gt;.json</c>).</summary>
	/// <param name="fileName">The file name.</param>
	/// <param name="activityId">The activity id.</param>
	/// <returns>Whether the name is an override file name.</returns>
	public static bool TryParseActivityOverrideName(string fileName, out long activityId)
	{
		ArgumentNullException.ThrowIfNull(fileName);
		return TryParseCanonicalId(fileName.EndsWith(".json", StringComparison.Ordinal) ? fileName[..^".json".Length] : string.Empty, out activityId);
	}

	/// <summary>Parses an activity FIT archive's file name (<c>&lt;id&gt;.zip</c>).</summary>
	/// <param name="fileName">The file name.</param>
	/// <param name="activityId">The activity id.</param>
	/// <returns>Whether the name is an activity FIT archive name.</returns>
	public static bool TryParseActivityZipName(string fileName, out long activityId)
	{
		ArgumentNullException.ThrowIfNull(fileName);
		return TryParseCanonicalId(fileName.EndsWith(ZipSuffix, StringComparison.Ordinal) ? fileName[..^ZipSuffix.Length] : string.Empty, out activityId);
	}

	/// <summary>Parses an activity's <c>startTimeLocal</c> (the device's local wall clock, no zone).</summary>
	/// <param name="text">The text, <c>yyyy-MM-dd HH:mm:ss</c>.</param>
	/// <param name="startTime">The time, of kind <see cref="DateTimeKind.Unspecified"/>.</param>
	/// <returns>Whether the text has that format.</returns>
	public static bool TryParseStartTime(string? text, out DateTime startTime) =>
		DateTime.TryParseExact(text, StartTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out startTime);

	/// <summary>Detects the kind of a FitIndex export from its header line (docs/architecture/ANALYTICS.md).</summary>
	/// <param name="headerLine">The first line, with or without the UTF-8 BOM.</param>
	/// <returns><see cref="ScaleKind"/> for a <c>Weight(kg)</c> column, <see cref="TapeKind"/> for <c>Neck(cm)</c>, otherwise <see langword="null"/>.</returns>
	public static string? DetectFitIndexKind(string headerLine)
	{
		ArgumentNullException.ThrowIfNull(headerLine);
		var columns = headerLine.TrimStart('﻿').Split(',', StringSplitOptions.TrimEntries);
		var scale = columns.Contains("Weight(kg)", StringComparer.Ordinal);
		var tape = columns.Contains("Neck(cm)", StringComparer.Ordinal);
		return scale == tape ? null : scale ? ScaleKind : TapeKind;
	}

	/// <summary>Gets the JSON payload files of one daily directory, in ordinal order.</summary>
	/// <param name="directory">An entry of <see cref="DailyDirectories"/>.</param>
	/// <returns>The paths.</returns>
	public static string[] DailyFiles(string directory) => Files(directory, "*.json");

	/// <summary>Builds the path of a daily payload.</summary>
	/// <param name="endpoint">The Garmin endpoint.</param>
	/// <param name="date">The day.</param>
	/// <returns>The path.</returns>
	public string DailyPath(string endpoint, DateOnly date) => Path.Combine(MetricsDirectory, endpoint, $"{date.ToString(DateFormat, CultureInfo.InvariantCulture)}.json");

	/// <summary>Builds the path of a profile payload.</summary>
	/// <param name="kind">The profile kind.</param>
	/// <returns>The path.</returns>
	public string ProfilePath(string kind) => Path.Combine(MetricsDirectory, $"{kind}.json");

	/// <summary>Builds the path of an activity summary.</summary>
	/// <param name="activityId">The Garmin activity id.</param>
	/// <returns>The path.</returns>
	public string ActivityMetaPath(long activityId) => Path.Combine(ActivitiesDirectory, $"{activityId.ToString(CultureInfo.InvariantCulture)}{MetaSuffix}");

	/// <summary>Builds the path of an activity's FIT archive.</summary>
	/// <param name="activityId">The Garmin activity id.</param>
	/// <returns>The path.</returns>
	public string ActivityZipPath(long activityId) => Path.Combine(ActivitiesDirectory, $"{activityId.ToString(CultureInfo.InvariantCulture)}{ZipSuffix}");

	/// <summary>Builds the path of an HR zone profile.</summary>
	/// <param name="validFrom">The day the profile starts to apply.</param>
	/// <returns>The path.</returns>
	public string HrZoneProfilePath(DateOnly validFrom) => Path.Combine(HrZoneProfilesDirectory, $"{validFrom.ToString(DateFormat, CultureInfo.InvariantCulture)}.json");

	/// <summary>Builds the path of an activity's workout-type override.</summary>
	/// <param name="activityId">The Garmin activity id.</param>
	/// <returns>The path.</returns>
	public string ActivityWorkoutOverridePath(long activityId) => Path.Combine(ActivityWorkoutOverridesDirectory, $"{activityId.ToString(CultureInfo.InvariantCulture)}.json");

	/// <summary>Builds the path of a day's tag file.</summary>
	/// <param name="date">The day.</param>
	/// <returns>The path.</returns>
	public string DayTagPath(DateOnly date) => Path.Combine(DayTagsDirectory, $"{date.ToString(DateFormat, CultureInfo.InvariantCulture)}.json");

	/// <summary>Builds the path of a FitIndex CSV.</summary>
	/// <param name="neutralName">The stored name (<c>&lt;kind&gt;-&lt;12 hex&gt;.csv</c>).</param>
	/// <returns>The path.</returns>
	public string FitIndexPath(string neutralName) => Path.Combine(FitIndexDirectory, neutralName);

	/// <summary>Gets the daily payload directories, in ordinal order.</summary>
	/// <returns>The directories; none when the metrics directory is missing.</returns>
	public string[] DailyDirectories() =>
		Directory.Exists(MetricsDirectory) ? [.. Directory.GetDirectories(MetricsDirectory).Order(StringComparer.Ordinal)] : [];

	/// <summary>Gets the profile payload files (every <c>garmin/metrics/*.json</c>), in ordinal order.</summary>
	/// <returns>The paths.</returns>
	public string[] ProfileFiles() => Files(MetricsDirectory, "*.json");

	/// <summary>Gets the activity summary files, in ordinal order.</summary>
	/// <returns>The paths.</returns>
	public string[] ActivityMetaFiles() => Files(ActivitiesDirectory, $"*{MetaSuffix}");

	/// <summary>Gets the activity FIT archives, in ordinal order.</summary>
	/// <returns>The paths.</returns>
	public string[] ActivityZipFiles() => Files(ActivitiesDirectory, $"*{ZipSuffix}");

	/// <summary>Gets the FitIndex CSV files, in ordinal order.</summary>
	/// <returns>The paths.</returns>
	public string[] FitIndexFiles() => Files(FitIndexDirectory, "*.csv");

	/// <summary>Gets a path fit to print: relative to the root, and never a FitIndex file name (it carries a real name).</summary>
	/// <param name="path">A path under the root.</param>
	/// <returns>The display text.</returns>
	public string Display(string path)
	{
		var relative = Path.GetRelativePath(_root, path).Replace('\\', '/');
		return relative.StartsWith("fitindex/", StringComparison.Ordinal) ? WithheldFitIndexName : relative;
	}

	/// <summary>Lists the archive for seeding and collects every name, id and header problem.</summary>
	/// <returns>The listing; its <see cref="ArchiveListing.Problems"/> are empty for a valid archive.</returns>
	public ArchiveListing List()
	{
		var problems = new List<string>();
		var daily = new List<DailyFile>();
		foreach (var directory in DailyDirectories())
		{
			var endpoint = Path.GetFileName(directory);
			if (!Endpoints.Contains(endpoint, StringComparer.Ordinal))
			{
				problems.Add(Display(directory));
				continue;
			}

			foreach (var file in DailyFiles(directory))
			{
				if (TryParseDailyName(Path.GetFileName(file), out var date))
				{
					daily.Add(new DailyFile(endpoint, date, file));
				}
				else
				{
					problems.Add(Display(file));
				}
			}
		}

		var profiles = new List<ProfileFile>();
		foreach (var file in ProfileFiles())
		{
			var kind = Path.GetFileNameWithoutExtension(file);
			if (ProfileKinds.Contains(kind, StringComparer.Ordinal))
			{
				profiles.Add(new ProfileFile(kind, file));
			}
			else
			{
				problems.Add(Display(file));
			}
		}

		var activities = new List<ActivityFile>();
		foreach (var file in ActivityMetaFiles())
		{
			if (TryParseActivityMetaName(Path.GetFileName(file), out var id))
			{
				var zip = ActivityZipPath(id);
				activities.Add(new ActivityFile(id, file, File.Exists(zip) ? zip : null));
			}
			else
			{
				problems.Add(Display(file));
			}
		}

		var fitIndex = new List<FitIndexFile>();
		foreach (var file in FitIndexFiles())
		{
			var kind = DetectFitIndexKind(ReadHeaderLine(file));
			if (kind is null)
			{
				problems.Add(Display(file));
			}
			else
			{
				fitIndex.Add(new FitIndexFile(kind, file));
			}
		}

		var (appSettings, hrZoneProfiles, overrides, dayTags) = ListSettings(problems);
		return new ArchiveListing(daily, profiles, activities, fitIndex, appSettings, hrZoneProfiles, overrides, dayTags, ActivityZipFiles(), problems);
	}

	// Canonical digits only: "042" would be the same activity as "44" in the database but not the same file on disk.
	private static bool TryParseCanonicalId(string stem, out long activityId)
	{
		if (long.TryParse(stem, NumberStyles.None, CultureInfo.InvariantCulture, out activityId)
			&& string.Equals(stem, activityId.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
		{
			return true;
		}

		activityId = 0;
		return false;
	}

	private static string ReadHeaderLine(string path)
	{
		using var reader = new StreamReader(path, new UTF8Encoding(false, throwOnInvalidBytes: false), detectEncodingFromByteOrderMarks: false);
		return reader.ReadLine() ?? string.Empty;
	}

	private static string[] Files(string directory, string pattern) =>
		Directory.Exists(directory) ? [.. Directory.GetFiles(directory, pattern).Order(StringComparer.Ordinal)] : [];

	// settings/ holds exactly app_settings.json, hr_zone_profiles/<date>.json, activity_workout_overrides/<id>.json and day_tags/<date>.json; anything else is a problem, never ignored.
	private (string? AppSettings, List<HrZoneProfileFile> Profiles, List<ActivityWorkoutOverrideFile> Overrides, List<DayTagFile> DayTags) ListSettings(List<string> problems)
	{
		string? appSettings = null;
		var profiles = new List<HrZoneProfileFile>();
		var overrides = new List<ActivityWorkoutOverrideFile>();
		var dayTags = new List<DayTagFile>();
		if (!Directory.Exists(SettingsDirectory))
		{
			return (appSettings, profiles, overrides, dayTags);
		}

		foreach (var entry in Directory.GetFileSystemEntries(SettingsDirectory).Order(StringComparer.Ordinal))
		{
			var name = Path.GetFileName(entry);
			if (File.Exists(entry) && string.Equals(name, AppSettingsFileName, StringComparison.Ordinal))
			{
				appSettings = entry;
			}
			else if (Directory.Exists(entry) && string.Equals(name, HrZoneProfilesDirectoryName, StringComparison.Ordinal))
			{
				foreach (var file in Directory.GetFileSystemEntries(entry).Order(StringComparer.Ordinal))
				{
					if (File.Exists(file) && TryParseDailyName(Path.GetFileName(file), out var validFrom))
					{
						profiles.Add(new HrZoneProfileFile(validFrom, file));
					}
					else
					{
						problems.Add(Display(file));
					}
				}
			}
			else if (Directory.Exists(entry) && string.Equals(name, ActivityWorkoutOverridesDirectoryName, StringComparison.Ordinal))
			{
				foreach (var file in Directory.GetFileSystemEntries(entry).Order(StringComparer.Ordinal))
				{
					if (File.Exists(file) && TryParseActivityOverrideName(Path.GetFileName(file), out var activityId))
					{
						overrides.Add(new ActivityWorkoutOverrideFile(activityId, file));
					}
					else
					{
						problems.Add(Display(file));
					}
				}
			}
			else if (Directory.Exists(entry) && string.Equals(name, DayTagsDirectoryName, StringComparison.Ordinal))
			{
				foreach (var file in Directory.GetFileSystemEntries(entry).Order(StringComparer.Ordinal))
				{
					if (File.Exists(file) && TryParseDailyName(Path.GetFileName(file), out var date))
					{
						dayTags.Add(new DayTagFile(date, file));
					}
					else
					{
						problems.Add(Display(file));
					}
				}
			}
			else
			{
				problems.Add(Display(entry));
			}
		}

		profiles.Sort((a, b) => a.ValidFrom.CompareTo(b.ValidFrom));
		overrides.Sort((a, b) => a.ActivityId.CompareTo(b.ActivityId));
		dayTags.Sort((a, b) => a.Date.CompareTo(b.Date));
		return (appSettings, profiles, overrides, dayTags);
	}
}
