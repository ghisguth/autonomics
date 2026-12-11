namespace Autonomics.EndToEndTests.Mutating;

/// <summary>
/// The gate for tests that write to the shared database in a way HTTP cannot undo. Only the local verify profile sets
/// <c>AUTONOMICS_E2E_LOCAL=1</c>; production runs this suite after every deploy and never sets it.
/// </summary>
internal static class LocalOnly
{
	public const string Variable = "AUTONOMICS_E2E_LOCAL";

	public static bool IsEnabled(string? value) => string.Equals(value, "1", StringComparison.Ordinal);

	public static void RequireLocal()
	{
		Assert.SkipUnless(IsEnabled(Environment.GetEnvironmentVariable(Variable)), $"{Variable}=1 is set by the local verify profile only; this test rewrites projections.");
	}
}
