using HotelNoSQL.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using HotelNoSQL.Api.Services.Auth;

namespace HotelNoSQL.Api.IntegrationTests;

public sealed class IntegrationTestFixture : IAsyncLifetime
{
    public const string DefaultTestConnection =
        "Server=(localdb)\\mssqllocaldb;Database=HotelNoSQL_IntegrationTest;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

    internal const string JwtKeyTest = "HotelNoSQL_INTEGRATION_TEST_JWT_KEY_TOI_THIEU_32_KY_TU_ABCXYZ";
    internal const string JwtIssuerTest = "HotelNoSQL.Api.IntegrationTests";
    internal const string JwtAudienceTest = "HotelNoSQL.Clients.IntegrationTests";

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("HotelNoSQL_TEST_CONNECTION") is { Length: > 0 } tuMoiTruong
            ? tuMoiTruong
            : DefaultTestConnection;

    public CapturingEmailSender Emails { get; } = new();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", ConnectionString);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "IntegrationTest");
        Environment.SetEnvironmentVariable("Jwt__Key", JwtKeyTest);
        Environment.SetEnvironmentVariable("Jwt__Issuer", JwtIssuerTest);
        Environment.SetEnvironmentVariable("Jwt__Audience", JwtAudienceTest);
        Environment.SetEnvironmentVariable("Jwt__AccessTokenExpiryMinutes", "30");
        Environment.SetEnvironmentVariable("Jwt__RefreshTokenExpiryDays", "7");

        if (Environment.GetEnvironmentVariable("HotelNoSQL_TEST_GIU_CSDL") != "1")
            await SqlScriptRunner.TaoLaiAsync(ConnectionString);

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("IntegrationTest");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IEmailSender>(Emails);
            });
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                    ["Jwt:Key"] = JwtKeyTest,
                    ["Jwt:Issuer"] = JwtIssuerTest,
                    ["Jwt:Audience"] = JwtAudienceTest,
                    ["Jwt:AccessTokenExpiryMinutes"] = "30",
                    ["Jwt:RefreshTokenExpiryDays"] = "7",
                    ["Auth:ForgotPasswordMaxPerIp"] = "10000",
                    ["Email:RetryDelaysSeconds:0"] = "0",
                    ["Email:RetryDelaysSeconds:1"] = "0"
                });
            });
        });

        Client = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();
        if (Factory is not null)
            await Factory.DisposeAsync();
    }
}
