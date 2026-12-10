using System.Threading;
using System.Threading.Tasks;

using Autonomics.Storage.Entities;

namespace Autonomics.Storage;

/// <summary>Reads and writes the one row of <c>garmin_auth_state</c>. It sees ciphertext only; protecting and unprotecting is the session service's job.</summary>
public interface IGarminAuthStore
{
	/// <summary>Reads the row.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The row, or <see langword="null"/> when the table is empty.</returns>
	Task<GarminAuthStateEntity?> ReadAsync(CancellationToken cancellationToken);

	/// <summary>Replaces the row in one statement, inserting it when it is missing.</summary>
	/// <param name="state">The new state; its <c>Id</c> is ignored.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the row is saved.</returns>
	Task WriteAsync(GarminAuthStateEntity state, CancellationToken cancellationToken);
}
