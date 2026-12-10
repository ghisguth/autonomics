using System;

namespace Autonomics.Storage.Entities;

/// <summary>The single row of <c>garmin_auth_state</c> (docs/architecture/DATA-MODEL.md §5). The token columns hold Data Protection ciphertext and are set only while the status is <c>Connected</c>.</summary>
public sealed class GarminAuthStateEntity
{
	/// <summary>The only id the table accepts.</summary>
	public const int SingleRowId = 1;

	/// <summary>Gets or sets the row id; always <see cref="SingleRowId"/>.</summary>
	public int Id { get; set; } = SingleRowId;

	/// <summary>Gets or sets the status name: Connected, Expired, MfaPending or Failed.</summary>
	public required string Status { get; set; }

	/// <summary>Gets or sets the protected access token; <see langword="null"/> unless Connected.</summary>
	public string? AccessToken { get; set; }

	/// <summary>Gets or sets the protected refresh token; <see langword="null"/> unless Connected.</summary>
	public string? RefreshToken { get; set; }

	/// <summary>Gets or sets the client id the tokens were issued to; <see langword="null"/> unless Connected.</summary>
	public string? ClientId { get; set; }

	/// <summary>Gets or sets when the access token expires; <see langword="null"/> unless Connected.</summary>
	public DateTimeOffset? AccessExpiresAt { get; set; }

	/// <summary>Gets or sets the reason of the last transition to a non-Connected status, as a failure name.</summary>
	public string? LastError { get; set; }

	/// <summary>Gets or sets when the row last changed; <see langword="null"/> until the first transition.</summary>
	public DateTimeOffset? UpdatedAt { get; set; }
}
