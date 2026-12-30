using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AuraSync;

public partial class MainWindow
{
    private readonly AuraUpdateClient updater = new();
    private readonly DispatcherTimer updateTimer = new() { Interval = TimeSpan.FromHours(6) };
    private CancellationTokenSource? updateOperation;
    private AuraRelease? pendingRelease;
    private bool updaterDisposed;
    private bool updateStarted;
    private string? notifiedTag;
    private static string UpdatesRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AuraSync", "updates");

    private void InitializeUpdater()
    {
        UpdateCurrentVersion.Text = "Installed version  " + AuraUpdateClient.InstalledVersion.ToString(3);
        Loaded += async (_, _) =>
        {
            if (updaterDisposed || updateStarted) return;
            updateStarted = true;
            updateTimer.Start();
            _ = Task.Run(CleanupOldUpdateStages);
            await Task.Delay(2200);
            if (!updaterDisposed) await CheckUpdatesAsync(notify: true);
        };
        updateTimer.Tick += async (_, _) => await CheckUpdatesAsync(notify: true);
    }

    private void OpenUpdateCenter()
    {
        if (isClosing || updaterDisposed) return;
        OpenProductWindow();
        NavSettings.IsChecked = true;
        UpdateCenterCard.BringIntoView();
    }

    private static void CleanupOldUpdateStages()
    {
        try
        {
            if (!Directory.Exists(UpdatesRoot)) return;
            foreach (string directory in Directory.EnumerateDirectories(UpdatesRoot))
                if (Directory.GetLastWriteTimeUtc(directory) < DateTime.UtcNow.AddDays(-2))
                    AuraUpdateClient.TryRemoveStage(directory);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private CancellationTokenSource BeginUpdateOperation(bool progress)
    {
        var cts = new CancellationTokenSource();
        updateOperation = cts;
        UpdateCheckButton.IsEnabled = false;
        UpdateInstallButton.IsEnabled = false;
        UpdateCancelButton.Visibility = Visibility.Visible;
        UpdateCancelButton.IsEnabled = true;
        UpdateProgress.Visibility = Visibility.Visible;
        UpdateProgress.IsIndeterminate = true;
        UpdateProgress.Value = 0;
        if (progress) UpdateStatus.Text = "Getting the verified installer…";
        return cts;
    }

    private void FinishUpdateOperation(CancellationTokenSource cts)
    {
        if (ReferenceEquals(updateOperation, cts)) updateOperation = null;
        cts.Dispose();
        if (updaterDisposed || isClosing) return;
        UpdateProgress.Visibility = Visibility.Collapsed;
        UpdateProgress.IsIndeterminate = false;
        UpdateCancelButton.Visibility = Visibility.Collapsed;
        UpdateCheckButton.IsEnabled = true;
        UpdateInstallButton.IsEnabled = pendingRelease != null;
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e) => await CheckUpdatesAsync(notify: false);

    private async Task CheckUpdatesAsync(bool notify)
    {
        if (updaterDisposed || isClosing || updateOperation != null) return;
        var cts = BeginUpdateOperation(progress: false);
        pendingRelease = null;
        UpdateStatus.Text = "Checking the official AuraSync releases…";
        try
        {
            var release = await updater.CheckAsync(AuraUpdateClient.InstalledVersion, cts.Token);
            if (updaterDisposed || isClosing) return;
            pendingRelease = release;
            if (release == null)
            {
                UpdateStatus.Text = "No newer stable update available.";
                UpdateInstallButton.Content = "Download & install";
            }
            else
            {
                UpdateStatus.Text = $"Version {release.Version.ToString(3)} available • {release.Installer.Size / 1048576d:F0} MB";
                UpdateInstallButton.Content = $"Download & install {release.Version.ToString(3)}";
                if (notify && notifiedTag != release.Tag && tray?.Visible == true)
                {
                    notifiedTag = release.Tag;
                    tray.ShowBalloonTip(5000, "AuraSync update available",
                        $"Version {release.Version.ToString(3)} is ready. Open Settings to install.",
                        System.Windows.Forms.ToolTipIcon.Info);
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (!updaterDisposed && !isClosing)
                UpdateStatus.Text = cts.IsCancellationRequested ? "Update check canceled." : "Update check timed out. Try again.";
        }
        catch (Exception ex)
        {
            if (!updaterDisposed && !isClosing)
            {
                UpdateStatus.Text = "Could not check for updates. " + UpdateErrorMessage(ex);
                ProductLog(ex);
            }
        }
        finally { FinishUpdateOperation(cts); }
    }

    private static string UpdateErrorMessage(Exception ex) =>
        ex is InvalidDataException or System.Net.Http.HttpRequestException ? ex.Message : "Please check your connection and try again.";

    private static bool IsInstalledCopy()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{E1BC7F9A-4F52-4C81-8B8E-53A37C0129D2}_is1");
            string? location = key?.GetValue("InstallLocation") as string;
            if (string.IsNullOrWhiteSpace(location)) location = key?.GetValue("Inno Setup: App Path") as string;
            if (string.IsNullOrWhiteSpace(location) || Environment.ProcessPath is not string exe) return false;
            string expected = Path.Combine(Path.GetFullPath(location), "AuraSync.exe");
            return string.Equals(Path.GetFullPath(exe), Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (updaterDisposed || isClosing || updateOperation != null || pendingRelease is not AuraRelease release) return;
        if (!IsInstalledCopy())
        {
            MessageBox.Show(this, "In-app installation is available for the installed AuraSync copy. Use the official setup for your first installation; debug and portable builds are not replaced.",
                "AuraSync Update Center", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show(this, $"Download and install AuraSync {release.Version.ToString(3)}? AuraSync will close during installation and reopen when setup completes.",
            "Install AuraSync update", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var cts = BeginUpdateOperation(progress: true);
        string? installer = null;
        bool handedOff = false;
        try
        {
            var progress = new Progress<AuraDownloadProgress>(p =>
            {
                if (updaterDisposed || isClosing || !ReferenceEquals(updateOperation, cts)) return;
                UpdateProgress.IsIndeterminate = false;
                UpdateProgress.Value = Math.Clamp(p.Received * 100d / Math.Max(1, p.Total), 0, 100);
                UpdateStatus.Text = $"Downloading  {p.Received / 1048576d:F1} / {p.Total / 1048576d:F1} MB  ({UpdateProgress.Value:F0}%)";
            });
            installer = await updater.DownloadAsync(release, UpdatesRoot, progress, cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            if (updaterDisposed || isClosing) return;
            UpdateCancelButton.IsEnabled = false;
            UpdateStatus.Text = "Checksum verified. Starting Windows Setup…";
            // Retain Windows' normal security prompts for internet-origin executables.
            try { File.WriteAllText(installer + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=" + release.Installer.Url + "\r\n"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            var start = new ProcessStartInfo(installer) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(installer)! };
            foreach (string arg in new[] { "/SP-", "/SILENT", "/NORESTART", "/CLOSEAPPLICATIONS", "/NORESTARTAPPLICATIONS", "/AURASYNCUPDATE=1" })
                start.ArgumentList.Add(arg);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Windows Setup could not start.");
            handedOff = true;
            exitRequested = true; // Bypass the existing close-to-tray behavior.
            Close(); // Installer relaunches AuraSync only after a successful installation.
        }
        catch (OperationCanceledException)
        {
            if (!updaterDisposed && !isClosing)
                UpdateStatus.Text = cts.IsCancellationRequested ? "Download canceled. No changes installed." : "Download timed out. Try again.";
        }
        catch (Exception ex)
        {
            if (!updaterDisposed && !isClosing)
            {
                UpdateStatus.Text = "Update failed. " + UpdateErrorMessage(ex);
                ProductLog(ex);
            }
        }
        finally
        {
            if (!handedOff && installer != null) AuraUpdateClient.TryRemoveStage(Path.GetDirectoryName(installer)!);
            FinishUpdateOperation(cts);
        }
    }

    private void CancelUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (updateOperation == null) return;
        UpdateCancelButton.IsEnabled = false;
        updateOperation.Cancel();
    }

    private void DisposeUpdater()
    {
        updaterDisposed = true;
        updateTimer.Stop();
        updateOperation?.Cancel();
        updater.Dispose();
    }
}
