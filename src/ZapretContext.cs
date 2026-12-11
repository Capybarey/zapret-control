using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ZapretControlCenter
{
    public sealed class ZapretContext
    {
        public const string ServiceName = "zapret";
        public const string StrategyRegistryValue = "zapret-discord-youtube";

        public string RootPath { get; private set; }
        public string BinPath { get; private set; }
        public string ListsPath { get; private set; }
        public string LuaPath { get; private set; }
        public string UtilsPath { get; private set; }
        public string ServiceBatPath { get; private set; }
        public string Version { get; private set; }

        public ZapretContext(string rootPath)
        {
            RootPath = rootPath;
            BinPath = Path.Combine(rootPath, "bin");
            ListsPath = Path.Combine(rootPath, "lists");
            LuaPath = Path.Combine(rootPath, "lua");
            UtilsPath = Path.Combine(rootPath, "utils");
            ServiceBatPath = Path.Combine(rootPath, "service.bat");
            Version = ReadVersion();
        }

        public bool IsValid
        {
            get
            {
                return File.Exists(ServiceBatPath)
                    && Directory.Exists(BinPath)
                    && (File.Exists(Path.Combine(BinPath, "winws2.exe")) || File.Exists(Path.Combine(BinPath, "winws.exe")));
            }
        }

        public static ZapretContext Locate(string overridePath, AppConfig config)
        {
            var candidates = new List<string>();
            if (!String.IsNullOrWhiteSpace(overridePath))
                candidates.Add(overridePath);
            candidates.Add(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
            string parent = Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
            if (!String.IsNullOrEmpty(parent))
                candidates.Add(parent);

            // Distributed layouts keep the executable next to a "zapret" folder.
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            AddChildContexts(candidates, baseDir);
            AddChildContexts(candidates, parent);

            if (config != null && !String.IsNullOrWhiteSpace(config.ZapretPath))
                candidates.Add(config.ZapretPath);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string candidate in candidates)
            {
                string normalized;
                try
                {
                    normalized = Path.GetFullPath(candidate).TrimEnd('\\');
                }
                catch
                {
                    continue;
                }
                if (!seen.Add(normalized))
                    continue;

                var ctx = new ZapretContext(normalized);
                if (!ctx.IsValid)
                    continue;
                if (config != null && !String.Equals(config.ZapretPath, normalized, StringComparison.OrdinalIgnoreCase))
                    config.SetZapretPath(normalized);
                return ctx;
            }
            return null;
        }

        private static void AddChildContexts(List<string> candidates, string directory)
        {
            if (String.IsNullOrEmpty(directory))
                return;
            try
            {
                if (!Directory.Exists(directory))
                    return;
                foreach (string child in Directory.GetDirectories(directory))
                {
                    try
                    {
                        if (File.Exists(Path.Combine(child, "service.bat")))
                            candidates.Add(child);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        public string GetHostsPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
        }

        public string GetIpsetPath()
        {
            return Path.Combine(ListsPath, "ipset-all.txt");
        }

        public string GetIpsetBackupPath()
        {
            return Path.Combine(ListsPath, "ipset-all.txt.backup");
        }

        public string GetGameFilterPath()
        {
            return Path.Combine(UtilsPath, "game_filter.enabled");
        }

        public string GetYoutubeWsPath()
        {
            return Path.Combine(UtilsPath, "youtube_ws.enabled");
        }

        public string GetAutoUpdatePath()
        {
            return Path.Combine(UtilsPath, "check_updates.enabled");
        }

        public string GetActiveDiscordFakePath()
        {
            return Path.Combine(BinPath, "ACTIVE_DISCORD_UDP.bin");
        }

        public string GetActiveGameFakePath()
        {
            return Path.Combine(BinPath, "ACTIVE_GAME_UDP.bin");
        }

        private string ReadVersion()
        {
            try
            {
                string text = File.ReadAllText(ServiceBatPath, Encoding.Default);
                Match match = Regex.Match(text, @"LOCAL_VERSION=([^\s\r\n]+)", RegexOptions.IgnoreCase);
                if (match.Success)
                    return match.Groups[1].Value.Trim().Trim('"', '\'', ' ', '\t');
            }
            catch
            {
            }
            return "—";
        }

        public List<StrategyItem> GetStrategies()
        {
            var result = new List<StrategyItem>();
            try
            {
                foreach (string file in Directory.GetFiles(RootPath, "*.bat", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileName(file);
                    if (name.StartsWith("service", StringComparison.OrdinalIgnoreCase))
                        continue;
                    result.Add(new StrategyItem
                    {
                        Name = Path.GetFileNameWithoutExtension(name),
                        FileName = name
                    });
                }
            }
            catch
            {
            }
            result.Sort(delegate(StrategyItem a, StrategyItem b) { return NaturalComparer.Compare(a.Name, b.Name); });            return result;
        }

        public GameFilterSettings ReadGameFilter()
        {
            var settings = new GameFilterSettings();
            string path = GetGameFilterPath();
            if (!File.Exists(path))
                return settings;

            try
            {
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0)
                        continue;
                    if (String.Equals(line, "all", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.Mode = GameFilterMode.All;
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (String.Equals(key, "mode", StringComparison.OrdinalIgnoreCase))
                    {
                        if (String.Equals(value, "all", StringComparison.OrdinalIgnoreCase))
                            settings.Mode = GameFilterMode.All;
                        else if (String.Equals(value, "tcp", StringComparison.OrdinalIgnoreCase))
                            settings.Mode = GameFilterMode.Tcp;
                        else if (String.Equals(value, "udp", StringComparison.OrdinalIgnoreCase))
                            settings.Mode = GameFilterMode.Udp;
                        else
                            settings.Mode = GameFilterMode.Disabled;
                    }
                    else if (String.Equals(key, "tcp", StringComparison.OrdinalIgnoreCase))
                    {
                        string normalized = NormalizePortRange(value);
                        if (normalized != null)
                            settings.TcpRange = normalized;
                    }
                    else if (String.Equals(key, "udp", StringComparison.OrdinalIgnoreCase))
                    {
                        string normalized = NormalizePortRange(value);
                        if (normalized != null)
                            settings.UdpRange = normalized;
                    }
                }
            }
            catch
            {
            }
            return settings;
        }

        public void SaveGameFilter(GameFilterSettings settings)
        {
            string tcp = NormalizePortRange(settings.TcpRange);
            string udp = NormalizePortRange(settings.UdpRange);
            if (tcp == null)
                throw new ArgumentException("Некорректный диапазон TCP-портов.");
            if (udp == null)
                throw new ArgumentException("Некорректный диапазон UDP-портов.");

            settings.TcpRange = tcp;
            settings.UdpRange = udp;
            Directory.CreateDirectory(UtilsPath);
            string content =
                "mode=" + settings.ModeKey + "\r\n" +
                "tcp=" + tcp + "\r\n" +
                "udp=" + udp + "\r\n";
            File.WriteAllText(GetGameFilterPath(), content, new UTF8Encoding(false));
        }

        public static string NormalizePortRange(string value)
        {
            if (String.IsNullOrWhiteSpace(value))
                return null;
            string compact = value.Replace(" ", "").Replace("\t", "");
            if (!Regex.IsMatch(compact, @"^[1-9][0-9]*(?:-[1-9][0-9]*)?(?:,[1-9][0-9]*(?:-[1-9][0-9]*)?)*$"))
                return null;

            foreach (string item in compact.Split(','))
            {
                string[] bounds = item.Split('-');
                int start;
                int end;
                if (!Int32.TryParse(bounds[0], out start))
                    return null;
                end = start;
                if (bounds.Length > 1 && !Int32.TryParse(bounds[1], out end))
                    return null;
                if (start < 1 || start > 65535 || end < 1 || end > 65535 || start > end)
                    return null;
            }
            return compact;
        }

        public string ReadYoutubeWs()
        {
            string path = GetYoutubeWsPath();
            if (!File.Exists(path))
            {
                try
                {
                    SaveYoutubeWs("ws-disorder");
                }
                catch
                {
                }
                return "ws-disorder";
            }

            try
            {
                foreach (string raw in File.ReadAllLines(path))
                {
                    Match match = Regex.Match(raw.Trim(), @"^mode=([a-z][a-z0-9-]*)$", RegexOptions.IgnoreCase);
                    if (!match.Success)
                        continue;
                    string mode = match.Groups[1].Value.ToLowerInvariant();
                    if (IsValidYoutubeWs(mode))
                        return mode;
                    return "disabled";
                }
            }
            catch
            {
            }
            return "disabled";
        }

        public static bool IsValidYoutubeWs(string mode)
        {
            return mode == "disabled" || mode == "ws-fake" || mode == "ws-disorder" || mode == "ws-disorder2";
        }

        public void SaveYoutubeWs(string mode)
        {
            if (!IsValidYoutubeWs(mode))
                throw new ArgumentException("Неизвестный режим YouTube WS.");
            Directory.CreateDirectory(UtilsPath);
            File.WriteAllText(GetYoutubeWsPath(), "mode=" + mode + "\r\n", new UTF8Encoding(false));
        }

        public bool ReadAutoUpdate()
        {
            return File.Exists(GetAutoUpdatePath());
        }

        public void SetAutoUpdate(bool enabled)
        {
            Directory.CreateDirectory(UtilsPath);
            string path = GetAutoUpdatePath();
            if (enabled)
                File.WriteAllText(path, "ENABLED\r\n", new UTF8Encoding(false));
            else if (File.Exists(path))
                File.Delete(path);
        }

        public IpsetMode GetIpsetMode()
        {
            string path = GetIpsetPath();
            try
            {
                if (!File.Exists(path))
                    return IpsetMode.Any;
                string text = File.ReadAllText(path);
                if (String.IsNullOrWhiteSpace(text))
                    return IpsetMode.Any;
                if (text.IndexOf("203.0.113.113/32", StringComparison.Ordinal) >= 0)
                    return IpsetMode.None;
                return IpsetMode.Loaded;
            }
            catch
            {
                return IpsetMode.Any;
            }
        }

        public void SetIpsetMode(IpsetMode target)
        {
            string currentPath = GetIpsetPath();
            string backupPath = GetIpsetBackupPath();
            IpsetMode current = GetIpsetMode();
            Directory.CreateDirectory(ListsPath);

            if (target == current)
                return;

            if (target == IpsetMode.Loaded)
            {
                if (!File.Exists(backupPath))
                    throw new InvalidOperationException("Нет резервной копии списка IPSet. Сначала обновите IPSet список.");
                if (File.Exists(currentPath))
                    File.Delete(currentPath);
                File.Move(backupPath, currentPath);
                return;
            }

            if (current == IpsetMode.Loaded && File.Exists(currentPath))
            {
                if (File.Exists(backupPath))
                    File.Delete(backupPath);
                File.Move(currentPath, backupPath);
            }

            if (target == IpsetMode.Any)
                File.WriteAllText(currentPath, "", new UTF8Encoding(false));
            else
                File.WriteAllText(currentPath, "203.0.113.113/32\r\n", new UTF8Encoding(false));
        }

        public List<string> GetFakeFiles()
        {
            var result = new List<string>();
            try
            {
                foreach (string file in Directory.GetFiles(BinPath, "*.bin", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (name.StartsWith("ACTIVE_", StringComparison.OrdinalIgnoreCase))
                        continue;
                    result.Add(name);
                }
            }
            catch
            {
            }
            result.Sort(NaturalComparer.Compare);
            return result;
        }

        public string GetActiveFakeName(string activeFileName)
        {
            try
            {
                string activePath = Path.Combine(BinPath, activeFileName);
                if (!File.Exists(activePath))
                    return null;
                string activeHash = ComputeSha256(activePath);
                foreach (string file in Directory.GetFiles(BinPath, "*.bin", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (name.StartsWith("ACTIVE_", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (String.Equals(ComputeSha256(file), activeHash, StringComparison.OrdinalIgnoreCase))
                        return name;
                }
            }
            catch
            {
            }
            return null;
        }

        public void ReplaceActiveFake(string activeFileName, string fakeName)
        {
            string source = Path.Combine(BinPath, fakeName + ".bin");
            string destination = Path.Combine(BinPath, activeFileName);
            if (!File.Exists(source))
                throw new FileNotFoundException("Не найден файл fake: " + source);
            File.Copy(source, destination, true);
        }

        private static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                var builder = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    builder.Append(b.ToString("x2"));
                return builder.ToString();
            }
        }

        public ServiceInfo GetServiceInfo()
        {
            var info = new ServiceInfo
            {
                Installed = false,
                State = ServiceState.NotInstalled,
                Strategy = null
            };

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName, false))
                {
                    if (key == null)
                        return info;
                    info.Installed = true;
                    object value = key.GetValue(StrategyRegistryValue);
                    if (value != null)
                        info.Strategy = Convert.ToString(value);
                }
            }
            catch
            {
                // Access to the registry can be denied in a restricted mode.
            }

            if (!info.Installed)
                return info;

            try
            {
                using (var service = new ServiceController(ServiceName))
                    info.State = MapState(service.Status);
            }
            catch
            {
                info.State = ServiceState.Unknown;
            }
            return info;
        }

        public static ServiceState GetServiceState(string name)
        {
            try
            {
                using (var service = new ServiceController(name))
                    return MapState(service.Status);
            }
            catch (InvalidOperationException)
            {
                return ServiceState.NotInstalled;
            }
            catch
            {
                return ServiceState.Unknown;
            }
        }

        private static ServiceState MapState(ServiceControllerStatus status)
        {
            switch (status)
            {
                case ServiceControllerStatus.Stopped: return ServiceState.Stopped;
                case ServiceControllerStatus.Running: return ServiceState.Running;
                case ServiceControllerStatus.StartPending: return ServiceState.StartPending;
                case ServiceControllerStatus.StopPending: return ServiceState.StopPending;
                case ServiceControllerStatus.Paused:
                case ServiceControllerStatus.PausePending:
                case ServiceControllerStatus.ContinuePending:
                    return ServiceState.Paused;
                default:
                    return ServiceState.Unknown;
            }
        }

        public bool IsBypassRunning()
        {
            return IsProcessRunning("winws2") || IsProcessRunning("winws");
        }

        public static bool IsProcessRunning(string processName)
        {
            try
            {
                System.Diagnostics.Process[] processes = System.Diagnostics.Process.GetProcessesByName(processName);
                bool running = processes.Length > 0;
                foreach (System.Diagnostics.Process process in processes)
                    process.Dispose();
                return running;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsAdmin()
        {
            try
            {
                var principal = new System.Security.Principal.WindowsPrincipal(
                    System.Security.Principal.WindowsIdentity.GetCurrent());
                return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    public static class NaturalComparer
    {
        public static int Compare(string x, string y)
        {
            return CompareStrings(x, y);
        }

        private static int CompareStrings(string x, string y)
        {
            if (String.IsNullOrEmpty(x) && String.IsNullOrEmpty(y))
                return 0;
            if (String.IsNullOrEmpty(x))
                return -1;
            if (String.IsNullOrEmpty(y))
                return 1;

            int i = 0;
            int j = 0;
            while (i < x.Length && j < y.Length)
            {
                char cx = x[i];
                char cy = y[j];
                if (Char.IsDigit(cx) && Char.IsDigit(cy))
                {
                    int si = i;
                    int sj = j;
                    while (i < x.Length && Char.IsDigit(x[i]))
                        i++;
                    while (j < y.Length && Char.IsDigit(y[j]))
                        j++;
                    string nx = x.Substring(si, i - si).TrimStart('0');
                    string ny = y.Substring(sj, j - sj).TrimStart('0');
                    if (nx.Length != ny.Length)
                        return nx.Length.CompareTo(ny.Length);
                    int numeric = String.Compare(nx, ny, StringComparison.Ordinal);
                    if (numeric != 0)
                        return numeric;
                }
                else
                {
                    int text = Char.ToUpperInvariant(cx).CompareTo(Char.ToUpperInvariant(cy));
                    if (text != 0)
                        return text;
                    i++;
                    j++;
                }
            }
            return (x.Length - i).CompareTo(y.Length - j);
        }
    }
}
