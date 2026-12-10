using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>
/// The Garmin Connect API client. It owns one <see cref="HttpClient"/> (30 s, HTTP/1.1) and the handler under it, and it
/// is a singleton: <see cref="OpenAsync"/> hands out a per-run <see cref="IGarminConnectSession"/>. There is no
/// IHttpClientFactory (no package, and its logging handler would write the display name from every path) and no logger:
/// the caller logs the failure and the <see cref="StepResult"/>.
/// </summary>
public sealed class GarminConnectClient : IGarminConnectClient, IDisposable
{
	private readonly Uri _origin;
	private readonly HttpMessageHandler _handler;
	private readonly HttpClient _http;
	private readonly IGarminSession _session;
	private readonly TimeProvider _time;

	/// <summary>Creates the client.</summary>
	/// <param name="baseUrls">The Garmin origins; only <see cref="GarminBaseUrls.ConnectApi"/> is used.</param>
	/// <param name="handler">The handler under the client, which the client disposes (<see cref="GarminHttpHandlerFactory.CreateConnect"/> in production, a stub in tests).</param>
	/// <param name="session">The Garmin session that grants tokens.</param>
	/// <param name="time">The clock.</param>
	public GarminConnectClient(GarminBaseUrls baseUrls, HttpMessageHandler handler, IGarminSession session, TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(baseUrls);
		ArgumentNullException.ThrowIfNull(handler);
		ArgumentNullException.ThrowIfNull(session);
		ArgumentNullException.ThrowIfNull(time);
		_origin = GarminBaseUrls.Require(baseUrls.ConnectApi, nameof(GarminBaseUrls.ConnectApi));
		_handler = handler;
		_http = GarminHttp.CreateClient(handler);
		_session = session;
		_time = time;
	}

	public async Task<GarminConnectOpen> OpenAsync(CancellationToken cancellationToken)
	{
		var access = await _session.GetAccessAsync(cancellationToken).ConfigureAwait(false);
		return access switch
		{
			GarminAccess.Granted granted => await new GarminConnectSession(_http, _origin, _session, _time, granted.AccessToken).OpenAsync(cancellationToken).ConfigureAwait(false),
			GarminAccess.Denied denied => new GarminConnectDenied(denied.Status),
			GarminAccess.Unavailable unavailable => new GarminConnectUnavailable(unavailable.Reason),
			_ => throw new InvalidOperationException("Unknown access."),
		};
	}

	public void Dispose()
	{
		_http.Dispose();
		_handler.Dispose();
	}
}
