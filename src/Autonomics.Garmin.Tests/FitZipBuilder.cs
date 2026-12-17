using System.IO.Compression;
using System.Text;

using Autonomics.Models;

using Dynastream.Fit;

namespace Autonomics.Garmin.Tests;

/// <summary>Writes synthetic activity FIT files with the SDK encoder and zips them in memory.</summary>
internal static class FitZipBuilder
{
	private const uint StartSeconds = 1_000_000_000;

	/// <summary>The profile of the M1.2 round example.</summary>
	public static HrZoneProfileDto RoundProfile { get; } = new()
	{
		Id = 7,
		ValidFrom = new DateOnly(2026, 1, 1),
		Method = HrZoneMethod.Garmin,
		MaxHrBpm = 190,
		RestingHrBpm = 50,
		Z1Floor = 95,
		Z2Floor = 114,
		Z3Floor = 133,
		Z4Floor = 152,
		Z5Floor = 171,
	};

	public static byte[] Fit(IEnumerable<FitSample> samples, IReadOnlyList<byte>? deviceTypes = null, IReadOnlyList<(byte? Hr, ushort? Power)>? sessions = null, IReadOnlyList<(uint Seconds, Event Event, EventType Type)>? events = null, SubSport? sessionSubSport = null)
	{
		using var stream = new MemoryStream();
		var encode = new Encode(ProtocolVersion.V20);
		encode.Open(stream);

		var fileId = new FileIdMesg();
		fileId.SetType(Dynastream.Fit.File.Activity);
		fileId.SetManufacturer(Manufacturer.Development);
		WriteMessage(encode, fileId, null);

		List<byte>? deviceFieldNums = null;
		foreach (var deviceType in deviceTypes ?? [])
		{
			var device = new DeviceInfoMesg();
			device.SetDeviceType(deviceType);
			deviceFieldNums = WriteMessage(encode, device, deviceFieldNums);
		}

		List<byte>? recordFieldNums = null;
		foreach (var sample in samples)
		{
			var record = new RecordMesg();
			record.SetTimestamp(new Dynastream.Fit.DateTime(StartSeconds + sample.Seconds));
			if (sample.HeartRate is { } hr)
			{
				record.SetHeartRate((byte)hr);
			}

			if (sample.Distance is { } distance)
			{
				record.SetDistance(distance);
			}

			if (sample.Speed is { } speed)
			{
				record.SetEnhancedSpeed(speed);
			}

			if (sample.PlainSpeed is { } plainSpeed)
			{
				record.SetSpeed(plainSpeed);
			}

			if (sample.Power is { } power)
			{
				record.SetPower((ushort)power);
			}

			recordFieldNums = WriteMessage(encode, record, recordFieldNums);
		}

		List<byte>? eventFieldNums = null;
		foreach (var (seconds, kind, type) in events ?? [])
		{
			var timerEvent = new EventMesg();
			timerEvent.SetTimestamp(new Dynastream.Fit.DateTime(StartSeconds + seconds));
			timerEvent.SetEvent(kind);
			timerEvent.SetEventType(type);
			eventFieldNums = WriteMessage(encode, timerEvent, eventFieldNums);
		}

		List<byte>? sessionFieldNums = null;
		foreach (var (hr, power) in sessions ?? [])
		{
			var session = new SessionMesg();
			if (hr is { } avgHr)
			{
				session.SetAvgHeartRate(avgHr);
			}

			if (power is { } avgPower)
			{
				session.SetAvgPower(avgPower);
			}

			if (sessionSubSport is { } subSport)
			{
				session.SetSubSport(subSport);
			}

			sessionFieldNums = WriteMessage(encode, session, sessionFieldNums);
		}

		encode.Close();
		return stream.ToArray();
	}

	public static byte[] Zip(params (string Name, byte[] Content)[] members)
	{
		using var stream = new MemoryStream();
		using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			foreach (var (name, content) in members)
			{
				var entry = archive.CreateEntry(name);
				using var entryStream = entry.Open();
				entryStream.Write(content);
			}
		}

		return stream.ToArray();
	}

	public static byte[] ZipOfFit(byte[] fit) => Zip(("1_ACTIVITY.fit", fit));

	public static byte[] ZipOfSamples(
		IEnumerable<FitSample> samples,
		IReadOnlyList<byte>? deviceTypes = null,
		IReadOnlyList<(byte? Hr, ushort? Power)>? sessions = null,
		IReadOnlyList<(uint Seconds, Event Event, EventType Type)>? events = null,
		SubSport? sessionSubSport = null) =>
		ZipOfFit(Fit(samples, deviceTypes, sessions, events, sessionSubSport));

	public static byte[] GpxZip() => Zip(("1.gpx", Encoding.UTF8.GetBytes("<gpx/>")));

	/// <summary>Samples at a fixed step with a constant heart rate.</summary>
	public static IEnumerable<FitSample> Steady(int count, uint step, int heartRate) =>
		Enumerable.Range(0, count).Select(i => new FitSample((uint)i * step, heartRate));

	/// <summary>Samples that cover distance at a speed, one record every <paramref name="step"/> seconds.</summary>
	public static IEnumerable<FitSample> Moving(double speed, double meters, uint step) =>
		Enumerable.Range(0, (int)Math.Ceiling(meters / (speed * step)) + 1).Select(i => new FitSample((uint)i * step, null, (float)(i * step * speed), (float)speed));

	/// <summary>Writes a message and returns its field numbers, never null. A message whose field set differs from the
	/// previous message of the same number is written under a definition of its own: the SDK encoder reuses a wider
	/// definition for a narrower record and backfills the missing fields from the shared profile template by mutating
	/// that template in place (Dynastream.Fit Mesg.Write), which corrupts every later decode in the process.</summary>
	private static List<byte> WriteMessage(Encode encode, Mesg mesg, List<byte>? previousFieldNums)
	{
		List<byte> fieldNums = [.. mesg.Fields.Select(field => field.Num)];
		if (previousFieldNums is null || !fieldNums.SequenceEqual(previousFieldNums))
		{
			encode.Write(new MesgDefinition(mesg));
		}

		encode.Write(mesg);
		return fieldNums;
	}
}
