using System.Text;

using Autonomics.Seeder.Seeding;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.Tests;

public sealed class CanonicalJsonTests
{
	[Fact]
	public void ToBytesShouldIndentNestedContainersWithFourSpacesAndKeepKeyOrder()
	{
		// Arrange
		const string json = """{"b":{"x":[1,2]},"a":"v"}""";

		// Act
		var text = Text(json);

		// Assert
		text.ShouldBe("{\n    \"b\": {\n        \"x\": [\n            1,\n            2\n        ]\n    },\n    \"a\": \"v\"\n}\n");
	}

	[Theory]
	[InlineData("{}", "{}\n")]
	[InlineData("[]", "[]\n")]
	[InlineData("""{"o":{},"l":[]}""", "{\n    \"o\": {},\n    \"l\": []\n}\n")]
	[InlineData("[1,[],{}]", "[\n    1,\n    [],\n    {}\n]\n")]
	public void ToBytesShouldWriteEmptyContainersOnOneLine(string json, string expected) => Text(json).ShouldBe(expected);

	[Fact]
	public void ToBytesShouldKeepTheTextOfEveryNumber()
	{
		// Arrange
		const string json = """[1.50,1e2,-0,0.1,123456789012345678,0.30000000000000004]""";

		// Act
		var text = Text(json);

		// Assert
		text.ShouldBe("[\n    1.50,\n    1e2,\n    -0,\n    0.1,\n    123456789012345678,\n    0.30000000000000004\n]\n");
	}

	[Fact]
	public void ToBytesShouldEscapeOnlyWhatJsonRequiresAndSurrogatePairs()
	{
		// Arrange: quote, tab, a control character, é, markup characters and an emoji (a surrogate pair).
		const string json = "{\"s\":\"\\\"q\\\" \\t \\u0001 é <a href='x'>&</a> \\u00a0 \\ud83d\\ude00\"}";

		// Act
		var text = Text(json);

		// Assert
		text.ShouldBe("{\n    \"s\": \"\\\"q\\\" \\t \\u0001 é <a href='x'>&</a> \\u00A0 \\uD83D\\uDE00\"\n}\n");
	}

	[Fact]
	public void ToBytesShouldWriteUtf8WithoutPreambleAndExactlyOneTrailingLineFeed()
	{
		// Act
		var bytes = CanonicalJson.ToBytes("""{"k":"é"}""");

		// Assert
		bytes.Take(3).ShouldNotBe([0xEF, 0xBB, 0xBF]);
		bytes.ShouldBe(Encoding.UTF8.GetBytes("{\n    \"k\": \"é\"\n}\n"));
		bytes.ShouldNotContain((byte)'\r');
	}

	[Fact]
	public void ToBytesShouldBeAFixedPointOnItsOwnOutput()
	{
		// Arrange
		var first = CanonicalJson.ToBytes("""{"z":[1.50,{"a":null,"b":true}],"y":"é"}""");

		// Act
		var second = CanonicalJson.ToBytes(Encoding.UTF8.GetString(first));

		// Assert
		second.ShouldBe(first);
	}

	private static string Text(string json) => Encoding.UTF8.GetString(CanonicalJson.ToBytes(json));
}
