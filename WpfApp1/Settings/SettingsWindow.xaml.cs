using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MinecraftLANHelper.Settings
{
    public partial class SettingsWindow : Window
    {
        private const string SETTINGS_FILE = "app_settings.json";
        private AppSettings settings;

        public SettingsWindow()
        {
            InitializeComponent();
            LoadSettings();
            ShowGeneralSettings();
        }

        private void LoadSettings()
        {
            try
            {
                if (File.Exists(SETTINGS_FILE))
                {
                    var json = File.ReadAllText(SETTINGS_FILE);
                    settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                }
                else
                {
                    settings = new AppSettings();
                }
            }
            catch
            {
                settings = new AppSettings();
            }
        }

        public void SaveSettings()
        {
            try
            {
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SETTINGS_FILE, json);
            }
            catch { }
        }

        public AppSettings GetSettings() => settings;

        private void BtnGeneralSettings_Click(object sender, RoutedEventArgs e)
        {
            ShowGeneralSettings();
        }

        private void BtnScanSettings_Click(object sender, RoutedEventArgs e)
        {
            ShowScanSettings();
        }

        private void BtnNetworkSettings_Click(object sender, RoutedEventArgs e)
        {
            ShowNetworkSettings();
        }

        private void BtnAppearanceSettings_Click(object sender, RoutedEventArgs e)
        {
            ShowAppearanceSettings();
        }

        private void BtnAbout_Click(object sender, RoutedEventArgs e)
        {
            ShowAbout();
        }

        private void ShowGeneralSettings()
        {
            contentPanel.Children.Clear();

            contentPanel.Children.Add(new TextBlock
            {
                Text = "🔧 General Settings",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 20)
            });

            // Auto-start with Windows
            var chkAutoStart = new CheckBox
            {
                Content = "Launch on Windows startup",
                IsChecked = settings.AutoStartWithWindows
            };
            chkAutoStart.Checked += (s, e) => { settings.AutoStartWithWindows = true; SaveSettings(); };
            chkAutoStart.Unchecked += (s, e) => { settings.AutoStartWithWindows = false; SaveSettings(); };
            contentPanel.Children.Add(chkAutoStart);

            // Minimize to tray
            var chkMinimizeTray = new CheckBox
            {
                Content = "Minimize to system tray",
                IsChecked = settings.MinimizeToTray
            };
            chkMinimizeTray.Checked += (s, e) => { settings.MinimizeToTray = true; SaveSettings(); };
            chkMinimizeTray.Unchecked += (s, e) => { settings.MinimizeToTray = false; SaveSettings(); };
            contentPanel.Children.Add(chkMinimizeTray);

            // Show notifications
            var chkNotifications = new CheckBox
            {
                Content = "Show desktop notifications when server found",
                IsChecked = settings.ShowNotifications
            };
            chkNotifications.Checked += (s, e) => { settings.ShowNotifications = true; SaveSettings(); };
            chkNotifications.Unchecked += (s, e) => { settings.ShowNotifications = false; SaveSettings(); };
            contentPanel.Children.Add(chkNotifications);

            contentPanel.Children.Add(new Separator { Margin = new Thickness(0, 20, 0, 20) });

            // Default Port
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Default Minecraft Port:",
                Margin = new Thickness(0, 10, 0, 5)
            });

            var txtPort = new TextBox
            {
                Text = settings.DefaultPort.ToString(),
                Width = 100,
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(5)
            };
            txtPort.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtPort.Text, out int port))
                {
                    settings.DefaultPort = port;
                    SaveSettings();
                }
            };
            contentPanel.Children.Add(txtPort);

            contentPanel.Children.Add(new TextBlock
            {
                Text = "Default: 25565",
                Foreground = Brushes.Gray,
                FontSize = 11,
                Margin = new Thickness(0, 5, 0, 0)
            });
        }

        private void ShowScanSettings()
        {
            contentPanel.Children.Clear();

            contentPanel.Children.Add(new TextBlock
            {
                Text = "🔍 Scan Settings",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 20)
            });

            // Auto-scan on startup
            var chkAutoScan = new CheckBox
            {
                Content = "Auto-scan network on startup",
                IsChecked = settings.AutoScanOnStartup
            };
            chkAutoScan.Checked += (s, e) => { settings.AutoScanOnStartup = true; SaveSettings(); };
            chkAutoScan.Unchecked += (s, e) => { settings.AutoScanOnStartup = false; SaveSettings(); };
            contentPanel.Children.Add(chkAutoScan);

            // Scan timeout
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Scan Timeout (seconds):",
                Margin = new Thickness(0, 20, 0, 5)
            });

            var txtTimeout = new TextBox
            {
                Text = settings.ScanTimeoutSeconds.ToString(),
                Width = 100,
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(5)
            };
            txtTimeout.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtTimeout.Text, out int timeout))
                {
                    settings.ScanTimeoutSeconds = timeout;
                    SaveSettings();
                }
            };
            contentPanel.Children.Add(txtTimeout);

            // Auto-refresh interval
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Auto-refresh Interval (seconds):",
                Margin = new Thickness(0, 20, 0, 5)
            });

            var txtInterval = new TextBox
            {
                Text = settings.AutoRefreshIntervalSeconds.ToString(),
                Width = 100,
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(5)
            };
            txtInterval.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtInterval.Text, out int interval))
                {
                    settings.AutoRefreshIntervalSeconds = interval;
                    SaveSettings();
                }
            };
            contentPanel.Children.Add(txtInterval);

            // Concurrent scan threads
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Concurrent Scan Threads:",
                Margin = new Thickness(0, 20, 0, 5)
            });

            var txtThreads = new TextBox
            {
                Text = settings.ConcurrentScanThreads.ToString(),
                Width = 100,
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(5)
            };
            txtThreads.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtThreads.Text, out int threads))
                {
                    settings.ConcurrentScanThreads = threads;
                    SaveSettings();
                }
            };
            contentPanel.Children.Add(txtThreads);

            contentPanel.Children.Add(new TextBlock
            {
                Text = "Higher value = faster scan but more CPU usage (Recommended: 50)",
                Foreground = Brushes.Gray,
                FontSize = 11,
                Margin = new Thickness(0, 5, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
        }

        private void ShowNetworkSettings()
        {
            contentPanel.Children.Clear();

            contentPanel.Children.Add(new TextBlock
            {
                Text = "🌐 Network Settings",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 20)
            });

            // Custom subnet
            var chkCustomSubnet = new CheckBox
            {
                Content = "Use custom subnet range",
                IsChecked = settings.UseCustomSubnet
            };
            chkCustomSubnet.Checked += (s, e) => { settings.UseCustomSubnet = true; SaveSettings(); };
            chkCustomSubnet.Unchecked += (s, e) => { settings.UseCustomSubnet = false; SaveSettings(); };
            contentPanel.Children.Add(chkCustomSubnet);

            contentPanel.Children.Add(new TextBlock
            {
                Text = "Custom Subnet (e.g., 192.168.1):",
                Margin = new Thickness(0, 10, 0, 5)
            });

            var txtSubnet = new TextBox
            {
                Text = settings.CustomSubnet,
                Width = 200,
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(5)
            };
            txtSubnet.TextChanged += (s, e) =>
            {
                settings.CustomSubnet = txtSubnet.Text;
                SaveSettings();
            };
            contentPanel.Children.Add(txtSubnet);

            contentPanel.Children.Add(new Separator { Margin = new Thickness(0, 20, 0, 20) });

            // Ping settings
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Ping Update Interval (seconds):",
                Margin = new Thickness(0, 0, 0, 5)
            });

            var txtPingInterval = new TextBox
            {
                Text = settings.PingUpdateIntervalSeconds.ToString(),
                Width = 100,
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(5)
            };
            txtPingInterval.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtPingInterval.Text, out int interval))
                {
                    settings.PingUpdateIntervalSeconds = interval;
                    SaveSettings();
                }
            };
            contentPanel.Children.Add(txtPingInterval);
        }

        private void ShowAppearanceSettings()
        {
            contentPanel.Children.Clear();

            contentPanel.Children.Add(new TextBlock
            {
                Text = "🎨 Appearance Settings",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 20)
            });

            // Theme selection
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Theme:",
                Margin = new Thickness(0, 0, 0, 10)
            });

            var cmbTheme = new ComboBox
            {
                Width = 200,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            cmbTheme.Items.Add("Dark (Default)");
            cmbTheme.Items.Add("Light");
            cmbTheme.SelectedIndex = settings.Theme == "Dark" ? 0 : 1;
            cmbTheme.SelectionChanged += (s, e) =>
            {
                settings.Theme = cmbTheme.SelectedIndex == 0 ? "Dark" : "Light";
                SaveSettings();
                MessageBox.Show("Theme will apply on next restart", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            contentPanel.Children.Add(cmbTheme);

            contentPanel.Children.Add(new Separator { Margin = new Thickness(0, 20, 0, 20) });

            // Show server icons
            var chkShowIcons = new CheckBox
            {
                Content = "Show server icons",
                IsChecked = settings.ShowServerIcons
            };
            chkShowIcons.Checked += (s, e) => { settings.ShowServerIcons = true; SaveSettings(); };
            chkShowIcons.Unchecked += (s, e) => { settings.ShowServerIcons = false; SaveSettings(); };
            contentPanel.Children.Add(chkShowIcons);

            // Compact view
            var chkCompactView = new CheckBox
            {
                Content = "Use compact view (smaller row height)",
                IsChecked = settings.CompactView
            };
            chkCompactView.Checked += (s, e) => { settings.CompactView = true; SaveSettings(); };
            chkCompactView.Unchecked += (s, e) => { settings.CompactView = false; SaveSettings(); };
            contentPanel.Children.Add(chkCompactView);
        }

        private void ShowAbout()
        {
            contentPanel.Children.Clear();

            contentPanel.Children.Add(new TextBlock
            {
                Text = "ℹ️ About",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 20)
            });

            // App icon
            contentPanel.Children.Add(new TextBlock
            {
                Text = "🎮",
                FontSize = 64,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 20)
            });

            // App name
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Minecraft LAN Helper",
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            });

            // Version
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Version 1.0.0",
                FontSize = 14,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 30)
            });

            // Description
            contentPanel.Children.Add(new TextBlock
            {
                Text = "A powerful tool to help you discover and connect to Minecraft servers on your local network.",
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(20, 0, 20, 30)
            });

            contentPanel.Children.Add(new Separator { Margin = new Thickness(0, 10, 0, 20) });

            // Features
            contentPanel.Children.Add(new TextBlock
            {
                Text = "✨ Features:",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var features = new[]
            {
                "🔍 Network scanning with auto-detection",
                "📡 Host your own Minecraft server",
                "⚡ Real-time ping monitoring",
                "👥 Player count tracking",
                "⭐ Favorites management",
                "🛡️ IP whitelist filtering",
                "🔄 Auto-refresh capability",
                "📋 One-click IP copy",
                "🎨 Customizable server icons",
                "🖥️ Real-time server terminal logs"
            };

            foreach (var feature in features)
            {
                contentPanel.Children.Add(new TextBlock
                {
                    Text = feature,
                    Margin = new Thickness(20, 5, 0, 5)
                });
            }

            contentPanel.Children.Add(new Separator { Margin = new Thickness(0, 20, 0, 20) });

            // Credits
            contentPanel.Children.Add(new TextBlock
            {
                Text = "Created for Minecraft players",
                FontSize = 13,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            });

            contentPanel.Children.Add(new TextBlock
            {
                Text = "Built with C# .NET 8 & WPF",
                FontSize = 12,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            });

            // GitHub/Support buttons
            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 0)
            };

            var btnDocs = new Button
            {
                Content = "📖 Documentation",
                Width = 150
            };
            btnDocs.Click += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "https://github.com/rillToMe",
                        UseShellExecute = true
                    });
                }
                catch
                {
                    MessageBox.Show("Cannot open link. Please visit: https://github.com/rillToMe", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            };

            var btnSupport = new Button
            {
                Content = "💬 Support",
                Width = 150
            };
            btnSupport.Click += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "https://github.com/rillToMe",
                        UseShellExecute = true
                    });
                }
                catch
                {
                    MessageBox.Show("Cannot open link. Please visit: https://github.com/rillToMe", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            };

            buttonPanel.Children.Add(btnDocs);
            buttonPanel.Children.Add(btnSupport);
            contentPanel.Children.Add(buttonPanel);

            contentPanel.Children.Add(new Separator { Margin = new Thickness(0, 30, 0, 20) });

            // License
            contentPanel.Children.Add(new TextBlock
            {
                Text = "License: MIT",
                FontSize = 11,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            // Dynamic copyright year
            var currentYear = DateTime.Now.Year;
            contentPanel.Children.Add(new TextBlock
            {
                Text = $"© {currentYear} DitDev. All rights reserved.",
                FontSize = 11,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 0)
            });
        }
    }

    public class AppSettings
    {
        // General
        public bool AutoStartWithWindows { get; set; } = false;
        public bool MinimizeToTray { get; set; } = true;
        public bool ShowNotifications { get; set; } = true;
        public int DefaultPort { get; set; } = 25565;

        // Scanning
        public bool AutoScanOnStartup { get; set; } = false;
        public int ScanTimeoutSeconds { get; set; } = 1;
        public int AutoRefreshIntervalSeconds { get; set; } = 10;
        public int ConcurrentScanThreads { get; set; } = 50;

        // Network
        public bool UseCustomSubnet { get; set; } = false;
        public string CustomSubnet { get; set; } = "192.168.1";
        public int PingUpdateIntervalSeconds { get; set; } = 3;

        // Appearance
        public string Theme { get; set; } = "Dark";
        public bool ShowServerIcons { get; set; } = true;
        public bool CompactView { get; set; } = false;
    }
}