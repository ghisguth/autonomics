using Autonomics.Garmin.Connect;

namespace Autonomics.ComponentTests;

/// <summary>A scripted Connect client: opens the one fake session, or the result a test sets, and records the open as a request.</summary>
internal sealed class FakeGarminConnectClient : IGarminConnectClient
{
	public FakeGarminConnectClient()
	{
		Session = new FakeGarminConnectSession(this);
	}

	public FakeGarminConnectSession Session { get; }

	/// <summary>Gets or sets the result of the next opens; null opens <see cref="Session"/>.</summary>
	public GarminConnectOpen? OpenResult { get; set; }

	/// <summary>Gets or sets what happens before an open answers, for tests that hold a run.</summary>
	public Func<CancellationToken, Task>? BeforeOpen { get; set; }

	public int OpenCalls { get; private set; }

	public async Task<GarminConnectOpen> OpenAsync(CancellationToken cancellationToken)
	{
		OpenCalls++;
		if (BeforeOpen is { } before)
		{
			await before(cancellationToken);
		}

		var result = OpenResult ?? new GarminConnectOpened(Session);
		if (result is GarminConnectOpened or GarminConnectFailed { Step: not null })
		{
			Session.Record("open");
		}

		return result;
	}
}
