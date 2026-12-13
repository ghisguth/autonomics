using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Testing;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The Garmin session lives in one encrypted row of the main database and survives a restart.</summary>
public sealed class GarminAuthStateComponentTests(PostgresFixture postgres)
{
	private const string AccessSentinel = "ACCESS-SENTINEL";
	private const string RefreshSentinel = "REFRESH-SENTINEL";

	private static readonly DateTimeOffset Start = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

	[Fact]
	public async Task MigrationShouldSeedOneExpiredRowAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var rows = await ReadRowsAsync(connection, "SELECT id, status, access_token, refresh_token, client_id, access_expires_at, last_error, updated_at FROM garmin_auth_state");

		// Assert
		rows.Count.ShouldBe(1);
		rows[0].ShouldBe([1, "Expired", null, null, null, null, null, null]);
	}

	[Fact]
	public async Task LoginShouldStoreCiphertextOnlyAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var host = CreateHost(connection, Start);

		// Act
		var outcome = await host.Services.GetRequiredService<IGarminSession>().LoginAsync("mock-password", TestContext.Current.CancellationToken);

		// Assert
		outcome.Status.ShouldBe(GarminAuthStatus.Connected);
		var rows = await ReadRowsAsync(connection, "SELECT status, access_token, refresh_token, client_id FROM garmin_auth_state");
		rows[0][0].ShouldBe("Connected");
		((string)rows[0][1]!).ShouldNotContain(AccessSentinel);
		((string)rows[0][2]!).ShouldNotContain(RefreshSentinel);
		((string)rows[0][1]!).ShouldNotBeEmpty();
		((string)rows[0][2]!).ShouldNotBeEmpty();
	}

	[Fact]
	public async Task TokensShouldOpenAfterARestartAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using (var hostA = CreateHost(connection, Start))
		{
			await hostA.Services.GetRequiredService<IGarminSession>().LoginAsync("mock-password", TestContext.Current.CancellationToken);
		}

		// Act
		await using var hostB = CreateHost(connection, Start.AddMinutes(1));
		var access = await hostB.Services.GetRequiredService<IGarminSession>().GetAccessAsync(TestContext.Current.CancellationToken);

		// Assert
		access.ShouldBe(new GarminAccessGranted(AccessSentinel));
	}

	[Theory]
	[InlineData("access_token = 'x'")]
	[InlineData("refresh_token = 'x'")]
	[InlineData("client_id = 'x'")]
	[InlineData("access_expires_at = now()")]
	public async Task TokensCheckShouldRejectTokensOutsideConnectedAsync(string assignment)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand($"UPDATE garmin_auth_state SET {assignment}");

		// Act
		var error = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));

		// Assert
		error.SqlState.ShouldBe("23514");
	}

	[Fact]
	public async Task AuthClientShouldBeOneInstanceAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);

		// Act
		var first = factory.Services.GetRequiredService<IGarminAuthClient>();
		var second = factory.Services.GetRequiredService<IGarminAuthClient>();

		// Assert
		second.ShouldBeSameAs(first);
		first.ShouldBeOfType<GarminAuthClient>();
	}

	[Fact]
	public async Task ConnectClientShouldBeOneInstanceAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);

		// Act
		var first = factory.Services.GetRequiredService<IGarminConnectClient>();
		var second = factory.Services.GetRequiredService<IGarminConnectClient>();

		// Assert
		second.ShouldBeSameAs(first);
		first.ShouldBeOfType<GarminConnectClient>();
	}

	[Fact]
	public async Task GarminBaseUrlsShouldComeFromConfigurationAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);

		// Act
		var urls = factory.Services.GetRequiredService<GarminBaseUrls>();

		// Assert
		urls.Sso.ShouldNotBeNull().Host.ShouldBe("unused.invalid");
		urls.DiAuth.ShouldNotBeNull().Host.ShouldBe("unused.invalid");
		urls.ConnectApi.ShouldNotBeNull().Host.ShouldBe("unused.invalid");
	}

	[Fact]
	public async Task AGarminComHostShouldStopTheAppFromStartingOutsideProductionAsync()
	{
		// Arrange: the factory builds the host without starting it, so the test drives the start and asserts the
		// host's own failure, not the exception the factory's failure-time disposal lets win under parallel load.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new UnstartedHostFactory(connection, builder => builder
			.UseEnvironment("Development")
			.UseSetting("Garmin:BaseUrls:ConnectApi", "https://connectapi.garmin.com"));
		var host = factory.BuildHost();

		// Act
		var thrown = await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));

		// Assert
		thrown.Failures.ShouldHaveSingleItem().ShouldContain("ConnectApi");
	}

	private static async Task<List<object?[]>> ReadRowsAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var rows = new List<object?[]>();
		while (await reader.ReadAsync(TestContext.Current.CancellationToken))
		{
			var row = new object?[reader.FieldCount];
			for (var i = 0; i < row.Length; i++)
			{
				row[i] = await reader.IsDBNullAsync(i, TestContext.Current.CancellationToken) ? null : reader.GetValue(i);
			}

			rows.Add(row);
		}

		return rows;
	}

	private static TestHost CreateHost(string connection, DateTimeOffset now) => new(connection, now);

	private sealed class TestHost : IAsyncDisposable
	{
		private readonly AutonomicsWebApplicationFactory _parent;
		private readonly WebApplicationFactory<Program> _child;

		public TestHost(string connection, DateTimeOffset now)
		{
			_parent = new AutonomicsWebApplicationFactory(connection, new FakeTimeProvider(now));
			try
			{
				_child = _parent.WithWebHostBuilder(builder =>
				{
					builder.UseSetting("Garmin:Email", "dev@example.com");
					builder.ConfigureTestServices(services =>
					{
						services.RemoveAll<IGarminAuthClient>();
						services.AddSingleton<IGarminAuthClient>(new FakeGarminAuthClient(new GarminTokenSet(AccessSentinel, RefreshSentinel, "client-sentinel", Start.AddHours(1))));
					});
				});
			}
			catch
			{
				_parent.Dispose();
				throw;
			}
		}

		public IServiceProvider Services => _child.Services;

		public async ValueTask DisposeAsync()
		{
			await _child.DisposeAsync();
			await _parent.DisposeAsync();
		}
	}
}
