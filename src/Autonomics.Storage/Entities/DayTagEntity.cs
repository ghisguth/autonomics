using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>day_tags</c>: one user-entered tag of one local day (docs/architecture/DATA-MODEL.md §5).</summary>
public sealed class DayTagEntity
{
	/// <summary>Gets or sets the local day (part of the key).</summary>
	public DateOnly Date { get; set; }

	/// <summary>Gets or sets the tag's stored text, one of the migration's CHECK values (part of the key).</summary>
	public required string Tag { get; set; }
}
