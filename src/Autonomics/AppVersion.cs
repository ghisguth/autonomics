using System.Reflection;

namespace Autonomics;

/// <summary>The version this build reports (<c>GET /api/status</c> and the Markdown export).</summary>
internal static class AppVersion
{
	/// <summary>Gets the informational version of the application assembly, <c>0.0.0</c> without one.</summary>
	public static string Current { get; } = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
}
