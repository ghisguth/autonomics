using System.Data.Common;

namespace Autonomics.Tests.GarminAuth;

/// <summary>The database failure a store throws: the session service keeps rotated or issued tokens when one reaches a write.</summary>
internal sealed class TestDbException : DbException
{
	public TestDbException()
	{
	}

	public TestDbException(string message)
		: base(message)
	{
	}

	public TestDbException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
