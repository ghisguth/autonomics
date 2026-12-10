using System.Diagnostics;

using Autonomics.Garmin.Connect;
using Autonomics.ServiceDefaults;

namespace Autonomics.GarminAuth;

/// <summary>Hides the display name in the Connect client's HTTP spans.</summary>
internal sealed class GarminSpanRedactor : ISpanRedactor
{
	public void Redact(Activity activity) => GarminTelemetry.Redact(activity);
}
