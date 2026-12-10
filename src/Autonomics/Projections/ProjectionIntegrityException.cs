using System;

namespace Autonomics.Projections;

/// <summary>
/// A stored upload or FIT file that a projection cannot use. The message names the upload or activity id and never quotes file content or an inner
/// message, so it is safe to return as the detail of a problem response.
/// </summary>
public sealed class ProjectionIntegrityException : InvalidOperationException
{
	/// <summary>Initializes a new instance of the <see cref="ProjectionIntegrityException"/> class.</summary>
	public ProjectionIntegrityException()
		: base("A stored file cannot be projected.")
	{
	}

	/// <summary>Initializes a new instance of the <see cref="ProjectionIntegrityException"/> class.</summary>
	/// <param name="message">The message, naming the upload or activity id.</param>
	public ProjectionIntegrityException(string message)
		: base(message)
	{
	}

	/// <summary>Initializes a new instance of the <see cref="ProjectionIntegrityException"/> class.</summary>
	/// <param name="message">The message, naming the upload or activity id.</param>
	/// <param name="innerException">The cause.</param>
	public ProjectionIntegrityException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
