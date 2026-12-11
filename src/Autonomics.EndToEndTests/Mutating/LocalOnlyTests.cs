namespace Autonomics.EndToEndTests.Mutating;

/// <summary>The gate that keeps rewriting tests off production: fail-closed on anything but <c>1</c>.</summary>
public sealed class LocalOnlyTests
{
	[Theory]
	[InlineData(null, false)]
	[InlineData("", false)]
	[InlineData("0", false)]
	[InlineData("true", false)]
	[InlineData("1", true)]
	public void GateShouldOpenOnlyForOne(string? value, bool expected)
	{
		LocalOnly.IsEnabled(value).ShouldBe(expected);
	}
}
