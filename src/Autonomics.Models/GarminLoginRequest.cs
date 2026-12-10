namespace Autonomics.Models;

/// <summary>The body of <c>POST /api/auth/garmin/login</c>. A class, never a record: a record's generated <c>ToString</c> would print the password.</summary>
public sealed class GarminLoginRequest
{
	/// <summary>Gets the Garmin password; it is used once and never stored, logged or echoed.</summary>
	public required string Password { get; init; }

	/// <inheritdoc />
	public override string ToString() => nameof(GarminLoginRequest);
}
