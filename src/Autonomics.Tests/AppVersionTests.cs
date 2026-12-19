using System.Text.Json;
using System.Xml.Linq;

using Shouldly;

using Xunit;

namespace Autonomics.Tests;

public sealed class AppVersionTests
{
	private const string Sha = "11298838547785efb76f10fda03085e74a8b6079";

	[Fact]
	public void VersionShouldAgreeAcrossBuildPropsAssemblyAndPackageJson()
	{
		// Arrange
		var root = FindRepoRoot();
		var props = XDocument.Load(Path.Combine(root, "Directory.Build.props"));
		var expected = props.Root?.Element("PropertyGroup")?.Element("VersionPrefix")?.Value;
		using var packageDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "src", "Autonomics", "ClientApp", "package.json")));
		var packageVersion = packageDoc.RootElement.GetProperty("version").GetString();

		// Assert
		expected.ShouldNotBeNullOrWhiteSpace();
		(string.Equals(AppVersion.Current, expected, StringComparison.Ordinal) ||
			AppVersion.Current.StartsWith($"{expected}+", StringComparison.Ordinal)).ShouldBeTrue($"AppVersion.Current was '{AppVersion.Current}', expected '{expected}' or '{expected}+<sha>'.");
		packageVersion.ShouldBe(expected);
	}

	[Fact]
	public void CommitOfShouldReturnTheShaAfterThePlus()
	{
		// Act
		var commit = AppVersion.CommitOf($"1.0.0+{Sha}");

		// Assert
		commit.ShouldBe(Sha);
	}

	[Theory]
	[InlineData("1.0.0")]
	[InlineData("1.0.0+test")]
	[InlineData("1.0.0+<no value>")]
	[InlineData("1.0.0+11298838547785efb76f10fda03085e74a8b607")]
	[InlineData("1.0.0+11298838547785EFB76F10FDA03085E74A8B6079")]
	[InlineData("1.0.0+11298838547785efb76f10fda03085e74a8b60791")]
	[InlineData("")]
	public void CommitOfShouldReturnNullWithoutAFortyCharacterLowercaseHexSha(string informationalVersion)
	{
		// Act
		var commit = AppVersion.CommitOf(informationalVersion);

		// Assert
		commit.ShouldBeNull();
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
