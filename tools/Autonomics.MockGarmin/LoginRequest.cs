namespace Autonomics.MockGarmin;

/// <summary>The JSON body of the SSO login (the other fields the client sends are ignored).</summary>
public sealed record LoginRequest(string? Username, string? Password);
