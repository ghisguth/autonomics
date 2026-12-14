namespace Autonomics.Models;

/// <summary>One deterministic observation of the weekly digest; every number in <see cref="Text"/> is a weekly-table number, a long-Z2 run's pace and HR, or a plain mean or median of them.</summary>
public sealed class DigestObservationDto
{
	/// <summary>Gets the signal the observation is about.</summary>
	public required DigestTopic Topic { get; init; }

	/// <summary>Gets the one-sentence observation.</summary>
	public required string Text { get; init; }

	/// <summary>Gets the digest week's value the sentence is about.</summary>
	public required decimal Value { get; init; }

	/// <summary>Gets the baseline the value is compared with.</summary>
	public required decimal Baseline { get; init; }
}
