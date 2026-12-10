namespace Autonomics.GarminProbe.Hosting;

/// <summary>The probe's only input: a typed yes and three hidden values. Nothing it returns is ever printed.</summary>
public interface IProbeTerminal
{
	/// <summary>Gets a value indicating whether a person can type at this terminal (standard input is not redirected).</summary>
	bool IsInteractive { get; }

	/// <summary>Reads a visible line (the typed yes).</summary>
	/// <param name="prompt">The prompt.</param>
	/// <returns>The line, or null at the end of input.</returns>
	string? ReadLine(string prompt);

	/// <summary>Reads a value without echo (e-mail, password, MFA code).</summary>
	/// <param name="prompt">The prompt.</param>
	/// <returns>The value, or null at the end of input.</returns>
	string? ReadSecret(string prompt);
}
