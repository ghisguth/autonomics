using Autonomics.Console;
using Autonomics.Seeder.Data;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.Tests;

public sealed class ArchiveScannerTests : IDisposable
{
	private readonly string _root = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"archive-{Guid.NewGuid():N}");

	[Fact]
	public void ScanShouldCountSourceFilesPerKindAndSkipDerivedCsvs()
	{
		// Arrange
		Write("garmin/metrics/sleep/2026-11-17.json", "{}");
		Write("garmin/metrics/sleep/2026-11-18.json", "{}");
		Write("garmin/metrics/hrv/2026-11-18.json", "{}");
		Write("garmin/metrics/user_profile.json", "{}");
		Write("garmin/activities/42_meta.json", "{}");
		Write("garmin/activities/42.zip", "zip");
		Write("garmin/activities/42.csv", "derived");
		Write("fitindex/scale.csv", "Time of Measurement");
		var scanner = new ArchiveScanner(new RichConsole(TextWriter.Null));

		// Act
		var scan = scanner.Scan(_root);

		// Assert
		scan.DailyPayloads["sleep"].ShouldBe(2);
		scan.DailyPayloads["hrv"].ShouldBe(1);
		scan.ProfilePayloads.ShouldBe(1);
		scan.ActivityMeta.ShouldBe(1);
		scan.ActivityZips.ShouldBe(1);
		scan.FitIndexCsvs.ShouldBe(1);
		scan.TotalBytes.ShouldBe(2 + 2 + 2 + 2 + 2 + 3 + 19); // every source file; the 7-byte derived CSV is not counted
	}

	[Fact]
	public void ScanOfAMissingArchiveShouldSayHowToCreateIt()
	{
		// Arrange
		var scanner = new ArchiveScanner(new RichConsole(TextWriter.Null));

		// Act / Assert
		var error = Should.Throw<DirectoryNotFoundException>(() => scanner.Scan(_root));
		error.Message.ShouldContain("make data-import");
		error.Message.ShouldContain("FROM=<archive dir>");
	}

	public void Dispose()
	{
		if (Directory.Exists(_root))
		{
			Directory.Delete(_root, recursive: true);
		}
	}

	private void Write(string relativePath, string content)
	{
		var path = Path.Combine(_root, relativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}
}
