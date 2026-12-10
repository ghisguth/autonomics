namespace Autonomics.MockGarmin;

/// <summary>The admin body of <c>POST /mock/tokens</c>.</summary>
public sealed record TokenRequest(string AccessToken, DateTimeOffset? ExpiresAt);
