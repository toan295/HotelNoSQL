using System.Diagnostics;
using System.Net.Http;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Desktop.UITests;

public sealed class DesktopUiFixture : IAsyncLifetime
{
    private const string ApiUrl = "http://localhost:5299";
    private const string ConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=HotelNoSQL_DesktopUiTest;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

    private Process? _apiProcess;
    private readonly System.Text.StringBuilder _nhatKyApi = new();
    public Application DesktopApp { get; private set; } = null!;
    public UIA3Automation Automation { get; private set; } = null!;
    public Window MainWindow { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await HotelNoSQL.Api.IntegrationTests.SqlScriptRunner.TaoLaiAsync(ConnectionString);

        var apiDll = TimDuongDan("HotelNoSQL.Api", "HotelNoSQL.Api.dll", windows: false);
        var psiApi = new ProcessStartInfo("dotnet", $"\"{apiDll}\" --urls {ApiUrl}")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psiApi.EnvironmentVariables["ASPNETCORE_ENVIRONMENT"] = "IntegrationTest";
        psiApi.EnvironmentVariables["ConnectionStrings__DefaultConnection"] = ConnectionString;
        psiApi.EnvironmentVariables["Jwt__Key"] = "HotelNoSQL_DESKTOP_UI_TEST_JWT_KEY_TOI_THIEU_32_KY_TU_ABC";
        psiApi.EnvironmentVariables["Jwt__Issuer"] = "HotelNoSQL.Desktop.UITests";
        psiApi.EnvironmentVariables["Jwt__Audience"] = "HotelNoSQL.Desktop.UITests.Audience";
        psiApi.EnvironmentVariables["Jwt__AccessTokenExpiryMinutes"] = "30";
        psiApi.EnvironmentVariables["Jwt__RefreshTokenExpiryDays"] = "7";
        _apiProcess = Process.Start(psiApi) ?? throw new InvalidOperationException("Không khởi động được HotelNoSQL.Api.");
        var nhatKyApi = _nhatKyApi;
        _apiProcess.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (nhatKyApi) nhatKyApi.AppendLine(e.Data); };
        _apiProcess.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (nhatKyApi) nhatKyApi.AppendLine("[stderr] " + e.Data); };
        _apiProcess.BeginOutputReadLine();
        _apiProcess.BeginErrorReadLine();

        await ChoApiSanSangAsync(_apiProcess, nhatKyApi);

        var desktopExe = TimDuongDan("HotelNoSQL.Desktop", "HotelNoSQL.Desktop.exe", windows: true);
        var psiDesktop = new ProcessStartInfo(desktopExe) { UseShellExecute = false };
        psiDesktop.EnvironmentVariables["Api__BaseUrl"] = ApiUrl + "/";
        DesktopApp = Application.Launch(psiDesktop);
        Automation = new UIA3Automation();
        MainWindow = DesktopApp.GetMainWindow(Automation, TimeSpan.FromSeconds(20))
            ?? throw new InvalidOperationException("Không tìm thấy cửa sổ chính của HotelNoSQL.Desktop.");
    }

    private static string TimDuongDan(string project, string tenFile, bool windows)
    {
        var tfm = windows ? "net8.0-windows" : "net8.0";
        var goc = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var duongDan = Path.Combine(goc, project, "bin", "Debug", tfm, tenFile);
        if (!File.Exists(duongDan))
            throw new FileNotFoundException(
                $"Chưa thấy {duongDan} — hãy `dotnet build HotelNoSQL.sln` (Debug) trước khi chạy HotelNoSQL.Desktop.UITests.", duongDan);
        return duongDan;
    }

    private static async Task ChoApiSanSangAsync(Process apiProcess, System.Text.StringBuilder nhatKy)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var hetHan = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < hetHan)
        {
            if (apiProcess.HasExited)
                throw new InvalidOperationException($"HotelNoSQL.Api thoát sớm (mã {apiProcess.ExitCode}) trước khi sẵn sàng. Nhật ký:\n{nhatKy}");
            try
            {
                var response = await http.GetAsync($"{ApiUrl}/api/v1/room-types");
                if (response.IsSuccessStatusCode) return;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(500);
        }
        throw new TimeoutException($"HotelNoSQL.Api (tiến trình thật cho Desktop UI test) không sẵn sàng sau 60 giây. Nhật ký:\n{nhatKy}");
    }

    public async Task DisposeAsync()
    {
        try { MainWindow?.Close(); } catch {  }
        Automation?.Dispose();
        try { DesktopApp?.Close(); DesktopApp?.Dispose(); } catch {  }

        try { lock (_nhatKyApi) File.WriteAllText(Path.Combine(Path.GetTempPath(), "hotelnosql-ui-api.log"), _nhatKyApi.ToString()); } catch {  }
        if (_apiProcess is { HasExited: false })
        {
            try { _apiProcess.Kill(entireProcessTree: true); } catch {  }
        }
        _apiProcess?.Dispose();
        await Task.CompletedTask;
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public class DesktopUiCollection : ICollectionFixture<DesktopUiFixture>
{
    public const string Name = "HotelNoSQL Desktop UI (FlaUI)";
}
