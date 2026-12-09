using System;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>
/// <see cref="IDatabaseProbe"/> over the registered context factories; a missing factory means the database is not
/// configured in this environment. Each probe gives up after <see cref="Timeout"/> so a dead database never stalls the
/// status endpoint.
/// </summary>
public sealed class DatabaseProbe : IDatabaseProbe
{
	/// <summary>How long one probe may take.</summary>
	public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

	private readonly IDbContextFactory<AutonomicsDbContext>? _main;
	private readonly IDbContextFactory<BlobDbContext>? _blobs;

	/// <summary>Initializes a new instance of the <see cref="DatabaseProbe"/> class.</summary>
	/// <param name="main">The main database context factory, or <see langword="null"/> when not configured.</param>
	/// <param name="blobs">The blob database context factory, or <see langword="null"/> when not configured.</param>
	public DatabaseProbe(IDbContextFactory<AutonomicsDbContext>? main = null, IDbContextFactory<BlobDbContext>? blobs = null)
	{
		_main = main;
		_blobs = blobs;
	}

	/// <inheritdoc />
	public Task<DependencyStatus> MainAsync(CancellationToken cancellationToken) => ProbeAsync(_main, cancellationToken);

	/// <inheritdoc />
	public Task<DependencyStatus> BlobsAsync(CancellationToken cancellationToken) => ProbeAsync(_blobs, cancellationToken);

	private static async Task<DependencyStatus> ProbeAsync<TContext>(IDbContextFactory<TContext>? factory, CancellationToken cancellationToken)
		where TContext : DbContext
	{
		if (factory is null)
		{
			return DependencyStatus.NotConfigured;
		}

		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(Timeout);
		try
		{
			await using var context = await factory.CreateDbContextAsync(timeout.Token).ConfigureAwait(false);
			return await context.Database.CanConnectAsync(timeout.Token).ConfigureAwait(false)
				? DependencyStatus.Reachable
				: DependencyStatus.Unreachable;
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			return DependencyStatus.Unreachable;
		}
	}
}
