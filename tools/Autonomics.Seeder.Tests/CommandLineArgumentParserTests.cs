using Autonomics.Seeder.Options;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.Tests;

public sealed class CommandLineArgumentParserTests
{
	[Fact]
	public void ParseShouldReadCommandDataAndFlags()
	{
		// Act
		var values = CommandLineArgumentParser.Parse(["blobs-seed", "--data", "/archive", "--connection", "Host=db", "--dry-run"]);

		// Assert
		values["Seeder:Command"].ShouldBe("blobs-seed");
		values["Seeder:DataRoot"].ShouldBe("/archive");
		values["Seeder:ConnectionString"].ShouldBe("Host=db");
		values["Seeder:DryRun"].ShouldBe("True");
		values["Seeder:Debug"].ShouldBe("False");
	}

	[Fact]
	public void ParseShouldDefaultToSeedAgainstTheLocalDatabase()
	{
		// Act
		var values = CommandLineArgumentParser.Parse(["--data", "/archive"]);

		// Assert
		values["Seeder:Command"].ShouldBe("seed");
		if (Environment.GetEnvironmentVariable("AUTONOMICS_POSTGRES") is null)
		{
			values["Seeder:ConnectionString"].ShouldBe(CommandLineArgumentParser.DefaultMainConnection);
		}
	}

	[Fact]
	public void FindDataRootShouldUseTheRepositoryNextToTheSolution()
	{
		// Arrange
		var repo = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"repo-{Guid.NewGuid():N}");
		var nested = Path.Combine(repo, "tools", "Autonomics.Seeder");
		Directory.CreateDirectory(nested);
		File.WriteAllText(Path.Combine(repo, "Autonomics.slnx"), "<Solution />");

		try
		{
			// Act
			var root = CommandLineArgumentParser.FindDataRoot(nested);

			// Assert
			root.ShouldBe(Path.Combine(repo, "data"));
		}
		finally
		{
			Directory.Delete(repo, recursive: true);
		}
	}
}
