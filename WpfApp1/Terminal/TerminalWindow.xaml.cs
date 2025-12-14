using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MinecraftLANHelper.Services;

namespace MinecraftLANHelper.Terminal
{
    public partial class TerminalWindow : Window
    {
        private ObservableCollection<LogEntry> displayLogs;
        private string serverName;
        private bool autoScroll = true;
        private DateTime serverStartTime;
        private DispatcherTimer uptimeTimer;
        private int onlinePlayers = 0;
        private int maxPlayers = 20;

        public TerminalWindow(string serverName = null, int maxPlayers = 20)
        {
            InitializeComponent();

            this.serverName = serverName;
            this.maxPlayers = maxPlayers;
            this.serverStartTime = DateTime.Now;

            // Setup display logs
            if (serverName != null)
            {
                displayLogs = LoggerService.Instance.GetServerLogs(serverName);
                txtServerTitle.Text = $"🖥️ Terminal - {serverName}";
                txtServerInfo.Text = $"Server: {serverName} | Started: {serverStartTime:HH:mm:ss}";
            }
            else
            {
                displayLogs = new ObservableCollection<LogEntry>(LoggerService.Instance.Logs);
                txtServerTitle.Text = "🖥️ Global Terminal";
                txtServerInfo.Text = "Monitoring all servers and activities";
            }

            logItems.ItemsSource = displayLogs;

            // Subscribe to new logs
            LoggerService.Instance.OnNewLog += OnNewLogReceived;

            // Setup uptime timer
            uptimeTimer = new DispatcherTimer();
            uptimeTimer.Interval = TimeSpan.FromSeconds(1);
            uptimeTimer.Tick += UpdateUptime;
            uptimeTimer.Start();

            UpdateStats();

            // Auto-scroll to bottom
            Loaded += (s, e) => ScrollToBottom();
        }

        private void OnNewLogReceived(object sender, LogEntry log)
        {
            // Filter by server if specific server terminal
            if (serverName != null && log.ServerName != serverName)
                return;

            Dispatcher.Invoke(() =>
            {
                displayLogs.Add(log);
                UpdateStats();

                if (autoScroll)
                {
                    ScrollToBottom();
                }

                // Update player count
                if (log.Level == LogLevel.PlayerJoin)
                {
                    onlinePlayers++;
                    UpdatePlayerCount();
                }
                else if (log.Level == LogLevel.PlayerLeft)
                {
                    onlinePlayers = Math.Max(0, onlinePlayers - 1);
                    UpdatePlayerCount();
                }
            });
        }

        private void UpdateUptime(object sender, EventArgs e)
        {
            var uptime = DateTime.Now - serverStartTime;
            txtUptime.Text = $"⏱️ Uptime: {uptime:hh\\:mm\\:ss}";
        }

        private void UpdateStats()
        {
            txtTotalLogs.Text = $"📊 Total Logs: {displayLogs.Count}";
        }

        private void UpdatePlayerCount()
        {
            txtPlayers.Text = $"👥 Players: {onlinePlayers}/{maxPlayers}";
        }

        private void ScrollToBottom()
        {
            logScroller.ScrollToBottom();
        }

        private void BtnAutoScroll_Click(object sender, RoutedEventArgs e)
        {
            autoScroll = !autoScroll;
            btnAutoScroll.Content = autoScroll ? "📜 Auto-scroll: ON" : "📜 Auto-scroll: OFF";

            if (autoScroll)
            {
                ScrollToBottom();
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Clear all logs from terminal?\n\nThis will only clear the display, logs are still saved to file.",
                "Clear Logs",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                displayLogs.Clear();
                UpdateStats();

                if (serverName != null)
                {
                    LoggerService.Instance.LogInfo($"Terminal cleared for server: {serverName}", serverName);
                }
                else
                {
                    LoggerService.Instance.LogInfo("Global terminal cleared");
                }
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var saveDialog = new SaveFileDialog
                {
                    Filter = "Text files (*.txt)|*.txt|Log files (*.log)|*.log|All files (*.*)|*.*",
                    FileName = $"server_logs_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
                    Title = "Export Logs"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"=== Server Logs Export ===");
                    sb.AppendLine($"Server: {serverName ?? "All Servers"}");
                    sb.AppendLine($"Export Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine($"Total Logs: {displayLogs.Count}");
                    sb.AppendLine($"Uptime: {DateTime.Now - serverStartTime:hh\\:mm\\:ss}");
                    sb.AppendLine($"");
                    sb.AppendLine($"=== Logs ===");
                    sb.AppendLine($"");

                    foreach (var log in displayLogs)
                    {
                        sb.AppendLine($"[{log.FormattedTimestamp}] [{log.Level}] {log.Message}");
                    }

                    File.WriteAllText(saveDialog.FileName, sb.ToString());

                    MessageBox.Show(
                        $"Logs exported successfully!\n\nFile: {saveDialog.FileName}",
                        "Export Complete",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);

                    LoggerService.Instance.LogSuccess($"Logs exported to {Path.GetFileName(saveDialog.FileName)}", serverName);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to export logs:\n{ex.Message}",
                    "Export Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            LoggerService.Instance.OnNewLog -= OnNewLogReceived;
            uptimeTimer?.Stop();
            base.OnClosed(e);
        }

        // Public methods for external control
        public void SimulatePlayerJoin(string playerName, string playerIP = "192.168.1.100")
        {
            if (serverName != null)
            {
                LoggerService.Instance.LogPlayerJoin(serverName, playerName, playerIP);
            }
        }

        public void SimulatePlayerLeft(string playerName, string reason = "Disconnected")
        {
            if (serverName != null)
            {
                LoggerService.Instance.LogPlayerLeft(serverName, playerName, reason);
            }
        }

        public void SetServerOffline(string reason = "Stopped")
        {
            if (serverName != null)
            {
                LoggerService.Instance.LogServerOffline(serverName, reason);
                txtStatus.Text = "🔴 Offline";
                txtStatus.Foreground = System.Windows.Media.Brushes.Red;
            }
        }
    }
}