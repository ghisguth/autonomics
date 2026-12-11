using System;

using Microsoft.Extensions.Options;

namespace Autonomics.Options;

/// <summary>Fails the start of the app when <c>Calendar:TimeZone</c> is missing, blank or unknown to the host.</summary>
internal sealed class CalendarOptionsValidator : IValidateOptions<CalendarOptions>
{
	/// <inheritdoc />
	public ValidateOptionsResult Validate(string? name, CalendarOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		var key = $"{CalendarOptions.Section}:{nameof(CalendarOptions.TimeZone)}";
		if (string.IsNullOrWhiteSpace(options.TimeZone))
		{
			return ValidateOptionsResult.Fail($"{key} is required: set it to an IANA time zone id such as America/Los_Angeles (value: '{options.TimeZone}').");
		}

		return TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZone, out _)
			? ValidateOptionsResult.Success
			: ValidateOptionsResult.Fail($"{key} is not a time zone known to this host (value: '{options.TimeZone}').");
	}
}
