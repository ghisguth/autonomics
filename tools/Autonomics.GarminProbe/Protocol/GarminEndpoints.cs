namespace Autonomics.GarminProbe.Protocol;

/// <summary>The hosts, client ids and headers of garminconnect 0.3.3 (client.py) that the mobile login, the DI exchange and the API check use.</summary>
public static class GarminEndpoints
{
	public const string Sso = "https://sso.garmin.com";

	public const string IosClientId = "GCM_IOS_DARK";

	public const string IosServiceUrl = "https://mobile.integration.garmin.com/gcm/ios";

	public const string IosLoginUserAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_7 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Mobile/15E148";

	public const string DiGrantType = "https://connectapi.garmin.com/di-oauth2-service/oauth/grant/service_ticket";

	public static readonly Uri DiTokenUri = new("https://diauth.garmin.com/di-oauth2-service/oauth/token");

	public static readonly Uri SocialProfileUri = new("https://connectapi.garmin.com/userprofile-service/socialProfile");

	public static readonly Uri LoginUri = new($"{Sso}/mobile/api/login?{LoginQuery}");

	public static readonly Uri MfaVerifyUri = new($"{Sso}/mobile/api/mfa/verifyCode?{LoginQuery}");

	/// <summary>The client ids the DI exchange tries in order.</summary>
	public static IReadOnlyList<string> DiClientIds { get; } =
	[
		"GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2",
		"GARMIN_CONNECT_MOBILE_ANDROID_DI_2024Q4",
		"GARMIN_CONNECT_MOBILE_ANDROID_DI",
		"GARMIN_CONNECT_MOBILE_IOS_DI",
	];

	private static string LoginQuery => $"clientId={IosClientId}&locale=en-US&service={Uri.EscapeDataString(IosServiceUrl)}";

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
