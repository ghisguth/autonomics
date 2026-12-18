using System;

namespace Autonomics.Storage.Entities;

/// <summary>The single row of <c>app_settings</c> (docs/architecture/DATA-MODEL.md §5); the sections are JSON text.</summary>
public sealed class AppSettingsEntity
{
	/// <summary>The only id the table accepts.</summary>
	public const int SingleRowId = 1;

	/// <summary>Gets or sets the row id; always <see cref="SingleRowId"/>.</summary>
	public int Id { get; set; } = SingleRowId;

	/// <summary>Gets or sets the Readiness Throttle section as JSON text.</summary>
	public required string Throttle { get; set; }

	/// <summary>Gets or sets the run-classification section as JSON text.</summary>
	public required string RunClassification { get; set; }

	/// <summary>Gets or sets the targets section as JSON text.</summary>
	public required string Targets { get; set; }

	/// <summary>Gets or sets the strength progression section as JSON text.</summary>
	public required string Strength { get; set; }

	/// <summary>Gets or sets the training block calendar section as JSON text.</summary>
	public required string TrainingCalendar { get; set; }

	/// <summary>Gets or sets when the settings were last replaced; <see langword="null"/> until the first PUT.</summary>
	public DateTimeOffset? UpdatedAt { get; set; }
}
