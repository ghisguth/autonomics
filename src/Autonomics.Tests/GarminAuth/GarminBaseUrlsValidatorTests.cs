using System.Text.RegularExpressions;

using Autonomics.Garmin.Auth;
using Autonomics.GarminAuth;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.GarminAuth;

/// <summary>The app refuses to start without Garmin origins, and outside Production it refuses a real garmin.com host.</summary>
public sealed partial class GarminBaseUrlsValidatorTests
{
	private const string Mock = "http://localhost:5299";
	private const string ClusterMock = "http://mock-garmin.autonomics.svc.cluster.local";

	[Theory]
	[InlineData("Development")]
	[InlineData("Production")]
	public void AMissingUrlShouldFail(string environment)
	{
		// Arrange
		var urls = new GarminBaseUrls { Sso = new Uri(Mock), DiAuth = new Uri(Mock) };

		// Act
		var result = Validate(urls, environment);

		// Assert
		result.Failed.ShouldBeTrue();
		result.Failures.ShouldHaveSingleItem().ShouldContain("ConnectApi");
	}

	[Theory]
	[InlineData("Development", "https://sso.garmin.com")]
	[InlineData("Development", "https://garmin.com")]
	[InlineData("Development", "https://GARMIN.com")]
	[InlineData("Development", "https://a.b.garmin.com")]
	[InlineData("Development", "https://garmin.com.")]
	[InlineData("Development", "https://sso.garmin.com.")]
	[InlineData("Development", "https://SSO.Garmin.COM.")]
	[InlineData("Staging", "https://connectapi.garmin.com")]
	public void AGarminHostShouldFailOutsideProduction(string environment, string host)
	{
		// Arrange
		var urls = new GarminBaseUrls { Sso = new Uri(host), DiAuth = new Uri(Mock), ConnectApi = new Uri(Mock) };

		// Act
		var result = Validate(urls, environment);

		// Assert
		result.Failed.ShouldBeTrue();
		result.Failures.ShouldHaveSingleItem().ShouldContain("Sso");
	}

	[Theory]
	[InlineData("/relative")]
	[InlineData("ftp://localhost")]
	public void ARelativeOrNonHttpUrlShouldFail(string value)
	{
		// Arrange
		var urls = new GarminBaseUrls { Sso = new Uri(Mock), DiAuth = new Uri(value, UriKind.RelativeOrAbsolute), ConnectApi = new Uri(Mock) };

		// Act
		var result = Validate(urls, "Production");

		// Assert
		result.Failed.ShouldBeTrue();
		result.Failures.ShouldHaveSingleItem().ShouldContain("DiAuth");
	}

	[Fact]
	public void AGarminHostShouldFailOnTheLocalClusterEvenInProduction()
	{
		// Arrange
		var urls = new GarminBaseUrls { Sso = new Uri(Mock), DiAuth = new Uri("https://diauth.garmin.com"), ConnectApi = new Uri(Mock) };

		// Act
		var result = Validate(urls, "Production", cluster: "Rancher-Desktop");

		// Assert
		result.Failed.ShouldBeTrue();
		result.Failures.ShouldHaveSingleItem().ShouldContain("DiAuth");
	}

	[Theory]
	[InlineData("https://notgarmin.com")]
	[InlineData("https://garmin.com.mock.example")]
	public void AHostThatOnlyLooksLikeGarminShouldPass(string host)
	{
		// Arrange
		var urls = new GarminBaseUrls { Sso = new Uri(host), DiAuth = new Uri(host), ConnectApi = new Uri(host) };

		// Act
		var result = Validate(urls, "Development");

		// Assert
		result.Succeeded.ShouldBeTrue();
	}

	[Fact]
	public void TheCommittedDevelopmentSettingsShouldPointAtMockGarmin()
	{
		// Arrange
		var configuration = Load("appsettings.json", "appsettings.Development.json");

		// Act
		var urls = configuration.GetSection(GarminBaseUrls.Section).Get<GarminBaseUrls>()!;
		var result = Validate(urls, "Development");

		// Assert
		urls.Sso.ShouldBe(new Uri(Mock));
		urls.DiAuth.ShouldBe(new Uri(Mock));
		urls.ConnectApi.ShouldBe(new Uri(Mock));
		result.Succeeded.ShouldBeTrue();
	}

