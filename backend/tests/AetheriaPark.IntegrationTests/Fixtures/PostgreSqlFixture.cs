using Testcontainers.PostgreSql;

namespace AetheriaPark.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16.15")
        .WithDatabase("aetheria_park_test")
        .WithUsername("aetheria_test")
        .WithPassword("aetheria_test_password")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}
