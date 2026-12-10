namespace Autonomics.Garmin.Auth;

/// <summary>What a sync gets when it asks for a way into Garmin Connect: a token, a reason it must not go, or a reason to try again later.</summary>
public abstract record GarminAccess
{
	private GarminAccess()
	{
	}

	/// <summary>A fresh access token.</summary>
	/// <param name="AccessToken">The token.</param>
	public sealed record Granted(string AccessToken) : GarminAccess
	{
		public sealed override string ToString() => "Granted(token hidden)";
	}

	/// <summary>The status forbids contacting Garmin; the sync records a skipped run.</summary>
	/// <param name="Status">Any status but Connected.</param>
	public sealed record Denied(GarminAuthStatus Status) : GarminAccess;

	/// <summary>The session is intact but this tick cannot have a token; the sync records a failed run and the next tick retries.</summary>
	/// <param name="Reason">A <see cref="GarminAuthFailure"/> name, or <c>TokenSaveFailed</c>.</param>
	public sealed record Unavailable(string Reason) : GarminAccess;
}
