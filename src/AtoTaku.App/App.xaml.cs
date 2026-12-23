using System.IO;
using System.Net.Http;
using System.Windows;
using AtoTaku.Core;
using AtoTaku.Core.MediaMtx;
using AtoTaku.Core.Obs;
using AtoTaku.Core.Updates;
using AtoTaku.Core.Vlc;

namespace AtoTaku.App;

public partial class App : Application
{
    /// <summary>監視用。応答の遅れをすぐ「届いていない」と判断できるよう短くする。</summary>
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

    /// <summary>MediaMTX（約60MB）とあと卓の更新のダウンロード用。</summary>
    private static readonly HttpClient DownloadHttp = new() { Timeout = TimeSpan.FromMinutes(10) };

    private SingleInstanceLock? _instanceLock;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instanceLock = SingleInstanceLock.TryAcquire(SingleInstanceLock.AppMutexName);
        if (_instanceLock is null)
        {
            MessageBox.Show("あと卓はすでに起動しています。", "あと卓", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "あと卓", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        var appDirectory = AppContext.BaseDirectory;
        AppUpdater.DeleteOldFiles(appDirectory);
        var settingsPath = Path.Combine(appDirectory, "settings.json");
        var configPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtoTaku", "mediamtx.yml");

        // 「開始」のたびと設定画面を閉じたときに settings.json を読み直し、その設定で共有を作り直す。
        ShareSession CreateSession()
        {
            var settings = LoadSettings(settingsPath);
            if (settings.Validate() is { } invalid)
            {
                throw new ShareException($"{invalid}「設定」で直してください。");
            }

            return new ShareSession(
                settings,
                new ObsWebSocketClient(settings.ObsWebSocketUri, settings.ObsWebSocketPassword),
                new MediaMtxServer(settings, appDirectory, configPath, Http),
                new VlcPlayer(settings, Http),
                TimeProvider.System);
        }

        var version = typeof(App).Assembly.GetName().Version!;
        new MainWindow(CreateSession, settingsPath, appDirectory, new MediaMtxInstaller(DownloadHttp), new AppUpdater(DownloadHttp), version).Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceLock?.Dispose();
        base.OnExit(e);
    }

    /// <summary>更新後に新しい版を起動する前に手放し、新しい版が「すでに起動しています」で終わらないようにする。</summary>
    public static void ReleaseInstanceLock() => ((App)Current)._instanceLock?.Dispose();

    public static AppSettings LoadSettings(string settingsPath)
    {
        try
        {
            return AppSettings.LoadOrCreate(settingsPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            throw new ShareException($"settings.jsonを読み込めませんでした（{settingsPath}）。\n{ex.Message}", ex);
        }
    }
}
