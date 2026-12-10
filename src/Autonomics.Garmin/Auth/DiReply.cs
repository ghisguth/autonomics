using System.Collections.Generic;

namespace Autonomics.Garmin.Auth;

/// <summary>The outcome of a DI exchange or refresh. Only names and lifetimes are exposed besides the tokens, whose <c>ToString</c> hides them.</summary>
/// <param name="Step">The printable facts.</param>
/// <param name="Tokens">The new tokens on success.</param>
/// <param name="ClientId">The client id the tokens belong to.</param>
/// <param name="Tried">How many client ids were tried.</param>
/// <param name="Keys">The names of the response's top-level keys.</param>
/// <param name="AccessLifetime">The access token lifetime in seconds, or "opaque".</param>
/// <param name="RefreshLifetime">The refresh token lifetime in seconds, or "opaque".</param>
/// <param name="NewRefresh">Whether the response carried a refresh token.</param>
public sealed record DiReply(StepResult Step, GarminTokenSet? Tokens, string? ClientId, int Tried, IReadOnlyList<string> Keys, string AccessLifetime, string RefreshLifetime, bool NewRefresh);
