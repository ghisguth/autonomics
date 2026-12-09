using System;

namespace Autonomics.Garmin.Fit;

/// <summary>An activity zip or its FIT file cannot be decoded; the message names the reason, never a value.</summary>
public sealed class FitDecodeException : Exception
{
	/// <summary>Initializes a new instance of the <see cref="FitDecodeException"/> class.</summary>
	public FitDecodeException()
	{
	}

	/// <summary>Initializes a new instance of the <see cref="FitDecodeException"/> class.</summary>
	/// <param name="message">The reason.</param>
	public FitDecodeException(string message)
		: base(message)
	{
	}

	/// <summary>Initializes a new instance of the <see cref="FitDecodeException"/> class.</summary>
	/// <param name="message">The reason.</param>
	/// <param name="innerException">The decoder error.</param>
	public FitDecodeException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
