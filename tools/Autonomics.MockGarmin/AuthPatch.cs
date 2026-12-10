namespace Autonomics.MockGarmin;

/// <summary>The body of <c>PUT /mock/auth</c>: every member present replaces the same <see cref="AuthSettings"/> member.</summary>
public sealed record AuthPatch(
	string? Username,
	string? Password,
	bool? MfaRequired,
	string? MfaCode,
	string? MfaMethod,
	IReadOnlyList<string>? DiClientIds,
	int? AccessTokenLifetimeSeconds,
	int? RefreshTokenLifetimeSeconds)
{
	public bool IsValid => (DiClientIds is null || (DiClientIds.Count > 0 && DiClientIds.All(id => !string.IsNullOrWhiteSpace(id))))
		&& AccessTokenLifetimeSeconds is null or > 0
		&& RefreshTokenLifetimeSeconds is null or > 0;

	public AuthSettings Apply(AuthSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);
		return settings with
		{
			Username = Username ?? settings.Username,
			Password = Password ?? settings.Password,
			MfaRequired = MfaRequired ?? settings.MfaRequired,
			MfaCode = MfaCode ?? settings.MfaCode,
			MfaMethod = MfaMethod ?? settings.MfaMethod,
			DiClientIds = DiClientIds ?? settings.DiClientIds,
			AccessTokenLifetimeSeconds = AccessTokenLifetimeSeconds ?? settings.AccessTokenLifetimeSeconds,
			RefreshTokenLifetimeSeconds = RefreshTokenLifetimeSeconds ?? settings.RefreshTokenLifetimeSeconds,
		};
	}
}
