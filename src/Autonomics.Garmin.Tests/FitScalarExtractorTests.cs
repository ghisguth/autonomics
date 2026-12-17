using Autonomics.Garmin.Fit;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class FitScalarExtractorTests
{
	private static readonly Models.HrZoneProfileDto Profile = FitZipBuilder.RoundProfile;

	[Theory]
	[InlineData(95, 0)]
	[InlineData(113, 0)]
	[InlineData(114, 1)]
	[InlineData(132, 1)]
	[InlineData(133, 2)]
	[InlineData(152, 3)]
	[InlineData(170, 3)]
	[InlineData(171, 4)]
	[InlineData(250, 4)]
	public void ZonesShouldPutHeartRateAtAFloorInThatZone(int heartRate, int zoneIndex)
	{
		var scalars = Extract(FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(11, 1, heartRate)));

		var expected = new int?[] { 0, 0, 0, 0, 0 };
		expected[zoneIndex] = 10;
		Zones(scalars).ShouldBe(expected);
		scalars.ZoneProfileId.ShouldBe(Profile.Id);
	}

	[Fact]
	public void ZonesShouldCountNothingBelowTheFirstFloor()
	{
		var scalars = Extract(FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(11, 1, 94)));

		Zones(scalars).ShouldBe([0, 0, 0, 0, 0]);
		scalars.ZoneProfileId.ShouldBe(Profile.Id);
	}

	[Fact]
	public void ZonesShouldHoldEachHeartRateUntilTheNextRecord()
	{
		FitSample[] samples = [new(0, 100), new(7, 120), new(20, 140), new(21, 200)];

		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples));

		Zones(scalars).ShouldBe([7, 13, 1, 0, 0]);
	}

	[Fact]
	public void ZonesShouldSkipAGapOverFiveMinutes()
	{
		FitSample[] samples = [new(0, 100), new(301, 100), new(311, 100), new(611, 100)];

		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples));

		Zones(scalars).ShouldBe([310, 0, 0, 0, 0]);
	}

	[Fact]
	public void ZonesShouldNotHoldAHeartRateAcrossATwoMinuteTimerPause()
	{
		// Arrange
		FitSample[] samples = [new(0, 175), new(10, 175), new(20, 175), new(30, 175), new(150, 100), new(160, 100), new(170, 100)];
		(uint, Dynastream.Fit.Event, Dynastream.Fit.EventType)[] timer =
		[
			(0, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
			(30, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.StopAll),
			(150, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
			(170, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.StopAll),
		];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples, events: timer));

		// Assert
		Zones(scalars).ShouldBe([20, 0, 0, 0, 30]);
	}

	[Fact]
	public void ZonesShouldEndTheHoldAtATimerStopBetweenRecords()
	{
		// Arrange
		FitSample[] samples = [new(0, 175), new(10, 175), new(140, 100), new(150, 100)];
		(uint, Dynastream.Fit.Event, Dynastream.Fit.EventType)[] timer =
		[
			(0, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
			(15, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Stop),
			(135, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
			(150, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Stop),
		];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples, events: timer));

		// Assert
		Zones(scalars).ShouldBe([10, 0, 0, 0, 15]);
	}

	[Fact]
	public void ZonesShouldCountNothingForARecordTakenWhileTheTimerIsStopped()
	{
		// Arrange
		FitSample[] samples = [new(0, 175), new(30, 175), new(90, 175), new(150, 100), new(160, 100)];
		(uint, Dynastream.Fit.Event, Dynastream.Fit.EventType)[] timer =
		[
			(0, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
			(30, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.StopAll),
			(150, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
		];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples, events: timer));

		// Assert
		Zones(scalars).ShouldBe([10, 0, 0, 0, 30]);
	}

	[Fact]
	public void ZonesShouldCountTheRunningSecondsBeforeAPauseLongerThanFiveMinutes()
	{
		// Arrange
		FitSample[] samples = [new(0, 175), new(100, 175), new(560, 100), new(570, 100)];
		(uint, Dynastream.Fit.Event, Dynastream.Fit.EventType)[] timer =
		[
			(0, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
			(160, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.StopAll),
			(560, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
		];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples, events: timer));

		// Assert
		Zones(scalars).ShouldBe([10, 0, 0, 0, 160]);
	}

	[Fact]
	public void ZonesShouldStillSkipAHoldOverFiveMinutesWhileTheTimerRuns()
	{
		// passes-at-base: locks the 300 s cap while the timer runs
		// Arrange
		FitSample[] samples = [new(0, 100), new(301, 100), new(311, 100)];
		(uint, Dynastream.Fit.Event, Dynastream.Fit.EventType)[] timer =
		[
			(0, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
		];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples, events: timer));

		// Assert
		Zones(scalars).ShouldBe([10, 0, 0, 0, 0]);
	}

	[Fact]
	public void ZonesShouldIgnoreAStopOfAnEventOtherThanTheTimer()
	{
		// passes-at-base: locks that only timer events pause the hold
		// Arrange
		FitSample[] samples = [new(0, 175), new(10, 175), new(20, 175)];
		(uint, Dynastream.Fit.Event, Dynastream.Fit.EventType)[] timer =
		[
			(0, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
			(10, Dynastream.Fit.Event.Workout, Dynastream.Fit.EventType.Stop),
		];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples, events: timer));

		// Assert
		Zones(scalars).ShouldBe([0, 0, 0, 0, 20]);
	}

	[Fact]
	public void ZonesShouldBeNullWithoutAProfile()
	{
		var scalars = Extract(FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(11, 1, 120)), withProfile: false);

		Zones(scalars).ShouldBe([null, null, null, null, null]);
		scalars.ZoneProfileId.ShouldBeNull();
	}

	[Fact]
	public void ZonesShouldBeNullWithoutHeartRate()
	{
		var scalars = Extract(FitZipBuilder.ZipOfSamples(FitZipBuilder.Moving(4, 100, 1)));

		Zones(scalars).ShouldBe([null, null, null, null, null]);
		scalars.ZoneProfileId.ShouldBeNull();
	}

	[Fact]
	public void HrSourceShouldBeStrapWhenADeviceHasType120()
	{
		var zip = FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(3, 1, 120), deviceTypes: [4, 120]);

		Extract(zip).HrSource.ShouldBe(HrSource.Strap);
	}

	[Fact]
	public void HrSourceShouldBeOpticalWithHeartRateAndNoStrap()
	{
		var zip = FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(3, 1, 120), deviceTypes: [4]);

		Extract(zip).HrSource.ShouldBe(HrSource.Optical);
	}

	[Fact]
	public void HrSourceShouldBeUnknownWithoutHeartRate()
	{
		var zip = FitZipBuilder.ZipOfSamples(FitZipBuilder.Moving(4, 100, 1));

		Extract(zip).HrSource.ShouldBe(HrSource.Unknown);
	}

	[Fact]
	public void FastestShouldReadConstantPace()
	{
		var scalars = Extract(FitZipBuilder.ZipOfSamples(FitZipBuilder.Moving(4, 5200, 10)));

		scalars.Fastest1kS.ShouldBe(250.0m);
		scalars.Fastest5kS.ShouldBe(1250.0m);
	}

	[Fact]
	public void FastestShouldFindAFasterMiddleKilometre()
	{
		var samples = new List<FitSample>();
		uint t = 0;
		float distance = 0;
		void Leg(float speed, float meters)
		{
			for (var covered = 0f; covered < meters; covered += speed * 10)
			{
				samples.Add(new FitSample(t, null, distance));
				t += 10;
				distance += speed * 10;
			}
		}

		Leg(4, 1000);
		Leg(5, 1000);
		Leg(4, 1000);
		samples.Add(new FitSample(t, null, distance));

		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples));

		scalars.Fastest1kS.ShouldBe(200.0m);
		scalars.Fastest5kS.ShouldBeNull();
	}

	[Fact]
	public void FastestShouldInterpolateBetweenRecords()
	{
		var scalars = Extract(FitZipBuilder.ZipOfSamples(FitZipBuilder.Moving(3.5, 1100, 3)));

		scalars.Fastest1kS.ShouldBe(285.7m);
	}

	[Fact]
	public void FastestShouldIgnoreADistanceThatGoesBackwards()
	{
		var samples = FitZipBuilder.Moving(4, 2000, 10).ToList();
		samples[10] = samples[10] with { Distance = 0 };

		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples));

		scalars.Fastest1kS.ShouldBe(250.0m);
	}

	[Fact]
	public void FastestShouldBeNullWhenTheDistanceIsNeverReached()
	{
		var scalars = Extract(FitZipBuilder.ZipOfSamples(FitZipBuilder.Moving(4, 900, 10)));

		scalars.Fastest1kS.ShouldBeNull();
		scalars.Fastest5kS.ShouldBeNull();
	}

	[Fact]
	public void DecouplingShouldCompareTheHalvesByPower()
	{
		var zip = FitZipBuilder.ZipOfSamples(TwoHalves(i => new FitSample((uint)i, i < 100 ? 100 : 125, null, null, 200)));

		Extract(zip).DecouplingPercent.ShouldBe(20.00m);
	}

	[Fact]
	public void DecouplingShouldSkipRecordsWithoutAHeartRateReading()
	{
		var zip = FitZipBuilder.ZipOfSamples(TwoHalves(i => new FitSample((uint)i, i % 10 == 0 ? 0 : i < 100 ? 100 : 125, null, null, 200)));

		Extract(zip).DecouplingPercent.ShouldBe(20.00m);
	}

	[Fact]
	public void DecouplingShouldFallBackToSpeedWithoutPower()
	{
		var zip = FitZipBuilder.ZipOfSamples(TwoHalves(i => new FitSample((uint)i, i < 100 ? 100 : 125, null, 3)));

		Extract(zip).DecouplingPercent.ShouldBe(20.00m);
	}

	[Fact]
	public void DecouplingShouldFallBackToSpeedWhenFewerThanOneHundredRecordsHavePower()
	{
		var zip = FitZipBuilder.ZipOfSamples(TwoHalves(i => new FitSample((uint)i, i < 100 ? 100 : 125, null, 3, i < 10 ? 200 : null)));

		Extract(zip).DecouplingPercent.ShouldBe(20.00m);
	}

	[Fact]
	public void DecouplingShouldFallBackToSpeedWhenThePowerRecordsHaveNoHeartRate()
	{
		var points = Points(200, i => new FitPoint((uint)i, i % 2 == 0 ? 0 : i < 100 ? 100 : 125, null, 3, i % 2 == 0 ? 200 : null));

		AerobicDecoupling.Compute(points).ShouldBe(20.00m);
	}

	// passes-at-base: locks the power path when enough records carry both power and heart rate
	[Fact]
	public void DecouplingShouldStillUsePowerWhenEnoughRecordsCarryPowerAndHeartRate()
	{
		var points = Points(250, i => new FitPoint((uint)i, i < 75 ? 100 : 125, null, i < 75 ? 3 : 6, i < 150 ? 200 : null));

		AerobicDecoupling.Compute(points).ShouldBe(20.00m);
	}

	// passes-at-base: locks the null result when neither power nor speed has one hundred records
	[Fact]
	public void DecouplingShouldBeNullWhenFewerThanOneHundredRecordsHaveEitherOutput()
	{
		var points = Points(150, i => new FitPoint((uint)i, i < 75 ? 100 : 125, null, i < 90 ? 3 : null, i >= 90 ? 200 : null));

		AerobicDecoupling.Compute(points).ShouldBeNull();
	}

	[Fact]
	public void DecouplingShouldPreferEnhancedSpeedOverPlainSpeed()
	{
		var zip = FitZipBuilder.ZipOfSamples(TwoHalves(i => new FitSample((uint)i, i < 100 ? 100 : 125, null, 3, null, i < 100 ? 3 : 6)));

		Extract(zip).DecouplingPercent.ShouldBe(20.00m);
	}

	[Fact]
	public void DecouplingShouldUsePlainSpeedWhenThereIsNoEnhancedSpeed()
	{
		var zip = FitZipBuilder.ZipOfSamples(TwoHalves(i => new FitSample((uint)i, i < 100 ? 100 : 125, PlainSpeed: 3)));

		Extract(zip).DecouplingPercent.ShouldBe(20.00m);
	}

	// Probabilistic: before the reader warmed the SDK's lazy static message dictionary this failed about 1 in 100 runs under 24 concurrent test processes.
	[Fact]
	public async Task ExtractionsShouldNotInfluenceEachOtherWhileRealFilesDecode()
	{
		var sample = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Samples", "90000000010.zip"), TestContext.Current.CancellationToken);
		using var stop = new CancellationTokenSource();
		var noise = Enumerable.Range(0, 4).Select(_ => Task.Run(() => ExtractUntilCancelled(sample, stop.Token), TestContext.Current.CancellationToken)).ToArray();

		var results = Enumerable.Range(0, 300).Select(n => Extract(FitZipBuilder.ZipOfSamples(n % 2 == 0 ? PlainSamples() : EnhancedSamples())).DecouplingPercent).ToList();

		await stop.CancelAsync();
		await Task.WhenAll(noise);
		results.ShouldAllBe(r => r == 20.00m);
	}

	[Fact]
	public void DecouplingShouldBeNullBelowOneHundredSamples()
	{
		var zip = FitZipBuilder.ZipOfSamples(Enumerable.Range(0, 99).Select(i => new FitSample((uint)i, i < 50 ? 100 : 125, null, null, 200)));

		Extract(zip).DecouplingPercent.ShouldBeNull();
	}

	[Fact]
	public void SessionShouldGiveAverageHeartRatePowerAndWattsPerBeat()
	{
		var zip = FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(3, 1, 120), sessions: [(125, 250)]);

		var scalars = Extract(zip);

		scalars.AvgHrBpm.ShouldBe(125);
		scalars.AvgPowerW.ShouldBe(250);
		scalars.WPerBpm.ShouldBe(2.00m);
	}

	[Fact]
	public void SessionShouldLeaveWattsPerBeatNullWhenThePowerIsZero()
	{
		var zip = FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(3, 1, 120), sessions: [(125, 0)]);

		var scalars = Extract(zip);

		scalars.AvgHrBpm.ShouldBe(125);
		scalars.AvgPowerW.ShouldBe(0);
		scalars.WPerBpm.ShouldBeNull();
	}

	[Fact]
	public void SessionShouldBeIgnoredWhenThereAreTwo()
	{
		var zip = FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(3, 1, 120), sessions: [(125, 250), (130, 260)]);

		var scalars = Extract(zip);

		scalars.AvgHrBpm.ShouldBeNull();
		scalars.AvgPowerW.ShouldBeNull();
		scalars.WPerBpm.ShouldBeNull();
	}

	[Fact]
	public void ExtractShouldReturnNullForAZipWithoutFit()
	{
		FitScalarExtractor.Extract(FitZipBuilder.GpxZip(), Profile, 162, 390).ShouldBeNull();
	}

	[Fact]
	public void ExtractShouldRejectTwoFitMembers()
	{
		var fit = FitZipBuilder.Fit(FitZipBuilder.Steady(3, 1, 120));
		var zip = FitZipBuilder.Zip(("a.fit", fit), ("B.FIT", fit));

		Should.Throw<FitDecodeException>(() => FitScalarExtractor.Extract(zip, Profile, 162, 390));
	}

	[Fact]
	public void ExtractShouldRejectBytesThatAreNotAZip()
	{
		Should.Throw<FitDecodeException>(() => FitScalarExtractor.Extract([1, 2, 3, 4], Profile, 162, 390));
	}

	[Fact]
	public void ExtractShouldWrapADecoderErrorAfterAValidCrc()
	{
		// A data message for a local message type that was never defined passes the integrity check and fails in the decoder.
		byte[] body = [0x00, 0x01, 0x02, 0x03, 0x04];
		var fit = new List<byte> { 12, 0x20, 0x00, 0x00, (byte)body.Length, 0, 0, 0, (byte)'.', (byte)'F', (byte)'I', (byte)'T' };
		fit.AddRange(body);
		ushort crc = 0;
		foreach (var value in fit)
		{
			crc = Dynastream.Fit.CRC.Get16(crc, value);
		}

		fit.Add((byte)(crc & 0xFF));
		fit.Add((byte)(crc >> 8));

		Should.Throw<FitDecodeException>(() => FitScalarExtractor.Extract(FitZipBuilder.ZipOfFit([.. fit]), Profile, 162, 390));
	}

	[Fact]
	public void ExtractShouldRejectAFitWithAFlippedCrcByte()
	{
		var fit = FitZipBuilder.Fit(FitZipBuilder.Steady(5, 1, 120));
		fit[^1] ^= 0xFF;

		Should.Throw<FitDecodeException>(() => FitScalarExtractor.Extract(FitZipBuilder.ZipOfFit(fit), Profile, 162, 390));
	}

	[Fact]
	public void CadenceLockShouldTreatALockRecordLikeAMissingHeartRateAndCountItsHold()
	{
		// Arrange: a Z2 sample, 60 s of cadence lock (high HR at a slow pace), then the Z2 sample again.
		FitSample[] samples = [new(0, 120, 0, 3), new(60, 180, 180, 1.5f), new(120, 120, 360, 3)];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples));

		// Assert
		Zones(scalars).ShouldBe([0, 60, 0, 0, 0]);
		scalars.CadenceLockExcludedS.ShouldBe(60);
	}

	[Fact]
	public void CadenceLockShouldEndTheExcludedHoldAtATimerStop()
	{
		// Arrange
		FitSample[] samples = [new(0, 180, 0, 1.5f), new(40, 180, 60, 1.5f), new(100, 120, 180, 3), new(140, 120, 300, 3)];
		(uint, Dynastream.Fit.Event, Dynastream.Fit.EventType)[] timer =
		[
			(0, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
			(40, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Stop),
			(100, Dynastream.Fit.Event.Timer, Dynastream.Fit.EventType.Start),
		];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples, events: timer));

		// Assert
		scalars.CadenceLockExcludedS.ShouldBe(40);
		Zones(scalars).ShouldBe([0, 40, 0, 0, 0]);
	}

	[Fact]
	public void CadenceLockShouldNeverCountAStoppedRunner()
	{
		// Arrange: GPS drift at a light keeps a high heart rate at no speed; below 1 m/s is never cadence lock.
		FitSample[] samples = [new(0, 200, 0, 0), new(60, 200, 0, 0), new(120, 200, 0, 0)];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples));

		// Assert
		Zones(scalars).ShouldBe([0, 0, 0, 0, 120]);
		scalars.CadenceLockExcludedS.ShouldBe(0);
	}

	[Fact]
	public void CadenceLockShouldNeverCountASampleBelowOneMetrePerSecond()
	{
		// Arrange
		FitSample[] samples = [new(0, 200, 0, 0.9f), new(60, 200, 0, 0.9f), new(120, 120, 108, 3)];

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples));

		// Assert
		scalars.CadenceLockExcludedS.ShouldBe(0);
		Zones(scalars).ShouldBe([0, 0, 0, 0, 120]);
	}

	[Fact]
	public void CadenceLockShouldUseTheConfiguredThresholds()
	{
		// Arrange: HR 163 at 2 m/s (500 s/km) locks at the defaults but not under a 170 bpm floor and a 600 s/km pace.
		FitSample[] samples = [new(0, 163, 0, 2), new(60, 163, 120, 2), new(120, 120, 240, 3)];

		// Act
		var locked = FitScalarExtractor.Extract(FitZipBuilder.ZipOfSamples(samples), Profile, 162, 390).ShouldNotBeNull();
		var relaxedHr = FitScalarExtractor.Extract(FitZipBuilder.ZipOfSamples(samples), Profile, 170, 390).ShouldNotBeNull();
		var relaxedPace = FitScalarExtractor.Extract(FitZipBuilder.ZipOfSamples(samples), Profile, 162, 600).ShouldNotBeNull();

		// Assert
		locked.CadenceLockExcludedS.ShouldBe(120);
		relaxedHr.CadenceLockExcludedS.ShouldBe(0);
		relaxedPace.CadenceLockExcludedS.ShouldBe(0);
	}

	[Fact]
	public void CadenceLockShouldExcludeLockRecordsFromDecoupling()
	{
		// Arrange: 90 power-backed records and 110 locked ones: the locked records drop below the decoupling minimum.
		var samples = Enumerable.Range(0, 200).Select(i => i < 90 ? new FitSample((uint)i, 120, null, null, 200) : new FitSample((uint)i, 180, null, 1.5f, 200)).ToList();

		// Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(samples));

		// Assert
		scalars.DecouplingPercent.ShouldBeNull();
		scalars.CadenceLockExcludedS.ShouldBe(109);
	}

	[Fact]
	public void IsTreadmillShouldComeFromTheSessionSubSport()
	{
		// Arrange
		var zip = FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(3, 1, 120), sessions: [(125, 250)], sessionSubSport: Dynastream.Fit.SubSport.Treadmill);

		// Act
		var scalars = Extract(zip);

		// Assert
		scalars.IsTreadmill.ShouldBeTrue();
	}

	[Fact]
	public void IsTreadmillShouldBeFalseWithoutTheSubSport()
	{
		// Arrange / Act
		var scalars = Extract(FitZipBuilder.ZipOfSamples(FitZipBuilder.Steady(3, 1, 120), sessions: [(125, 250)]));

		// Assert
		scalars.IsTreadmill.ShouldBeFalse();
	}

	[Fact]
	public void CadenceLockShouldNotFilterATreadmillRun()
	{
		// Arrange: the same samples as the lock test, on a treadmill session: no pace is ever cadence lock there.
		FitSample[] samples = [new(0, 120, 0, 3), new(60, 180, 180, 1.5f), new(120, 120, 360, 3)];
		var zip = FitZipBuilder.ZipOfSamples(samples, sessions: [(125, null)], sessionSubSport: Dynastream.Fit.SubSport.Treadmill);

		// Act
		var scalars = Extract(zip);

		// Assert
		Zones(scalars).ShouldBe([0, 60, 0, 0, 60]);
		scalars.CadenceLockExcludedS.ShouldBeNull();
	}

	private static FitActivityScalars Extract(byte[] zip, bool withProfile = true) =>
		FitScalarExtractor.Extract(zip, withProfile ? Profile : null, 162, 390).ShouldNotBeNull();

	private static int?[] Zones(FitActivityScalars s) => [s.Z1S, s.Z2S, s.Z3S, s.Z4S, s.Z5S];

	private static void ExtractUntilCancelled(byte[] zip, CancellationToken token)
	{
		while (!token.IsCancellationRequested)
		{
			FitScalarExtractor.Extract(zip, Profile, 162, 390);
		}
	}

	private static IEnumerable<FitSample> PlainSamples() => TwoHalves(i => new FitSample((uint)i, i < 100 ? 100 : 125, PlainSpeed: 3));

	private static IEnumerable<FitSample> EnhancedSamples() => TwoHalves(i => new FitSample((uint)i, i < 100 ? 100 : 125, null, 3, null, i < 100 ? 3 : 6));

	private static List<FitPoint> Points(int count, Func<int, FitPoint> point) => [.. Enumerable.Range(0, count).Select(point)];

	private static IEnumerable<FitSample> TwoHalves(Func<int, FitSample> sample) => Enumerable.Range(0, 200).Select(sample);
}
