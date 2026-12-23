using System.IO;
using System.Net.Http;
using System.Windows;
using AtoTaku.Core;
using AtoTaku.Core.MediaMtx;
using AtoTaku.Core.Obs;
using AtoTaku.Core.Vlc;

namespace AtoTaku.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "あと卓", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        var appDirectory = AppContext.BaseDirectory;
        var settingsPath = Path.Combine(appDirectory, "settings.json");
        AppSettings settings;
        Uri obsUrl;
        try
        {
            settings = AppSettings.LoadOrCreate(settingsPath);
            obsUrl = new Uri(settings.ObsWebSocketUrl);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"settings.jsonを読み込めませんでした（{settingsPath}）。\n{ex.Message}", "あと卓", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var configPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtoTaku", "mediamtx.yml");
        var session = new ShareSession(
            settings,
            new ObsWebSocketClient(obsUrl, settings.ObsWebSocketPassword),
            new MediaMtxServer(settings, appDirectory, configPath, http),
            new VlcPlayer(settings, http),
            TimeProvider.System);
        new MainWindow(session, settingsPath).Show();
    }
}
