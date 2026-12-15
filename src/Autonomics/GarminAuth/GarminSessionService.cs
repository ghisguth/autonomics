using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.Options;
using Autonomics.Storage;
using Autonomics.Storage.Entities;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Autonomics.GarminAuth;

/// <summary>
/// The one owner of the Garmin session. The session is one row of <c>garmin_auth_state</c> whose tokens are protected
/// with Data Protection. Every transition (login, MFA verify, refresh and every write) runs under one in-process
/// semaphore. That is enough because every caller is in this process: the sync CronJobs call the app's HTTP route, and
/// the deployment is one replica with the Recreate strategy (the MFA challenge cache depends on the same fact). A second
/// replica would need a row lock instead. The refresh token rotates, so a second refresh of one set would be rejected
/// and wrongly expire the session; the gate is what prevents it.
/// </summary>
internal sealed partial class GarminSessionService : IGarminSession, IDisposable
{
	/// <summary>The Data Protection purpose of the stored tokens. A new purpose orphans every stored token: they would no longer open and the session would read as Expired.</summary>
	internal const string TokenPurpose = "Autonomics.Garmin.Tokens";

	/// <summary>How long a login or MFA step is refused after Garmin rate limited or blocked one. In memory only: a restart clears it.</summary>
	internal static readonly TimeSpan LoginCoolDown = TimeSpan.FromMinutes(15);

	private const string TokensUnreadable = "TokensUnreadable";
	private const string KeyRingUnavailable = "KeyRingUnavailable";
	private const string TokenSaveFailed = "TokenSaveFailed";
	private const string RejectedReason = "Rejected";

	private readonly SemaphoreSlim _gate = new(1, 1);
	private readonly IGarminAuthClient _client;
	private readonly IGarminAuthStore _store;
	private readonly IDataProtector _protector;
	private readonly IOptions<GarminOptions> _options;
	private readonly TimeProvider _time;
	private readonly ILogger<GarminSessionService> _logger;

	// A refreshed or issued set whose save failed: Garmin has rotated the token or issued a new one at login, so this is
	// the only valid one. Guarded by the gate.
	private GarminTokenSet? _pending;

	// Until when logins are refused after a RateLimited, Blocked or Outage answer. Guarded by the gate.
	private DateTimeOffset? _loginLockedUntil;

	public GarminSessionService(IGarminAuthClient client, IGarminAuthStore store, IDataProtectionProvider protection, IOptions<GarminOptions> options, TimeProvider time, ILogger<GarminSessionService> logger)
	{
		ArgumentNullException.ThrowIfNull(client);
		ArgumentNullException.ThrowIfNull(store);
		ArgumentNullException.ThrowIfNull(protection);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(time);
		ArgumentNullException.ThrowIfNull(logger);
		_client = client;
		_store = store;
		_protector = protection.CreateProtector(TokenPurpose);
		_options = options;
		_time = time;
		_logger = logger;
	}

	private enum OpenResult
	{
		Opened,
		Unreadable,
		Unavailable,
	}

	private string? Email => string.IsNullOrWhiteSpace(_options.Value.Email) ? null : _options.Value.Email;

	public void Dispose() => _gate.Dispose();