	[Fact]
	public void TheLocalClusterManifestShouldPointAtMockGarmin()
	{
		// Arrange
		var manifest = File.ReadAllText(Path.Combine(FindRepoRoot(), "deploy/manifests/autonomics/deployment-local.yaml"));
		var values = EnvPattern().Matches(manifest).ToDictionary(m => m.Groups["name"].Value, m => m.Groups["value"].Value);
		var configuration = Load("appsettings.json", "appsettings.Development.json");
		var overlay = new ConfigurationBuilder().AddConfiguration(configuration).AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key.Replace("__", ":", StringComparison.Ordinal), v.Value))).Build();

		// Act
		var urls = overlay.GetSection(GarminBaseUrls.Section).Get<GarminBaseUrls>()!;
		var result = Validate(urls, "Development", cluster: "rancher-desktop");

		// Assert
		values.Keys.Order(StringComparer.Ordinal).ShouldBe(["Garmin__BaseUrls__ConnectApi", "Garmin__BaseUrls__DiAuth", "Garmin__BaseUrls__Sso"]);
		urls.Sso.ShouldBe(new Uri(ClusterMock));
		urls.DiAuth.ShouldBe(new Uri(ClusterMock));
		urls.ConnectApi.ShouldBe(new Uri(ClusterMock));
		result.Succeeded.ShouldBeTrue();
	}

	[Fact]
	public void TheProductionSettingsShouldNameTheRealHostsAndPassProduction()
	{
		// Arrange
		var configuration = Load("appsettings.json", "appsettings.Production.json");

		// Act
		var urls = configuration.GetSection(GarminBaseUrls.Section).Get<GarminBaseUrls>()!;
		var result = Validate(urls, "Production");

		// Assert
		urls.Sso.ShouldBe(new Uri("https://sso.garmin.com"));
		urls.DiAuth.ShouldBe(new Uri("https://diauth.garmin.com"));
		urls.ConnectApi.ShouldBe(new Uri("https://connectapi.garmin.com"));
		result.Succeeded.ShouldBeTrue();
	}

	[Fact]
	public void OnlyTheProductionSettingsShouldNameAGarminHost()
	{
		// Arrange
		var shared = Load("appsettings.json", "appsettings.Development.json");
		var root = FindRepoRoot();

		// Act
		var configMap = File.ReadAllText(Path.Combine(root, "deploy/manifests/autonomics/config-map.yaml"));

		// Assert
		shared.GetSection(GarminBaseUrls.Section).Get<GarminBaseUrls>()!.Sso!.Host.ShouldNotEndWith("garmin.com");
		File.ReadAllText(AppSettings("appsettings.json")).ShouldNotContain("BaseUrls");
		configMap.ShouldNotContain("Garmin__BaseUrls");
		File.ReadAllText(Path.Combine(root, "deploy/manifests/autonomics/deployment-prod.yaml")).ShouldNotContain("Garmin__BaseUrls");
	}

	[GeneratedRegex(@"- name: (?<name>Garmin__BaseUrls__\w+)\s*\r?\n\s*value: ""(?<value>[^""]+)""")]
	private static partial Regex EnvPattern();

	private static ValidateOptionsResult Validate(GarminBaseUrls urls, string environment, string? cluster = null)
	{
		var host = Substitute.For<IHostEnvironment>();
		host.EnvironmentName.Returns(environment);
		var configuration = new ConfigurationBuilder().AddInMemoryCollection(cluster is null ? [] : [new KeyValuePair<string, string?>("CLUSTER", cluster)]).Build();
		return new GarminBaseUrlsValidator(host, configuration).Validate(null, urls);
	}

	private static string AppSettings(string file) => Path.Combine(FindRepoRoot(), "src/Autonomics", file);

	private static IConfigurationRoot Load(params string[] files)
	{
		var builder = new ConfigurationBuilder();
		foreach (var file in files)
		{
			builder.AddJsonFile(AppSettings(file), optional: false);
		}

		return builder.Build();
	}

	private static string FindRepoRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Autonomics.slnx")))
		{
			dir = dir.Parent;
		}

		return dir?.FullName ?? throw new InvalidOperationException("Could not locate repository root containing Autonomics.slnx.");
	}
}
