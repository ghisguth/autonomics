using System;
using System.Collections.Generic;

using Autonomics.Storage;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Autonomics.Sync;

/// <summary>
/// Fails the start of the app unless <c>Sync:Source</c> matches the environment: <c>mock</c> only in Development (the one environment that reaches only MockGarmin, see
/// <see cref="GarminAuth.GarminBaseUrlsValidator"/>), and only <c>mock</c> there. Any other environment, Production included, can only write <c>sync</c>.
/// </summary>
internal sealed class SyncSourceOptionsValidator(IHostEnvironment environment) : IValidateOptions<SyncSourceOptions>
{
	/// <inheritdoc />
	public ValidateOptionsResult Validate(string? name, SyncSourceOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		var failures = new List<string>();
		var key = $"{SyncSourceOptions.Section}:{nameof(SyncSourceOptions.Source)}";
		if (options.Source is not (SyncSourceOptions.Real or SyncSourceOptions.Mock))
		{
			failures.Add($"{key} must be '{SyncSourceOptions.Real}' or '{SyncSourceOptions.Mock}'.");
		}
		else if (environment.IsDevelopment() && options.Source != SyncSourceOptions.Mock)
		{
			failures.Add($"{key} must be '{SyncSourceOptions.Mock}' in Development, which reaches only MockGarmin.");
		}
		else if (!environment.IsDevelopment() && options.Source == SyncSourceOptions.Mock)
		{
			failures.Add($"{key} may be '{SyncSourceOptions.Mock}' only in Development.");
		}

		return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
	}
}
