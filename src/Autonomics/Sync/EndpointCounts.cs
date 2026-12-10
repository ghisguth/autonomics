namespace Autonomics.Sync;

/// <summary>What a run did with one daily or profile key.</summary>
internal sealed class EndpointCounts
{
	public int Stored { get; set; }

	public int Empty { get; set; }

	public int NoData { get; set; }

	public int Failed { get; set; }
}
