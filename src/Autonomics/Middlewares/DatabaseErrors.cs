using System;
using System.Collections.Generic;

namespace Autonomics.Middlewares;

/// <summary>
/// The one walk of an exception's inner chain — through <see cref="AggregateException"/>s and inner exceptions — that
/// the database exception handler and the Garmin session service share. It returns the first exception of the chain
/// the caller's predicate matches, and <see langword="null"/> when none matches.
/// </summary>
internal static class DatabaseErrors
{
	/// <summary>Walks the chain and returns the first exception <paramref name="matches"/> accepts.</summary>
	/// <param name="exception">The exception whose chain is walked.</param>
	/// <param name="matches">Tests one exception of the chain.</param>
	/// <returns>The first match, or <see langword="null"/> when the chain holds none.</returns>
	internal static Exception? Find(Exception exception, Func<Exception, bool> matches)
	{
		ArgumentNullException.ThrowIfNull(exception);
		ArgumentNullException.ThrowIfNull(matches);
		var pending = new Stack<Exception>();
		pending.Push(exception);
		while (pending.Count > 0)
		{
			var current = pending.Pop();
			if (matches(current))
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
}
