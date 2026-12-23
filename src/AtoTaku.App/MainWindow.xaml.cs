using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using AtoTaku.Core;
using AtoTaku.Core.MediaMtx;
using AtoTaku.Core.Updates;

namespace AtoTaku.App;

public partial class MainWindow : Window
{
    private readonly Func<ShareSession> _createSession;
    private readonly string _settingsPath;
    private readonly string _appDirectory;
    private readonly MediaMtxInstaller _installer;
    private readonly AppUpdater _updater;
    private readonly Version _version;

    /// <summary>更新で今のexeの名前が変わる前に控えておく、再起動に使うパス。</summary>
    private readonly string _executablePath = Environment.ProcessPath!;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private ShareSession? _session;
    private bool _ticking;
    private bool _closing;
    private bool _disposed;
    private bool _restartAfterClose;

    public MainWindow(
        Func<ShareSession> createSession, string settingsPath, string appDirectory, MediaMtxInstaller installer, AppUpdater updater, Version version)
    {
        InitializeComponent();
        _createSession = createSession;
        _settingsPath = settingsPath;
        _appDirectory = appDirectory;
        _installer = installer;
        _updater = updater;
        _version = version;
        Title = $"あと卓 v{version.ToString(3)}";
        SettingsPath.Text = $"設定: {settingsPath}";
        _timer.Tick += OnTick;
        _timer.Start();
        Render(TryCreateSession() ?? _session!.Status);
    }

    private SharePhase Phase => _session?.Phase ?? SharePhase.Error;

    protected override async void OnClosing(CancelEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        e.Cancel = true;
        if (_closing)
        {
            return;
        }

        if (_session is { IsPlaybackInProgress: true } && MessageBox.Show(
                "まだ共有の再生中です。閉じるとVLCも閉じるため、視聴者は最後まで見られません。閉じますか？",
                "あと卓", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        _closing = true;
        IsEnabled = false;
        _timer.Stop();
        if (_session is not null)
        {
            await _session.DisposeAsync();
        }

        // 後片付けが同期的に終わると、まだ Closing の処理中なので Close() は例外になる。処理が終わってから閉じ直す。
        _disposed = true;
        _ = Dispatcher.InvokeAsync(Close);
    }

    /// <summary>更新を適用した後は、閉じ終えてから新しい版を起動する。</summary>
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_restartAfterClose)
        {
            App.ReleaseInstanceLock();
            Process.Start(new ProcessStartInfo(_executablePath) { UseShellExecute = false, WorkingDirectory = _appDirectory });
        }
    }

    private async void OnTick(object? sender, EventArgs e)
    {
        if (_ticking || _session is null)
        {
            return;
        }

        _ticking = true;
        try
        {
            Render(await _session.TickAsync(CancellationToken.None));
        }
        finally
        {
            _ticking = false;
        }
    }

    /// <summary>settings.json を読み直して共有を作り直す。読めなかったときは表示するエラーを返す。</summary>
    private ShareStatus? TryCreateSession()
    {
        try
        {
            _session = _createSession();
            return null;
        }
        catch (ShareException ex)
        {
            _session = null;
            return new ShareStatus(ShareStatusKind.Error, "エラー", ex.Message);
        }
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        StartButton.IsEnabled = false;
        _ticking = true;
        try
        {
            if (_session is not null)
            {
                await _session.DisposeAsync();
            }

            if (TryCreateSession() is { } error)
            {
                Render(error);
                return;
            }

            Render(new ShareStatus(ShareStatusKind.Preparing, "準備中", "OBS・MediaMTX・VLCを準備しています。まだ共有しないでください。"));
            await _session!.StartAsync(CancellationToken.None);
            Render(_session.Status);
        }
        finally
        {
            _ticking = false;
        }
    }

