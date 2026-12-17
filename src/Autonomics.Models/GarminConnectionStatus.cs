using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The state of the Garmin connection as the SPA shows it (docs/architecture/GARMIN.md §2).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum GarminConnectionStatus
{
	/// <summary>No Garmin e-mail is configured.</summary>
	[JsonStringEnumMemberName("notConfigured")]
	NotConfigured,

	/// <summary>The tokens are valid; a sync may contact Garmin.</summary>
	[JsonStringEnumMemberName("connected")]
	Connected,

	/// <summary>No usable session; the user must log in.</summary>
	[JsonStringEnumMemberName("expired")]
	Expired,

	/// <summary>A login is waiting for the MFA code.</summary>
	[JsonStringEnumMemberName("mfaPending")]
	MfaPending,

	/// <summary>The last login attempt failed.</summary>
	[JsonStringEnumMemberName("failed")]
	Failed,
}
