namespace Autonomics.MockGarmin;

/// <summary>The scriptable account and token policy (<c>MockGarmin:Auth:*</c>, changed at runtime by <c>PUT /mock/auth</c>). Durations are whole seconds.</summary>
public sealed record AuthSettings
{
	public const string DefaultClientId = "GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2";

	public string Username { get; init; } = "dev@example.com";

	public string Password { get; init; } = "mock-password";

	public bool MfaRequired { get; init; }

	public string MfaCode { get; init; } = "123456";

	public string MfaMethod { get; init; } = "email";

	/// <summary>The accepted DI client ids; null (nothing configured) means just <see cref="DefaultClientId"/>.</summary>
	public IReadOnlyList<string>? DiClientIds { get; init; }

	public int AccessTokenLifetimeSeconds { get; init; } = 86400;

	public int RefreshTokenLifetimeSeconds { get; init; } = 2592000;

	public bool AcceptsClient(string clientId) => (DiClientIds ?? [DefaultClientId]).Contains(clientId, StringComparer.Ordinal);
}
