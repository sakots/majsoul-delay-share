using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using AtoTaku.Core;

namespace AtoTaku.App;

public partial class MainWindow : Window
{
    private readonly Func<ShareSession> _createSession;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private ShareSession? _session;
    private bool _ticking;
    private bool _disposed;

    public MainWindow(Func<ShareSession> createSession, string settingsPath)
    {
        InitializeComponent();
        _createSession = createSession;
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
        if (_session is { IsPlaybackInProgress: true } && MessageBox.Show(
                "まだ共有の再生中です。閉じるとVLCも閉じるため、視聴者は最後まで見られません。閉じますか？",
                "あと卓", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        _timer.Stop();
        if (_session is not null)
        {
            await _session.DisposeAsync();
        }

        _disposed = true;
        Close();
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
        StartButton.IsEnabled = Phase is SharePhase.Idle or SharePhase.Finished or SharePhase.Error;
        StopButton.IsEnabled = Phase == SharePhase.Running;
    }
}
