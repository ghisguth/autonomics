using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>
/// One run's Connect calls (docs/architecture/GARMIN.md §3, §4). It is not thread-safe: the sync holds the process-wide
/// lock. A 401 gets the run's one forced refresh (the social profile call counts); a 429, a Cloudflare block or a 401
/// that survives it stops the session, and every later call fails without a request. Nothing is retried in a loop.
/// </summary>
internal sealed class GarminConnectSession : IGarminConnectSession
{
	private const string JsonAccept = "application/json";
	private const string AnyAccept = "*/*";
	private const string SocialProfileStep = "social_profile";
	private const string ActivitiesStep = "activities";
	private const string DownloadStep = "download";
	private const int MaxActivityLimit = 1000;

	private static readonly JsonSerializerOptions MergeOptions = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

	private readonly HttpClient _http;
	private readonly Uri _origin;
	private readonly IGarminSession _access;
	private readonly TimeProvider _time;
	private readonly TimeSpan _requestDelay;
	private string _token;
	private bool _refreshUsed;
	private string _displayName = string.Empty;
	private long? _profileId;

	public GarminConnectSession(HttpClient http, Uri origin, IGarminSession access, TimeProvider time, string token, TimeSpan requestDelay)
	{
		_http = http;
		_origin = origin;
		_access = access;
		_time = time;
		_token = token;
		_requestDelay = requestDelay;
	}

	public GarminConnectStop? Stopped { get; private set; }

	public int RequestsSent { get; private set; }

	public async Task<GarminConnectOpen> OpenAsync(CancellationToken cancellationToken)
	{
		using var exchange = await ExecuteAsync(SocialProfileStep, GarminConnectRoutes.SocialProfile, JsonAccept, binary: false, cancellationToken).ConfigureAwait(false);
		if (exchange.Failure is { } failure)
		{
			return new GarminConnectFailed(failure, exchange.FailureStep, Stopped?.Refresh, RequestsSent);
		}

		var response = exchange.Response!;
		if (response.Json is { ValueKind: JsonValueKind.Object } root
			&& root.TryGetProperty("displayName", out var name)
			&& name.ValueKind == JsonValueKind.String
			&& !string.IsNullOrWhiteSpace(name.GetString()))
		{
			_displayName = name.GetString()!;
			_profileId = root.TryGetProperty("profileId", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var pk) ? pk : null;
			return new GarminConnectOpened(this);
		}

		return new GarminConnectFailed(GarminFetchFailure.Unexpected, exchange.Describe(StepOutcome.Unexpected), RequestsSent: RequestsSent);
	}

	public async Task<GarminFetch<string>> GetDailyAsync(string endpoint, DateOnly day, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(endpoint);
		if (endpoint == GarminDailyEndpoints.StatsAndBody)
		{
			return await GetStatsAndBodyAsync(day, cancellationToken).ConfigureAwait(false);
		}

		var path = GarminConnectRoutes.Fill(GarminConnectRoutes.DailyTemplate(endpoint), _displayName, day, null);
		return (await FetchJsonAsync(endpoint, path, privacyCheck: endpoint == "summary", cancellationToken).ConfigureAwait(false)).Result;
	}

	public async Task<GarminFetch<string>> GetProfileAsync(string kind, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(kind);
		var template = GarminConnectRoutes.ProfileTemplate(kind);
		if (kind == GarminProfileKinds.Gear && _profileId is null)
		{
			// No profile id: the request would be wrong, so none is sent and the session goes on.
			return new GarminFetchFailed<string>(GarminFetchFailure.Unexpected, null);
		}

		var path = GarminConnectRoutes.Fill(template, _displayName, null, _profileId);
		return (await FetchJsonAsync(kind, path, privacyCheck: false, cancellationToken).ConfigureAwait(false)).Result;
	}

