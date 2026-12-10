using System;
using System.Collections.Generic;
using System.Diagnostics;

using OpenTelemetry;

namespace Autonomics.ServiceDefaults;

/// <summary>Runs every <see cref="ISpanRedactor"/> over each finished <c>System.Net.Http</c> span. It is added before the exporters, so they only see the redacted span.</summary>
/// <param name="redactors">The redactors to run.</param>
internal sealed class SpanRedactionProcessor(IEnumerable<ISpanRedactor> redactors) : BaseProcessor<Activity>
{
	private const string HttpSourceName = "System.Net.Http";

	private readonly ISpanRedactor[] _redactors = [.. redactors];

	public override void OnEnd(Activity data)
	{
		ArgumentNullException.ThrowIfNull(data);
		if (!string.Equals(data.Source.Name, HttpSourceName, StringComparison.Ordinal))
		{
			return;
		}

		foreach (var redactor in _redactors)
		{
			redactor.Redact(data);
		}
	}
}
