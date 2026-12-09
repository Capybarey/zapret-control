using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace ZapretControlCenter
{
    public static class UpdatesService
    {
        private const string VersionUrl = "https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/main/.service/version.txt";
        private const string IpsetUrl = "https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/refs/heads/main/.service/ipset-service.txt";
        private const string HostsUrl = "https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/refs/heads/main/.service/hosts";
        private const string ReleaseUrl = "https://github.com/Flowseal/zapret-discord-youtube/releases/latest";

        static UpdatesService()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch
            {
            }
        }

        public static string ReleasePage
        {
            get { return ReleaseUrl; }
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(20);
            try
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ZapretControlCenter/1.0");
            }
            catch
            {
            }
            return client;
        }

        private static string CacheBust(string url)
        {
            return url + (url.IndexOf('?') >= 0 ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks;
        }

        public static async Task<UpdateCheckResult> CheckVersionAsync(string localVersion)
        {
            var result = new UpdateCheckResult { LocalVersion = localVersion };
            try
            {
                using (var client = CreateClient())
                using (HttpResponseMessage response = await client.GetAsync(CacheBust(VersionUrl)))
                {
                    response.EnsureSuccessStatusCode();
                    result.RemoteVersion = (await response.Content.ReadAsStringAsync()).Trim();
                }
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
            }
            return result;
        }

        public static async Task<byte[]> DownloadIpsetAsync()
        {
            using (var client = CreateClient())
            using (HttpResponseMessage response = await client.GetAsync(CacheBust(IpsetUrl)))
            {
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsByteArrayAsync();
            }
        }

        public static async Task<HostsCheckResult> DownloadHostsAsync(string hostsPath)
        {
            var result = new HostsCheckResult();
            try
            {
                using (var client = CreateClient())
                using (HttpResponseMessage response = await client.GetAsync(CacheBust(HostsUrl)))
                {
                    response.EnsureSuccessStatusCode();
                    byte[] bytes = await response.Content.ReadAsByteArrayAsync();
                    result.Content = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
                }

                string[] newLines = result.Content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                if (newLines.Length == 0)
                {
                    result.Error = "Сервер вернул пустой файл hosts.";
                    return result;
                }

                result.FirstLine = newLines[0].Trim();
                result.LastLine = newLines[newLines.Length - 1].Trim();

                string current = File.Exists(hostsPath) ? File.ReadAllText(hostsPath) : "";
                bool firstFound = current.IndexOf(result.FirstLine, StringComparison.OrdinalIgnoreCase) >= 0;
                bool lastFound = current.IndexOf(result.LastLine, StringComparison.OrdinalIgnoreCase) >= 0;
                result.NeedsUpdate = !(firstFound && lastFound);
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
            }
            return result;
        }

        public static void OpenReleasePage()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = ReleaseUrl,
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }
    }
}
