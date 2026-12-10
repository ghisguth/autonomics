using Autonomics.Garmin.Connect;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests.Connect;

public sealed class GarminKeyListTests
{
	[Fact]
	public void DailyEndpointsShouldBeTheSampleDirectories()
	{
		// Arrange
		var directories = Directory.EnumerateDirectories(Path.Combine(GarminSamples.Root, "metrics")).Select(directory => Path.GetFileName(directory)!).Order(StringComparer.Ordinal).ToList();

		// Act
		var keys = GarminDailyEndpoints.All.Order(StringComparer.Ordinal).ToList();

		// Assert
		directories.Count.ShouldBe(20);
		keys.ShouldBe(directories);
		GarminDailyEndpoints.All.Distinct().Count().ShouldBe(20);
	}

	[Fact]
	public void ProfileKindsShouldBeTheFourStoredKinds()
	{
		GarminProfileKinds.All.ShouldBe(["user_profile", "devices", "gear", "personal_records"]);
		GarminProfileKinds.All.Where(kind => kind != GarminProfileKinds.Gear).ShouldAllBe(kind => File.Exists(Path.Combine(GarminSamples.Root, "metrics", kind + ".json")));
	}

	[Fact]
	public void ResultsShouldShowSizesOnly()
	{
		// Arrange
		GarminFetch<string> text = new GarminFetch<string>.Fetched("BODY-SENTINEL");
		GarminFetch<byte[]> bytes = new GarminFetch<byte[]>.Fetched([1, 2, 3]);
		GarminFetch<IReadOnlyList<GarminActivityMeta>> list = new GarminFetch<IReadOnlyList<GarminActivityMeta>>.Fetched([new GarminActivityMeta(7, "META-SENTINEL")]);

		// Act
		var shown = new[] { text.ToString(), bytes.ToString(), list.ToString(), list.ShouldBeOfType<GarminFetch<IReadOnlyList<GarminActivityMeta>>.Fetched>().Value[0].ToString() };

		// Assert
		shown.ShouldNotContain(s => s.Contains("SENTINEL", StringComparison.Ordinal));
		shown[0].ShouldBe("Fetched(13 chars)");
		shown[1].ShouldBe("Fetched(3 bytes)");
		shown[2].ShouldBe("Fetched(1 activities)");
	}
}
