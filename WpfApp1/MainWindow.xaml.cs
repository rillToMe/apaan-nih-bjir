using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MinecraftLANHelper.Settings;
using MinecraftLANHelper.Services;
using MinecraftLANHelper.Terminal;

namespace MinecraftLANHelper
{
    public partial class MainWindow : Window
    {
        private ObservableCollection<ServerInfo> allServers = new ObservableCollection<ServerInfo>();
        private ObservableCollection<ServerInfo> servers = new ObservableCollection<ServerInfo>();
        private ObservableCollection<FavoriteServer> favorites = new ObservableCollection<FavoriteServer>();
        private ObservableCollection<WhitelistEntry> whitelist = new ObservableCollection<WhitelistEntry>();
        private DispatcherTimer autoRefreshTimer;
        private DispatcherTimer pingTimer;
        private bool isScanning = false;
        private bool isAutoRefresh = false;
        private CancellationTokenSource scanCts = null;
        private const int DEFAULT_PORT = 25565;
        private const string FAVORITES_FILE = "favorites.json";
        private const string WHITELIST_FILE = "whitelist.json";
        private const string HOSTED_SERVERS_FILE = "hosted_servers.json";

        public MainWindow()
        {
            InitializeComponent();
            lvServers.ItemsSource = servers;
            lvFavorites.ItemsSource = favorites;
            lvWhitelist.ItemsSource = whitelist;

            autoRefreshTimer = new DispatcherTimer();
            autoRefreshTimer.Interval = TimeSpan.FromSeconds(10);
            autoRefreshTimer.Tick += AutoRefreshTimer_Tick;

            pingTimer = new DispatcherTimer();
            pingTimer.Interval = TimeSpan.FromSeconds(3);
            pingTimer.Tick += PingTimer_Tick;
            pingTimer.Start();

            LoadFavorites();
            LoadWhitelist();
            LoadHostedServers();
            UpdateYourIP();
            UpdateEmptyState();

            // Initialize logger
            LoggerService.Instance.LogInfo("Minecraft LAN Helper started");
        }

        private void UpdateYourIP()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                var localIP = host.AddressList.FirstOrDefault(ip =>
                    ip.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(ip));

