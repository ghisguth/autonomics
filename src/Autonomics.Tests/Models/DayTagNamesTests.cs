using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Models;

public sealed class DayTagNamesTests
{
	[Fact]
	public void MustListOnlyMessageShouldListTheSixDayTagWireNames()
	{
		DayTagNames.MustListOnlyMessage.ShouldBe("Must list only illness, travel, alcohol, injury, race or fast.");
	}
}
