using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>A string enum converter that refuses a bare number: an Autonomics enum is read only by its wire names.</summary>
public sealed class StrictJsonStringEnumConverter : JsonStringEnumConverter
{
	/// <summary>Initializes a new instance of the <see cref="StrictJsonStringEnumConverter"/> class, refusing integers.</summary>
	public StrictJsonStringEnumConverter()
		: base(allowIntegerValues: false)
	{
	}
}
