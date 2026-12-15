using System.Collections.Generic;

namespace Autonomics.Garmin.Fit;

/// <summary>The decoded parts of an activity FIT file.</summary>
internal sealed record FitContent(IReadOnlyList<FitPoint> Points, bool HasStrap, IReadOnlyList<FitSession> Sessions, IReadOnlyList<FitTimerEvent> TimerEvents, IReadOnlyList<FitRawSet> Sets);
