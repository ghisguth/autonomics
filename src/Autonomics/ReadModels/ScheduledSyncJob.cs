using System.Collections.Generic;
using System.Globalization;

namespace Autonomics.ReadModels;

/// <summary>One garmin-sync CronJob: its name and the wall-clock times it ticks at, in <c>Calendar:TimeZone</c>.</summary>
/// <param name="CronJobName">The CronJob's name; its manifest is <c>deploy/manifests/autonomics/&lt;name&gt;-cronjob.yaml</c>.</param>
/// <param name="Minute">The minute of every tick.</param>
/// <param name="Hours">The hours (0-23) of the ticks.</param>
public sealed record ScheduledSyncJob(string CronJobName, int Minute, IReadOnlyList<int> Hours)
{
	/// <summary>Gets the CronJob <c>schedule:</c> value of this job.</summary>
	public string Cron => string.Create(CultureInfo.InvariantCulture, $"{Minute} {string.Join(',', Hours)} * * *");
}
