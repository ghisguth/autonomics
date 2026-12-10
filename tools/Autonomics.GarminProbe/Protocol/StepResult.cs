namespace Autonomics.GarminProbe.Protocol;

/// <summary>The printable facts of one request. It holds no body, ticket or token.</summary>
/// <param name="Step">The step id (sso-login, mfa-verify, di-exchange, api-get, di-refresh).</param>
/// <param name="Outcome">The classified outcome.</param>
/// <param name="Status">The HTTP status, 0 when the request failed in transport.</param>
/// <param name="Body">The body shape.</param>
/// <param name="Result">The response's result code when it looks like one (A-Z and underscore), else null.</param>
/// <param name="Server">The server header, sanitized.</param>
/// <param name="CfMitigated">The cf-mitigated header, sanitized.</param>
/// <param name="ElapsedMs">The elapsed milliseconds.</param>
/// <param name="Title">The HTML title, cut and made printable.</param>
public sealed record StepResult(string Step, StepOutcome Outcome, int Status, BodyKind Body, string? Result, string? Server, string? CfMitigated, long ElapsedMs, string? Title);
