using System;
using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>One stored upload as <see cref="BodyMeasurementProjector"/> reads it.</summary>
/// <param name="Id">The <c>fitindex_uploads.id</c>.</param>
/// <param name="UploadedAt">When the file was uploaded.</param>
/// <param name="Kind">The kind of the file.</param>
/// <param name="Readings">The file's rows in file order, as parsed.</param>
public sealed record FitIndexUploadInput(long Id, DateTimeOffset UploadedAt, FitIndexKind Kind, IReadOnlyList<FitIndexReading> Readings);
