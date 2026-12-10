namespace Autonomics.Options;

/// <summary>The Garmin account the one user logs in with.</summary>
internal sealed class GarminOptions
{
	/// <summary>The configuration section (<c>Garmin:Email</c>, from the <c>Garmin__Email</c> secret file).</summary>
	public const string Section = "Garmin";

	/// <summary>Gets or sets the Garmin account e-mail; empty means "not configured".</summary>
	public string? Email { get; set; }
}
