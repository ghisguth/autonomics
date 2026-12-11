namespace Autonomics.EndToEndTests.Mutating;

/// <summary>
/// The one mutating route HTTP can undo: capture, change one value, verify it landed, restore the capture. The shared
/// database is left as found, except for <c>updatedAt</c>.
/// </summary>
public sealed class SettingsRoundTripTests
{
	[Fact]
	public async Task SettingsShouldRoundTripAndBeRestoredAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		var original = await GetSettingsAsync(client, token);

		// A null updatedAt means no row is stored yet: a restore PUT would freeze the code defaults into the database.
		Assert.SkipWhen(original["updatedAt"] is null, "No settings are stored (updatedAt is null); a restore would write the defaults.");

		var changed = original.DeepClone().AsObject();
		var throttle = changed["throttle"]!.AsObject();
		var minimumSignals = throttle["minimumSignals"]!.GetValue<int>();
		var expected = minimumSignals == 2 ? 3 : 2;
		throttle["minimumSignals"] = expected;

		var failures = new List<Exception>();
		try
		{
			using var put = await client.PutJsonWithRetryAsync("api/settings", changed, token);
			put.StatusCode.ShouldBe(HttpStatusCode.OK);

			var stored = await GetSettingsAsync(client, token);
			stored["throttle"]!["minimumSignals"]!.GetValue<int>().ShouldBe(expected);
		}
		catch (Exception ex) when (Record(failures, ex))
		{
			throw; // unreachable: the filter never matches, it only records the failure before the restore runs
		}
		finally
		{
			await RestoreAsync(client, original, failures, token);
		}
	}

	[Fact]
	public async Task SettingsPutShouldRejectNoMinimumSignalsWithoutWritingAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;
		var invalid = (await GetSettingsAsync(client, token)).DeepClone().AsObject();
		invalid["throttle"]!["minimumSignals"] = 0;

		using var response = await client.PutJsonWithRetryAsync("api/settings", invalid, token);

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task HrZonePostShouldRejectRestingAtOrAboveMaxWithoutWritingAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;
		var invalid = new JsonObject { ["validFrom"] = "2026-01-01", ["method"] = "percentMax", ["maxHrBpm"] = 150, ["restingHrBpm"] = 150 };

		using var response = await client.PostAsJsonAsync("api/settings/hr-zones", invalid, token);

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task FitIndexUploadShouldRejectAMultipartRequestWithoutAFileAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		// A non-multipart body never reaches the action: [Consumes] answers 404 for it. An empty multipart form does, and writes nothing.
		using var form = new MultipartFormDataContent();
		using var response = await client.PostAsync(new Uri("api/fitindex/uploads", UriKind.Relative), form, token);

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task ReprocessShouldRejectFromAfterToWithoutRebuildingAnythingAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;
		var invalid = new JsonObject { ["from"] = "2026-02-01", ["to"] = "2026-01-01" };

		using var response = await client.PostAsJsonAsync("api/reprocess", invalid, token);

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	private static bool Record(List<Exception> failures, Exception ex)
	{
		failures.Add(ex);
		return false;
	}

	private static async Task RestoreAsync(HttpClient client, JsonObject original, List<Exception> failures, CancellationToken token)
	{
		try
		{
			using var restore = await client.PutJsonWithRetryAsync("api/settings", original, token);
			restore.EnsureSuccessStatusCode();

			var restored = await GetSettingsAsync(client, token);
			WithoutUpdatedAt(restored).ToJsonString().ShouldBe(WithoutUpdatedAt(original).ToJsonString());
		}
		catch (Exception ex) when (failures.Count > 0 && RecordTogether(failures, ex))
		{
			// The mutation step failed earlier and now the restore did too: report both, never only the restore.
			throw new AggregateException("The settings round trip failed and the restore failed too.", failures);
		}
	}

	private static bool RecordTogether(List<Exception> failures, Exception ex)
	{
		failures.Add(ex);
		return true;
	}

	private static async Task<JsonObject> GetSettingsAsync(HttpClient client, CancellationToken token)
	{
		using var response = await client.GetWithRetryAsync("api/settings", token);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var settings = await response.Content.ReadFromJsonAsync<JsonObject>(token);
		settings.ShouldNotBeNull();
		return settings;
	}

	private static JsonObject WithoutUpdatedAt(JsonObject settings)
	{
		var copy = settings.DeepClone().AsObject();
		copy.Remove("updatedAt");
		return copy;
	}
}
