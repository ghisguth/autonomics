using System;

namespace Autonomics.Models;

/// <summary>The body of <c>GET /api/auth/garmin/status</c>.</summary>
public sealed class GarminAuthStatusResponse
{
	/// <summary>Gets the connection status.</summary>
	public required GarminConnectionStatus Status { get; init; }

	/// <summary>Gets when the status last changed, or <see langword="null"/> before the first login attempt.</summary>
	public DateTimeOffset? UpdatedAt { get; init; }

	/// <summary>Gets why the session is not connected: a failure kind name or <c>TokensUnreadable</c>, never text from Garmin.</summary>
	public string? LastError { get; init; }
}
