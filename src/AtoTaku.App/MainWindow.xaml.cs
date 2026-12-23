using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using AtoTaku.Core;

namespace AtoTaku.App;

public partial class MainWindow : Window
{
    private readonly ShareSession _session;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _ticking;
    private bool _disposed;

    public MainWindow(ShareSession session, string settingsPath)
    {
        InitializeComponent();
        _session = session;
        SettingsPath.Text = $"設定: {settingsPath}";
        _timer.Tick += OnTick;
        _timer.Start();
        Render(_session.Status);
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        e.Cancel = true;
        if (_session.IsPlaybackInProgress && MessageBox.Show(
                "まだ共有の再生中です。閉じるとVLCも閉じるため、視聴者は最後まで見られません。閉じますか？",
                "あと卓", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        _timer.Stop();
        await _session.DisposeAsync();
        _disposed = true;
        Close();
    }

    private async void OnTick(object? sender, EventArgs e)
    {
        if (_ticking)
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

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        StartButton.IsEnabled = false;
        Render(new ShareStatus(ShareStatusKind.Preparing, "準備中", "OBS・MediaMTX・VLCを準備しています。まだ共有しないでください。"));
        await _session.StartAsync(CancellationToken.None);
        Render(_session.Status);
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        StopButton.IsEnabled = false;
        try
        {
            await _session.StopAsync(CancellationToken.None);
        }
        catch (ShareException ex)
        {
            MessageBox.Show(ex.Message, "あと卓", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        Render(_session.Status);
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
        StartButton.IsEnabled = _session.Phase is SharePhase.Idle or SharePhase.Finished or SharePhase.Error;
        StopButton.IsEnabled = _session.Phase == SharePhase.Running;
    }
}
