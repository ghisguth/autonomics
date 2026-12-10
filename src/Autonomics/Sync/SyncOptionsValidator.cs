using System;
using System.Collections.Generic;

using Microsoft.Extensions.Options;

namespace Autonomics.Sync;

/// <summary>Fails the start of the app when <c>Sync:MaxConsecutiveOutages</c> is below 1: a limit of 1 stops at the first outage, and a limit of 0 or less has no meaning.</summary>
internal sealed class SyncOptionsValidator : IValidateOptions<SyncOptions>
{
	/// <inheritdoc />
	public ValidateOptionsResult Validate(string? name, SyncOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		var failures = new List<string>();
		if (options.MaxConsecutiveOutages < 1)
		{
			failures.Add($"{SyncOptions.Section}:{nameof(SyncOptions.MaxConsecutiveOutages)} must be at least 1.");
		}

		return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
	}
}
