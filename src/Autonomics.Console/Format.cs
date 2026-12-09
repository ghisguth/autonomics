using System;
using System.Text.RegularExpressions;

namespace Autonomics.Console;

public static class Format
{
	public static string Count(long count) => count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

	public static string Bytes(long bytes)
	{
		string[] sizes = ["B", "KB", "MB", "GB", "TB"];
		double len = bytes;
		var order = 0;
		while (len >= 1024 && order < sizes.Length - 1)
		{
			order++;
			len /= 1024;
		}

		return $"{len:0.##} {sizes[order]}";
	}

	public static string Duration(TimeSpan duration)
	{
		if (duration.TotalHours >= 1)
		{
			return $"{(int)duration.TotalHours:00}:{duration.Minutes:00}:{duration.Seconds:00}";
		}

		return $"{duration.Minutes:00}:{duration.Seconds:00}";
	}

	public static string Rate(double rate)
	{
		// Fixed width per magnitude so the progress line does not jump as the value changes.
		if (rate < 1.0)
		{
			return rate.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
		}

		if (rate < 10.0)
		{
			return rate.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
		}

		if (rate < 100.0)
		{
			return rate.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
		}

		if (rate < 1000.0)
		{
			return rate.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
		}

		return rate.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
	}

	public static string Delta(long delta, int width = 0)
	{
		var text = delta > 0 ? $"+{Count(delta)}" : Count(delta);
		if (width != 0)
		{
			text = string.Format(System.Globalization.CultureInfo.InvariantCulture, $"{{0,{width}}}", text);
		}

		if (delta > 0)
		{
			return $"{AnsiColor.BrightGreen}{text}{AnsiColor.Reset}";
		}

		if (delta < 0)
		{
			return $"{AnsiColor.BrightRed}{text}{AnsiColor.Reset}";
		}

		return $"{AnsiColor.Dim}{text}{AnsiColor.Reset}";
	}

	public static string RedactConnectionString(string connectionString)
	{
		if (string.IsNullOrEmpty(connectionString))
		{
			return connectionString;
		}

		return Regex.Replace(
			connectionString,
			@"([Pp]assword|[Pp]wd)\s*=\s*[^;]+",
			"$1=********",
			RegexOptions.Compiled);
	}

	/// <summary>
	/// Formats a visual progress bar with partial Unicode block characters (tqdm-style).
	/// Example: "|████████████████████▏                                  |"
	/// </summary>
	public static string ProgressBar(long current, long total, int width = 20)
	{
		var pct = total > 0 ? (double)current / total : 1.0;
		return ProgressBar(pct, width);
	}

	/// <summary>
	/// Formats a visual progress bar with partial Unicode block characters (tqdm-style).
	/// </summary>
	public static string ProgressBar(double percentage, int width = 20)
	{
		if (width < 1)
		{
			width = 1;
		}

		var clampedPct = Math.Clamp(percentage, 0.0, 1.0);
		var totalSubBlocks = (int)Math.Round(clampedPct * width * 8);
		var fullBlocks = totalSubBlocks / 8;
		var remainder = totalSubBlocks % 8;

		string[] partialBlocks = [string.Empty, "▏", "▎", "▍", "▌", "▋", "▊", "▉"];

		var partialChar = remainder > 0 ? partialBlocks[remainder] : string.Empty;
		var emptyBlocks = width - fullBlocks - (remainder > 0 ? 1 : 0);
		if (emptyBlocks < 0)
		{
			emptyBlocks = 0;
		}

		return $"|{new string('█', fullBlocks)}{partialChar}{new string(' ', emptyBlocks)}|";
	}

	/// <summary>
	/// Formats timing and rate details in tqdm format: "[00:18&lt;01:39, 1.49s/it]" or "[00:18&lt;01:39, 23.4it/s]".
	/// </summary>
	public static string TqdmStats(TimeSpan elapsed, TimeSpan eta, double itemsPerSecond, string unit = "it")
	{
		var elapsedStr = Duration(elapsed);
		var etaStr = Duration(eta);

		string rateStr;
		if (itemsPerSecond <= 0)
		{
			rateStr = $"?{unit}/s";
		}
		else if (itemsPerSecond < 1.0)
		{
			var secondsPerItem = 1.0 / itemsPerSecond;
			rateStr = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{secondsPerItem:0.##}s/{unit}");
		}
		else
		{
			rateStr = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Rate(itemsPerSecond)}{unit}/s");
		}

		return $"[{elapsedStr}<{etaStr}, {rateStr}]";
	}
}
