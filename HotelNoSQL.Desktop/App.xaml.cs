using System.Windows;
using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;
using Microsoft.Extensions.Configuration;

namespace HotelNoSQL.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage("vi-VN")));

        var vn = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = vn;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = vn;
        System.Globalization.CultureInfo.CurrentCulture = vn;

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables()
            .Build();

        var apiBaseUrl = configuration["Api:BaseUrl"]
            ?? throw new InvalidOperationException("Thiếu cấu hình Api:BaseUrl trong appsettings.json.");

        var mainWindow = new MainWindow
        {
            DataContext = new ManHinhChinhViewModel(new ApiClient(apiBaseUrl) { WebBaseUrl = configuration["Web:BaseUrl"] }, AppSession.Current)
        };

        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
