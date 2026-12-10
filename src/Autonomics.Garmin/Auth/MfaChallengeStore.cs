using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;

namespace Autonomics.Garmin.Auth;

/// <summary>Parks the session of a login that needs an MFA code, under a random single-use id, for a fixed time. It never holds the e-mail or the password. Every call purges expired entries and disposes their sessions.</summary>
internal sealed class MfaChallengeStore : IDisposable
{
	private readonly Lock _gate = new();
	private readonly Dictionary<string, Entry> _entries = [];
	private readonly TimeProvider _time;
	private readonly TimeSpan _lifetime;
	private bool _disposed;

	public MfaChallengeStore(TimeProvider time, TimeSpan lifetime)
	{
		_time = time;
		_lifetime = lifetime;
	}

	/// <summary>Parks a session.</summary>
	/// <param name="session">The session; the store owns it from now on.</param>
	/// <param name="method">The MFA method Garmin reported.</param>
	/// <returns>The challenge id and the time the session is dropped.</returns>
	public (string ChallengeId, DateTimeOffset ExpiresAt) Park(AuthSession session, string method)
	{
		var expired = new List<AuthSession>();
		try
		{
			lock (_gate)
			{
				ObjectDisposedException.ThrowIf(_disposed, this);
				var now = _time.GetUtcNow();
				Purge(now, expired);
				var id = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
				_entries[id] = new Entry(session, method, now);
				return (id, now + _lifetime);
			}
		}
		finally
		{
			DisposeAll(expired);
		}
	}

	/// <summary>Takes a challenge out of the store (single use).</summary>
	/// <param name="challengeId">The id.</param>
	/// <returns>The parked session and method, or null when the id is unknown, used or expired.</returns>
	public (AuthSession Session, string Method)? Take(string challengeId)
	{
		var expired = new List<AuthSession>();
		try
		{
			lock (_gate)
			{
				Purge(_time.GetUtcNow(), expired);
				if (_entries.Remove(challengeId, out var entry))
				{
					return (entry.Session, entry.Method);
				}

				return null;
			}
		}
		finally
		{
			DisposeAll(expired);
		}
	}

	public void Dispose()
	{
		var all = new List<AuthSession>();
		lock (_gate)
		{
			_disposed = true;
			foreach (var entry in _entries.Values)
			{
				all.Add(entry.Session);
			}

			_entries.Clear();
		}

		DisposeAll(all);
	}

	private static void DisposeAll(List<AuthSession> sessions)
	{
		foreach (var session in sessions)
		{
			session.Dispose();
		}
	}

	private void Purge(DateTimeOffset now, List<AuthSession> expired)
	{
		var keys = new List<string>();
		foreach (var (id, entry) in _entries)
		{
			if (now >= entry.CreatedAt + _lifetime)
			{
				keys.Add(id);
				expired.Add(entry.Session);
			}
		}

		foreach (var id in keys)
		{
			_entries.Remove(id);
		}
	}

	private sealed record Entry(AuthSession Session, string Method, DateTimeOffset CreatedAt);
}