	public async Task<GarminFetch<IReadOnlyList<GarminActivityMeta>>> GetActivitiesAsync(int start, int limit, CancellationToken cancellationToken)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(start);
		ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaxActivityLimit);
		var path = $"{GarminConnectRoutes.ActivityList}?start={start.ToString(CultureInfo.InvariantCulture)}&limit={limit.ToString(CultureInfo.InvariantCulture)}";
		using var exchange = await ExecuteAsync(ActivitiesStep, path, JsonAccept, binary: false, cancellationToken).ConfigureAwait(false);
		if (exchange.Failure is { } failure)
		{
			return new GarminFetchFailed<IReadOnlyList<GarminActivityMeta>>(failure, exchange.FailureStep);
		}

		var response = exchange.Response!;
		if (IsEmpty(response))
		{
			return new GarminFetched<IReadOnlyList<GarminActivityMeta>>([]);
		}

		var metas = response.Json is { ValueKind: JsonValueKind.Array } list ? ReadMetas(list) : null;
		return metas is null
			? new GarminFetchFailed<IReadOnlyList<GarminActivityMeta>>(GarminFetchFailure.Unexpected, exchange.Describe(StepOutcome.Unexpected))
			: new GarminFetched<IReadOnlyList<GarminActivityMeta>>(metas);
	}

	public async Task<GarminFetch<byte[]>> DownloadOriginalAsync(long activityId, CancellationToken cancellationToken)
	{
		var path = $"/download-service/files/activity/{activityId.ToString(CultureInfo.InvariantCulture)}";
		using var exchange = await ExecuteAsync(DownloadStep, path, AnyAccept, binary: true, cancellationToken).ConfigureAwait(false);
		if (exchange.Failure is { } failure)
		{
			// Garmin has no file for this activity (DATA-MODEL §2).
			return failure == GarminFetchFailure.Rejected && exchange.Response?.Status == 404
				? new GarminNoData<byte[]>()
				: new GarminFetchFailed<byte[]>(failure, exchange.FailureStep);
		}

		var bytes = exchange.Response!.Bytes;
		return bytes.AsSpan().StartsWith("PK\u0003\u0004"u8)
			? new GarminFetched<byte[]>(bytes)
			: new GarminFetchFailed<byte[]>(GarminFetchFailure.Unexpected, exchange.Describe(StepOutcome.Unexpected));
	}

	public override string ToString() => Stopped is { } stop ? $"GarminConnectSession(stopped: {stop.Failure})" : "GarminConnectSession(running)";

	private static bool IsEmpty(GarminResponse response) => response.Status == 204 || string.IsNullOrWhiteSpace(response.Text) || response.Json is { ValueKind: JsonValueKind.Null };

	private static List<GarminActivityMeta>? ReadMetas(JsonElement list)
	{
		var metas = new List<GarminActivityMeta>();
		foreach (var element in list.EnumerateArray())
		{
			if (element.ValueKind != JsonValueKind.Object
				|| !element.TryGetProperty("activityId", out var id)
				|| id.ValueKind != JsonValueKind.Number
				|| !id.TryGetInt64(out var activityId))
			{
				return null;
			}

			metas.Add(new GarminActivityMeta(activityId, element.GetRawText()));
		}

		return metas;
	}

	private static bool IsPrivacyProtected(JsonElement root) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty("privacyProtected", out var flag) && flag.ValueKind == JsonValueKind.True;

	private static GarminFetchFailure? Classify(GarminResponse response)
	{
		if (response.Status == 0)
		{
			return GarminFetchFailure.Transport;
		}

		if (response.IsSuccess && response.CfMitigated is null)
		{
			return null;
		}

		// Garmin's own HTML error page on a 5xx is an outage; any mitigation header, or a 4xx page, is still a block.
		if (GarminResponse.IsOutage(response.Status, response.Kind, response.CfMitigated))
		{
			return GarminFetchFailure.Outage;
		}

		var outcome = GarminResponse.Failure(response.Status, response.CfMitigated, response.Kind);
		if (outcome == StepOutcome.RateLimited)
		{
			return GarminFetchFailure.RateLimited;
		}

		if (outcome == StepOutcome.Blocked)
		{
			return GarminFetchFailure.Blocked;
		}

		if (response.Status == 401)
		{
			return GarminFetchFailure.Unauthorized;
		}

		if (response.Status is >= 400 and < 500)
		{
			return GarminFetchFailure.Rejected;
		}

		return response.Status >= 500 ? GarminFetchFailure.ServerError : GarminFetchFailure.Unexpected;
	}

	private async Task<GarminFetch<string>> GetStatsAndBodyAsync(DateOnly day, CancellationToken cancellationToken)
	{
		// garminconnect builds it as {**summary, **dateRange.totalAverage or {}}: the one payload that is re-serialized.
		var step = GarminDailyEndpoints.StatsAndBody;
		var summaryPath = GarminConnectRoutes.Fill(GarminConnectRoutes.DailyTemplate("summary"), _displayName, day, null);
		var summary = await FetchJsonAsync(step, summaryPath, privacyCheck: true, cancellationToken).ConfigureAwait(false);
		if (summary.Result is not GarminFetched<string> fetched)
		{
			return summary.Result;
		}

		if (JsonNode.Parse(fetched.Value) is not JsonObject merged)
		{
			// GARMIN.md §3: a summary that is not an object ([] on an empty day) is returned as it is.
			return fetched;
		}

		if (_requestDelay > TimeSpan.Zero)
		{
			await Task.Delay(_requestDelay, _time, cancellationToken).ConfigureAwait(false);
		}

		var range = await FetchJsonAsync(step, GarminConnectRoutes.Fill(GarminConnectRoutes.DateRange, null, day, null), privacyCheck: false, cancellationToken).ConfigureAwait(false);
		switch (range.Result)
		{
			case GarminFetchFailed<string> failed:
				return failed;
			case GarminFetched<string> rangeBody:
				if (JsonNode.Parse(rangeBody.Value) is not JsonObject rangeObject)
				{
					return new GarminFetchFailed<string>(GarminFetchFailure.Unexpected, range.Step);
				}

				if (rangeObject["totalAverage"] is JsonObject average)
				{
					foreach (var (key, value) in average)
					{
						merged[key] = value?.DeepClone();
					}
				}

				break;
			default:
				break;
		}

		return new GarminFetched<string>(merged.ToJsonString(MergeOptions));
	}

	private async Task<JsonFetch> FetchJsonAsync(string step, string path, bool privacyCheck, CancellationToken cancellationToken)
	{
		using var exchange = await ExecuteAsync(step, path, JsonAccept, binary: false, cancellationToken).ConfigureAwait(false);
		if (exchange.Failure is { } failure)
		{
			return new JsonFetch(new GarminFetchFailed<string>(failure, exchange.FailureStep), exchange.FailureStep);
		}

		var response = exchange.Response!;
		if (IsEmpty(response))
		{
			return new JsonFetch(new GarminNoData<string>(), exchange.Describe(StepOutcome.Success));
		}

		if (response.Json is not { } root)
		{
			var unexpected = exchange.Describe(StepOutcome.Unexpected);
			return new JsonFetch(new GarminFetchFailed<string>(GarminFetchFailure.Unexpected, unexpected), unexpected);
		}

		// A masked day stored verbatim would overwrite a good one with nulls, and NoData would hide an account mismatch.
		if (privacyCheck && IsPrivacyProtected(root))
		{
			var masked = exchange.Describe(StepOutcome.Success);
			return new JsonFetch(new GarminFetchFailed<string>(GarminFetchFailure.PrivacyProtected, masked), masked);
		}

		return new JsonFetch(new GarminFetched<string>(response.Text), exchange.Describe(StepOutcome.Success));
	}

	private async Task<GarminConnectExchange> ExecuteAsync(string step, string path, string accept, bool binary, CancellationToken cancellationToken)
	{
		if (Stopped is { } stop)
		{
			return new GarminConnectExchange(step, null, stop.Failure);
		}

		var uri = new Uri(_origin, path);
		while (true)
		{
			using var request = CreateRequest(uri, accept);
			RequestsSent++;
			var response = await GarminResponse.SendAsync(_http, request, _time, cancellationToken, binary).ConfigureAwait(false);
			var failure = Classify(response);
			if (failure != GarminFetchFailure.Unauthorized)
			{
				if (failure is GarminFetchFailure.RateLimited or GarminFetchFailure.Blocked or GarminFetchFailure.Outage)
				{
					Stopped = new GarminConnectStop(failure.Value, null);
				}

				return new GarminConnectExchange(step, response, failure);
			}

			// The first 401 of the run gets one forced refresh; any later one (the retry included) ends the run.
			if (_refreshUsed)
			{
				Stopped = new GarminConnectStop(GarminFetchFailure.Unauthorized, null);
				return new GarminConnectExchange(step, response, failure);
			}

			_refreshUsed = true;
			var access = await _access.RefreshRejectedAsync(_token, cancellationToken).ConfigureAwait(false);
			if (access is not GarminAccessGranted granted)
			{
				Stopped = new GarminConnectStop(GarminFetchFailure.Unauthorized, access);
				return new GarminConnectExchange(step, response, failure);
			}

			_token = granted.AccessToken;
			response.Dispose();
		}
	}

	private HttpRequestMessage CreateRequest(Uri uri, string accept)
	{
		var request = GarminResponse.CreateRequest(HttpMethod.Get, uri);
		foreach (var (name, value) in GarminEndpoints.NativeHeaders())
		{
			request.Headers.TryAddWithoutValidation(name, value);
		}

		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
		request.Headers.TryAddWithoutValidation("Accept", accept);
		return request;
	}

	private sealed record JsonFetch(GarminFetch<string> Result, StepResult? Step);
}
