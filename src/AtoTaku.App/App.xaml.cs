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
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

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
        var configPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtoTaku", "mediamtx.yml");

        // 「開始」のたびに settings.json を読み直し、その設定で共有を作り直す。
        ShareSession CreateSession()
        {
            AppSettings settings;
            Uri obsUrl;
            try
            {
                settings = AppSettings.LoadOrCreate(settingsPath);
                obsUrl = new Uri(settings.ObsWebSocketUrl);
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UriFormatException)
            {
                throw new ShareException($"settings.jsonを読み込めませんでした（{settingsPath}）。\n{ex.Message}", ex);
            }

            return new ShareSession(
                settings,
                new ObsWebSocketClient(obsUrl, settings.ObsWebSocketPassword),
                new MediaMtxServer(settings, appDirectory, configPath, Http),
                new VlcPlayer(settings, Http),
                TimeProvider.System);
        }

        new MainWindow(CreateSession, settingsPath).Show();
    }
}
