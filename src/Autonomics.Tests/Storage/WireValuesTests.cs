using Autonomics.Models;
using Autonomics.Storage;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Storage;

public sealed class WireValuesTests
{
	[Theory]
	[InlineData(HrZoneMethod.PercentMax, "percent_max")]
	[InlineData(HrZoneMethod.Hrr, "hrr")]
	[InlineData(HrZoneMethod.Garmin, "garmin")]
	public void HrZoneMethodShouldMapToTheTextTheMigrationAllows(HrZoneMethod method, string text)
	{
		// Arrange / Act
		var stored = WireValues.ToText(method);
		var parsed = WireValues.ParseHrZoneMethod(text);

		// Assert
		stored.ShouldBe(text);
		parsed.ShouldBe(method);
	}

	[Fact]
	public void UnknownHrZoneMethodTextShouldThrow()
	{
		// Arrange / Act / Assert
		Should.Throw<InvalidOperationException>(() => WireValues.ParseHrZoneMethod("percentMax"));
	}
}
