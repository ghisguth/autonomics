using System;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Autonomics;

/// <summary>The version and commit this build reports (<c>GET /api/status</c> and the Markdown export).</summary>
internal static partial class AppVersion
{
	/// <summary>Gets the informational version of the application assembly, <c>0.0.0</c> without one.</summary>
	public static string Current { get; } = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

	/// <summary>Gets the commit this build was made from, <see langword="null"/> when the build carries none.</summary>
	public static string? Commit { get; } = CommitOf(Current);

	/// <summary>Returns the build metadata after <c>+</c> when it is exactly 40 lowercase hex characters (a Git sha), else <see langword="null"/>.</summary>
	/// <param name="informationalVersion">The informational version, for example <c>1.0.0+&lt;sha&gt;</c>.</param>
	/// <returns>The sha, or <see langword="null"/>.</returns>
	internal static string? CommitOf(string informationalVersion)
	{
		var plus = informationalVersion.IndexOf('+', StringComparison.Ordinal);
		if (plus < 0)
		{
			return null;
		}

		var metadata = informationalVersion[(plus + 1)..];
		return Sha().IsMatch(metadata) ? metadata : null;
	}

	[GeneratedRegex("^[0-9a-f]{40}$")]
	private static partial Regex Sha();
}