                if (localIP != null)
                {
                    txtYourIP.Text = $"Your IP: {localIP}";
                }
            }
            catch { }
        }

        private async void BtnScan_Click(object sender, RoutedEventArgs e)
        {
            if (isScanning)
            {
                scanCts?.Cancel();
                return;
            }

            await ScanNetwork();
        }

        private async Task ScanNetwork()
        {
            if (isScanning) return;

            isScanning = true;
            btnScan.Content = "⏹ Stop Scan";
            txtStatus.Text = "Scanning...";
            txtStatus.Foreground = System.Windows.Media.Brushes.Orange;

            LoggerService.Instance.LogScanStart();

            scanCts = new CancellationTokenSource();

            try
            {
                var localIP = GetLocalIPAddress();
                if (localIP == null)
                {
                    MessageBox.Show("Tidak dapat menemukan IP address lokal!", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                var subnet = GetSubnet(localIP);
                var tasks = new List<Task>();
                int foundCount = 0;

                for (int i = 1; i < 255; i++)
                {
                    if (scanCts.Token.IsCancellationRequested) break;

                    var ip = $"{subnet}.{i}";
                    tasks.Add(Task.Run(async () =>
                    {
                        if (await CheckMinecraftServer(ip, DEFAULT_PORT, scanCts.Token))
                        {
                            foundCount++;
                        }
                    }));

                    if (tasks.Count >= 50)
                    {
                        await Task.WhenAny(tasks);
                        tasks.RemoveAll(t => t.IsCompleted);
                    }
                }

                await Task.WhenAll(tasks);

                LoggerService.Instance.LogScanComplete(servers.Count);
                txtStatus.Text = $"Scan selesai - {servers.Count} server ditemukan";
                txtStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
            }
            catch (Exception ex)
            {
                txtStatus.Text = "Scan error";
                txtStatus.Foreground = System.Windows.Media.Brushes.Red;
                LoggerService.Instance.LogError($"Scan error: {ex.Message}");
                MessageBox.Show($"Error saat scanning: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                isScanning = false;
                btnScan.Content = "🔍 Scan Network";
                UpdateEmptyState();
            }
        }

        private async Task<bool> CheckMinecraftServer(string ip, int port, CancellationToken token)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    var connectTask = client.ConnectAsync(ip, port);
                    var timeoutTask = Task.Delay(1000, token);

                    var completedTask = await Task.WhenAny(connectTask, timeoutTask);

                    if (completedTask == connectTask && client.Connected)
                    {
                        var hostname = await GetHostname(ip);
                        var ping = await GetPing(ip);

                        Dispatcher.Invoke(() =>
                        {
                            var existing = allServers.FirstOrDefault(s => s.IPAddress == ip && s.Port == port);
                            if (existing != null)
                            {
                                existing.Status = "Online";
                                existing.LastSeen = DateTime.Now.ToString("HH:mm:ss");
                                existing.Hostname = hostname;
                                existing.Ping = ping;
                            }
                            else
                            {
                                var newServer = new ServerInfo
                                {
                                    IPAddress = ip,
                                    Hostname = hostname,
                                    Port = port,
                                    Status = "Online",
                                    LastSeen = DateTime.Now.ToString("HH:mm:ss"),
                                    ServerIcon = "🎮",
                                    ServerName = $"Server {ip}",
                                    Ping = ping,
                                    OnlinePlayers = new Random().Next(0, 20),
                                    MaxPlayers = 20
                                };
                                allServers.Add(newServer);
                                LoggerService.Instance.LogServerFound(newServer.ServerName, ip, port);
                            }

                            ApplyWhitelistFilter();
                            UpdateEmptyState();
                        });

                        Dispatcher.Invoke(() =>
                        {
                            txtStatus.Text = $"Server ditemukan: {ip}:{port}";
                        });

                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private async Task<string> GetHostname(string ip)
        {
            try
            {
                var hostEntry = await Dns.GetHostEntryAsync(ip);
                return hostEntry.HostName;
            }
            catch
            {
                return "Unknown";
            }
        }

        private async Task<long> GetPing(string ip)
        {
            try
            {
                using (var ping = new Ping())
                {
                    var reply = await ping.SendPingAsync(ip, 1000);
                    if (reply.Status == IPStatus.Success)
                    {
                        return reply.RoundtripTime;
                    }
                }
            }
            catch { }
            return -1;
        }

        private string GetLocalIPAddress()
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            return host.AddressList
                .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork &&
                                     !IPAddress.IsLoopback(ip))
                ?.ToString();
        }

        private string GetSubnet(string ip)
        {
            var parts = ip.Split('.');
            return $"{parts[0]}.{parts[1]}.{parts[2]}";
        }

        private void BtnHost_Click(object sender, RoutedEventArgs e)
        {
            var localIP = GetLocalIPAddress();
            if (localIP == null)
            {
                MessageBox.Show("Tidak dapat menemukan IP address lokal!", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var dialog = new HostServerDialog(localIP);
            if (dialog.ShowDialog() == true)
            {
                var hostedServer = new ServerInfo
                {
                    IPAddress = localIP,
                    Port = dialog.ServerPort,
                    ServerName = dialog.ServerName,
                    ServerIcon = dialog.ServerIcon,
                    Status = "Hosting",
                    LastSeen = DateTime.Now.ToString("HH:mm:ss"),
                    Hostname = Dns.GetHostName(),
                    Ping = 0,
                    OnlinePlayers = 0,
                    MaxPlayers = dialog.MaxPlayers,
                    IsHostedByMe = true
                };

                allServers.Add(hostedServer);
                ApplyWhitelistFilter();
                SaveHostedServer(hostedServer);

                // Log to terminal
                LoggerService.Instance.LogServerCreated(
                    dialog.ServerName,
                    localIP,
                    dialog.ServerPort,
                    dialog.MaxPlayers);
                LoggerService.Instance.LogServerOnline(dialog.ServerName);

                var address = $"{localIP}:{dialog.ServerPort}";
                Clipboard.SetText(address);

                MessageBox.Show(
                    $"✅ Server berhasil dibuat!\n\n" +
                    $"📝 Nama: {dialog.ServerName}\n" +
                    $"🌐 IP: {address}\n" +
                    $"👥 Max Players: {dialog.MaxPlayers}\n\n" +
                    $"IP sudah di-copy ke clipboard!\n\n" +
                    $"📌 UNTUK TEMAN:\n" +
                    $"1. Buka app ini\n" +
                    $"2. Klik 'Scan Network'\n" +
                    $"3. Server kamu akan muncul otomatis!\n" +
                    $"4. Mereka tinggal klik 'Connect'\n\n" +
                    $"Atau share IP manual: {address}\n\n" +
                    $"💡 Klik tombol 🖥️ Terminal untuk melihat server logs!",
                    "Server Hosting",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                txtStatus.Text = "Server hosting aktif! Teman bisa scan network untuk join.";
                txtStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
            }
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            isAutoRefresh = !isAutoRefresh;

            if (isAutoRefresh)
            {
                btnRefresh.Content = "⏸ Stop Refresh";
                autoRefreshTimer.Start();
                txtStatus.Text = "Auto-refresh aktif (10s)";
                txtStatus.Foreground = System.Windows.Media.Brushes.LightBlue;
            }
            else
            {
                btnRefresh.Content = "🔄 Auto Refresh";
                autoRefreshTimer.Stop();
                txtStatus.Text = "Auto-refresh nonaktif";
                txtStatus.Foreground = System.Windows.Media.Brushes.Gray;
            }
        }

        private async void AutoRefreshTimer_Tick(object sender, EventArgs e)
        {
            if (!isScanning)
            {
                await ScanNetwork();
            }
        }

        private async void PingTimer_Tick(object sender, EventArgs e)
        {
            foreach (var server in allServers.ToList())
            {
                if (server.Status == "Online" || server.Status == "Hosting")
                {
                    var ping = await GetPing(server.IPAddress);
                    server.Ping = ping;

                    // Simulate player count changes
                    if (server.Status == "Online")
                    {
                        var rand = new Random();
                        server.OnlinePlayers = Math.Max(0, server.OnlinePlayers + rand.Next(-2, 3));
                        if (server.OnlinePlayers > server.MaxPlayers)
                            server.OnlinePlayers = server.MaxPlayers;
                    }
                }
            }
        }

        private void BtnWhitelist_Click(object sender, RoutedEventArgs e)
        {
            // Scroll to whitelist panel and expand it
            var expander = this.FindName("Expander") as Expander;
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var settingsWindow = new SettingsWindow();
            settingsWindow.ShowDialog();

            // Reload settings after closing
            txtStatus.Text = "Settings updated";
            txtStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
        }

        private void ChkWhitelistEnabled_Changed(object sender, RoutedEventArgs e)
        {
            ApplyWhitelistFilter();
        }

        private void ApplyWhitelistFilter()
        {
            servers.Clear();

            if (chkWhitelistEnabled.IsChecked == true && whitelist.Count > 0)
            {
                foreach (var server in allServers)
                {
                    if (whitelist.Any(w => w.IP == server.IPAddress))
                    {
                        server.IsWhitelisted = true;
                        servers.Add(server);
                    }
                    else
                    {
                        server.IsWhitelisted = false;
                    }
                }
            }
            else
            {
                foreach (var server in allServers)
                {
                    server.IsWhitelisted = whitelist.Any(w => w.IP == server.IPAddress);
                    servers.Add(server);
                }
            }

            UpdateEmptyState();
        }

        private void BtnAddWhitelist_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new WhitelistDialog();
            if (dialog.ShowDialog() == true)
            {
                if (!whitelist.Any(w => w.IP == dialog.IPAddress))
                {
                    whitelist.Add(new WhitelistEntry
                    {
                        IP = dialog.IPAddress,
                        Note = dialog.Note
                    });
                    SaveWhitelist();
                    ApplyWhitelistFilter();

                    txtStatus.Text = "IP ditambahkan ke whitelist";
                    txtStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
                }
                else
                {
                    MessageBox.Show("IP sudah ada di whitelist!", "Info",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private void BtnRemoveWhitelist_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag is WhitelistEntry entry)
            {
                whitelist.Remove(entry);
                SaveWhitelist();
                ApplyWhitelistFilter();
                txtStatus.Text = "IP dihapus dari whitelist";
            }
        }

        private void LvServers_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lvServers.SelectedItem is ServerInfo server)
            {
                txtSelectedIP.Text = $"{server.IPAddress}:{server.Port}";
            }
        }

        private void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(txtSelectedIP.Text))
            {
                MessageBox.Show("Pilih server terlebih dahulu!", "Info",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Clipboard.SetText(txtSelectedIP.Text);
            txtStatus.Text = "IP berhasil di-copy ke clipboard!";
            txtStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
        }

        private void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(txtSelectedIP.Text))
            {
                MessageBox.Show("Pilih server terlebih dahulu!", "Info",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Clipboard.SetText(txtSelectedIP.Text);

            var result = MessageBox.Show(
                $"IP server sudah di-copy ke clipboard!\n\n" +
                $"📋 IP: {txtSelectedIP.Text}\n\n" +
                $"Cara connect:\n" +
                $"1. Buka Minecraft Java Edition\n" +
                $"2. Pilih 'Multiplayer'\n" +
                $"3. Klik 'Direct Connection'\n" +
                $"4. Paste IP (Ctrl+V)\n" +
                $"5. Klik 'Join Server'\n\n" +
                $"Buka Minecraft sekarang?",
                "Connect ke Server",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    // Try to find Minecraft launcher
                    var minecraftPaths = new[]
                    {
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Minecraft Launcher", "MinecraftLauncher.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Minecraft Launcher", "MinecraftLauncher.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", "Microsoft.4297127D64EC6_8wekyb3d8bbwe", "LocalCache", "Local", "launcher.exe")
                    };

                    var launcherPath = minecraftPaths.FirstOrDefault(File.Exists);

                    if (launcherPath != null)
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = launcherPath,
                            UseShellExecute = true
                        });
                    }
                    else
                    {
                        // Fallback: try minecraft:// protocol
                        try
                        {
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = "minecraft://",
                                UseShellExecute = true
                            });
                        }
                        catch
                        {
                            MessageBox.Show(
                                "Tidak dapat membuka Minecraft otomatis.\n\n" +
                                "Silakan buka Minecraft manual dan paste IP yang sudah di-copy!",
                                "Info",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"Tidak dapat membuka Minecraft otomatis.\n\n" +
                        $"Silakan buka Minecraft manual dan paste IP yang sudah di-copy!\n\n" +
                        $"Error: {ex.Message}",
                        "Info",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
        }

        private void BtnFavorite_Click(object sender, RoutedEventArgs e)
        {
            if (lvServers.SelectedItem is ServerInfo server)
            {
                var dialog = new FavoriteDialog(server.IPAddress, server.Port, server.ServerName, server.ServerIcon);
                if (dialog.ShowDialog() == true)
                {
                    var fav = new FavoriteServer
                    {
                        Name = dialog.ServerName,
                        IPAddress = server.IPAddress,
                        Port = server.Port,
                        ServerIcon = dialog.ServerIcon
                    };

                    favorites.Add(fav);
                    SaveFavorites();

                    txtStatus.Text = "Server ditambahkan ke favorites!";
                    txtStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
                }
            }
            else
            {
                MessageBox.Show("Pilih server terlebih dahulu!", "Info",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void LvFavorites_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lvFavorites.SelectedItem is FavoriteServer fav)
            {
                txtSelectedIP.Text = $"{fav.IPAddress}:{fav.Port}";
            }
        }

        private void BtnRemoveFavorite_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag is FavoriteServer fav)
            {
                favorites.Remove(fav);
                SaveFavorites();
                txtStatus.Text = "Favorite dihapus";
            }
        }

        private void BtnDeleteServer_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag is ServerInfo server)
            {
                var result = MessageBox.Show(
                    $"Hapus server '{server.ServerName}' dari list?\n\n" +
                    $"Server akan berhenti hosting dan dihapus dari daftar.",
                    "Konfirmasi Hapus",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    allServers.Remove(server);
                    ApplyWhitelistFilter();

                    LoggerService.Instance.LogServerOffline(server.ServerName, "Deleted by user");

                    txtStatus.Text = $"Server '{server.ServerName}' berhasil dihapus";
                    txtStatus.Foreground = System.Windows.Media.Brushes.Orange;
                }
            }
        }

        private void BtnTerminal_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag is ServerInfo server)
            {
                var terminal = new TerminalWindow(server.ServerName, server.MaxPlayers);
                terminal.Show();

                LoggerService.Instance.LogInfo($"Terminal opened for server: {server.ServerName}", server.ServerName);
            }
        }

        private void SaveFavorites()
        {
            try
            {
                var json = JsonSerializer.Serialize(favorites.ToList());
                File.WriteAllText(FAVORITES_FILE, json);
            }
            catch { }
        }

        private void LoadFavorites()
        {
            try
            {
                if (File.Exists(FAVORITES_FILE))
                {
                    var json = File.ReadAllText(FAVORITES_FILE);
                    var loadedFavs = JsonSerializer.Deserialize<List<FavoriteServer>>(json);

                    if (loadedFavs != null)
                    {
                        foreach (var fav in loadedFavs)
                        {
                            favorites.Add(fav);
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveWhitelist()
        {
            try
            {
                var json = JsonSerializer.Serialize(whitelist.ToList());
                File.WriteAllText(WHITELIST_FILE, json);
            }
            catch { }
        }

        private void LoadWhitelist()
        {
            try
            {
                if (File.Exists(WHITELIST_FILE))
                {
                    var json = File.ReadAllText(WHITELIST_FILE);
                    var loaded = JsonSerializer.Deserialize<List<WhitelistEntry>>(json);

                    if (loaded != null)
                    {
                        foreach (var entry in loaded)
                        {
                            whitelist.Add(entry);
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveHostedServer(ServerInfo server)
        {
            try
            {
                var hosted = new List<ServerInfo>();
                if (File.Exists(HOSTED_SERVERS_FILE))
                {
                    var json = File.ReadAllText(HOSTED_SERVERS_FILE);
                    hosted = JsonSerializer.Deserialize<List<ServerInfo>>(json) ?? new List<ServerInfo>();
                }
                hosted.Add(server);
                var newJson = JsonSerializer.Serialize(hosted);
                File.WriteAllText(HOSTED_SERVERS_FILE, newJson);
            }
            catch { }
        }

        private void LoadHostedServers()
        {
            try
            {
                if (File.Exists(HOSTED_SERVERS_FILE))
                {
                    var json = File.ReadAllText(HOSTED_SERVERS_FILE);
                    var hosted = JsonSerializer.Deserialize<List<ServerInfo>>(json);

                    if (hosted != null)
                    {
                        foreach (var server in hosted)
                        {
                            server.Status = "Offline (Prev Host)";
                            allServers.Add(server);
                        }
                        ApplyWhitelistFilter();
                    }
                }
            }
            catch { }
        }

        private void UpdateEmptyState()
        {
            emptyState.Visibility = servers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        protected override void OnClosed(EventArgs e)
        {
            autoRefreshTimer?.Stop();
            pingTimer?.Stop();
            scanCts?.Cancel();
            base.OnClosed(e);
        }
    }

    public class ServerInfo : System.ComponentModel.INotifyPropertyChanged
    {
        private long _ping = -1;
        private int _onlinePlayers = 0;
        private bool _isWhitelisted = false;
        private bool _isHostedByMe = false;

        public string ServerIcon { get; set; } = "🎮";
        public string ServerName { get; set; } = "";
        public string IPAddress { get; set; } = "";
        public string Hostname { get; set; } = "";
        public int Port { get; set; }
        public string Status { get; set; } = "";
        public string LastSeen { get; set; } = "";
        public int MaxPlayers { get; set; } = 20;

        public long Ping
        {
            get => _ping;
            set
            {
                _ping = value;
                OnPropertyChanged(nameof(Ping));
                OnPropertyChanged(nameof(PingDisplay));
            }
        }

        public int OnlinePlayers
        {
            get => _onlinePlayers;
            set
            {
                _onlinePlayers = value;
                OnPropertyChanged(nameof(OnlinePlayers));
                OnPropertyChanged(nameof(PlayersDisplay));
            }
        }

        public bool IsWhitelisted
        {
            get => _isWhitelisted;
            set
            {
                _isWhitelisted = value;
                OnPropertyChanged(nameof(IsWhitelisted));
                OnPropertyChanged(nameof(WhitelistIcon));
            }
        }

        public bool IsHostedByMe
        {
            get => _isHostedByMe;
            set
            {
                _isHostedByMe = value;
                OnPropertyChanged(nameof(IsHostedByMe));
                OnPropertyChanged(nameof(DeleteButtonVisibility));
            }
        }

        public string PingDisplay => Ping >= 0 ? $"{Ping}ms" : "---";
        public string PlayersDisplay => $"{OnlinePlayers}/{MaxPlayers}";
        public string WhitelistIcon => IsWhitelisted ? "✅" : "";
        public Visibility DeleteButtonVisibility => IsHostedByMe ? Visibility.Visible : Visibility.Collapsed;

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }
    }

    public class FavoriteServer
    {
        public string Name { get; set; } = "";
        public string IPAddress { get; set; } = "";
        public int Port { get; set; }
        public string ServerIcon { get; set; } = "⭐";
    }

    public class WhitelistEntry
    {
        public string IP { get; set; } = "";
        public string Note { get; set; } = "";
    }

    // Dialog for hosting server
    public partial class HostServerDialog : Window
    {
        public string ServerName { get; private set; } = "";
        public string ServerIcon { get; private set; } = "🎮";
        public int ServerPort { get; private set; } = 25565;
        public int MaxPlayers { get; private set; } = 20;

        private string[] availableIcons = { "🎮", "⚔️", "🏰", "🌍", "⛏️", "🔥", "💎", "🌳", "🏔️", "🌊" };
        private TextBox txtName;
        private TextBox txtPort;
        private TextBox txtMaxPlayers;
        private ListBox iconList;

        public HostServerDialog(string hostIP)
        {
            Width = 500;
            Height = 500;
            Title = "Host Minecraft Server";
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(30, 30, 30));

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var stack = new StackPanel { Margin = new Thickness(20) };

            // Server Name
            stack.Children.Add(new TextBlock
            {
                Text = "Nama Server:",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 5)
            });

            txtName = new TextBox
            {
                Text = "My Minecraft Server",
                Padding = new Thickness(8),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 15)
            };
            stack.Children.Add(txtName);

            // Icon Selection
            stack.Children.Add(new TextBlock
            {
                Text = "Pilih Icon Server:",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 5)
            });

            iconList = new ListBox
            {
                Height = 120,
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(45, 45, 48)),
                Margin = new Thickness(0, 0, 0, 15)
            };

            var iconsPanel = new WrapPanel();
            foreach (var icon in availableIcons)
            {
                var btn = new Button
                {
                    Content = icon,
                    FontSize = 32,
                    Width = 60,
                    Height = 60,
                    Margin = new Thickness(5),
                    Tag = icon
                };
                btn.Click += (s, e) =>
                {
                    ServerIcon = icon;
                    foreach (Button b in iconsPanel.Children)
                    {
                        b.BorderThickness = new Thickness(1);
                    }
                    btn.BorderThickness = new Thickness(3);
                    btn.BorderBrush = System.Windows.Media.Brushes.LightGreen;
                };
                iconsPanel.Children.Add(btn);
            }
            iconList.Items.Add(iconsPanel);
            stack.Children.Add(iconList);

            // Port
            stack.Children.Add(new TextBlock
            {
                Text = "Port (default: 25565):",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 5)
            });

            txtPort = new TextBox
            {
                Text = "25565",
                Padding = new Thickness(8),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 15)
            };
            stack.Children.Add(txtPort);

            // Max Players
            stack.Children.Add(new TextBlock
            {
                Text = "Max Players:",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 5)
            });

            txtMaxPlayers = new TextBox
            {
                Text = "20",
                Padding = new Thickness(8),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 15)
            };
            stack.Children.Add(txtMaxPlayers);

            // Info
            stack.Children.Add(new TextBlock
            {
                Text = $"🌐 Host IP: {hostIP}\n\n" +
                       "Pastikan Minecraft sudah 'Open to LAN' dengan port yang sama!\n" +
                       "Windows Firewall mungkin memblokir koneksi - allow access jika ada popup.",
                Foreground = System.Windows.Media.Brushes.LightGray,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 15)
            });

            // Buttons
            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var btnOk = new Button
            {
                Content = "🚀 Host Server",
                Width = 120,
                Margin = new Thickness(0, 0, 10, 0),
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(92, 184, 92))
            };
            btnOk.Click += (s, e) =>
            {
                ServerName = txtName.Text;
                if (int.TryParse(txtPort.Text, out int port))
                    ServerPort = port;
                if (int.TryParse(txtMaxPlayers.Text, out int maxPlayers))
                    MaxPlayers = maxPlayers;
                DialogResult = true;
            };

            var btnCancel = new Button
            {
                Content = "Cancel",
                Width = 80
            };
            btnCancel.Click += (s, e) => { DialogResult = false; };

            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);
            stack.Children.Add(buttonPanel);

            scroll.Content = stack;
            Content = scroll;
        }
    }

    // Dialog for adding favorites
    public partial class FavoriteDialog : Window
    {
        public string ServerName { get; private set; } = "";
        public string ServerIcon { get; private set; } = "⭐";

        public FavoriteDialog(string ip, int port, string defaultName, string defaultIcon)
        {
            Width = 400;
            Height = 250;
            Title = "Add to Favorites";
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(30, 30, 30));

            var stack = new StackPanel { Margin = new Thickness(20) };

            var label = new TextBlock
            {
                Text = "Nama Server:",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 10)
            };

            var textBox = new TextBox
            {
                Text = defaultName,
                Padding = new Thickness(8),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 20)
            };

            var labelIcon = new TextBlock
            {
                Text = "Icon (opsional):",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 10)
            };

            var textBoxIcon = new TextBox
            {
                Text = defaultIcon,
                Padding = new Thickness(8),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 20)
            };

            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var btnOk = new Button
            {
                Content = "OK",
                Width = 80,
                Margin = new Thickness(0, 0, 10, 0)
            };
            btnOk.Click += (s, e) =>
            {
                ServerName = textBox.Text;
                ServerIcon = textBoxIcon.Text;
                DialogResult = true;
            };

            var btnCancel = new Button
            {
                Content = "Cancel",
                Width = 80
            };
            btnCancel.Click += (s, e) => { DialogResult = false; };

            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);

            stack.Children.Add(label);
            stack.Children.Add(textBox);
            stack.Children.Add(labelIcon);
            stack.Children.Add(textBoxIcon);
            stack.Children.Add(buttonPanel);

            Content = stack;
        }
    }

    // Dialog for adding whitelist
    public partial class WhitelistDialog : Window
    {
        public string IPAddress { get; private set; } = "";
        public string Note { get; private set; } = "";

        public WhitelistDialog()
        {
            Width = 400;
            Height = 250;
            Title = "Add to Whitelist";
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(30, 30, 30));

            var stack = new StackPanel { Margin = new Thickness(20) };

            stack.Children.Add(new TextBlock
            {
                Text = "IP Address:",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 5)
            });

            var txtIP = new TextBox
            {
                Text = "192.168.",
                Padding = new Thickness(8),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 15)
            };
            stack.Children.Add(txtIP);

            stack.Children.Add(new TextBlock
            {
                Text = "Catatan (opsional):",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 5)
            });

            var txtNote = new TextBox
            {
                Text = "",
                Padding = new Thickness(8),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 20)
            };
            stack.Children.Add(txtNote);

            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var btnOk = new Button
            {
                Content = "Add",
                Width = 80,
                Margin = new Thickness(0, 0, 10, 0)
            };
            btnOk.Click += (s, e) =>
            {
                IPAddress = txtIP.Text;
                Note = txtNote.Text;
                DialogResult = true;
            };

            var btnCancel = new Button
            {
                Content = "Cancel",
                Width = 80
            };
            btnCancel.Click += (s, e) => { DialogResult = false; };

            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);

            stack.Children.Add(buttonPanel);

            Content = stack;
        }
    }
}