	public async Task<GarminSessionState> GetStateAsync(CancellationToken cancellationToken)
	{
		// Fast path: a plain status read needs no gate, so the status endpoint and the SPA's auth polling never hang behind a refresh's
		// Garmin call. The read may report a state one step behind a transition in flight; polling accepts that, and the gate still
		// serialises every write.
		var row = await _store.ReadAsync(cancellationToken).ConfigureAwait(false);
		if (_pending is null && !IsStaleMfa(row))
		{
			return new GarminSessionState(EffectiveStatus(row), row?.UpdatedAt, row?.LastError);
		}

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			// Under the gate the pending set may have appeared meanwhile; re-check, then flush it so a status read persists the tokens
			// of a login whose write failed instead of forcing a second SSO login.
			if (_pending is not null)
			{
				await TrySavePendingAsync().ConfigureAwait(false);
			}

			row = await _store.ReadAsync(cancellationToken).ConfigureAwait(false);
			if (IsStaleMfa(row))
			{
				row = await ReadResolvedAsync(cancellationToken).ConfigureAwait(false);
			}

			return new GarminSessionState(EffectiveStatus(row), row?.UpdatedAt, row?.LastError);
		}
		finally
		{
			_gate.Release();
		}
	}

	public Task<GarminLoginOutcome> LoginAsync(string password, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrEmpty(password);
		return TransitionAsync((email, token) => _client.LoginAsync(email, password, token), cancellationToken);
	}

	public Task<GarminLoginOutcome> VerifyMfaAsync(string challengeId, string code, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(challengeId);
		ArgumentException.ThrowIfNullOrEmpty(code);
		return TransitionAsync((_, token) => _client.VerifyMfaAsync(challengeId, code, token), cancellationToken);
	}

	public Task<GarminAccess> GetAccessAsync(CancellationToken cancellationToken) => AccessAsync(null, cancellationToken);

	public Task<GarminAccess> RefreshRejectedAsync(string rejectedAccessToken, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrEmpty(rejectedAccessToken);
		return AccessAsync(rejectedAccessToken, cancellationToken);
	}

	[LoggerMessage(Level = LogLevel.Error, Message = "Garmin refreshed the tokens but saving them failed; the new set is kept in memory and saved first on the next call")]
	private static partial void LogSaveFailed(ILogger logger, Exception exception);

	[LoggerMessage(Level = LogLevel.Warning, Message = "A Garmin login issued the tokens but saving them failed; the set is kept in memory and saved first on the next call")]
	private static partial void LogLoginSaveFailed(ILogger logger, Exception exception);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Garmin rejected the refresh, the session is Expired: {Diagnostics}")]
	private static partial void LogRefreshRejected(ILogger logger, StepResult diagnostics);

	[LoggerMessage(Level = LogLevel.Warning, Message = "The stored Garmin tokens cannot be opened with the Data Protection ring, the session is Expired")]
	private static partial void LogTokensUnreadable(ILogger logger);

	[LoggerMessage(Level = LogLevel.Warning, Message = "The Data Protection key ring could not be loaded ({CauseType}); the stored Garmin tokens are kept and the next call retries")]
	private static partial void LogKeyRingUnavailable(ILogger logger, string causeType);

	// A ring that fails to load because the database or the disk hiccuped carries that error as the inner exception; a ring that really lacks the key has none.
	private static Exception? InfrastructureCause(Exception exception)
	{
		var pending = new Stack<Exception>();
		pending.Push(exception);
		while (pending.Count > 0)
		{
			var current = pending.Pop();
			if (current is DbException or TimeoutException or IOException or SocketException)
			{
				return current;
			}

			if (current is AggregateException aggregate)
			{
				foreach (var inner in aggregate.InnerExceptions)
				{
					pending.Push(inner);
				}
			}
			else if (current.InnerException is { } next)
			{
				pending.Push(next);
			}
		}

		return null;
	}

	private static GarminAuthStatus ParseStatus(string text) => text switch
	{
		"Connected" => GarminAuthStatus.Connected,
		"Expired" => GarminAuthStatus.Expired,
		"MfaPending" => GarminAuthStatus.MfaPending,
		"Failed" => GarminAuthStatus.Failed,
		_ => throw new InvalidOperationException($"garmin_auth_state.status holds an unknown value '{text}'."),
	};

	private static string StatusText(GarminAuthStatus status) => status switch
	{
		GarminAuthStatus.Connected => "Connected",
		GarminAuthStatus.Expired => "Expired",
		GarminAuthStatus.MfaPending => "MfaPending",
		GarminAuthStatus.Failed => "Failed",
		GarminAuthStatus.NotConfigured => throw new NotImplementedException(),
		_ => throw new ArgumentOutOfRangeException(nameof(status), status, "Only the four stored statuses are written."),
	};

	private bool IsStaleMfa(GarminAuthStateEntity? row) =>
		row is not null
		&& ParseStatus(row.Status) == GarminAuthStatus.MfaPending
		&& (row.UpdatedAt is null || _time.GetUtcNow() >= row.UpdatedAt + GarminAuthClient.MfaChallengeLifetime);

	private GarminAuthStatus EffectiveStatus(GarminAuthStateEntity? row)
	{
		var status = row is null ? GarminAuthStatus.Expired : ParseStatus(row.Status);
		return status != GarminAuthStatus.Connected && Email is null ? GarminAuthStatus.NotConfigured : status;
	}

	private async Task<GarminAuthStateEntity?> ReadResolvedAsync(CancellationToken cancellationToken)
	{
		var row = await _store.ReadAsync(cancellationToken).ConfigureAwait(false);
		return IsStaleMfa(row) ? await WriteAsync(GarminAuthStatus.Failed, null, nameof(GarminAuthFailure.MfaExpired)).ConfigureAwait(false) : row;
	}

	private async Task<GarminLoginOutcome> TransitionAsync(Func<string, CancellationToken, Task<GarminLoginResult>> call, CancellationToken cancellationToken)
	{
		if (Email is not { } email)
		{
			return new GarminLoginOutcome(GarminAuthStatus.NotConfigured, null, null, null);
		}

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			// A login whose write failed keeps its tokens pending; persist them first so the checks below see the session they create.
			if (_pending is not null)
			{
				await TrySavePendingAsync().ConfigureAwait(false);
			}

			// Only a Connected result may replace a Connected row; any other attempt would wipe the one valid token set.
			var current = await ReadResolvedAsync(cancellationToken).ConfigureAwait(false);
			if (current is not null && ParseStatus(current.Status) == GarminAuthStatus.Connected)
			{
				return new GarminLoginOutcome(GarminAuthStatus.Failed, null, null, GarminAuthFailure.AlreadyConnected);
			}

			if (_loginLockedUntil is { } lockedUntil && _time.GetUtcNow() < lockedUntil)
			{
				return new GarminLoginOutcome(GarminAuthStatus.Failed, null, null, GarminAuthFailure.RateLimited);
			}

			var result = await call(email, cancellationToken).ConfigureAwait(false);
			if (result is GarminLoginFailed { Failure: GarminAuthFailure.RateLimited or GarminAuthFailure.Blocked or GarminAuthFailure.Outage })
			{
				_loginLockedUntil = _time.GetUtcNow() + LoginCoolDown;
			}

			// A newer session replaces the unsaved rotation, which must never overwrite it later.
			_pending = null;
			switch (result)
			{
				case GarminLoginConnected connected:
					try
					{
						await WriteAsync(GarminAuthStatus.Connected, connected.Tokens, null).ConfigureAwait(false);
						return new GarminLoginOutcome(GarminAuthStatus.Connected, null, null, null);
					}
					catch (DbException exception)
					{
						// Garmin has issued the only valid set; a dead database must not lose it, cancelled request or not, so the next call saves it first.
						_pending = connected.Tokens;
						LogLoginSaveFailed(_logger, exception);
						throw;
					}

				case GarminLoginMfaRequired mfa:
					await WriteAsync(GarminAuthStatus.MfaPending, null, null).ConfigureAwait(false);
					return new GarminLoginOutcome(GarminAuthStatus.MfaPending, mfa.ChallengeId, mfa.ExpiresAt, null);
				case GarminLoginFailed failed:
					await WriteAsync(GarminAuthStatus.Failed, null, failed.Failure.ToString()).ConfigureAwait(false);
					return new GarminLoginOutcome(GarminAuthStatus.Failed, null, null, failed.Failure);
				default:
					throw new InvalidOperationException("Unknown login result.");
			}
		}
		finally
		{
			_gate.Release();
		}
	}

	private async Task<GarminAccess> AccessAsync(string? rejectedAccessToken, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if (_pending is not null && !await TrySavePendingAsync().ConfigureAwait(false))
			{
				return new GarminAccessUnavailable(TokenSaveFailed);
			}

			// Read under the gate: a waiter that queued behind a refresh sees the rotated set and does not refresh again.
			var row = await ReadResolvedAsync(cancellationToken).ConfigureAwait(false);
			var status = EffectiveStatus(row);
			if (row is null || status != GarminAuthStatus.Connected)
			{
				return new GarminAccessDenied(status);
			}

			var opened = TryOpen(row, out var tokens);
			if (opened == OpenResult.Unavailable)
			{
				return new GarminAccessUnavailable(KeyRingUnavailable);
			}

			if (opened == OpenResult.Unreadable)
			{
				await WriteAsync(GarminAuthStatus.Expired, null, TokensUnreadable).ConfigureAwait(false);
				return new GarminAccessDenied(GarminAuthStatus.Expired);
			}

			// After a 401 the stored token decides: a newer one than the rejected token is what the caller needs; the same one is refreshed even when it is not due.
			if (rejectedAccessToken is not null ? tokens.AccessToken != rejectedAccessToken : !tokens.NeedsRefresh(_time.GetUtcNow()))
			{
				return new GarminAccessGranted(tokens.AccessToken);
			}

			return await RefreshAsync(tokens).ConfigureAwait(false);
		}
		finally
		{
			_gate.Release();
		}
	}

	private async Task<GarminAccess> RefreshAsync(GarminTokenSet tokens)
	{
		// Not cancellable: a cancel between Garmin rotating the token and the save would lose the only valid one. The client bounds the call.
		var result = await _client.RefreshAsync(tokens, CancellationToken.None).ConfigureAwait(false);
		switch (result)
		{
			case GarminRefreshRefreshed refreshed:
				if (!await TrySaveAsync(refreshed.Tokens).ConfigureAwait(false))
				{
					_pending = refreshed.Tokens;
					return new GarminAccessUnavailable(TokenSaveFailed);
				}

				return new GarminAccessGranted(refreshed.Tokens.AccessToken);
			case GarminRefreshRejected rejected:
				await WriteAsync(GarminAuthStatus.Expired, null, RejectedReason).ConfigureAwait(false);
				LogRefreshRejected(_logger, rejected.Diagnostics);
				return new GarminAccessDenied(GarminAuthStatus.Expired);
			case GarminRefreshTransient transient:
				return new GarminAccessUnavailable(transient.Failure.ToString());
			default:
				throw new InvalidOperationException("Unknown refresh result.");
		}
	}

	private async Task<bool> TrySavePendingAsync()
	{
		if (!await TrySaveAsync(_pending!).ConfigureAwait(false))
		{
			return false;
		}

		_pending = null;
		return true;
	}

	private async Task<bool> TrySaveAsync(GarminTokenSet tokens)
	{
#pragma warning disable CA1031 // Reason: whatever the store throws, the rotated set must be kept for the next call; it is logged and reported as TokenSaveFailed.
		try
		{
			await WriteAsync(GarminAuthStatus.Connected, tokens, null).ConfigureAwait(false);
			return true;
		}
		catch (Exception exception)
		{
			LogSaveFailed(_logger, exception);
			return false;
		}
#pragma warning restore CA1031
	}

	private OpenResult TryOpen(GarminAuthStateEntity row, out GarminTokenSet tokens)
	{
		try
		{
			var access = _protector.Unprotect(row.AccessToken ?? throw new InvalidOperationException("A Connected row has no access token."));
			var refresh = _protector.Unprotect(row.RefreshToken ?? throw new InvalidOperationException("A Connected row has no refresh token."));
			tokens = new GarminTokenSet(access, refresh.Length == 0 ? null : refresh, row.ClientId ?? string.Empty, row.AccessExpiresAt ?? default);
			return OpenResult.Opened;
		}
		catch (CryptographicException exception)
		{
			tokens = null!;
			if (InfrastructureCause(exception) is { } cause)
			{
				LogKeyRingUnavailable(_logger, cause.GetType().Name);
				return OpenResult.Unavailable;
			}

			LogTokensUnreadable(_logger);
			return OpenResult.Unreadable;
		}
	}

	private async Task<GarminAuthStateEntity> WriteAsync(GarminAuthStatus status, GarminTokenSet? tokens, string? lastError)
	{
		var entity = new GarminAuthStateEntity
		{
			Status = StatusText(status),
			AccessToken = tokens is null ? null : _protector.Protect(tokens.AccessToken),
			RefreshToken = tokens is null ? null : _protector.Protect(tokens.RefreshToken ?? string.Empty),
			ClientId = tokens?.ClientId,
			AccessExpiresAt = tokens?.AccessExpiresAt,
			LastError = lastError,
			UpdatedAt = _time.GetUtcNow(),
		};

		// Not cancellable: the call before it may already have rotated or issued the only valid tokens.
		await _store.WriteAsync(entity, CancellationToken.None).ConfigureAwait(false);
		return entity;
	}
}
