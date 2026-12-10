using System;
using System.Collections.Generic;

using Autonomics.Garmin.Auth;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Autonomics.GarminAuth;

/// <summary>
/// Fails the start of the app when a Garmin origin is missing, and when anything but Production (a developer machine,
/// the local cluster) is configured to reach a real <c>garmin.com</c> host: only <c>appsettings.Production.json</c> may
/// name them, so a local run can never talk to Garmin by accident.
/// </summary>
public sealed class GarminBaseUrlsValidator(IHostEnvironment environment, IConfiguration configuration) : IValidateOptions<GarminBaseUrls>
{
	private const string GarminDomain = "garmin.com";
	private const string LocalCluster = "rancher-desktop";

	/// <inheritdoc />
	public ValidateOptionsResult Validate(string? name, GarminBaseUrls options)
	{
		ArgumentNullException.ThrowIfNull(options);
		var failures = new List<string>();
		var local = !environment.IsProduction() || string.Equals(configuration["CLUSTER"], LocalCluster, StringComparison.OrdinalIgnoreCase);
		Check(failures, nameof(GarminBaseUrls.Sso), options.Sso, local);
		Check(failures, nameof(GarminBaseUrls.DiAuth), options.DiAuth, local);
		Check(failures, nameof(GarminBaseUrls.ConnectApi), options.ConnectApi, local);
		return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
	}

	private static void Check(List<string> failures, string property, Uri? uri, bool local)
	{
		if (!GarminBaseUrls.IsOrigin(uri))
		{
			failures.Add($"{GarminBaseUrls.Section}:{property} must be an absolute http or https URL.");
			return;
		}

		// A trailing dot names the same host (sso.garmin.com.), so it is not a way around the check.
		var host = uri!.Host.TrimEnd('.');
		if (local && (host.Equals(GarminDomain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + GarminDomain, StringComparison.OrdinalIgnoreCase)))
		{
			failures.Add($"{GarminBaseUrls.Section}:{property} names a garmin.com host, which only Production may reach; point it at MockGarmin.");
		}
	}
}
