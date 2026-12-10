namespace Autonomics.MockGarmin;

/// <summary>The admin body of <c>POST /mock/scenarios</c>: the next <paramref name="Times"/> matching requests answer <paramref name="Status"/>, or the canned <paramref name="Body"/> (<see cref="ScenarioBodies"/>) with that body's default status.</summary>
public sealed record Scenario(string PathPrefix, int? Status = null, int? RetryAfterSeconds = null, int Times = 1, string? Body = null);
