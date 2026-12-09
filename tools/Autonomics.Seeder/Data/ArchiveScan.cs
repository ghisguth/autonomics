using System.Collections.Generic;

namespace Autonomics.Seeder.Data;

/// <summary>What <see cref="ArchiveScanner"/> found in the archive: file counts and bytes per kind.</summary>
/// <param name="DailyPayloads">Daily payload files per Garmin endpoint (<c>garmin/metrics/&lt;endpoint&gt;/*.json</c>).</param>
/// <param name="ProfilePayloads">Profile payload files (<c>garmin/metrics/*.json</c>).</param>
/// <param name="ActivityMeta">Activity summary files (<c>garmin/activities/*_meta.json</c>).</param>
/// <param name="ActivityZips">Activity FIT archives (<c>garmin/activities/*.zip</c>).</param>
/// <param name="FitIndexCsvs">FitIndex CSV exports (<c>fitindex/*.csv</c>).</param>
/// <param name="TotalBytes">The size of every counted file.</param>
public sealed record ArchiveScan(
	IReadOnlyDictionary<string, int> DailyPayloads,
	int ProfilePayloads,
	int ActivityMeta,
	int ActivityZips,
	int FitIndexCsvs,
	long TotalBytes);
