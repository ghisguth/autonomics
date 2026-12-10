namespace Autonomics.MockGarmin;

/// <summary>The admin body of <c>POST /mock/scenarios</c>: the next <paramref name="Times"/> matching requests answer <paramref name="Status"/>.</summary>
public sealed record Scenario(string PathPrefix, int Status, int? RetryAfterSeconds = null, int Times = 1);
