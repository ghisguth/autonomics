using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>One stored upload as <see cref="BodyMeasurementProjector"/> reads it.</summary>
/// <param name="Id">The <c>fitindex_uploads.id</c>.</param>
/// <param name="Sha256">The sha256 of the file (lower-case hex): the tie-break of the rank, equal for no two files.</param>
/// <param name="Kind">The kind of the file.</param>
/// <param name="Readings">The file's rows in file order, as parsed.</param>
public sealed record FitIndexUploadInput(long Id, string Sha256, FitIndexKind Kind, IReadOnlyList<FitIndexReading> Readings);
