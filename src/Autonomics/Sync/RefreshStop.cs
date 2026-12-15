using Autonomics.Garmin.Auth;
using Autonomics.Storage;

namespace Autonomics.Sync;

/// <summary>
/// A token refresh that Garmin answered with a rate limit, a Cloudflare block or an outage ends the run like the same answer to a Connect call does, so the cool-down
/// (docs/architecture/GARMIN.md section 4) covers it. Any other reason stays what it was. The names are matched exactly, never by substring.
/// </summary>
internal static class RefreshStop
{
	/// <summary>The step of the failure a refresh stop records: <c>"&lt;RateLimited|Blocked|Outage&gt; at refresh"</c>.</summary>
	public const string Step = "refresh";

	/// <summary>Maps the reason of an unavailable access to the failure kind a cool-down matches.</summary>
	/// <param name="reason">The <see cref="GarminAccessUnavailable.Reason"/>.</param>
	/// <returns><c>RateLimited</c>, <c>Blocked</c> or <c>Outage</c>, or <see langword="null"/> for any other reason.</returns>
	public static string? KindOf(string reason) => reason switch
	{
		nameof(GarminAuthFailure.RateLimited) => SyncRunStore.RateLimitedError,
		nameof(GarminAuthFailure.Blocked) => SyncRunStore.BlockedError,
		nameof(GarminAuthFailure.Outage) => SyncRunStore.OutageError,
		_ => null,
	};

	/// <summary>Maps the answer of a failed forced refresh to the failure kind a cool-down matches.</summary>
	/// <param name="refresh">The answer a stopped session carries, or <see langword="null"/>.</param>
	/// <returns><c>RateLimited</c>, <c>Blocked</c> or <c>Outage</c>, or <see langword="null"/> for any other answer.</returns>
	public static string? KindOf(GarminAccess? refresh) => refresh is GarminAccessUnavailable unavailable ? KindOf(unavailable.Reason) : null;
}
