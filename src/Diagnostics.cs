using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ZapretControlCenter
{
    public static class DiagnosticsService
    {
        public static List<DiagnosticResult> Run(ZapretContext context)
        {
            var results = new List<DiagnosticResult>();
            ServiceInfo info = context.GetServiceInfo();
            bool bypassRunning = context.IsBypassRunning();
            ServiceState windivert = ZapretContext.GetServiceState("WinDivert");

            if (!info.Installed)
                results.Add(new DiagnosticResult("Служба zapret", "Служба не установлена.", DiagnosticSeverity.Warning));
            else if (info.State == ServiceState.Running)
                results.Add(new DiagnosticResult("Служба zapret", "Установлена и запущена. Стратегия: " + (info.Strategy ?? "неизвестна") + ".", DiagnosticSeverity.Ok));
            else
                results.Add(new DiagnosticResult("Служба zapret", "Установлена, но не запущена (состояние: " + info.State + ").", DiagnosticSeverity.Warning));

            results.Add(bypassRunning
                ? new DiagnosticResult("Процесс обхода", "winws2.exe запущен.", DiagnosticSeverity.Ok)
                : new DiagnosticResult("Процесс обхода", "winws2.exe не найден в процессах.", DiagnosticSeverity.Warning));

            switch (windivert)
            {
                case ServiceState.Running:
                    results.Add(new DiagnosticResult("WinDivert", "Драйвер WinDivert запущен.", DiagnosticSeverity.Ok));
                    break;
                case ServiceState.NotInstalled:
                    results.Add(new DiagnosticResult("WinDivert", "Служба WinDivert не установлена. Она создаётся при первом запуске обхода.", DiagnosticSeverity.Info));
                    break;
                default:
                    results.Add(new DiagnosticResult("WinDivert", "Служба WinDivert в состоянии " + windivert + ".", DiagnosticSeverity.Warning));
                    break;
            }

            ServiceState bfe = ZapretContext.GetServiceState("BFE");
            results.Add(bfe == ServiceState.Running
                ? new DiagnosticResult("Base Filtering Engine", "Служба BFE запущена.", DiagnosticSeverity.Ok)
                : new DiagnosticResult("Base Filtering Engine", "Служба BFE не запущена. Без неё zapret не работает.", DiagnosticSeverity.Error));

            CheckProxy(results);
            CheckTcpTimestamps(results);
            CheckAdguard(results);
            CheckServices(results, bypassRunning, windivert);
            CheckPath(results, context);
            CheckWinDivertFile(results, context);
            CheckSecureDns(results);
            CheckHosts(results, context);
            CheckDiscordCache(results);
            return results;
        }

        private static void CheckProxy(List<DiagnosticResult> results)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", false))
                {
                    object enabled = key == null ? null : key.GetValue("ProxyEnable");
                    if (enabled != null && Convert.ToInt32(enabled) == 1)
                    {
                        object server = key.GetValue("ProxyServer");
                        string serverText = server == null ? "не указан" : Convert.ToString(server);
                        results.Add(new DiagnosticResult("Системный прокси", "Прокси включён: " + serverText + ". Убедитесь, что он работает, или отключите его.", DiagnosticSeverity.Warning));
                        return;
                    }
                }
            }
            catch
            {
            }
            results.Add(new DiagnosticResult("Системный прокси", "Системный прокси выключен.", DiagnosticSeverity.Ok));
        }

        private static void CheckTcpTimestamps(List<DiagnosticResult> results)
        {
            string output = RunHidden("cmd.exe", "/c chcp 437>nul & netsh interface tcp show global", 437);
            bool found = false;
            bool enabled = false;
            foreach (string line in output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.IndexOf("timestamps", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    found = true;
                    enabled = line.IndexOf("enabled", StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
                }
            }

            if (!found)
                results.Add(new DiagnosticResult("TCP timestamps", "Не удалось прочитать состояние. Проверьте вручную: netsh interface tcp show global.", DiagnosticSeverity.Info));
            else if (enabled)
                results.Add(new DiagnosticResult("TCP timestamps", "TCP timestamps включены.", DiagnosticSeverity.Ok));
            else
                results.Add(new DiagnosticResult("TCP timestamps", "TCP timestamps выключены. Для zapret их рекомендуется включить: netsh interface tcp set global timestamps=enabled.", DiagnosticSeverity.Warning));
        }

        private static void CheckAdguard(List<DiagnosticResult> results)
        {
            try
            {
                Process[] processes = Process.GetProcessesByName("AdguardSvc");
                if (processes.Length > 0)
                {
                    results.Add(new DiagnosticResult("Adguard", "Найден процесс AdguardSvc. Adguard может мешать Discord.", DiagnosticSeverity.Error));
                    foreach (Process p in processes)
                        p.Dispose();
                }
                else
                {
                    results.Add(new DiagnosticResult("Adguard", "Adguard не запущен.", DiagnosticSeverity.Ok));
                }
            }
            catch
            {
                results.Add(new DiagnosticResult("Adguard", "Не удалось проверить процесс Adguard.", DiagnosticSeverity.Info));
            }
        }

        private static void CheckServices(List<DiagnosticResult> results, bool bypassRunning, ServiceState windivert)
        {
            var conflicts = new List<string>();
            var vpn = new List<string>();
            bool killer = false;
            bool intel = false;
            bool checkpoint = false;
            bool smartbyte = false;

            try
            {
                foreach (ServiceController service in ServiceController.GetServices())
                {
                    string name;
                    string display;
                    try
                    {
                        name = service.ServiceName;
                        display = service.DisplayName;
                    }
                    catch
                    {
                        service.Dispose();
                        continue;
                    }

                    string both = (name + " " + display).ToLowerInvariant();
                    if (both.Contains("killer"))
                        killer = true;
                    if (both.Contains("intel") && both.Contains("connectivity") && both.Contains("network"))
                        intel = true;
                    if (both.Contains("tracsrvwrapper") || both.Contains("epwd"))
                        checkpoint = true;
                    if (both.Contains("smartbyte"))
                        smartbyte = true;
                    if ((both.Contains("vpn") || both.Contains("happ")) && !vpn.Contains(name))
                        vpn.Add(name);

                    if (String.Equals(name, "GoodbyeDPI", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(name, "discordfix_zapret", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(name, "winws1", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(name, "winws2", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!conflicts.Contains(name))
                            conflicts.Add(name);
                    }
                    service.Dispose();
                }
            }
            catch
            {
                results.Add(new DiagnosticResult("Конфликтующие службы", "Не удалось полностью прочитать список служб.", DiagnosticSeverity.Info));
            }

            if (killer)
                results.Add(new DiagnosticResult("Killer", "Найдены службы Killer. Они конфликтуют с zapret.", DiagnosticSeverity.Error));
            else
                results.Add(new DiagnosticResult("Killer", "Конфликтующие службы Killer не найдены.", DiagnosticSeverity.Ok));

            if (intel)
                results.Add(new DiagnosticResult("Intel Connectivity", "Найдена служба Intel Connectivity Network. Она конфликтует с zapret.", DiagnosticSeverity.Error));
            else
                results.Add(new DiagnosticResult("Intel Connectivity", "Intel Connectivity Network не найдена.", DiagnosticSeverity.Ok));

            if (checkpoint)
                results.Add(new DiagnosticResult("Check Point", "Найдены службы Check Point. Они конфликтуют с zapret.", DiagnosticSeverity.Error));
            else
                results.Add(new DiagnosticResult("Check Point", "Check Point не найден.", DiagnosticSeverity.Ok));

            if (smartbyte)
                results.Add(new DiagnosticResult("SmartByte", "Найдены службы SmartByte. Они конфликтуют с zapret.", DiagnosticSeverity.Error));
            else
                results.Add(new DiagnosticResult("SmartByte", "SmartByte не найден.", DiagnosticSeverity.Ok));

            if (conflicts.Count > 0)
                results.Add(new DiagnosticResult("Другие обходы", "Найдены службы: " + String.Join(", ", conflicts.ToArray()) + ". Их нужно удалить.", DiagnosticSeverity.Error));
            else
                results.Add(new DiagnosticResult("Другие обходы", "Другие службы обхода не найдены.", DiagnosticSeverity.Ok));

            if (vpn.Count > 0)
                results.Add(new DiagnosticResult("VPN", "Найдены VPN-службы: " + String.Join(", ", vpn.ToArray()) + ". Некоторые VPN конфликтуют с zapret.", DiagnosticSeverity.Warning));
            else
                results.Add(new DiagnosticResult("VPN", "VPN-службы не найдены.", DiagnosticSeverity.Ok));

            if (!bypassRunning && (windivert == ServiceState.Running || windivert == ServiceState.StopPending))
                results.Add(new DiagnosticResult("Конфликт WinDivert", "WinDivert активен, но обход не запущен. Возможно, драйвер удерживает другой обход.", DiagnosticSeverity.Warning));
            else
                results.Add(new DiagnosticResult("Конфликт WinDivert", "Конфликтов WinDivert не обнаружено.", DiagnosticSeverity.Ok));
        }

        private static void CheckPath(List<DiagnosticResult> results, ZapretContext context)
        {
            if (Regex.IsMatch(context.RootPath, @"[а-яА-ЯёЁ]"))
                results.Add(new DiagnosticResult("Путь установки", "Путь содержит кириллицу. Если обход не работает, перенесите zapret в C:\\zapret.", DiagnosticSeverity.Warning));
            else
                results.Add(new DiagnosticResult("Путь установки", "Путь не содержит кириллицу.", DiagnosticSeverity.Ok));

            string oneDrive = Environment.GetEnvironmentVariable("OneDrive");
            if (!String.IsNullOrEmpty(oneDrive) &&
                context.RootPath.StartsWith(oneDrive.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new DiagnosticResult("OneDrive", "Zapret находится в папке OneDrive. Это может мешать работе.", DiagnosticSeverity.Warning));
            }
            else
            {
                results.Add(new DiagnosticResult("OneDrive", "Zapret не находится в OneDrive.", DiagnosticSeverity.Ok));
            }
        }

        private static void CheckWinDivertFile(List<DiagnosticResult> results, ZapretContext context)
        {
            try
            {
                string[] files = Directory.GetFiles(context.BinPath, "*.sys", SearchOption.TopDirectoryOnly);
                if (files.Length == 0)
                    results.Add(new DiagnosticResult("WinDivert64.sys", "Файл драйвера не найден в папке bin.", DiagnosticSeverity.Error));
                else
                    results.Add(new DiagnosticResult("WinDivert64.sys", "Файл драйвера найден.", DiagnosticSeverity.Ok));
            }
            catch
            {
                results.Add(new DiagnosticResult("WinDivert64.sys", "Не удалось проверить файл драйвера.", DiagnosticSeverity.Info));
            }
        }

        private static void CheckSecureDns(List<DiagnosticResult> results)
        {
            int found = 0;
            try
            {
                using (RegistryKey root = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\Dnscache\InterfaceSpecificParameters", false))
                {
                    if (root != null)
                    {
                        foreach (string name in root.GetSubKeyNames())
                        {
                            using (RegistryKey sub = root.OpenSubKey(name, false))
                            {
                                if (sub == null)
                                    continue;
                                object flags = sub.GetValue("DohFlags");
                                if (flags != null && Convert.ToInt32(flags) > 0)
                                    found++;
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            if (found > 0)
                results.Add(new DiagnosticResult("Secure DNS", "Найдены настройки secure DNS (" + found + " интерфейсов).", DiagnosticSeverity.Ok));
            else
                results.Add(new DiagnosticResult("Secure DNS", "Secure DNS не настроен. Если YouTube или Discord не открываются, настройте DNS в браузере или Windows.", DiagnosticSeverity.Warning));
        }

        private static void CheckHosts(List<DiagnosticResult> results, ZapretContext context)
        {
            try
            {
                string hosts = context.GetHostsPath();
                if (!File.Exists(hosts))
                {
                    results.Add(new DiagnosticResult("Файл hosts", "Файл hosts не найден.", DiagnosticSeverity.Warning));
                    return;
                }
                string text = File.ReadAllText(hosts);
                if (text.IndexOf("youtube.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.IndexOf("youtu.be", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    results.Add(new DiagnosticResult("Файл hosts", "В hosts есть записи youtube.com или youtu.be. Это может мешать YouTube.", DiagnosticSeverity.Warning));
                }
                else
                {
                    results.Add(new DiagnosticResult("Файл hosts", "Записей YouTube в hosts нет.", DiagnosticSeverity.Ok));
                }
            }
            catch
            {
                results.Add(new DiagnosticResult("Файл hosts", "Не удалось прочитать файл hosts.", DiagnosticSeverity.Info));
            }
        }

        private static void CheckDiscordCache(List<DiagnosticResult> results)
        {
            var dirs = new List<string>();
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (string name in new[] { "discord", "discordptb", "discordcanary", "discorddevelopment" })
            {
                string path = Path.Combine(appData, name);
                if (Directory.Exists(path))
                    dirs.Add(path);
            }

            if (dirs.Count > 0)
                results.Add(new DiagnosticResult("Кэш Discord", "Найден кэш Discord: " + String.Join("; ", dirs.ToArray()) + ". При проблемах со звуком кэш можно очистить.", DiagnosticSeverity.Info));
            else
                results.Add(new DiagnosticResult("Кэш Discord", "Установки Discord не найдены.", DiagnosticSeverity.Ok));
        }

        private static string RunHidden(string fileName, string arguments, int encodingCodePage)
        {
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                if (encodingCodePage > 0)
                {
                    try
                    {
                        info.StandardOutputEncoding = Encoding.GetEncoding(encodingCodePage);
                        info.StandardErrorEncoding = Encoding.GetEncoding(encodingCodePage);
                    }
                    catch
                    {
                    }
                }

                using (var process = Process.Start(info))
                {
                    if (process == null)
                        return "";
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(5000);
                    return output;
                }
            }
            catch
            {
                return "";
            }
        }
    }
}
