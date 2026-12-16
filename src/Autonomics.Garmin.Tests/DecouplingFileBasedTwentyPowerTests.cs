using Autonomics.Garmin.Fit;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

// A class of its own on purpose: xUnit runs classes in parallel, and the M3.34 regression (SDK template
// poisoning across parallel file-based tests) only shows when these two run at the same time; folded into one
// class they would run sequentially and the guard would stop guarding.
public sealed class DecouplingFileBasedTwentyPowerTests
{
	// passes-at-base: M3.34 fixes the test builder FitZipBuilder, which the batch-base verdict copies in, so this passes there; without the fix this file decodes power as 65535 - the red proof is the falsifier's revert experiment.
	[Fact]
	public void DecouplingFileBasedTwentyPowerRecordsShouldFallBackToSpeed()
	{
		var zip = FitZipBuilder.ZipOfSamples(Enumerable.Range(0, 200).Select(i => new FitSample((uint)i, i < 100 ? 110 : 140, null, i < 100 ? 4 : 8, i < 20 ? 300 : null)));

		var content = FitReader.Read(zip).ShouldNotBeNull();
		content.Points[15].Power.ShouldBe(300);
		content.Points[150].Power.ShouldBeNull();
		AerobicDecoupling.Compute(content.Points).ShouldBe(-57.14m);
	}
}
