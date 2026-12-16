using Autonomics.Garmin.Fit;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

// A class of its own on purpose: xUnit runs classes in parallel, and the M3.34 regression (SDK template
// poisoning across parallel file-based tests) only shows when these two run at the same time; folded into one
// class they would run sequentially and the guard would stop guarding.
public sealed class DecouplingFileBasedTenPowerTests
{
	// passes-at-base: M3.34 fixes the test builder FitZipBuilder, which the batch-base verdict copies in, so this passes there; without the fix this file decodes power as 65535 - the red proof is the falsifier's revert experiment.
	[Fact]
	public void DecouplingFileBasedTenPowerRecordsShouldFallBackToSpeed()
	{
		var zip = FitZipBuilder.ZipOfSamples(Enumerable.Range(0, 200).Select(i => new FitSample((uint)i, i < 100 ? 100 : 125, null, i < 100 ? 3 : 6, i < 10 ? 200 : null)));

		var content = FitReader.Read(zip).ShouldNotBeNull();
		content.Points[5].Power.ShouldBe(200);
		content.Points[150].Power.ShouldBeNull();
		AerobicDecoupling.Compute(content.Points).ShouldBe(-60.00m);
	}
}
