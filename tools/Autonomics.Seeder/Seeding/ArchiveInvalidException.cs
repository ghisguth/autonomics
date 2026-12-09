using System;

namespace Autonomics.Seeder.Seeding;

/// <summary>A file's content is not what the archive layout promises. The message names the file (never a FitIndex file name).</summary>
public sealed class ArchiveInvalidException : Exception
{
	/// <summary>Initializes a new instance of the <see cref="ArchiveInvalidException"/> class.</summary>
	public ArchiveInvalidException()
	{
	}

	/// <summary>Initializes a new instance of the <see cref="ArchiveInvalidException"/> class.</summary>
	/// <param name="message">The message.</param>
	public ArchiveInvalidException(string message)
		: base(message)
	{
	}

	/// <summary>Initializes a new instance of the <see cref="ArchiveInvalidException"/> class.</summary>
	/// <param name="message">The message.</param>
	/// <param name="innerException">The cause.</param>
	public ArchiveInvalidException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
