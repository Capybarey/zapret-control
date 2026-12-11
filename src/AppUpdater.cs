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
            public string AssetName { get; set; }
            public string PageUrl { get; set; }
            public bool IsExe { get; set; }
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

                    string zipUrl = null;
                    foreach (Match match in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
                    {
                        string url = match.Groups[1].Value.Replace("\\/", "/");
                        if (url.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            info.DownloadUrl = url;
                            info.AssetName = FileNameOf(url);
                            info.IsExe = true;
                            break;
                        }
                        if (zipUrl == null && url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                            zipUrl = url;
                    }

                    if (String.IsNullOrEmpty(info.DownloadUrl) && zipUrl != null)
                    {
                        info.DownloadUrl = zipUrl;
                        info.AssetName = FileNameOf(zipUrl);
                        info.IsExe = false;
                    }

                    if (String.IsNullOrEmpty(info.Version))
                        info.Error = "Не удалось определить версию последнего релиза.";
                    else if (String.IsNullOrEmpty(info.DownloadUrl))
                        info.Error = "В последнем релизе нет EXE или ZIP-файла.";
                }
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
            }

            return info;
        }

        private static string FileNameOf(string url)
        {
            int slash = url.LastIndexOf('/');
            return slash >= 0 ? url.Substring(slash + 1) : url;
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

        /// <summary>
        /// Скачивает обновление. Для EXE возвращает путь к файлу, для ZIP — к распакованной папке.
        /// </summary>
        public static async Task<string> PrepareAsync(string downloadUrl, bool isExe, Action<string> status)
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

            if (status != null)
                status("Скачиваю обновление…");

            if (isExe)
            {
                string exePath = Path.Combine(root, "ZAPRETControl.new.exe");
                await DownloadFileAsync(downloadUrl, exePath);
                return exePath;
            }

            string zipPath = Path.Combine(root, "update.zip");
            await DownloadFileAsync(downloadUrl, zipPath);

            if (status != null)
                status("Распаковываю обновление…");

            string files = Path.Combine(root, "files");
            Directory.CreateDirectory(files);
            ZipFile.ExtractToDirectory(zipPath, files);
            return files;
        }

        private static async Task DownloadFileAsync(string url, string path)
        {
            using (var client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromMinutes(5);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ZAPRET-Control/" + CurrentVersion);
                using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
                {
                    response.EnsureSuccessStatusCode();
                    using (Stream input = await response.Content.ReadAsStreamAsync())
                    using (var output = File.Create(path))
                    {
                        await input.CopyToAsync(output);
                    }
                }
            }
        }

        public static void Apply(string payloadPath, bool isExe, Action<string> status)
        {
            if (status != null)
                status("Перезапускаю приложение…");

            string targetDir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
            string exeName = Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName);
            if (String.IsNullOrEmpty(targetDir) || String.IsNullOrEmpty(exeName))
                throw new InvalidOperationException("Не удалось определить папку приложения.");

            string source;
            if (isExe)
            {
                if (!File.Exists(payloadPath))
                    throw new InvalidOperationException("Скачанный EXE не найден.");
                source = payloadPath;
            }
            else
            {
                source = FindAppFolder(payloadPath, exeName);
                if (!File.Exists(Path.Combine(source, exeName)))
                    throw new InvalidOperationException("В архиве не найден " + exeName + ".");
            }

            string scriptPath = Path.Combine(Path.GetTempPath(), "zapret-control-update.ps1");
            File.WriteAllText(scriptPath, UpdaterScript, new UTF8Encoding(false));

            var startInfo = new ProcessStartInfo("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath + "\""
                + " -WaitPid " + Process.GetCurrentProcess().Id
                + " -Source \"" + source + "\""
                + " -Target \"" + targetDir + "\""
                + " -ExeName \"" + exeName + "\""
                + " -Mode " + (isExe ? "exe" : "zip"));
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
@"param([int]$WaitPid, [string]$Source, [string]$Target, [string]$ExeName, [string]$Mode)
$log = Join-Path $env:TEMP 'zapret-control-update.log'
function LogLine([string]$m) {
  try { Add-Content -LiteralPath $log -Value ('[' + (Get-Date -Format 'HH:mm:ss') + '] ' + $m) -Encoding UTF8 } catch { }
}
try {
  LogLine ('wait for pid ' + $WaitPid + ', mode ' + $Mode)
  try {
    $p = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue
    if ($p) { $p.WaitForExit(30000) | Out-Null }
  } catch { }
  Start-Sleep -Milliseconds 700

  if ($Mode -eq 'exe') {
    $dest = Join-Path $Target $ExeName
    $ok = $false
    for ($i = 0; $i -lt 12; $i++) {
      try {
        Copy-Item -LiteralPath $Source -Destination $dest -Force -ErrorAction Stop
        $ok = $true
        break
      } catch {
        Start-Sleep -Milliseconds 700
      }
    }
    if (-not $ok) { throw 'cannot replace exe' }
    LogLine 'exe replaced'
    Start-Process -FilePath $dest -WorkingDirectory $Target
    Remove-Item -LiteralPath $Source -Force -ErrorAction SilentlyContinue
  } else {
    $exclude = @('*-user.txt','ipset-all.txt','ipset-all.txt.backup')
    LogLine ('copy ' + $Source + ' -> ' + $Target)
    robocopy $Source $Target /E /R:1 /W:1 /XF $exclude /NFL /NDL /NJH /NJS /NP | Out-Null
    LogLine ('robocopy exit ' + $LASTEXITCODE)
    Start-Process -FilePath (Join-Path $Target $ExeName) -WorkingDirectory $Target
    Start-Sleep -Seconds 2
    Remove-Item -LiteralPath (Split-Path $Source -Parent) -Recurse -Force -ErrorAction SilentlyContinue
  }

  Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
} catch {
  LogLine ('error: ' + $_.Exception.Message)
}";
    }
}
