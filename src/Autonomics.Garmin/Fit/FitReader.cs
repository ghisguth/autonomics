using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

using Dynastream.Fit;

namespace Autonomics.Garmin.Fit;

/// <summary>Finds the FIT member of an activity zip and decodes it in memory.</summary>
internal static class FitReader
{
	private const byte StrapDeviceType = 120;

	// Garmin.FIT.Sdk builds each message template lazily into one static Dictionary whose reads take no lock, so a thread that
	// reads while another adds a message type first used can get wrong values. Touching every number once here makes the
	// dictionary read-only before any decode starts.
	static FitReader()
	{
		for (var number = 0; number <= ushort.MaxValue; number++)
		{
			Profile.GetMesg((ushort)number);
		}
	}

	/// <summary>Reads the zip; null when it holds no FIT file.</summary>
	/// <param name="zipBytes">The original activity zip.</param>
	/// <returns>The decoded content, or null.</returns>
	public static FitContent? Read(byte[] zipBytes)
	{
		try
		{
			using var zipStream = new MemoryStream(zipBytes, writable: false);
			using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);
			var members = archive.Entries.Where(e => e.FullName.EndsWith(".fit", StringComparison.OrdinalIgnoreCase)).ToList();
			if (members.Count == 0)
			{
				return null;
			}

			if (members.Count > 1)
			{
				throw new FitDecodeException("The zip holds more than one FIT file.");
			}

			using var fitStream = new MemoryStream();
			using (var entryStream = members[0].Open())
			{
				entryStream.CopyTo(fitStream);
			}

			return Decode(fitStream);
		}
		catch (InvalidDataException ex)
		{
			throw new FitDecodeException("The zip or its FIT file is corrupt.", ex);
		}
		catch (IOException ex)
		{
			throw new FitDecodeException("The zip or its FIT file cannot be read.", ex);
		}
	}

	private static FitContent Decode(MemoryStream fit)
	{
		var decode = new Decode();
		fit.Position = 0;
		if (!decode.IsFIT(fit))
		{
			throw new FitDecodeException("The file is not a FIT file.");
		}

		fit.Position = 0;
		if (!decode.CheckIntegrity(fit))
		{
			throw new FitDecodeException("The FIT file failed its integrity check.");
		}

		fit.Position = 0;
		var listener = new FitListener();
		decode.MesgEvent += listener.OnMesg;
		try
		{
			decode.Read(fit);
		}
		catch (FitException ex)
		{
			throw new FitDecodeException("The FIT file cannot be decoded.", ex);
		}

		var points = new List<FitPoint>();
		foreach (var record in listener.FitMessages.RecordMesgs)
		{
			if (record.GetTimestamp() is not { } timestamp)
			{
				continue;
			}

			points.Add(new FitPoint(timestamp.GetTimeStamp(), record.GetHeartRate(), record.GetDistance(), record.GetEnhancedSpeed() ?? record.GetSpeed(), record.GetPower()));
		}

		var timerEvents = new List<FitTimerEvent>();
		foreach (var message in listener.FitMessages.EventMesgs)
		{
			if (message.GetEvent() != Event.Timer || message.GetTimestamp() is not { } timestamp)
			{
				continue;
			}

			bool? running = message.GetEventType() switch
			{
				EventType.Start => true,
				EventType.Stop or EventType.StopAll or EventType.StopDisable or EventType.StopDisableAll => false,
				EventType.Invalid or EventType.Marker or EventType.ConsecutiveDepreciated or EventType.BeginDepreciated or EventType.EndDepreciated or EventType.EndAllDepreciated => null,
				_ => null,
			};
			if (running is { } value)
			{
				timerEvents.Add(new FitTimerEvent(timestamp.GetTimeStamp(), value));
			}
		}

		var hasStrap = listener.FitMessages.DeviceInfoMesgs.Any(d => d.GetDeviceType() == StrapDeviceType);
		var sessions = listener.FitMessages.SessionMesgs.Select(s => new FitSession(s.GetAvgHeartRate(), s.GetAvgPower(), s.GetSubSport() == SubSport.Treadmill)).ToList();
		var sets = listener.FitMessages.SetMesgs
			.Select(m => new FitRawSet(m.GetSetType(), m.GetCategory(0), m.GetCategorySubtype(0), m.GetRepetitions(), m.GetWeight(), m.GetDuration()))
			.ToList();
		return new FitContent(points, hasStrap, sessions, [.. timerEvents.OrderBy(e => e.Seconds)], sets);
	}
}
