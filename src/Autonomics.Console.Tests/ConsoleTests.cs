using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Console.Tests;

public class ConsoleTests
{
	[Fact]
	public void FormatCountFormatsProperly()
	{
		Format.Count(5264).ShouldBe("5,264");
	}

	[Fact]
	public void FormatBytesFormatsProperly()
	{
		Format.Bytes(1024).ShouldBe("1 KB");
		Format.Bytes(1536).ShouldBe("1.5 KB");
		Format.Bytes(1024 * 1024).ShouldBe("1 MB");
	}

	[Fact]
	public void FormatDurationFormatsProperly()
	{
		Format.Duration(TimeSpan.FromSeconds(42)).ShouldBe("00:42");
		Format.Duration(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(3)).ShouldBe("05:03");
		Format.Duration(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(3)).ShouldBe("02:05:03");
	}

	[Fact]
	public void FormatRateFormatsProperly()
	{
		Format.Rate(0.0042).ShouldBe("0.004");
		Format.Rate(0.5).ShouldBe("0.500");
		Format.Rate(1.234).ShouldBe("1.23");
		Format.Rate(9.876).ShouldBe("9.88");
		Format.Rate(12.34).ShouldBe("12.3");
		Format.Rate(99.99).ShouldBe("100.0");
		Format.Rate(118.5).ShouldBe("119");
		Format.Rate(118.0).ShouldBe("118");
		Format.Rate(999.4).ShouldBe("999");
		Format.Rate(1234.4).ShouldBe("1,234");
		Format.Rate(1234.6).ShouldBe("1,235");
		Format.Rate(10000.0).ShouldBe("10,000");
	}

	[Fact]
	public void FormatDeltaFormatsProperly()
	{
		Format.Delta(0).ShouldBe($"{AnsiColor.Dim}0{AnsiColor.Reset}");
		Format.Delta(5).ShouldBe($"{AnsiColor.BrightGreen}+5{AnsiColor.Reset}");
		Format.Delta(-8).ShouldBe($"{AnsiColor.BrightRed}-8{AnsiColor.Reset}");

		Format.Delta(0, -8).ShouldBe($"{AnsiColor.Dim}0       {AnsiColor.Reset}");
		Format.Delta(5, -8).ShouldBe($"{AnsiColor.BrightGreen}+5      {AnsiColor.Reset}");
		Format.Delta(-8, -8).ShouldBe($"{AnsiColor.BrightRed}-8      {AnsiColor.Reset}");
	}

	[Fact]
	public void FormatRedactConnectionStringRedactsPassword()
	{
		var connectionString = "Host=127.0.0.1;Port=1;Database=x;Username=y;Password=z";
		var redacted = Format.RedactConnectionString(connectionString);
		redacted.ShouldBe("Host=127.0.0.1;Port=1;Database=x;Username=y;Password=********");

		var connectionString2 = "Host=localhost;pwd=secret;Database=db";
		var redacted2 = Format.RedactConnectionString(connectionString2);
		redacted2.ShouldBe("Host=localhost;pwd=********;Database=db");
	}

	[Fact]
	public void FormatProgressBarFormatsProperly()
	{
		Format.ProgressBar(0, 100, 10).ShouldBe("|          |");
		Format.ProgressBar(1.0, 10).ShouldBe("|██████████|");
		Format.ProgressBar(0.42, 10).ShouldBe("|████▎     |");
	}

	[Fact]
	public void FormatTqdmStatsFormatsProperly()
	{
		Format.TqdmStats(TimeSpan.FromSeconds(18), TimeSpan.FromSeconds(99), 1.0 / 1.49, "sample")
			.ShouldBe("[00:18<01:39, 1.49s/sample]");
		Format.TqdmStats(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(12), 23.4, "it")
			.ShouldBe("[00:05<00:12, 23.4it/s]");
	}

	[Fact]
	public void ProgressScopeFormatsOutputProperly()
	{
		using var writer = new StringWriter();
		var timeProvider = new FakeTimeProvider();
		using var animation = new ProgressAnimation(writer, intervalMs: 80, isTty: false);
		var richConsole = Substitute.For<IRichConsole>();
		richConsole.IsTty.Returns(false);
		using var scope = new ProgressScope(richConsole, animation, "Test", 5264, timeProvider);

		scope.Advance(1);
		timeProvider.Advance(TimeSpan.FromSeconds(1));
		scope.Advance(100);

		scope.Dispose();

		var output = writer.ToString();
		output.ShouldContain("[0000/5264]");
		output.ShouldContain("[0101/5264]");
	}

	[Fact]
	public void ProgressScopeThrottlesNonTtyOutputVolumeCap()
	{
		using var writer = new StringWriter();
		var timeProvider = new FakeTimeProvider();
		using var animation = new ProgressAnimation(writer, intervalMs: 80, isTty: false);
		var richConsole = Substitute.For<IRichConsole>();
		richConsole.IsTty.Returns(false);

		using var scope = new ProgressScope(richConsole, animation, "Test", 5264, timeProvider);

		for (var i = 1; i <= 5264; i++)
		{
			timeProvider.Advance(TimeSpan.FromSeconds(0.01));
			scope.Advance(1);
		}

		scope.Dispose();

		var output = writer.ToString();
		var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

		lines.Length.ShouldBeLessThanOrEqualTo(25);
		output.ShouldContain("[5264/5264]");
	}

