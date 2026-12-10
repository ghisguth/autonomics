using System.Diagnostics;

namespace Autonomics.ServiceDefaults;

/// <summary>Removes data that must not leave the process from a finished <c>System.Net.Http</c> span, before any exporter sees it.</summary>
public interface ISpanRedactor
{
	/// <summary>Rewrites the name and tags of the span in place.</summary>
	/// <param name="activity">The finished span.</param>
	void Redact(Activity activity);
}
