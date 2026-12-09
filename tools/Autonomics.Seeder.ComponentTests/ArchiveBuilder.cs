using System.Text;

namespace Autonomics.Seeder.ComponentTests;

/// <summary>A throwaway archive under the temp directory, laid out as in docs/infra/DATA.md, with invented content only.</summary>
public sealed class ArchiveBuilder : IDisposable
{
	public const string ScaleHeader = "Time of Measurement,Weight(kg),BMI,Body Fat(%)";
	public const string TapeHeader = "Time of Measurement,Neck(cm),Shoulder(cm),Chest(cm)";

	public ArchiveBuilder()
	{
		Root = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"seed-{Guid.NewGuid():N}");
		Directory.CreateDirectory(Root);
	}

	public string Root { get; }

	/// <summary>Writes a small, valid archive: 3 daily files, 2 profile files, 2 activities (one without a zip), 2 CSVs.</summary>
	/// <returns>The builder.</returns>
	public ArchiveBuilder WithValidContent()
	{
		Write("garmin/metrics/sleep/2026-01-01.json", """{"score": 80, "stages": [1, 2, 3]}""");
		Write("garmin/metrics/sleep/2026-01-02.json", """{"score": 75, "stages": [3, 2, 1]}""");
		Write("garmin/metrics/hrv/2026-01-02.json", """{"weeklyAvg": 55, "status": "BALANCED"}""");
		Write("garmin/metrics/user_profile.json", """{"displayName": "invented", "level": 3}""");
		Write("garmin/metrics/devices.json", """[{"deviceId": 1}, {"deviceId": 2}]""");
		Write("garmin/activities/42_meta.json", """{"activityId": 42, "startTimeLocal": "2026-01-05 07:30:15", "distance": 5000.5}""");
		WriteBytes("garmin/activities/42.zip", [0x50, 0x4B, 0x03, 0x04, 1, 2, 3]);
		Write("garmin/activities/43_meta.json", """{"activityId": 43, "startTimeLocal": "2026-01-06 18:00:00"}""");
		WriteBytes("fitindex/invented-scale-export.csv", Bom($"{ScaleHeader}\n01/05/2026, 07:00:00,80.5,24.1,12.0\n"));
		WriteBytes("fitindex/invented-tape-export.csv", Bom($"{TapeHeader}\n01/05/2026, 07:00:00,38.0,120.0,100.0\n"));
		return this;
	}

	public void Write(string relativePath, string content) => WriteBytes(relativePath, new UTF8Encoding(false).GetBytes(content));

	public void WriteBytes(string relativePath, byte[] content)
	{
		var path = Path.Combine(Root, relativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllBytes(path, content);
	}

	public byte[] ReadBytes(string relativePath) => File.ReadAllBytes(Path.Combine(Root, relativePath));

	public void Dispose()
	{
		if (Directory.Exists(Root))
		{
			Directory.Delete(Root, recursive: true);
		}
	}

	private static byte[] Bom(string text) => [.. Encoding.UTF8.GetPreamble(), .. new UTF8Encoding(false).GetBytes(text)];
}
