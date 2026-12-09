using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AetheriaPark.IntegrationTests.Fixtures;

public sealed class AetheriaParkWebApplicationFactory(
    PostgreSqlFixture fixture,
    Action<IServiceCollection>? configureServices = null)
    : WebApplicationFactory<Program>
{
    internal const string SigningKey = "integration-test-signing-key-32-bytes!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _ = builder.UseEnvironment("Testing");
        _ = builder.ConfigureServices(services =>
        {
            _ = services.AddSingleton<IStartupFilter, RemoteIpStartupFilter>();
            configureServices?.Invoke(services);
        });
        _ = builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = fixture.ConnectionString,
                ["Jwt:Issuer"] = "AetheriaPark",
                ["Jwt:Audience"] = "AetheriaParkPortal",
                ["Jwt:SigningKey"] = SigningKey,
                ["BootstrapAdmin:FirstName"] = "Ada",
                ["BootstrapAdmin:LastName"] = "Lovelace",
                ["BootstrapAdmin:DocumentNumber"] = "ADMIN-001",
                ["BootstrapAdmin:Email"] = "admin@aetheria.park",
                ["BootstrapAdmin:Username"] = "admin",
                ["BootstrapAdmin:Password"] = "ChangeMe123!",
            }));
    }
}
