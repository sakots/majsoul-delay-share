using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AtoTaku.Core;
using AtoTaku.Core.MediaMtx;
using Microsoft.Win32;

namespace AtoTaku.App;

public partial class SettingsWindow : Window
{
    private readonly string _settingsPath;
    private readonly string _appDirectory;
    private readonly MediaMtxInstaller _installer;
    private bool _installing;

    public SettingsWindow(AppSettings settings, string settingsPath, string appDirectory, MediaMtxInstaller installer)
    {
        InitializeComponent();
        _settingsPath = settingsPath;
        _appDirectory = appDirectory;
        _installer = installer;

        ObsHost.Text = settings.ObsWebSocketHost;
        ObsPort.Text = settings.ObsWebSocketPort.ToString();
        ObsPassword.Password = settings.ObsWebSocketPassword;
        DelaySeconds.Text = settings.DelaySeconds.ToString();
        StreamKey.Text = settings.StreamKey;
        MediaMtxPath.Text = settings.MediaMtxPath;
        VlcPath.Text = settings.VlcPath;
        RtmpPort.Text = settings.RtmpPort.ToString();
        RtspPort.Text = settings.RtspPort.ToString();
        MediaMtxApiPort.Text = settings.MediaMtxApiPort.ToString();
        VlcHttpPort.Text = settings.VlcHttpPort.ToString();
    }

    /// <summary>PasswordBox には伏せ字を外す機能が無いため、重ねた TextBox と値を写しながら切り替える。</summary>
    private void OnTogglePassword(object sender, RoutedEventArgs e)
    {
        var show = ObsPasswordText.Visibility != Visibility.Visible;
        if (show)
        {
            ObsPasswordText.Text = ObsPassword.Password;
        }
        else
        {
            ObsPassword.Password = ObsPasswordText.Text;
        }

        ObsPasswordText.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ObsPassword.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        TogglePasswordButton.Content = show ? "隠す" : "表示";
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = _installing;
        base.OnClosing(e);
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!TryReadNumber(ObsPort, "OBSのWebSocketのポート", out var obsPort)
            || !TryReadNumber(DelaySeconds, "遅延秒数", out var delaySeconds)
            || !TryReadNumber(RtmpPort, "RTMPのポート", out var rtmpPort)
            || !TryReadNumber(RtspPort, "RTSPのポート", out var rtspPort)
            || !TryReadNumber(MediaMtxApiPort, "MediaMTX APIのポート", out var apiPort)
            || !TryReadNumber(VlcHttpPort, "VLC HTTPのポート", out var vlcHttpPort))
        {
            return;
        }

        var settings = new AppSettings
        {
            ObsWebSocketHost = ObsHost.Text.Trim(),
            ObsWebSocketPort = obsPort,
            ObsWebSocketPassword = ObsPasswordText.Visibility == Visibility.Visible ? ObsPasswordText.Text : ObsPassword.Password,
            DelaySeconds = delaySeconds,
            StreamKey = StreamKey.Text.Trim(),
            MediaMtxPath = MediaMtxPath.Text.Trim(),
            VlcPath = VlcPath.Text.Trim(),
            RtmpPort = rtmpPort,
            RtspPort = rtspPort,
            MediaMtxApiPort = apiPort,
            VlcHttpPort = vlcHttpPort,
        };
        if (settings.Validate() is { } invalid)
        {
            ShowError(invalid);
            return;
        }

        try
        {
            settings.Save(_settingsPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError($"settings.jsonに保存できませんでした（{_settingsPath}）。\n{ex.Message}");
            return;
        }

        DialogResult = true;
    }

    private async void OnInstallMediaMtx(object sender, RoutedEventArgs e)
    {
        _installing = true;
        IsEnabledWhileInstalling(false);
        InstallStatus.Text = "MediaMTXをダウンロードしています…";
        try
        {
            var tag = await _installer.InstallAsync(Path.Combine(_appDirectory, "tools", "mediamtx"), CancellationToken.None);
            MediaMtxPath.Text = AppSettings.DefaultMediaMtxPath;
            InstallStatus.Text = $"MediaMTX {tag}を導入しました。「保存」で設定に反映します。";
        }
        catch (ShareException ex)
        {
            InstallStatus.Text = "導入できませんでした。";
            ShowError(ex.Message);
        }
        finally
        {
            _installing = false;
            IsEnabledWhileInstalling(true);
        }
    }

    private void OnBrowseMediaMtx(object sender, RoutedEventArgs e) => Browse(MediaMtxPath, "mediamtx.exe");

    private void OnBrowseVlc(object sender, RoutedEventArgs e) => Browse(VlcPath, "vlc.exe");

    private void Browse(TextBox target, string fileName)
    {
        var dialog = new OpenFileDialog { Filter = $"{fileName}|{fileName}|実行ファイル (*.exe)|*.exe", FileName = fileName };
        if (!string.IsNullOrWhiteSpace(target.Text)
            && Path.GetDirectoryName(Path.GetFullPath(target.Text.Trim(), _appDirectory)) is { } directory
            && Directory.Exists(directory))
        {
            dialog.InitialDirectory = directory;
        }

        if (dialog.ShowDialog(this) == true)
        {
            target.Text = dialog.FileName;
        }
    }

    private void IsEnabledWhileInstalling(bool enabled)
    {
        InstallButton.IsEnabled = enabled;
        SaveButton.IsEnabled = enabled;
        CancelButton.IsEnabled = enabled;
    }

    private bool TryReadNumber(TextBox box, string name, out int value)
    {
        if (int.TryParse(box.Text.Trim(), out value))
        {
            return true;
        }

        ShowError($"{name}は数値で入力してください。");
        box.Focus();
        return false;
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, "あと卓 設定", MessageBoxButton.OK, MessageBoxImage.Warning);
}
