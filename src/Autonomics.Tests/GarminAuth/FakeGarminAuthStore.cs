using Autonomics.Storage;
using Autonomics.Storage.Entities;

namespace Autonomics.Tests.GarminAuth;

/// <summary>An in-memory <see cref="IGarminAuthStore"/> that holds copies, so a test sees what a database would hold.</summary>
internal sealed class FakeGarminAuthStore : IGarminAuthStore
{
	public GarminAuthStateEntity? Row { get; set; }

	public bool FailNextWrite { get; set; }

	/// <summary>Gets or sets an action run at the start of every read; a test can cancel the caller's request there.</summary>
	public Action? OnRead { get; set; }

	public int Writes { get; private set; }

	public Task<GarminAuthStateEntity?> ReadAsync(CancellationToken cancellationToken)
	{
		OnRead?.Invoke();
		return Task.FromResult(Row is null ? null : Copy(Row));
	}

	public Task WriteAsync(GarminAuthStateEntity state, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(state);
		if (FailNextWrite)
		{
			FailNextWrite = false;
			throw new TestDbException("The database is down.");
		}

		Writes++;
		Row = Copy(state);
		return Task.CompletedTask;
	}

	private static GarminAuthStateEntity Copy(GarminAuthStateEntity e) => new()
	{
		Id = e.Id,
		Status = e.Status,
		AccessToken = e.AccessToken,
		RefreshToken = e.RefreshToken,
		ClientId = e.ClientId,
		AccessExpiresAt = e.AccessExpiresAt,
		LastError = e.LastError,
		UpdatedAt = e.UpdatedAt,
	};
}
