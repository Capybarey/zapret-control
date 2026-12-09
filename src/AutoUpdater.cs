using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace ZapretControlCenter
{
    public sealed class ReleaseInfo
    {
        public string Version { get; set; }
        public string DownloadUrl { get; set; }
    }

    public sealed class AutoUpdateResult
    {
        public string Version { get; set; }
        public string Strategy { get; set; }
        public string BackupPath { get; set; }
    }

    public static class AutoUpdater
    {
        private const string LatestReleaseApi = "https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest";
        private const string ExeName = "ZAPRETControl.exe";

        private static readonly string[] PersonalFiles =
        {
            @"utils\game_filter.enabled",
            @"utils\youtube_ws.enabled",
            @"utils\check_updates.enabled",
            @"lists\ipset-all.txt",
            @"lists\ipset-all.txt.backup",
            @"lists\ipset-exclude-user.txt",
            @"lists\list-exclude-user.txt",
            @"lists\list-general-user.txt",
            @"bin\ACTIVE_DISCORD_UDP.bin",
            @"bin\ACTIVE_GAME_UDP.bin"
        };

        static AutoUpdater()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch
            {
            }
        }

        public static ReleaseInfo GetLatestRelease()
        {
            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "ZapretControlCenter/1.0";
                client.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                string json = client.DownloadString(LatestReleaseApi);

                var info = new ReleaseInfo();
                Match tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                if (tag.Success)
                    info.Version = tag.Groups[1].Value.TrimStart('v', 'V');

                foreach (Match match in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
                {
                    string url = match.Groups[1].Value.Replace("\\/", "/");
                    if (url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        info.DownloadUrl = url;
                        break;
                    }
                }

                if (String.IsNullOrEmpty(info.DownloadUrl))
                    throw new InvalidOperationException("В последнем релизе не найден zip-архив.");
                return info;
            }
        }

        public static AutoUpdateResult Update(ZapretContext context, string remoteVersion, Action<string> progress)
        {
            if (context == null)
                throw new ArgumentNullException("context");

            string tempRoot = Path.Combine(Path.GetTempPath(), "zcc-update-" + Guid.NewGuid().ToString("N"));
            string extractPath = Path.Combine(tempRoot, "release");
            string backupPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZapretControlCenter",
                "backups",
                "zapret-" + context.Version + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));

            string oldStrategy = ReadInstalledStrategy();
            var personal = new Dictionary<string, byte[]>();
            string downloaded = null;

            try
            {
                Directory.CreateDirectory(tempRoot);

                progress("Получаю информацию о релизе…");
                ReleaseInfo release = GetLatestRelease();

                progress("Скачиваю обновление…");
                downloaded = Path.Combine(tempRoot, "release.zip");
                using (var client = new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent] = "ZapretControlCenter/1.0";
                    client.DownloadFile(release.DownloadUrl, downloaded);
                }

                progress("Распаковываю архив…");
                ZipFile.ExtractToDirectory(downloaded, extractPath);
                string newRoot = FindRoot(extractPath);
                if (newRoot == null)
                    throw new InvalidOperationException("В архиве не найдены service.bat и bin\\winws2.exe.");

                progress("Сохраняю настройки…");
                foreach (string relative in PersonalFiles)
                {
                    string source = Path.Combine(context.RootPath, relative);
                    if (File.Exists(source))
                        personal[relative] = File.ReadAllBytes(source);
                }

                progress("Создаю резервную копию…");
                Directory.CreateDirectory(backupPath);
                CopyDirectory(context.RootPath, backupPath, ExeName, true);

                progress("Останавливаю службу…");
                NativeService.StopAndDelete(ZapretContext.ServiceName);
                NativeService.KillBypassProcesses();

                progress("Освобождаю драйвер WinDivert…");
                NativeService.CleanupWinDivert();
                Thread.Sleep(500);

                progress("Устанавливаю новую версию…");
                DeleteContents(context.RootPath, ExeName);
                CopyDirectory(newRoot, context.RootPath, ExeName, true);

                progress("Возвращаю настройки…");
                foreach (var pair in personal)
                {
                    string target = Path.Combine(context.RootPath, pair.Key);
                    string folder = Path.GetDirectoryName(target);
                    if (!String.IsNullOrEmpty(folder))
                        Directory.CreateDirectory(folder);
                    File.WriteAllBytes(target, pair.Value);
                }

                progress("Переустанавливаю службу…");
                StrategyItem strategy = ChooseStrategy(context, oldStrategy);
                if (strategy == null)
                    throw new InvalidOperationException("В новой версии не найдены стратегии (.bat).");
                NativeService.Install(context, StrategyBuilder.Build(context, strategy.Name));

                progress("Готово.");
                return new AutoUpdateResult
                {
                    Version = String.IsNullOrEmpty(remoteVersion) ? release.Version : remoteVersion,
                    Strategy = strategy.Name,
                    BackupPath = backupPath
                };
            }
            catch (Exception ex)
            {
                string restoreNote = TryRollback(context, backupPath, oldStrategy);
                throw new InvalidOperationException(
                    "Не удалось обновить zapret: " + ex.Message + Environment.NewLine + restoreNote, ex);
            }
            finally
            {
                try
                {
                    if (downloaded != null && File.Exists(downloaded))
                        File.Delete(downloaded);
                }
                catch
                {
                }
                try
                {
                    if (Directory.Exists(tempRoot))
                        Directory.Delete(tempRoot, true);
                }
                catch
                {
                }
            }
        }

        private static string TryRollback(ZapretContext context, string backupPath, string oldStrategy)
        {
            try
            {
                if (!Directory.Exists(backupPath))
                    return "Резервная копия не найдена.";

                NativeService.StopAndDelete(ZapretContext.ServiceName);
                NativeService.KillBypassProcesses();
                NativeService.CleanupWinDivert();
                Thread.Sleep(500);
                DeleteContents(context.RootPath, ExeName);
                CopyDirectory(backupPath, context.RootPath, ExeName, true);

                StrategyItem strategy = ChooseStrategy(context, oldStrategy);
                if (strategy != null)
                    NativeService.Install(context, StrategyBuilder.Build(context, strategy.Name));

                return "Выполнен откат к предыдущей версии.";
            }
            catch (Exception ex)
            {
                return "Откат не удался: " + ex.Message + ". Бэкап: " + backupPath;
            }
        }

        private static StrategyItem ChooseStrategy(ZapretContext context, string preferred)
        {
            List<StrategyItem> strategies = context.GetStrategies();
            StrategyItem chosen = null;

            if (!String.IsNullOrEmpty(preferred))
            {
                foreach (StrategyItem item in strategies)
                {
                    if (String.Equals(item.Name, preferred, StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = item;
                        break;
                    }
                }
            }

            if (chosen == null)
            {
                foreach (StrategyItem item in strategies)
                {
                    if (String.Equals(item.Name, "general (SIMPLE FAKE)", StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = item;
                        break;
                    }
                }
            }

            if (chosen == null && strategies.Count > 0)
                chosen = strategies[0];
            return chosen;
        }

        private static string ReadInstalledStrategy()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\" + ZapretContext.ServiceName, false))
                {
                    if (key == null)
                        return null;
                    object value = key.GetValue(ZapretContext.StrategyRegistryValue);
                    return value == null ? null : Convert.ToString(value);
                }
            }
            catch
            {
                return null;
            }
        }

        private static string FindRoot(string directory)
        {
            foreach (string file in Directory.GetFiles(directory, "service.bat", SearchOption.AllDirectories))
            {
                string folder = Path.GetDirectoryName(file);
                if (File.Exists(Path.Combine(folder, "bin", "winws2.exe"))
                    || File.Exists(Path.Combine(folder, "bin", "winws.exe")))
                    return folder;
            }
            return null;
        }

        private static void DeleteContents(string directory, string keepFileName)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                try
                {
                    DeleteContentsOnce(directory, keepFileName);
                    return;
                }
                catch (UnauthorizedAccessException)
                {
                    Thread.Sleep(400);
                }
                catch (IOException)
                {
                    Thread.Sleep(400);
                }
            }
            DeleteContentsOnce(directory, keepFileName);
        }

        private static void DeleteContentsOnce(string directory, string keepFileName)
        {
            foreach (string entry in Directory.GetFileSystemEntries(directory))
            {
                string name = Path.GetFileName(entry);
                if (String.Equals(name, keepFileName, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (Directory.Exists(entry))
                    Directory.Delete(entry, true);
                else
                    File.Delete(entry);
            }
        }

        private static void CopyDirectory(string source, string destination, string skipFileName, bool overwrite)
        {
            Directory.CreateDirectory(destination);

            foreach (string file in Directory.GetFiles(source))
            {
                string name = Path.GetFileName(file);
                if (!String.IsNullOrEmpty(skipFileName) && String.Equals(name, skipFileName, StringComparison.OrdinalIgnoreCase))
                    continue;
                File.Copy(file, Path.Combine(destination, name), overwrite);
            }

            foreach (string folder in Directory.GetDirectories(source))
            {
                string name = Path.GetFileName(folder);
                CopyDirectory(folder, Path.Combine(destination, name), skipFileName, overwrite);
            }
        }
    }
}
