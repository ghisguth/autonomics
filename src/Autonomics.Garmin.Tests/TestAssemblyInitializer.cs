using System.Runtime.CompilerServices;

using Autonomics.Garmin.Fit;

namespace Autonomics.Garmin.Tests;

internal static class TestAssemblyInitializer
{
	/// <summary>The SDK fills its static message-template dictionary lazily and unsafely: every test that touches the SDK directly (the encoder, a raw decoder) must wait for the one warm-up in the reader's static constructor.</summary>
	[ModuleInitializer]
	public static void WarmUpFitSdk() => RuntimeHelpers.RunClassConstructor(typeof(FitReader).TypeHandle);
}
