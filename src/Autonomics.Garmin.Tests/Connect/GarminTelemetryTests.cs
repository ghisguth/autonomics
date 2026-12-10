using System.Diagnostics;

using Autonomics.Garmin.Connect;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests.Connect;

public sealed class GarminTelemetryTests
{
	private const string Sentinel = "DISPLAY-NAME-SENTINEL";

	private static readonly DateOnly Day = new(2026, 1, 2);

	public static TheoryData<string> DisplayNameTemplates() => [.. GarminConnectRoutes.DisplayNameTemplates()];

	[Theory]
	[MemberData(nameof(DisplayNameTemplates))]
	public void RedactShouldHideTheDisplayNameInEveryConnectPath(string template)
	{
		// Arrange
		ArgumentNullException.ThrowIfNull(template);
		var path = GarminConnectRoutes.Fill(template, Sentinel, Day, null);
		using var activity = Started("https://connect.test" + path);
		var before = Flatten(activity);
		before.ShouldContain(Sentinel);

		// Act
		GarminTelemetry.Redact(activity);

		// Assert
		Flatten(activity).ShouldNotContain(Sentinel);
		activity.GetTagItem("url.full").ShouldBe("https://connect.test" + template[..template.IndexOf("{u}", StringComparison.Ordinal)] + "{u}" + QueryOf(path));
		activity.GetTagItem("http.request.method").ShouldBe("GET");
		activity.GetTagItem("server.address").ShouldBe("connect.test");
	}

	[Fact]
	public void RedactShouldHideTheUnescapedFormToo()
	{
		// Arrange
		using var activity = Started("https://connect.test" + GarminConnectRoutes.Fill("/personalrecord-service/personalrecord/prs/{u}", "SAMPLE NAME", null, null));
		activity.SetTag("url.path", "/personalrecord-service/personalrecord/prs/SAMPLE NAME");
		Flatten(activity).ShouldContain("SAMPLE NAME");

		// Act
		GarminTelemetry.Redact(activity);

		// Assert
		Flatten(activity).ShouldNotContain("SAMPLE");
		Flatten(activity).ShouldNotContain("NAME");
	}

	[Theory]
	[InlineData("get")]
	[InlineData("com")]
	[InlineData("connect.test")]
	public void RedactShouldNotCorruptOtherTagsForAShortDisplayName(string displayName)
	{
		// Arrange
		using var activity = Started("https://connect.test" + GarminConnectRoutes.Fill("/personalrecord-service/personalrecord/prs/{u}", displayName, null, null));

		// Act
		GarminTelemetry.Redact(activity);

		// Assert
		activity.GetTagItem("url.full").ShouldBe("https://connect.test/personalrecord-service/personalrecord/prs/{u}");
		activity.GetTagItem("http.request.method").ShouldBe("GET");
		activity.GetTagItem("server.address").ShouldBe("connect.test");
	}

	[Theory]
	[InlineData("/activitylist-service/activities/search/activities?limit=1&start=0")]
	[InlineData("/wellness-service/wellness/daily/spo2/2026-01-02")]
	[InlineData("/userprofile-service/socialProfile")]
	public void RedactShouldLeaveOtherPathsUntouched(string path)
	{
		// Arrange
		using var activity = Started("https://connect.test" + path);
		var before = Flatten(activity);

		// Act
		GarminTelemetry.Redact(activity);

		// Assert
		Flatten(activity).ShouldBe(before);
	}

	private static string QueryOf(string path)
	{
		var index = path.IndexOf('?', StringComparison.Ordinal);
		return index < 0 ? string.Empty : path[index..];
	}

	private static string Flatten(Activity activity) => string.Join('\n', new[] { activity.DisplayName }.Concat(activity.TagObjects.Select(tag => $"{tag.Key}={tag.Value}")));

	private static Activity Started(string url)
	{
		var activity = new Activity("GET");
		activity.SetTag("http.request.method", "GET");
		activity.SetTag("server.address", "connect.test");
		activity.SetTag("url.full", url);
		return activity;
	}
}
