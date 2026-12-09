using Autonomics.Analytics.Projections;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class FitIndexCsvParserTests
{
	private const string ScaleHeader = "Time of Measurement,Weight(kg),BMI,Body Fat(%),Fat-free Body Weight(kg),Subcutaneous Fat(%),Visceral Fat,Body Water(%),Skeletal Muscle(%),Muscle Mass(kg),Bone Mass(kg),Protein(%),BMR(kcal),Metabolic Age,Remarks";
	private const string TapeHeader = "Time of Measurement,Neck(cm),Shoulder(cm),Chest(cm),Waist(cm),Abdomen(cm),Hip(cm),L-Biceps(cm),R-Biceps(cm),L-Thigh(cm),R-Thigh(cm),L-Calf(cm),R-Calf(cm),Waist–Hip Ratio";
	private const string ScaleRow = "\"03/01/2026, 07:10:00\",80,24.5,21.5,62.8,--,8,55.1,40.2,31.3,3.4,17.5,1700,35,--";
	private const string TapeRow = "\"03/01/2026, 07:10:00\",38.5,--,100.5,85,86,95.5,31,31.5,55,55.5,36,36.5,0.85";

	[Theory]
	[InlineData("﻿", "\n")]
	[InlineData("", "\n")]
	[InlineData("﻿", "\r\n")]
	[InlineData("", "\r\n")]
	public void ParseShouldReadAScaleFileWithOrWithoutABomAndWithEitherLineBreak(string bom, string eol)
	{
		// Arrange
		var csv = bom + ScaleHeader + eol + ScaleRow + eol;

		// Act
		var file = FitIndexCsvParser.Parse(csv);

		// Assert
		file.Kind.ShouldBe(FitIndexKind.Scale);
		var reading = file.Readings.ShouldHaveSingleItem();
		reading.Kind.ShouldBe(FitIndexKind.Scale);
		reading.MeasuredLocal.ShouldBe(new DateTime(2026, 3, 1, 7, 10, 0, DateTimeKind.Unspecified));
		reading.MeasuredLocal.Kind.ShouldBe(DateTimeKind.Unspecified);
		reading.WeightKg.ShouldBe(80m);
		reading.Bmi.ShouldBe(24.5m);
		reading.BodyFatPercent.ShouldBe(21.5m);
		reading.FatFreeKg.ShouldBe(62.8m);
		reading.SubcutaneousFatPercent.ShouldBeNull();
		reading.VisceralFat.ShouldBe(8m);
		reading.BodyWaterPercent.ShouldBe(55.1m);
		reading.SkeletalMusclePercent.ShouldBe(40.2m);
		reading.MuscleMassKg.ShouldBe(31.3m);
		reading.BoneMassKg.ShouldBe(3.4m);
		reading.ProteinPercent.ShouldBe(17.5m);
		reading.BmrKcal.ShouldBe(1700m);
		reading.MetabolicAge.ShouldBe(35m);
		reading.NeckCm.ShouldBeNull();
		reading.WaistHipRatio.ShouldBeNull();
	}

	[Fact]
	public void ParseShouldReadATapeFileWithTheEnDashHeader()
	{
		// Arrange
		var csv = TapeHeader + "\n" + TapeRow + "\n";

		// Act
		var file = FitIndexCsvParser.Parse(csv);

		// Assert
		file.Kind.ShouldBe(FitIndexKind.Tape);
		var reading = file.Readings.ShouldHaveSingleItem();
		(reading.NeckCm, reading.ShoulderCm, reading.ChestCm, reading.WaistCm, reading.AbdomenCm, reading.HipCm).ShouldBe((38.5m, null, 100.5m, 85m, 86m, 95.5m));
		(reading.BicepsLeftCm, reading.BicepsRightCm, reading.ThighLeftCm, reading.ThighRightCm, reading.CalfLeftCm, reading.CalfRightCm, reading.WaistHipRatio)
			.ShouldBe((31m, 31.5m, 55m, 55.5m, 36m, 36.5m, 0.85m));
		reading.WeightKg.ShouldBeNull();
	}

	[Fact]
	public void ParseShouldTreatDashesAndEmptyCellsAsMissingAndKeepWholeNumbers()
	{
		// Arrange
		var csv = ScaleHeader + "\n\"03/01/2026, 07:10:00\",80,--,,--,--,--,--,--,--,--,--,--,--,--\n";

		// Act
		var reading = FitIndexCsvParser.Parse(csv).Readings.Single();

		// Assert
		reading.WeightKg.ShouldBe(80m);
		reading.Bmi.ShouldBeNull();
		reading.BodyFatPercent.ShouldBeNull();
		reading.MetabolicAge.ShouldBeNull();
	}

	[Fact]
	public void ParseShouldKeepRowsInFileOrderAndIgnoreTrailingBlankLines()
	{
		// Arrange
		var csv = ScaleHeader + "\n" + ScaleRow.Replace("07:10", "07:11", StringComparison.Ordinal) + "\n" + ScaleRow + "\n\n\n";

		// Act
		var readings = FitIndexCsvParser.Parse(csv).Readings;

		// Assert
		readings.Select(r => r.MeasuredLocal.Minute).ShouldBe([11, 10]);
	}

	[Fact]
	public void ParseShouldReadAHeaderOnlyFileAsNoReadings()
	{
		// Arrange / Act
		var file = FitIndexCsvParser.Parse(ScaleHeader);

		// Assert
		file.Kind.ShouldBe(FitIndexKind.Scale);
		file.Readings.ShouldBeEmpty();
	}

	[Fact]
	public void ParseShouldReadAQuotedCellWithACommaADoubledQuoteAndALineBreak()
	{
		// Arrange
		var csv = ScaleHeader + "\n\"03/01/2026, 07:10:00\",80,--,--,--,--,--,--,--,--,--,--,--,--,\"a, \"\"b\"\"\nc\"\n";

		// Act
		var readings = FitIndexCsvParser.Parse(csv).Readings;

		// Assert
		readings.ShouldHaveSingleItem().WeightKg.ShouldBe(80m);
		readings[0].MetabolicAge.ShouldBeNull();
	}

	[Theory]
	[InlineData("", 1, null, "Line 1: The file is empty.")]
	[InlineData("﻿", 1, null, "Line 1: The file is empty.")]
	[InlineData("Time of Measurement,Height(cm)\n", 1, null, "Line 1: The header has neither scale nor tape columns.")]
	[InlineData("Time of Measurement,Weight(kg),Neck(cm)\n", 1, null, "Line 1: The header has both scale and tape columns.")]
	[InlineData("Time of Measurement,Weight(kg),Body Fat(%)\n", 1, 3, "Line 1, column 3: The header column is unknown or out of order.")]
	[InlineData("Time of Measurement,Weight(kg),BMI\n", 1, null, "Line 1: The header has a missing or an extra column.")]
	public void ParseShouldRejectABadHeaderWithItsLine(string csv, int line, int? column, string message)
	{
		// Arrange / Act
		var error = Should.Throw<FitIndexCsvException>(() => FitIndexCsvParser.Parse(csv));

		// Assert
		error.Line.ShouldBe(line);
		error.Column.ShouldBe(column);
		error.Message.ShouldBe(message);
	}

	[Theory]
	[InlineData("\"2026-03-02 07:10\",80,--,--,--,--,--,--,--,--,--,--,--,--,--", 2, 1, "Line 2, column 1: The time of measurement is not MM/DD/YYYY, HH:MM:SS.")]
	[InlineData("\"03/01/2026, 07:10:00\",80", 2, null, "Line 2: The row has the wrong number of cells.")]
	[InlineData("\"03/01/2026, 07:10:00\",80,abc,--,--,--,--,--,--,--,--,--,--,--,--", 2, 3, "Line 2, column 3: The value is not a number.")]
	[InlineData("\"03/01/2026, 07:10:00\",80,1e3,--,--,--,--,--,--,--,--,--,--,--,--", 2, 3, "Line 2, column 3: The value is not a number.")]
	[InlineData("\"13/01/2026, 07:10:00\",80,--,--,--,--,--,--,--,--,--,--,--,--,--", 2, 1, "Line 2, column 1: The time of measurement is not MM/DD/YYYY, HH:MM:SS.")]
	[InlineData("\"03/01/2026, 07:10:00\",\"80,--,--,--,--,--,--,--,--,--,--,--,--,--", 2, 2, "Line 2, column 2: A quoted cell is not closed.")]
	[InlineData("\"03/01/2026, 07:10:00\",80,--,--,--,--,--,--,--,--,--,--,--,--,a\0b", 2, 15, "Line 2, column 15: A NUL character is not allowed.")]
	[InlineData("\"03/01/2026, 07:10:00\"x,80,--,--,--,--,--,--,--,--,--,--,--,--,--", 2, 1, "Line 2, column 1: A quote is misplaced.")]
	public void ParseShouldRejectABadRowWithItsLineAndColumnButNotItsText(string row, int line, int? column, string message)
	{
		// Arrange
		var csv = ScaleHeader + "\n" + row + "\n";

		// Act
		var error = Should.Throw<FitIndexCsvException>(() => FitIndexCsvParser.Parse(csv));

		// Assert
		error.Line.ShouldBe(line);
		error.Column.ShouldBe(column);
		error.Message.ShouldBe(message);
		error.Message.ShouldNotContain("abc");
	}

	[Fact]
	public void ParseShouldNameTheLineOfARowThatFollowsAMultilineCell()
	{
		// Arrange
		var csv = ScaleHeader + "\n\"03/01/2026, 07:10:00\",80,--,--,--,--,--,--,--,--,--,--,--,--,\"a\nb\"\n\"03/02/2026, 07:10:00\",nope,--,--,--,--,--,--,--,--,--,--,--,--,--\n";

		// Act
		var error = Should.Throw<FitIndexCsvException>(() => FitIndexCsvParser.Parse(csv));

		// Assert
		error.Line.ShouldBe(4);
		error.Column.ShouldBe(2);
	}
}
