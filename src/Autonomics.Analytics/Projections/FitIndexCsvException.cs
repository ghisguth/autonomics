using System;

namespace Autonomics.Analytics.Projections;

/// <summary>A FitIndex CSV that cannot be read. The message names the line and column and never quotes a cell or a file name.</summary>
public sealed class FitIndexCsvException : FormatException
{
	/// <summary>Initializes a new instance of the <see cref="FitIndexCsvException"/> class.</summary>
	public FitIndexCsvException()
		: this(1, null, "The file cannot be read")
	{
	}

	/// <summary>Initializes a new instance of the <see cref="FitIndexCsvException"/> class.</summary>
	/// <param name="message">The message.</param>
	public FitIndexCsvException(string message)
		: this(1, null, message)
	{
	}

	/// <summary>Initializes a new instance of the <see cref="FitIndexCsvException"/> class.</summary>
	/// <param name="message">The message.</param>
	/// <param name="innerException">The cause.</param>
	public FitIndexCsvException(string message, Exception innerException)
		: base(message, innerException)
	{
		Line = 1;
	}

	/// <summary>Initializes a new instance of the <see cref="FitIndexCsvException"/> class.</summary>
	/// <param name="line">The one-based line of the problem.</param>
	/// <param name="column">The one-based column of the problem, or <see langword="null"/> when it is the whole line.</param>
	/// <param name="reason">What is wrong, without cell text.</param>
	public FitIndexCsvException(int line, int? column, string reason)
		: base(column is { } c ? $"Line {line}, column {c}: {reason}." : $"Line {line}: {reason}.")
	{
		Line = line;
		Column = column;
	}

	/// <summary>Gets the one-based line of the problem.</summary>
	public int Line { get; }

	/// <summary>Gets the one-based column of the problem, or <see langword="null"/> when it is the whole line.</summary>
	public int? Column { get; }
}
