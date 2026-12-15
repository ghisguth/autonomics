using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// Pins the <c>200</c> body of every read model byte for byte against a committed file, from one made-up dataset built from raw input only (<see cref="GoldenDataset"/>). A changed
/// payload fails with the first differing line and the <c>cp</c> that accepts it; run it, read the diff of the baseline and commit it with the code change.
/// </summary>
public sealed class ApiGoldenSnapshotTests(GoldenDataset dataset) : IClassFixture<GoldenDataset>
{
	private const string Range = "from=" + GoldenDataset.From + "&to=" + GoldenDataset.To;

	private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

	/// <summary>The read-model routes that are not snapshotted: operations carrying clock and id values, and the Markdown export (it has its own baseline in the export tests).</summary>
	private static readonly string[] NotReadModels = ["api/status", "api/sync/runs", "api/auth/garmin/status", "api/export/markdown"];

	private static readonly (string Name, string Route, string Pattern)[] Cases =
	[
		("api-throttle", "api/throttle?date=" + GoldenDataset.To, "api/throttle"),
		("api-throttle-history", "api/throttle/history?" + Range, "api/throttle/history"),
		("api-summary", "api/summary?" + Range, "api/summary"),
		("api-weekly", "api/weekly?" + Range, "api/weekly"),
		("api-runs-comparisons", "api/runs/comparisons?" + Range, "api/runs/comparisons"),
		("api-strength", "api/strength?" + Range, "api/strength"),
		("api-activities", "api/activities?" + Range, "api/activities"),
		("api-activities-detail-run", "api/activities/90000000010", "api/activities/{activityId:long}"),
		("api-activities-detail-strength", "api/activities/90000000011", "api/activities/{activityId:long}"),
		("api-wellness", "api/wellness?" + Range, "api/wellness"),
		("api-wellness-vo2", "api/wellness?" + Range + "&metrics=vo2Max", "api/wellness"),
		("api-body", "api/body?" + Range, "api/body"),
		("api-body-goal", "api/body/goal?date=" + GoldenDataset.To, "api/body/goal"),
		("api-body-last", "api/body/last?kind=scale", "api/body/last"),
		("api-settings", "api/settings", "api/settings"),
		("api-settings-hr-zones", "api/settings/hr-zones", "api/settings/hr-zones"),
		("api-day-tags", "api/day-tags?" + Range, "api/day-tags"),
		("api-hypotheses", "api/hypotheses", "api/hypotheses"),
	];

	public static TheoryData<string, string> Snapshots
	{
		get
		{
			var data = new TheoryData<string, string>();
			foreach (var (name, route, _) in Cases)
			{
				data.Add(name, route);
			}

			return data;
		}
	}

	[Theory]
	[MemberData(nameof(Snapshots))]
	public async Task ReadModelShouldMatchItsGoldenSnapshotAsync(string name, string route)
	{
		// Act
		var text = await GetAsync(route);

		// Assert
		BaselineFile.Verify(text, $"src/Autonomics.ComponentTests/Baselines/Api/{name}.json");
	}

	[Fact]
	public void EveryReadModelRouteShouldHaveASnapshot()
	{
		// Arrange
		var source = dataset.Factory.Services.GetRequiredService<EndpointDataSource>();

		// Act
		var routes = source.Endpoints.OfType<RouteEndpoint>()
			.Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
			.Select(e => e.RoutePattern.RawText!.TrimStart('/'))
			.Where(p => p.StartsWith("api/", StringComparison.Ordinal) && !NotReadModels.Contains(p))
			.Order(StringComparer.Ordinal)
			.ToList();

		// Assert
		var covered = Cases.Select(c => c.Pattern).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
		routes.ShouldBe(covered, "A GET read route without a golden snapshot: add it to Cases (and its baseline), or list it in NotReadModels with the reason.");
	}

	[Fact]
	public async Task GoldenDatasetShouldCoverEveryCaseTheSnapshotsExistToPinAsync()
	{
		// Arrange
		var history = JsonNode.Parse(await GetAsync("api/throttle/history?" + Range))!.AsArray();
		var comparisons = JsonNode.Parse(await GetAsync("api/runs/comparisons?" + Range))!.AsObject();
		var strength = JsonNode.Parse(await GetAsync("api/strength?" + Range))!.AsObject();
		var wellness = JsonNode.Parse(await GetAsync("api/wellness?" + Range))!.AsObject();

		// Act
		var conditions = history.Select(d => d!["condition"]!.GetValue<string>()).Distinct().Order(StringComparer.Ordinal).ToList();
		var groups = comparisons["groups"]!.AsArray();
		var cells = strength["routines"]!.AsArray().SelectMany(r => r!["exercises"]!.AsArray()).SelectMany(e => e!["cells"]!.AsArray()).ToList();

		// Assert
		conditions.ShouldBe(["green", "red", "unknown"]);
		groups.Any(g => g!["sessions"]!.AsArray().Count >= 6 && g["deltas"] is not null && g["verdict"]!.GetValue<string>() != "insufficientData").ShouldBeTrue();
		strength["routines"]!.AsArray().Any(r => r!["exercises"]!.AsArray().Any(e => e!["deltaKg"] is not null)).ShouldBeTrue();
		cells.Any(c => c!["outlier"]!.GetValue<bool>()).ShouldBeTrue();
		wellness["vo2Trend"]!["phases"]!.AsArray().Count.ShouldBeGreaterThan(0);
	}

	private async Task<string> GetAsync(string route)
	{
		using var response = await dataset.Client.GetAsync(new Uri("/autonomics/" + route, UriKind.Relative), TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
		var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		return JsonNode.Parse(body)!.ToJsonString(Indented) + "\n";
	}
}
