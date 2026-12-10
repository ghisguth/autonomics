namespace Autonomics.Garmin.Tests.Connect;

/// <summary>A handler whose answer a test writes inline (timeouts, byte bodies, cancellation); it never leaves the process.</summary>
internal sealed class LambdaHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
	public int Calls { get; private set; }

	protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		Calls++;
		return respond(request, cancellationToken);
	}
}
