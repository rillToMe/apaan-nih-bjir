using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;

namespace MinecraftLANHelper.Services
{
    public class LoggerService
    {
        private static LoggerService _instance;
        public static LoggerService Instance => _instance ??= new LoggerService();

        private ObservableCollection<LogEntry> _logs = new ObservableCollection<LogEntry>();
        private const string LOG_FILE = "server_logs.txt";
        private const int MAX_LOGS = 1000; // Keep last 1000 logs in memory

        public ObservableCollection<LogEntry> Logs => _logs;

        private LoggerService()
        {
            LoadLogsFromFile();
        }

        public void Log(LogLevel level, string message, string serverName = null)
        {
            var entry = new LogEntry
            {
                Timestamp = DateTime.Now,
                Level = level,
                Message = message,
                ServerName = serverName
            };

            // Add to memory
            _logs.Add(entry);

            // Keep only last MAX_LOGS
            if (_logs.Count > MAX_LOGS)
            {
                _logs.RemoveAt(0);
            }

            // Write to file
            WriteToFile(entry);

            // Trigger event for real-time updates
            OnNewLog?.Invoke(this, entry);
        }

        public event EventHandler<LogEntry> OnNewLog;

        public void LogServerCreated(string serverName, string ip, int port, int maxPlayers)
        {
            Log(LogLevel.Success, $"Server '{serverName}' created successfully!", serverName);
            Log(LogLevel.Info, $"IP: {ip}:{port} | Max Players: {maxPlayers}", serverName);
            Log(LogLevel.Info, "Waiting for players to join...", serverName);
        }

        public void LogPlayerJoin(string serverName, string playerName, string playerIP)
        {
            Log(LogLevel.PlayerJoin, $"Player '{playerName}' joined from {playerIP}", serverName);
        }

        public void LogPlayerLeft(string serverName, string playerName, string reason = "Disconnected")
        {
            Log(LogLevel.PlayerLeft, $"Player '{playerName}' left ({reason})", serverName);
        }

        public void LogServerOnline(string serverName)
        {
            Log(LogLevel.Success, $"Server is now ONLINE and accepting connections", serverName);
        }

        public void LogServerOffline(string serverName, string reason = "Stopped")
        {
            Log(LogLevel.Warning, $"Server went OFFLINE ({reason})", serverName);
        }

        public void LogScanStart()
        {
            Log(LogLevel.Info, "Network scan started...");
        }

        public void LogScanComplete(int serversFound)
        {
            Log(LogLevel.Success, $"Network scan completed - {serversFound} server(s) found");
        }

        public void LogServerFound(string serverName, string ip, int port)
        {
            Log(LogLevel.Info, $"Server discovered: {serverName} at {ip}:{port}");
        }

        public void LogError(string message, string serverName = null)
        {
            Log(LogLevel.Error, message, serverName);
        }

        public void LogWarning(string message, string serverName = null)
        {
            Log(LogLevel.Warning, message, serverName);
        }

        public void LogInfo(string message, string serverName = null)
        {
            Log(LogLevel.Info, message, serverName);
        }

        public void LogSuccess(string message, string serverName = null)
        {
            Log(LogLevel.Success, message, serverName);
        }

        private void WriteToFile(LogEntry entry)
        {
            try
            {
                var logLine = $"[{entry.Timestamp:yyyy-MM-dd HH:mm:ss}] [{entry.Level}] " +
                             $"{(entry.ServerName != null ? $"[{entry.ServerName}] " : "")}{entry.Message}";

                File.AppendAllText(LOG_FILE, logLine + Environment.NewLine);
            }
            catch { }
        }

        private void LoadLogsFromFile()
        {
            try
            {
                if (File.Exists(LOG_FILE))
                {
                    var lines = File.ReadAllLines(LOG_FILE).TakeLast(MAX_LOGS);
                    foreach (var line in lines)
                    {
                        // Parse log line (simple parsing)
                        if (line.Length > 20)
                        {
                            _logs.Add(new LogEntry
                            {
                                Timestamp = DateTime.Now,
                                Level = LogLevel.Info,
                                Message = line
                            });
                        }
                    }
                }
            }
            catch { }
        }

        public void ClearLogs()
        {
            _logs.Clear();
            try
            {
                File.Delete(LOG_FILE);
            }
            catch { }
        }

        public ObservableCollection<LogEntry> GetServerLogs(string serverName)
        {
            var filtered = new ObservableCollection<LogEntry>();
            foreach (var log in _logs.Where(l => l.ServerName == serverName))
            {
                filtered.Add(log);
            }
            return filtered;
        }
    }

    public class LogEntry
    {
        public DateTime Timestamp { get; set; }
        public LogLevel Level { get; set; }
        public string Message { get; set; }
        public string ServerName { get; set; }

        public string FormattedTime => Timestamp.ToString("HH:mm:ss");
        public string FormattedTimestamp => Timestamp.ToString("yyyy-MM-dd HH:mm:ss");

        public string LevelIcon
        {
            get
            {
                return Level switch
                {
                    LogLevel.Info => "ℹ️",
                    LogLevel.Success => "✅",
                    LogLevel.Warning => "⚠️",
                    LogLevel.Error => "❌",
                    LogLevel.PlayerJoin => "👋",
                    LogLevel.PlayerLeft => "👋",
                    _ => "📝"
                };
            }
        }

        public string LevelColor
        {
            get
            {
                return Level switch
                {
                    LogLevel.Info => "#90caf9",
                    LogLevel.Success => "#81c784",
                    LogLevel.Warning => "#ffb74d",
                    LogLevel.Error => "#e57373",
                    LogLevel.PlayerJoin => "#64b5f6",
                    LogLevel.PlayerLeft => "#ff8a65",
                    _ => "#ffffff"
                };
            }
        }

        public string DisplayText => $"[{FormattedTime}] {LevelIcon} {Message}";
    }

    public enum LogLevel
    {
        Info,
        Success,
        Warning,
        Error,
        PlayerJoin,
        PlayerLeft
    }
}