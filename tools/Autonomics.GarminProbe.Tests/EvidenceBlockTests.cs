using Autonomics.GarminProbe.Hosting;
using Autonomics.GarminProbe.Protocol;

using Shouldly;

using Xunit;

namespace Autonomics.GarminProbe.Tests;

public sealed class EvidenceBlockTests
{
	[Fact]
	public void AStepLineShouldReplaceUnsafeFreeTextWithOtherAndDropAnUnsafeResult()
	{
		// Arrange
		var block = new EvidenceBlock();
		var step = new StepResult("api-get", StepOutcome.Blocked, 403, BodyKind.Html, null, "bad;value\"x", "chal\nlenge", 12, "it's a title");

		// Act
		block.AddStep(step);

		// Assert
		block.Lines.ShouldBe(["step=api-get status=403 body=html result=- server=other cf-mitigated=other ms=12 title='it?s a title'"]);
	}

	[Fact]
	public void ADiLineShouldReplaceUnsafeKeyNamesAndClientIds()
	{
		// Arrange
		var block = new EvidenceBlock();
		var step = new StepResult("di-exchange", StepOutcome.Success, 200, BodyKind.Json, null, null, null, 1, null);
		var reply = new DiReply(step, null, "client;id", 2, ["access_token", "dev@example.com\n"], "3600", "opaque", false);

		// Act
		block.AddDi(reply);

		// Assert
		block.Lines.ShouldBe(["step=di-exchange status=200 body=json result=- server=- cf-mitigated=- ms=1 client=other tried=2 keys=access_token,other access-lifetime-s=3600 refresh-lifetime-s=opaque new-refresh=no"]);
	}
}
