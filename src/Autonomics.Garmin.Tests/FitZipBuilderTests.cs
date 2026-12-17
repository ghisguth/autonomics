using Autonomics.Garmin.Fit;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

/// <summary>Guards on the builder itself: the synthetic FIT files it writes must decode exactly as given, session power drops included (M6.85).</summary>
public sealed class FitZipBuilderTests
{
	// passes-at-base: M6.85 fixes FitZipBuilder (a test helper) itself, which the batch-base verdict copies into BASE, so this passes there; without the fix the drop file decodes powers 250,65535 and the follow-up file extracts 65535 - the red proof is the falsifier's revert experiment.
	[Fact]
	public void SessionPowerDropMustNotPoisonTheTemplate()
	{
		var drop = FitZipBuilder.Fit(FitZipBuilder.Steady(3, 1, 120), sessions: [(125, 250), (130, null)]);
		var followUp = FitZipBuilder.Fit(FitZipBuilder.Steady(3, 1, 120), sessions: [(125, null)]);

		var dropped = FitReader.Read(FitZipBuilder.ZipOfFit(drop)).ShouldNotBeNull();
		dropped.Sessions.Select(session => session.AvgPower).ShouldBe([250, null], "the dropped power must decode as absent, never as the template's invalid 65535");

		var followUpScalars = FitScalarExtractor.Extract(FitZipBuilder.ZipOfFit(followUp), FitZipBuilder.RoundProfile, 162, 390).ShouldNotBeNull();
		followUpScalars.AvgPowerW.ShouldBeNull("a later file must not inherit a poisoned session template");
	}
}
