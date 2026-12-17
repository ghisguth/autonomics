using System.Globalization;
using System.Text;
using System.Text.Json;

using Autonomics.Garmin.Fit;
using Autonomics.Models;
using Autonomics.Testing;

using Dynastream.Fit;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

/// <summary>Golden tests on the committed sample activities, cross-checked against the numbers Garmin wrote into the same files.</summary>
public sealed class FitSampleGoldenTests
{
	private const string RunId = "90000000010";
	private const string StrengthId = "90000000011";

	// The run is smart-recorded: sample-and-hold is about 0.2 percent off Garmin's own seconds (4.1 s of 2214 s on the committed sample).
	private const double ZoneToleranceSeconds = 5;

	[Fact]
	public void RunZonesShouldMatchTheFilesOwnTimeInZone()
	{
		// Arrange
		var zip = ReadZip(RunId);
		var (floors, seconds) = ReadTimeInZone(zip);
		var profile = ProfileOf(floors);

		// Act
		var scalars = FitScalarExtractor.Extract(zip, profile, 162, 390).ShouldNotBeNull();

		// Assert
		scalars.ZoneProfileId.ShouldBe(profile.Id);
		int?[] zones = [scalars.Z1S, scalars.Z2S, scalars.Z3S, scalars.Z4S, scalars.Z5S];
		for (var n = 0; n < zones.Length; n++)
		{
			zones[n].ShouldNotBeNull();
			Math.Abs(zones[n]!.Value - seconds[n + 1]).ShouldBeLessThanOrEqualTo(ZoneToleranceSeconds, $"zone {n + 1}");
		}
	}

	[Fact]
	public void RunScalarsShouldMatchTheMeta()
	{
		// Arrange
		var meta = ReadMeta(RunId);

		// Act
		var scalars = FitScalarExtractor.Extract(ReadZip(RunId), FitZipBuilder.RoundProfile, 162, 390).ShouldNotBeNull();

		// Assert
		Math.Abs((double)scalars.Fastest1kS.ShouldNotBeNull() - meta.GetProperty("fastestSplit_1000").GetDouble()).ShouldBeLessThanOrEqualTo(0.05);
		Math.Abs((double)scalars.Fastest5kS.ShouldNotBeNull() - meta.GetProperty("fastestSplit_5000").GetDouble()).ShouldBeLessThanOrEqualTo(0.05);
		scalars.AvgPowerW.ShouldBe((int)Math.Round(meta.GetProperty("avgPower").GetDouble()));
		scalars.AvgHrBpm.ShouldBe((int)Math.Round(meta.GetProperty("averageHR").GetDouble()));
		scalars.HrSource.ShouldBe(HrSource.Strap);
	}

	[Fact]
	public void StrengthScalarsShouldMatchTheMeta()
	{
		// Arrange
		var meta = ReadMeta(StrengthId);

		// Act
		var scalars = FitScalarExtractor.Extract(ReadZip(StrengthId), FitZipBuilder.RoundProfile, 162, 390).ShouldNotBeNull();

		// Assert
		scalars.AvgHrBpm.ShouldBe((int)Math.Round(meta.GetProperty("averageHR").GetDouble()));
		scalars.HrSource.ShouldBe(HrSource.Strap);
	}

	[Fact]
	public void SamplesAgainstTheRoundProfileShouldMatchTheBaseline()
	{
		// Arrange
		var text = new StringBuilder();

		// Act
		foreach (var id in new[] { RunId, StrengthId })
		{
			var s = FitScalarExtractor.Extract(ReadZip(id), FitZipBuilder.RoundProfile, 162, 390).ShouldNotBeNull();
			text.AppendLine(CultureInfo.InvariantCulture, $"{id} hr_source={s.HrSource} profile={s.ZoneProfileId} z={s.Z1S},{s.Z2S},{s.Z3S},{s.Z4S},{s.Z5S} decoupling={s.DecouplingPercent} fastest1k={s.Fastest1kS} fastest5k={s.Fastest5kS} avg_hr={s.AvgHrBpm} avg_power={s.AvgPowerW} w_per_bpm={s.WPerBpm}");
		}

		// Assert
		BaselineFile.Verify(text.ToString(), "Baselines/FitSamples.txt");
	}

	private static byte[] ReadZip(string id) => System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", $"{id}.zip"));

	private static JsonElement ReadMeta(string id) => JsonElement.Parse(System.IO.File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", $"{id}_meta.json")));

	private static HrZoneProfileDto ProfileOf(int[] floors) => new()
	{
		Id = 1,
		ValidFrom = new DateOnly(2026, 1, 1),
		Method = HrZoneMethod.Garmin,
		MaxHrBpm = floors[4],
		RestingHrBpm = 0,
		Z1Floor = floors[0],
		Z2Floor = floors[1],
		Z3Floor = floors[2],
		Z4Floor = floors[3],
		Z5Floor = floors[4],
	};

	private static (int[] Floors, double[] Seconds) ReadTimeInZone(byte[] zip)
	{
		using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(zip));
		using var fit = new MemoryStream();
		using (var entry = archive.Entries.Single(e => e.FullName.EndsWith(".fit", StringComparison.OrdinalIgnoreCase)).Open())
		{
			entry.CopyTo(fit);
		}

		fit.Position = 0;
		var listener = new FitListener();
		var decode = new Decode();
		decode.MesgEvent += listener.OnMesg;
		decode.Read(fit);
		var session = listener.FitMessages.TimeInZoneMesgs.Single(m => m.GetReferenceMesg() == MesgNum.Session);
		var floors = Enumerable.Range(0, 5).Select(i => (int)session.GetHrZoneHighBoundary(i)!).ToArray();
		var seconds = Enumerable.Range(0, session.GetNumTimeInHrZone()).Select(i => (double)session.GetTimeInHrZone(i)!).ToArray();
		return (floors, seconds);
	}
}
