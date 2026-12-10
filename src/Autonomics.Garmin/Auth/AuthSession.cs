using System;
using System.Net.Http;

namespace Autonomics.Garmin.Auth;

/// <summary>One login or refresh: a handler with its own cookie jar, the client over it and the protocol steps that share it. Disposing it disposes both.</summary>
internal sealed class AuthSession : IDisposable
{
	private readonly HttpMessageHandler _handler;
	private readonly HttpClient _client;

	public AuthSession(HttpMessageHandler handler, GarminEndpoints endpoints, TimeProvider time)
	{
		_handler = handler;
		_client = GarminHttp.CreateClient(handler);
		Sso = new MobileSsoLogin(_client, endpoints, time);
		Di = new DiTokenClient(_client, endpoints, time);
	}

	public MobileSsoLogin Sso { get; }

	public DiTokenClient Di { get; }

	public void Dispose()
	{
		_client.Dispose();
		_handler.Dispose();
	}
}
