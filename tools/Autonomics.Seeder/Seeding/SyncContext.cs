using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Autonomics.Seeder.Data;

namespace Autonomics.Seeder.Seeding;

/// <summary>What the sync tables of one run share: the archive layout and what the archive already holds.</summary>
internal sealed class SyncContext
{
	private readonly Lazy<HashSet<string>> _fitIndexHashes;

	/// <summary>Initializes a new instance of the <see cref="SyncContext"/> class.</summary>
	/// <param name="layout">The archive layout.</param>
	public SyncContext(ArchiveLayout layout)
	{
		Layout = layout;
		_fitIndexHashes = new Lazy<HashSet<string>>(() => [.. layout.FitIndexFiles().Select(f => Sha256Hex.Of(File.ReadAllBytes(f)))], isThreadSafe: false);
	}

	/// <summary>Gets the archive layout.</summary>
	public ArchiveLayout Layout { get; }

	/// <summary>Gets a value indicating whether a FitIndex CSV with these bytes is already in the archive, under any name.</summary>
	/// <param name="sha256">The lower-case hex sha256.</param>
	/// <returns>Whether the archive holds the file.</returns>
	public bool HoldsFitIndex(string sha256) => _fitIndexHashes.Value.Contains(sha256);
}