    /// <summary>
    /// 残っているMediaMTX・VLCを止めてから設定画面を開き（mediamtx.exe を置き換えられるように）、閉じたら設定を読み直す。
    /// </summary>
    private async void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        SettingsButton.IsEnabled = false;
        StartButton.IsEnabled = false;
        _ticking = true;
        try
        {
            if (_session is not null)
            {
                await _session.DisposeAsync();
                _session = null;
            }

            AppSettings settings;
            try
            {
                settings = App.LoadSettings(_settingsPath);
            }
            catch (ShareException ex)
            {
                MessageBox.Show(this, $"{ex.Message}\n既定値で設定画面を開きます。", "あと卓", MessageBoxButton.OK, MessageBoxImage.Warning);
                settings = new AppSettings();
            }

            new SettingsWindow(settings, _settingsPath, _appDirectory, _installer) { Owner = this }.ShowDialog();
            Render(TryCreateSession() ?? _session!.Status);
        }
        finally
        {
            _ticking = false;
        }
    }

    /// <summary>
    /// 新しい版があれば確認を取り、ダウンロード・検証してファイルを置き換え、再起動する。
    /// 失敗したときは理由を表示して今の版のまま続ける。
    /// </summary>
    private async void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        SettingsButton.IsEnabled = false;
        StartButton.IsEnabled = false;
        _ticking = true;
        try
        {
            if (_session is not null)
            {
                await _session.DisposeAsync();
                _session = null;
            }

            var release = await _updater.CheckAsync(_version, CancellationToken.None);
            if (release is null)
            {
                MessageBox.Show(this, $"最新版（v{_version.ToString(3)}）を使っています。", "あと卓", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var notes = release.Notes.Length > 800 ? release.Notes[..800] + "…" : release.Notes;
            if (MessageBox.Show(
                    this,
                    $"新しい版 {release.Tag} があります（今は v{_version.ToString(3)}）。\nダウンロードして、あと卓を再起動して更新しますか？\n\n{notes}",
                    "あと卓 更新", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) != MessageBoxResult.Yes)
            {
                return;
            }

            var staging = Path.Combine(_appDirectory, "update");
            await _updater.DownloadAsync(release, staging, CancellationToken.None);
            AppUpdater.Apply(staging, _appDirectory);
            _restartAfterClose = true;
            Close();
        }
        catch (ShareException ex)
        {
            MessageBox.Show(this, ex.Message, "あと卓 更新", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _ticking = false;
            if (!_restartAfterClose)
            {
                Render(TryCreateSession() ?? _session!.Status);
            }
        }
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        StopButton.IsEnabled = false;
        var session = _session!;
        try
        {
            await session.StopAsync(CancellationToken.None);
        }
        catch (ShareException ex)
        {
            MessageBox.Show(ex.Message, "あと卓", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        Render(session.Status);
    }

    private async void OnAbortClick(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(
                this,
                "遅延バッファの残りを捨てて、今すぐ共有を終えます。まだ再生していない残りは視聴者に届きません。終了しますか？",
                "あと卓", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        StopButton.IsEnabled = false;
        AbortButton.IsEnabled = false;
        var session = _session!;
        try
        {
            await session.AbortAsync(CancellationToken.None);
        }
        catch (ShareException ex)
        {
            MessageBox.Show(this, $"{ex.Message}\nOBSの「配信終了」から止めてください。", "あと卓", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        Render(session.Status);
    }

    private void Render(ShareStatus status)
    {
        StatusTitle.Text = status.Title;
        StatusMessage.Text = status.Message;
        StatusPanel.Background = new SolidColorBrush(status.Kind switch
        {
            ShareStatusKind.Preparing => Color.FromRgb(0xC7, 0x7C, 0x0E),
            ShareStatusKind.ShareOk => Color.FromRgb(0x2E, 0x8B, 0x47),
            ShareStatusKind.Interrupted => Color.FromRgb(0xC6, 0x28, 0x28),
            ShareStatusKind.Draining => Color.FromRgb(0x1F, 0x5F, 0xBF),
            ShareStatusKind.Error => Color.FromRgb(0x8E, 0x1B, 0x1B),
            _ => Color.FromRgb(0x5F, 0x63, 0x68),
        });
        StartButton.IsEnabled = Phase is SharePhase.Idle or SharePhase.Finished or SharePhase.Aborted or SharePhase.Error;
        SettingsButton.IsEnabled = StartButton.IsEnabled;
        UpdateButton.IsEnabled = StartButton.IsEnabled;
        StopButton.IsEnabled = Phase == SharePhase.Running;
        AbortButton.IsEnabled = _session is { IsPlaybackInProgress: true };
    }
}
