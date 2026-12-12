using HotelNoSQL.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DesktopApiClient = HotelNoSQL.Desktop.Services.ApiClient;
using WebApiClient = HotelNoSQL.Web.Services.ApiClient;

namespace HotelNoSQL.Clients.SystemTests;

public sealed class ClientSystemFixture : IAsyncLifetime
{
    public const string ConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=HotelNoSQL_ClientSystemTest;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

    public WebApplicationFactory<Program> ApiFactory { get; private set; } = null!;
    public WebApplicationFactory<WebApiClient> WebFactory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", ConnectionString);
        Environment.SetEnvironmentVariable("Jwt__Key", "HotelNoSQL_CLIENT_SYSTEM_TEST_JWT_KEY_TOI_THIEU_32_KY_TU_XYZ");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "HotelNoSQL.Clients.SystemTests");
        Environment.SetEnvironmentVariable("Jwt__Audience", "HotelNoSQL.Clients.SystemTests.Audience");
        Environment.SetEnvironmentVariable("Jwt__AccessTokenExpiryMinutes", "30");
        Environment.SetEnvironmentVariable("Jwt__RefreshTokenExpiryDays", "7");

        await HotelNoSQL.Api.IntegrationTests.SqlScriptRunner.TaoLaiAsync(ConnectionString);

        ApiFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("IntegrationTest"));
        _ = ApiFactory.Server;

        WebFactory = new WebApplicationFactory<WebApiClient>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.ConfigureServices(services =>
                services.AddHttpClient<WebApiClient>()
                    .ConfigurePrimaryHttpMessageHandler(() => ApiFactory.Server.CreateHandler()));
        });
        _ = WebFactory.Server;
    }

    public TrinhDuyetWeb MoTrinhDuyet() => new(WebFactory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    }));

    public async Task<DesktopApiClient> MoDesktopAsync(string tenDangNhap, string matKhau = "Demo@123")
    {
        var desktop = new DesktopApiClient(ApiFactory.CreateClient());
        var ketQua = await desktop.LoginAsync(tenDangNhap, matKhau);
        desktop.SetAccessToken(ketQua.AccessToken);
        return desktop;
    }

    public async Task<T> DocCsdlAsync<T>(Func<HotelNoSQLDbContext, Task<T>> truyVan)
    {
        using var scope = ApiFactory.Services.CreateScope();
        return await truyVan(scope.ServiceProvider.GetRequiredService<HotelNoSQLDbContext>());
    }

    public async Task DisposeAsync()
    {
        if (WebFactory is not null) await WebFactory.DisposeAsync();
        if (ApiFactory is not null) await ApiFactory.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class ClientSystemCollection : ICollectionFixture<ClientSystemFixture>
{
    public const string Name = "HotelNoSQL 3 client cung 1 Api";
}
