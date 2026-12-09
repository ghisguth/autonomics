using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>
/// Reads a FitIndex scale or tape CSV (ANALYTICS.md §2). Pure: no time zone, no file name. The header must be exactly one kind's
/// column set; every timestamp is <c>MM/dd/yyyy, HH:mm:ss</c>; <c>--</c> and an empty cell are missing. Errors name the line and column, never the cell.
/// </summary>
public static class FitIndexCsvParser
{
	private const string TimeHeader = "Time of Measurement";
	private const string TimeFormat = "MM/dd/yyyy, HH:mm:ss";
	private const char ByteOrderMark = '﻿';

	private static readonly string[] ScaleHeader =
	[
		TimeHeader, "Weight(kg)", "BMI", "Body Fat(%)", "Fat-free Body Weight(kg)", "Subcutaneous Fat(%)", "Visceral Fat", "Body Water(%)",
		"Skeletal Muscle(%)", "Muscle Mass(kg)", "Bone Mass(kg)", "Protein(%)", "BMR(kcal)", "Metabolic Age", "Remarks",
	];

	private static readonly string[] TapeHeader =
	[
		TimeHeader, "Neck(cm)", "Shoulder(cm)", "Chest(cm)", "Waist(cm)", "Abdomen(cm)", "Hip(cm)", "L-Biceps(cm)", "R-Biceps(cm)", "L-Thigh(cm)", "R-Thigh(cm)",
		"L-Calf(cm)", "R-Calf(cm)", "Waist–Hip Ratio",
	];

	/// <summary>Parses a CSV.</summary>
	/// <param name="csv">The text, with or without a leading UTF-8 BOM.</param>
	/// <returns>The kind and every data row in file order.</returns>
	/// <exception cref="FitIndexCsvException">The file is empty, its header is not a scale or tape header, or a row is malformed.</exception>
	public static FitIndexFile Parse(string csv)
	{
		ArgumentNullException.ThrowIfNull(csv);
		var records = Tokenize(csv.Length > 0 && csv[0] == ByteOrderMark ? csv[1..] : csv);
		if (records.Count == 0)
		{
			throw new FitIndexCsvException(1, null, "The file is empty");
		}

		var header = records[0].Fields;
		var scale = header.Contains("Weight(kg)", StringComparer.Ordinal);
		var tape = header.Contains("Neck(cm)", StringComparer.Ordinal);
		if (scale == tape)
		{
			throw new FitIndexCsvException(records[0].Line, null, scale ? "The header has both scale and tape columns" : "The header has neither scale nor tape columns");
		}

		var expected = scale ? ScaleHeader : TapeHeader;
		for (var i = 0; i < Math.Min(header.Count, expected.Length); i++)
		{
			if (!string.Equals(header[i], expected[i], StringComparison.Ordinal))
			{
				throw new FitIndexCsvException(records[0].Line, i + 1, "The header column is unknown or out of order");
			}
		}

		if (header.Count != expected.Length)
		{
			throw new FitIndexCsvException(records[0].Line, null, "The header has a missing or an extra column");
		}

		var kind = scale ? FitIndexKind.Scale : FitIndexKind.Tape;
		var readings = new List<FitIndexReading>(records.Count - 1);
		foreach (var record in records.Skip(1))
		{
			readings.Add(ParseRow(record, kind, expected.Length));
		}

		return new FitIndexFile(kind, readings);
	}

	private static FitIndexReading ParseRow(Record record, FitIndexKind kind, int width)
	{
		if (record.Fields.Count != width)
		{
			throw new FitIndexCsvException(record.Line, null, "The row has the wrong number of cells");
		}

		if (!DateTime.TryParseExact(record.Fields[0], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
		{
			throw new FitIndexCsvException(record.Line, 1, "The time of measurement is not MM/DD/YYYY, HH:MM:SS");
		}

		var v = new decimal?[width];
		var last = kind == FitIndexKind.Scale ? width - 1 : width;
		for (var i = 1; i < last; i++)
		{
			v[i] = ParseCell(record, i);
		}

		return kind == FitIndexKind.Scale
			? new FitIndexReading
			{
				Kind = kind,
				MeasuredLocal = time,
				WeightKg = v[1],
				Bmi = v[2],
				BodyFatPercent = v[3],
				FatFreeKg = v[4],
				SubcutaneousFatPercent = v[5],
				VisceralFat = v[6],
				BodyWaterPercent = v[7],
				SkeletalMusclePercent = v[8],
				MuscleMassKg = v[9],
				BoneMassKg = v[10],
				ProteinPercent = v[11],
				BmrKcal = v[12],
				MetabolicAge = v[13],
			}
			: new FitIndexReading
			{
				Kind = kind,
				MeasuredLocal = time,
				NeckCm = v[1],
				ShoulderCm = v[2],
				ChestCm = v[3],
				WaistCm = v[4],
				AbdomenCm = v[5],
				HipCm = v[6],
				BicepsLeftCm = v[7],
				BicepsRightCm = v[8],
				ThighLeftCm = v[9],
				ThighRightCm = v[10],
				CalfLeftCm = v[11],
				CalfRightCm = v[12],
				WaistHipRatio = v[13],
			};
	}

	private static decimal? ParseCell(Record record, int index)
	{
		var cell = record.Fields[index];
		if (cell.Length == 0 || string.Equals(cell, "--", StringComparison.Ordinal))
		{
			return null;
		}

		if (!decimal.TryParse(cell, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
		{
			throw new FitIndexCsvException(record.Line, index + 1, "The value is not a number");
		}

		return value;
	}

	// RFC 4180: quoted fields with "" for a quote and any line break inside, LF or CRLF between records. Blank lines at the end are dropped.
	private static List<Record> Tokenize(string text)
	{
		var records = new List<Record>();
		var fields = new List<string>();
		var cell = new StringBuilder();
		var line = 1;
		var recordLine = 1;
		var quoted = false;
		var closed = false;
		var i = 0;
		while (i < text.Length)
		{
			var c = text[i];
			if (c == '\0')
			{
				throw new FitIndexCsvException(line, fields.Count + 1, "A NUL character is not allowed");
			}

			if (quoted)
			{
				if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
				{
					cell.Append('"');
					i += 2;
					continue;
				}

				if (c == '"')
				{
					quoted = false;
					closed = true;
				}
				else
				{
					line += c == '\n' ? 1 : 0;
					cell.Append(c);
				}

				i++;
				continue;
			}

			if (c == '"' && cell.Length == 0 && !closed)
			{
				quoted = true;
			}
			else if (c == ',')
			{
				fields.Add(cell.ToString());
				cell.Clear();
				closed = false;
			}
			else if (c is '\n' or '\r')
			{
				i += c == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 1 : 0;
				fields.Add(cell.ToString());
				cell.Clear();
				closed = false;
				records.Add(new Record(recordLine, fields));
				fields = [];
				line++;
				recordLine = line;
			}
			else if (c == '"' || closed)
			{
				throw new FitIndexCsvException(line, fields.Count + 1, "A quote is misplaced");
			}
			else
			{
				cell.Append(c);
			}

			i++;
		}

		if (quoted)
		{
			throw new FitIndexCsvException(recordLine, fields.Count + 1, "A quoted cell is not closed");
		}

		if (cell.Length > 0 || fields.Count > 0 || closed)
		{
			fields.Add(cell.ToString());
			records.Add(new Record(recordLine, fields));
		}

		while (records.Count > 0 && records[^1].Fields is [""])
		{
			records.RemoveAt(records.Count - 1);
		}

		return records;
	}

	private sealed record Record(int Line, List<string> Fields);
}
