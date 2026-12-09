using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace ZapretControlCenter
{
    public enum LogLevel
    {
        Info,
        Success,
        Warning,
        Error,
        Command
    }

    public sealed class LogEntry
    {
        public string Time { get; set; }
        public string Message { get; set; }
        public Brush Brush { get; set; }
        public LogLevel Level { get; set; }
    }

    public enum ServiceState
    {
        NotInstalled,
        Stopped,
        Running,
        StartPending,
        StopPending,
        Paused,
        Unknown
    }

    public enum GameFilterMode
    {
        Disabled,
        All,
        Tcp,
        Udp
    }

    public sealed class GameFilterSettings
    {
        public GameFilterMode Mode { get; set; }
        public string TcpRange { get; set; }
        public string UdpRange { get; set; }

        public GameFilterSettings()
        {
            Mode = GameFilterMode.Disabled;
            TcpRange = "1024-65535";
            UdpRange = "1024-65535";
        }

        public string ModeKey
        {
            get
            {
                switch (Mode)
                {
                    case GameFilterMode.All: return "all";
                    case GameFilterMode.Tcp: return "tcp";
                    case GameFilterMode.Udp: return "udp";
                    default: return "disabled";
                }
            }
        }

        public string GameFilterValue
        {
            get
            {
                switch (Mode)
                {
                    case GameFilterMode.All: return TcpRange;
                    case GameFilterMode.Tcp: return TcpRange;
                    case GameFilterMode.Udp: return UdpRange;
                    default: return "12";
                }
            }
        }

        public string GameFilterTcpValue
        {
            get
            {
                switch (Mode)
                {
                    case GameFilterMode.All:
                    case GameFilterMode.Tcp:
                        return TcpRange;
                    default:
                        return "12";
                }
            }
        }

        public string GameFilterUdpValue
        {
            get
            {
                switch (Mode)
                {
                    case GameFilterMode.All:
                    case GameFilterMode.Udp:
                        return UdpRange;
                    default:
                        return "12";
                }
            }
        }
    }

    public enum IpsetMode
    {
        Any,
        None,
        Loaded
    }

    public sealed class ServiceInfo
    {
        public bool Installed { get; set; }
        public ServiceState State { get; set; }
        public string Strategy { get; set; }
    }

    public sealed class StrategyItem
    {
        public string Name { get; set; }
        public string FileName { get; set; }

        public override string ToString()
        {
            return Name;
        }
    }

    public sealed class StrategyCommand
    {
        public string StrategyName { get; set; }
        public string StrategyFile { get; set; }
        public string ExecutablePath { get; set; }
        public string Arguments { get; set; }
        public string BinPath { get; set; }
    }

    public enum DiagnosticSeverity
    {
        Ok,
        Info,
        Warning,
        Error
    }

    public sealed class DiagnosticResult
    {
        public string Title { get; set; }
        public string Detail { get; set; }
        public DiagnosticSeverity Severity { get; set; }

        public DiagnosticResult(string title, string detail, DiagnosticSeverity severity)
        {
            Title = title;
            Detail = detail;
            Severity = severity;
        }
    }

    public sealed class UpdateCheckResult
    {
        public string LocalVersion { get; set; }
        public string RemoteVersion { get; set; }
        public string Error { get; set; }

        public bool IsNewer
        {
            get
            {
                if (!String.IsNullOrEmpty(Error) || String.IsNullOrEmpty(RemoteVersion))
                    return false;

                Version local;
                Version remote;
                if (Version.TryParse(CleanVersion(LocalVersion), out local) &&
                    Version.TryParse(CleanVersion(RemoteVersion), out remote))
                {
                    return remote > local;
                }

                return !String.Equals(LocalVersion, RemoteVersion, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static string CleanVersion(string value)
        {
            if (String.IsNullOrEmpty(value))
                return "0.0";
            string text = value.Trim();
            if (text.Length > 0 && (text[0] == 'v' || text[0] == 'V'))
                text = text.Substring(1);
            int space = text.IndexOf(' ');
            if (space > 0)
                text = text.Substring(0, space);
            return text;
        }
    }

    public sealed class HostsCheckResult
    {
        public bool NeedsUpdate { get; set; }
        public string Content { get; set; }
        public string FirstLine { get; set; }
        public string LastLine { get; set; }
        public string Error { get; set; }
    }

    public sealed class StrategyList : List<StrategyItem>
    {
    }
}
