namespace Autonomics.MockGarmin;

/// <summary>What one exchange or refresh issued; the MFA members are set only for an MFA-verified ticket.</summary>
public sealed record TokenGrant(string AccessToken, string RefreshToken, int ExpiresInSeconds, string? MfaToken, DateTimeOffset? MfaExpiresAt);
