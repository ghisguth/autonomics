using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>What <see cref="FitIndexSpanPlanner"/> needs to know of a stored upload: no text, no readings.</summary>
/// <param name="Id">The <c>fitindex_uploads.id</c>.</param>
/// <param name="Kind">The kind of the file.</param>
/// <param name="Sha256">The sha256 of the file (lower-case hex), the tie-break of the rank.</param>
/// <param name="Span">The first and last reading, or <see langword="null"/> for a file with no readings.</param>
public sealed record FitIndexUploadSpan(long Id, FitIndexKind Kind, string Sha256, FitIndexSpan? Span);
