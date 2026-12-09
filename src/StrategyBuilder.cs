using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ZapretControlCenter
{
    public static class StrategyBuilder
    {
        private const string YoutubeOptionsBase =
            "--wf-tcp-empty=1 --ipcache-hostname=1 --lua-init=@\"..\\lua\\wssize-compensate.lua\" --lua-init=@\"..\\lua\\wssize-retry.lua\"";

        private const string YoutubeProfileTemplate =
            "--name=GooglevideoWS --filter-tcp=443 --hostlist-domains=googlevideo.com --payload=all --in-range=-s1 --lua-desync=wssize_first_retry --lua-desync=wssize_compensate --in-range=x --lua-desync=wssize:wsize=1:scale=1 --payload=tls_client_hello {0} --new";

        public static StrategyCommand Build(ZapretContext context, string strategyName)
        {
            if (context == null)
                throw new ArgumentNullException("context");
            if (String.IsNullOrWhiteSpace(strategyName))
                throw new ArgumentException("Не выбрана стратегия.");

            string fileName = strategyName;
            if (!fileName.EndsWith(".bat", StringComparison.OrdinalIgnoreCase))
                fileName += ".bat";
            string strategyPath = Path.Combine(context.RootPath, fileName);
            if (!File.Exists(strategyPath))
                throw new FileNotFoundException("Файл стратегии не найден: " + strategyPath);

            string exeName = File.Exists(Path.Combine(context.BinPath, "winws2.exe")) ? "winws2.exe" : "winws.exe";
            string exePath = Path.Combine(context.BinPath, exeName);
            if (!File.Exists(exePath))
                throw new FileNotFoundException("Не найден " + exeName + " в папке bin.");

            GameFilterSettings gameFilter = context.ReadGameFilter();
            string youtubeMode = context.ReadYoutubeWs();
            string youtubeOptions = "";
            string youtubeProfile = "";
            if (youtubeMode != "disabled")
            {
                youtubeOptions = YoutubeOptionsBase;
                string actions;
                switch (youtubeMode)
                {
                    case "ws-fake":
                        actions = "--lua-desync=fake:blob=gz:tcp_seq=-10000:tcp_ack=-66000:ip_id=zero:repeats=5 --lua-desync=multidisorder:pos=1,midsld:ip_id=zero";
                        youtubeOptions += " --blob=gz:0x00000000";
                        break;
                    case "ws-disorder2":
                        actions = "--lua-desync=multidisorder:pos=1,sld+2,midsld+2,endhost-3:ip_id=zero";
                        break;
                    default:
                        actions = "--lua-desync=multidisorder:pos=1,midsld-1:ip_id=zero";
                        break;
                }
                youtubeProfile = String.Format(YoutubeProfileTemplate, actions);
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(strategyPath, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                throw new IOException("Не удалось прочитать стратегию: " + ex.Message, ex);
            }

            int startIndex = -1;
            int exeIndex = -1;
            string firstTail = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].TrimStart();
                if (!trimmed.StartsWith("start ", StringComparison.OrdinalIgnoreCase))
                    continue;
                int found = trimmed.IndexOf(exeName, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                    continue;
                startIndex = i;
                exeIndex = found + exeName.Length;
                firstTail = trimmed.Substring(exeIndex);
                while (firstTail.StartsWith("\"", StringComparison.Ordinal))
                    firstTail = firstTail.Substring(1);
                break;
            }

            if (startIndex < 0)
                throw new InvalidOperationException("В файле стратегии не найдена команда запуска " + exeName + ".");

            var argumentLines = new List<string>();
            bool complete = false;
            for (int i = startIndex; i < lines.Length; i++)
            {
                string line = (i == startIndex) ? firstTail : lines[i];
                string trimmedStart = line.TrimStart();
                if (String.IsNullOrWhiteSpace(trimmedStart))
                    continue;
                if (trimmedStart.StartsWith(";", StringComparison.Ordinal))
                    continue;

                bool continued = line.TrimEnd().EndsWith("^", StringComparison.Ordinal);
                if (continued)
                    line = line.TrimEnd();
                if (continued && line.Length > 0)
                    line = line.Substring(0, line.Length - 1);

                line = line.Trim();
                line = ApplyPlaceholders(line, context, gameFilter, youtubeOptions, youtubeProfile);
                if (line.Length > 0)
                    argumentLines.Add(line);

                if (!continued)
                {
                    complete = true;
                    break;
                }
            }

            if (!complete)
                throw new InvalidOperationException("Не удалось прочитать полную команду запуска из стратегии " + fileName + ".");

            string arguments = "--chdir";
            if (argumentLines.Count > 0)
                arguments += " " + String.Join(" ", argumentLines.ToArray());

            Match unresolved = Regex.Match(arguments, @"%[A-Za-z_][A-Za-z0-9_]*%");
            if (unresolved.Success)
                throw new InvalidOperationException("В стратегии осталась неизвестная переменная " + unresolved.Value + ". Проверьте файл стратегии.");

            return new StrategyCommand
            {
                StrategyName = Path.GetFileNameWithoutExtension(fileName),
                StrategyFile = strategyPath,
                ExecutablePath = exePath,
                Arguments = arguments,
                BinPath = "\"" + exePath + "\" " + arguments
            };
        }

        private static string ApplyPlaceholders(
            string line,
            ZapretContext context,
            GameFilterSettings gameFilter,
            string youtubeOptions,
            string youtubeProfile)
        {
            line = line.Replace("%BIN%", ".\\");
            line = line.Replace("%LISTS%", "..\\lists\\");
            line = line.Replace("%LUA%", "..\\lua\\");
            line = line.Replace("%GameFilter%", gameFilter.GameFilterValue);
            line = line.Replace("%GameFilterTCP%", gameFilter.GameFilterTcpValue);
            line = line.Replace("%GameFilterUDP%", gameFilter.GameFilterUdpValue);
            line = line.Replace("%YoutubeWSOptions%", youtubeOptions);
            line = line.Replace("%YoutubeWSProfile%", youtubeProfile);
            return line;
        }
    }
}
