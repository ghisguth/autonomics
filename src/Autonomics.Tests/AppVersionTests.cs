using Shouldly;

using Xunit;

namespace Autonomics.Tests;

public sealed class AppVersionTests
{
	private const string Sha = "11298838547785efb76f10fda03085e74a8b6079";

	[Fact]
	public void CommitOfShouldReturnTheShaAfterThePlus()
	{
		// Act
		var commit = AppVersion.CommitOf($"1.0.0+{Sha}");

		// Assert
		commit.ShouldBe(Sha);
	}

	[Theory]
	[InlineData("1.0.0")]
	[InlineData("1.0.0+test")]
	[InlineData("1.0.0+<no value>")]
	[InlineData("1.0.0+11298838547785efb76f10fda03085e74a8b607")]
	[InlineData("1.0.0+11298838547785EFB76F10FDA03085E74A8B6079")]
	[InlineData("1.0.0+11298838547785efb76f10fda03085e74a8b60791")]
	[InlineData("")]
	public void CommitOfShouldReturnNullWithoutAFortyCharacterLowercaseHexSha(string informationalVersion)
	{
		// Act
		var commit = AppVersion.CommitOf(informationalVersion);

		// Assert
		commit.ShouldBeNull();
	}
}
