using System.Text;

namespace Autonomics.GarminProbe.Hosting;

/// <summary>The real terminal. Prompts go to standard error so standard output holds the evidence block only; typed secrets are never echoed.</summary>
public sealed class ConsoleTerminal : IProbeTerminal
{
	public bool IsInteractive => !System.Console.IsInputRedirected;

	public string? ReadLine(string prompt)
	{
		System.Console.Error.Write(prompt);
		return System.Console.ReadLine();
	}

	public string? ReadSecret(string prompt)
	{
		System.Console.Error.Write(prompt);
		var typed = new StringBuilder();
		while (true)
		{
			var key = System.Console.ReadKey(intercept: true);
			if (key.Key == ConsoleKey.Enter)
			{
				System.Console.Error.WriteLine();
				return typed.ToString();
			}

			if (key.Key == ConsoleKey.Backspace)
			{
				if (typed.Length > 0)
				{
					typed.Length--;
				}
			}
			else if (!char.IsControl(key.KeyChar))
			{
				typed.Append(key.KeyChar);
			}
		}
	}
}
