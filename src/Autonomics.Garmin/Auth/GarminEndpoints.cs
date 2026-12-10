using System;
using System.Collections.Generic;

namespace Autonomics.Garmin.Auth;

/// <summary>The hosts, client ids and headers of garminconnect 0.3.3 (client.py) that the mobile login, the DI exchange and the API check use. The URIs are composed from <see cref="GarminBaseUrls"/>; the constants are static.</summary>
public sealed class GarminEndpoints
{
	public const string IosClientId = "GCM_IOS_DARK";

	public const string IosServiceUrl = "https://mobile.integration.garmin.com/gcm/ios";

	public const string IosLoginUserAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_7 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Mobile/15E148";

	public const string DiGrantType = "https://connectapi.garmin.com/di-oauth2-service/oauth/grant/service_ticket";

	public GarminEndpoints(GarminBaseUrls baseUrls)
	{
		ArgumentNullException.ThrowIfNull(baseUrls);
		var query = $"clientId={IosClientId}&locale=en-US&service={Uri.EscapeDataString(IosServiceUrl)}";
		var sso = GarminBaseUrls.Require(baseUrls.Sso, nameof(GarminBaseUrls.Sso));
		var diAuth = GarminBaseUrls.Require(baseUrls.DiAuth, nameof(GarminBaseUrls.DiAuth));
		var connectApi = GarminBaseUrls.Require(baseUrls.ConnectApi, nameof(GarminBaseUrls.ConnectApi));
		SsoOrigin = sso.GetLeftPart(UriPartial.Authority);
		LoginUri = new Uri(sso, $"/mobile/api/login?{query}");
		MfaVerifyUri = new Uri(sso, $"/mobile/api/mfa/verifyCode?{query}");
		DiTokenUri = new Uri(diAuth, "/di-oauth2-service/oauth/token");
		SocialProfileUri = new Uri(connectApi, "/userprofile-service/socialProfile");
	}

	/// <summary>The client ids the DI exchange tries in order.</summary>
	public static IReadOnlyList<string> DiClientIds { get; } =
	[
		"GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2",
		"GARMIN_CONNECT_MOBILE_ANDROID_DI_2024Q4",
		"GARMIN_CONNECT_MOBILE_ANDROID_DI",
		"GARMIN_CONNECT_MOBILE_IOS_DI",
	];

	public string SsoOrigin { get; }

	public Uri LoginUri { get; }

	public Uri MfaVerifyUri { get; }

	public Uri DiTokenUri { get; }

	public Uri SocialProfileUri { get; }

	/// <summary>The headers of the native Android app, which the DI and API calls send.</summary>
	/// <returns>The header name and value pairs.</returns>
	public static IEnumerable<KeyValuePair<string, string>> NativeHeaders()
	{
		yield return new("User-Agent", "GCM-Android-5.23");
		yield return new("X-Garmin-User-Agent", "com.garmin.android.apps.connectmobile/5.23; ; Google/sdk_gphone64_arm64/google; Android/33; Dalvik/2.1.0");
		yield return new("X-Garmin-Paired-App-Version", "10861");
		yield return new("X-Garmin-Client-Platform", "Android");
		yield return new("X-App-Ver", "10861");
		yield return new("X-Lang", "en");
		yield return new("X-GCExperience", "GC5");
		yield return new("Accept-Language", "en-US,en;q=0.9");
	}
}
