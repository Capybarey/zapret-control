using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ZapretControlCenter
{
    public static class AppUpdater
    {
        private const string LatestApi = "https://api.github.com/repos/Capybarey/zapret-control/releases/latest";

        public sealed class AppUpdateInfo
        {
            public string Version { get; set; }
            public string DownloadUrl { get; set; }
            public string PageUrl { get; set; }
            public string Error { get; set; }
        }

        static AppUpdater()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch
            {
            }
        }

        public static string CurrentVersion
        {
            get
            {
                try
                {
                    var attr = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
                        Assembly.GetExecutingAssembly(), typeof(AssemblyInformationalVersionAttribute));
                    if (attr != null && !String.IsNullOrWhiteSpace(attr.InformationalVersion))
                        return attr.InformationalVersion.Trim();
                    Version version = Assembly.GetExecutingAssembly().GetName().Version;
                    return version.Major + "." + version.Minor + "." + version.Build;
                }
                catch
                {
                    return "1.0.0";
                }
            }
        }

        public static async Task<AppUpdateInfo> CheckAsync()
        {
            var info = new AppUpdateInfo();
            try
            {
                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(20);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("ZAPRET-Control/" + CurrentVersion);
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                    string json = await client.GetStringAsync(LatestApi);

                    Match tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    if (tag.Success)
                        info.Version = tag.Groups[1].Value.Trim().TrimStart('v', 'V');

                    Match page = Regex.Match(json, "\"html_url\"\\s*:\\s*\"([^\"]+)\"");
                    if (page.Success)
                        info.PageUrl = page.Groups[1].Value.Replace("\\/", "/");

                    foreach (Match match in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
                    {
                        string url = match.Groups[1].Value.Replace("\\/", "/");
                        if (url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        {
                            info.DownloadUrl = url;
                            break;
                        }
                    }

                    if (String.IsNullOrEmpty(info.Version))
                        info.Error = "Не удалось определить версию последнего релиза.";
                    else if (String.IsNullOrEmpty(info.DownloadUrl))
                        info.Error = "В последнем релизе нет ZIP-архива.";
                }
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
            }

            return info;
        }

        public static bool IsNewer(string remote, string current)
        {
            int[] r = ParseVersion(remote);
            int[] c = ParseVersion(current);
            int length = Math.Max(r.Length, c.Length);
            for (int i = 0; i < length; i++)
            {
                int a = i < r.Length ? r[i] : 0;
                int b = i < c.Length ? c[i] : 0;
                if (a != b)
                    return a > b;
            }
            return false;
        }

        private static int[] ParseVersion(string text)
        {
            if (String.IsNullOrWhiteSpace(text))
                return new int[0];

            string clean = text.Trim().TrimStart('v', 'V');
            int dash = clean.IndexOf('-');
            if (dash >= 0)
                clean = clean.Substring(0, dash);

            string[] parts = clean.Split('.');
            var result = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int value;
                result[i] = Int32.TryParse(parts[i], out value) ? value : 0;
            }
            return result;
        }

        public static async Task<string> PrepareAsync(string downloadUrl, Action<string> status)
        {
            string root = Path.Combine(Path.GetTempPath(), "ZapretControlUpdate");
            if (Directory.Exists(root))
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch
                {
                }
            }
            Directory.CreateDirectory(root);

            string zipPath = Path.Combine(root, "update.zip");
            if (status != null)
                status("Скачиваю обновление…");

            using (var client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromMinutes(5);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ZAPRET-Control/" + CurrentVersion);
                using (var response = await client.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead))
                {
                    response.EnsureSuccessStatusCode();
                    using (Stream input = await response.Content.ReadAsStreamAsync())
                    using (var output = File.Create(zipPath))
                    {
                        await input.CopyToAsync(output);
                    }
                }
            }

            if (status != null)
                status("Распаковываю обновление…");

            string files = Path.Combine(root, "files");
            Directory.CreateDirectory(files);
            ZipFile.ExtractToDirectory(zipPath, files);
            return files;
        }

        public static void ApplyPrepared(string filesDir, string exeName, Action<string> status)
        {
            string source = FindAppFolder(filesDir, exeName);
            string target = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
            if (String.IsNullOrEmpty(target) || !File.Exists(Path.Combine(source, exeName)))
                throw new InvalidOperationException("В скачанном архиве не найден " + exeName + ".");

            if (status != null)
                status("Перезапускаю приложение…");

            string scriptPath = Path.Combine(Path.GetTempPath(), "zapret-control-update.ps1");
            File.WriteAllText(scriptPath, UpdaterScript, new UTF8Encoding(false));

            var startInfo = new ProcessStartInfo("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath + "\""
                + " -WaitPid " + Process.GetCurrentProcess().Id
                + " -Source \"" + source + "\""
                + " -Target \"" + target + "\""
                + " -ExeName \"" + exeName + "\"");
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            Process.Start(startInfo);
        }

        private static string FindAppFolder(string root, string exeName)
        {
            try
            {
                string[] found = Directory.GetFiles(root, exeName, SearchOption.AllDirectories);
                if (found.Length > 0)
                    return Path.GetDirectoryName(found[0]);
            }
            catch
            {
            }
            return root;
        }

        private const string UpdaterScript =
@"param([int]$WaitPid, [string]$Source, [string]$Target, [string]$ExeName)
$log = Join-Path $env:TEMP 'zapret-control-update.log'
function LogLine([string]$m) {
  try { Add-Content -LiteralPath $log -Value ('[' + (Get-Date -Format 'HH:mm:ss') + '] ' + $m) -Encoding UTF8 } catch { }
}
try {
  LogLine ('wait for pid ' + $WaitPid)
  try {
    $p = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue
    if ($p) { $p.WaitForExit(30000) | Out-Null }
  } catch { }
  Start-Sleep -Milliseconds 600
  $exclude = @('*-user.txt','ipset-all.txt','ipset-all.txt.backup')
  LogLine ('copy ' + $Source + ' -> ' + $Target)
  robocopy $Source $Target /E /R:1 /W:1 /XF $exclude /NFL /NDL /NJH /NJS /NP | Out-Null
  LogLine ('robocopy exit ' + $LASTEXITCODE)
  Start-Process -FilePath (Join-Path $Target $ExeName) -WorkingDirectory $Target
  Start-Sleep -Seconds 2
  Remove-Item -LiteralPath (Split-Path $Source -Parent) -Recurse -Force -ErrorAction SilentlyContinue
  Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
} catch {
  LogLine ('error: ' + $_.Exception.Message)
}";
    }
}