	[Fact]
	public void ProgressScopeZeroPadsCounterToDigitWidthOfTotal()
	{
		using var writer = new StringWriter();
		var timeProvider = new FakeTimeProvider();
		using var animation = new ProgressAnimation(writer, intervalMs: 80, isTty: false);
		var richConsole = Substitute.For<IRichConsole>();
		richConsole.IsTty.Returns(false);
		using var scope = new ProgressScope(richConsole, animation, "Test", 5264, timeProvider);

		// Advance past the initial report so we get a second line
		timeProvider.Advance(TimeSpan.FromSeconds(6));
		scope.Advance(234);
		scope.Dispose();

		var output = writer.ToString();

		// 234 must be zero-padded to 4 digits to match width of 5264
		output.ShouldContain("[0234/5264]");

		// initial line must show 0000
		output.ShouldContain("[0000/5264]");
	}

	[Fact]
	public void ProgressScopeOmitsEtaBeforeSampleFloor()
	{
		using var writer = new StringWriter();
		var timeProvider = new FakeTimeProvider();
		using var animation = new ProgressAnimation(writer, intervalMs: 80, isTty: false);
		var richConsole = Substitute.For<IRichConsole>();
		richConsole.IsTty.Returns(false);
		using var scope = new ProgressScope(richConsole, animation, "Test", 5264, timeProvider);

		// Only 1 s elapsed and only 1% done — below both 2% and 2 s thresholds
		timeProvider.Advance(TimeSpan.FromSeconds(1));
		scope.Advance(52); // ~1% of 5264
		scope.Dispose();

		var output = writer.ToString();
		output.ShouldNotContain("eta");
	}

	[Fact]
	public void ProgressScopeCompleteEmitsExactlyOneFinalHundredPercentLine()
	{
		using var writer = new StringWriter();
		var timeProvider = new FakeTimeProvider();
		using var animation = new ProgressAnimation(writer, intervalMs: 80, isTty: false);
		var richConsole = Substitute.For<IRichConsole>();
		richConsole.IsTty.Returns(false);
		using var scope = new ProgressScope(richConsole, animation, "Test", 5264, timeProvider);

		scope.Advance(5264);
		scope.Complete(null);

		var output = writer.ToString();
		var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		var hundredPctLines = lines.Count(l => l.Contains("100%", StringComparison.Ordinal));
		hundredPctLines.ShouldBe(1);
		lines.Last(l => l.Contains('%', StringComparison.Ordinal)).ShouldContain("100%");
	}

	[Fact]
	public void RichConsoleStartProgressNonTtyEmitsInitialLineWithoutDuplicateLabel()
	{
		using var writer = new StringWriter();
		var richConsole = new RichConsole(writer);

		// Non-TTY StartProgress should output the 0% progress line without a duplicate bare label line
		using var scope = richConsole.StartProgress("Scoring", 10);
		scope.Complete(null);

		var output = writer.ToString();
		var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

		// First line must be the 0% progress bar, not a bare "Scoring" line
		lines[0].ShouldStartWith("Scoring:   0%|");
		lines[0].ShouldContain("[00/10]");
	}

	[Fact]
	public void ProgressScopeThrottlesByTimeWhenProgressUnderFivePercent()
	{
		using var writer = new StringWriter();
		var timeProvider = new FakeTimeProvider();
		using var animation = new ProgressAnimation(writer, intervalMs: 80, isTty: false);
		var richConsole = Substitute.For<IRichConsole>();
		richConsole.IsTty.Returns(false);

		using var scope = new ProgressScope(richConsole, animation, "Processing", 1000, timeProvider);

		// 1 item is 0.1% progress (< 5%). Advancing with < 120s should NOT emit a line.
		timeProvider.Advance(TimeSpan.FromSeconds(60));
		scope.Advance(1);

		var outputAfter60s = writer.ToString();
		var linesAfter60s = outputAfter60s.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		linesAfter60s.Length.ShouldBe(1); // Only initial 0% line

		// Advancing another 60s makes total elapsed 120s. Next advance should emit a line.
		timeProvider.Advance(TimeSpan.FromSeconds(60));
		scope.Advance(1);

		var outputAfter120s = writer.ToString();
		var linesAfter120s = outputAfter120s.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		linesAfter120s.Length.ShouldBe(2);
		linesAfter120s[1].ShouldContain("[0002/1000]");
	}

	[Fact]
	public void ProgressScopeConcurrentAdvanceIsThreadSafe()
	{
		using var writer = new StringWriter();
		var timeProvider = new FakeTimeProvider();
		using var animation = new ProgressAnimation(writer, intervalMs: 80, isTty: false);
		var richConsole = Substitute.For<IRichConsole>();
		richConsole.IsTty.Returns(false);

		const int total = 200;
		using (var scope = new ProgressScope(richConsole, animation, "ParallelTask", total, timeProvider))
		{
			Parallel.For(0, total, new ParallelOptions { MaxDegreeOfParallelism = 8 }, _ =>
			{
				scope.Advance(1);
			});
		}

		var output = writer.ToString();
		var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

		// Should have throttled output (5% of 200 is 10 items -> at most ~22 lines)
		lines.Length.ShouldBeLessThanOrEqualTo(25);
		lines.Last().ShouldContain("[200/200]");
	}

	[Fact]
	public void ProgressAnimationStopEmitsFinalMessageInNonTty()
	{
		using var writer = new StringWriter();
		using var animation = new ProgressAnimation(writer, intervalMs: 80, isTty: false);

		animation.Start("Initial task");
		animation.Stop("Task completed successfully.");

		var output = writer.ToString();
		output.ShouldContain("Initial task");
		output.ShouldContain("Task completed successfully.");
	}
}
