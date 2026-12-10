using System;

namespace Autonomics.Garmin.Auth;

/// <summary>
/// The three Garmin origins (SSO, DI-OAuth2, Connect API). There is no default: code never names a Garmin host. The
/// real hosts are configured only in <c>appsettings.Production.json</c>; Development and the local cluster point all
/// three at MockGarmin under <see cref="Section"/>. A value is an origin: any path is dropped.
/// </summary>
public sealed class GarminBaseUrls
{
	public const string Section = "Garmin:BaseUrls";

	public Uri? Sso { get; set; }

	public Uri? DiAuth { get; set; }

	public Uri? ConnectApi { get; set; }

	/// <summary>Tells whether a configured value can serve as an origin.</summary>
	/// <param name="uri">The configured value.</param>
	/// <returns>True for an absolute http or https URI.</returns>
	public static bool IsOrigin(Uri? uri) => uri is { IsAbsoluteUri: true } && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

	/// <summary>Returns the origin or throws.</summary>
	/// <param name="uri">The configured value.</param>
	/// <param name="name">The property name, for the message.</param>
	/// <returns>The same URI, known to be an absolute http or https URI.</returns>
	/// <exception cref="ArgumentException">The value is missing, relative or not http or https.</exception>
	internal static Uri Require(Uri? uri, string name) => IsOrigin(uri) ? uri! : throw new ArgumentException($"Garmin:BaseUrls:{name} must be an absolute http or https URL.", name);
}
