using System.Security.Cryptography;

using Autonomics.Testing;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The Data Protection key ring lives in the main database: rows survive a restart and do not follow a host onto another database.</summary>
public sealed class DataProtectionComponentTests(PostgresFixture postgres)
{
	private const string Purpose = "component-test";
	private const string Dummy = "not-a-real-token";

	[Fact]
	public async Task KeyRingShouldBeOneRowInTheMainDatabaseAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);

		// Act
		_ = Protect(factory, Dummy);

		// Assert
		var xml = await ReadKeyXmlAsync(connection);
		xml.Count.ShouldBe(1);
		xml[0].ShouldContain("<key id=");
	}

	[Fact]
	public async Task ProtectedTextShouldOpenAfterARestartAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		string protectedText;
		await using (var hostA = new AutonomicsWebApplicationFactory(connection))
		{
			protectedText = Protect(hostA, Dummy);
		}

		// Act
		await using var hostB = new AutonomicsWebApplicationFactory(connection);
		var opened = Unprotect(hostB, protectedText);

		// Assert
		opened.ShouldBe(Dummy);
	}

	[Fact]
	public async Task ProtectedTextShouldNotOpenOnAnotherDatabaseAsync()
	{
		// Arrange
		var first = await postgres.CreateDatabaseAsync();
		var second = await postgres.CreateDatabaseAsync();
		string protectedText;
		await using (var hostA = new AutonomicsWebApplicationFactory(first))
		{
			protectedText = Protect(hostA, Dummy);
		}

		// Act
		await using var hostC = new AutonomicsWebApplicationFactory(second);

		// Assert
		Should.Throw<CryptographicException>(() => Unprotect(hostC, protectedText));
	}

	private static string Protect(AutonomicsWebApplicationFactory factory, string text) =>
		factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(text);

	private static string Unprotect(AutonomicsWebApplicationFactory factory, string text) =>
		factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Unprotect(text);

	private static async Task<List<string>> ReadKeyXmlAsync(string connection)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand("SELECT xml FROM data_protection_keys");
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var rows = new List<string>();
		while (await reader.ReadAsync(TestContext.Current.CancellationToken))
		{
			rows.Add(reader.GetString(0));
		}

		return rows;
	}
}
