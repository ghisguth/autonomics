namespace Autonomics.MockGarmin;

/// <summary>The JSON body of the MFA verify (the other fields the client sends are ignored).</summary>
public sealed record VerifyRequest(string? MfaVerificationCode);
