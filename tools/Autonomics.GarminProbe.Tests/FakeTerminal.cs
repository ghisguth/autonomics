using Autonomics.GarminProbe.Hosting;

namespace Autonomics.GarminProbe.Tests;

/// <summary>A terminal that "types" queued answers and records the prompts it was shown.</summary>
internal sealed class FakeTerminal : IProbeTerminal
{
	private readonly Queue<string?> _answers;

	public FakeTerminal(bool interactive, params string?[] answers)
	{
		IsInteractive = interactive;
		_answers = new Queue<string?>(answers);
	}

	public bool IsInteractive { get; }

	public List<string> Prompts { get; } = [];

	public string? ReadLine(string prompt) => Next(prompt);

	public string? ReadSecret(string prompt) => Next(prompt);

	private string? Next(string prompt)
	{
		Prompts.Add(prompt);
		return _answers.Count > 0 ? _answers.Dequeue() : null;
	}
}
