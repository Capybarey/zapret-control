using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ZapretControlCenter
{
    public sealed class StrategyTestResult
    {
        public string Name { get; set; }
        public int Passed { get; set; }
        public int Total { get; set; }
        public string Error { get; set; }

        public bool Works
        {
            get { return Passed > 0; }
        }
    }

    public static class StrategyTester
    {
        private static readonly string[] Targets =
        {
            "https://discord.com/api/v10/gateway",
            "https://www.youtube.com/",
            "https://www.google.com/generate_204"
        };

        static StrategyTester()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch
            {
            }
        }

        public static List<StrategyTestResult> Run(ZapretContext context, Action<int, int, string> progress, CancellationToken token)
        {
            var results = new List<StrategyTestResult>();
            List<StrategyItem> strategies = context.GetStrategies();
            if (strategies.Count == 0)
                return results;

            if (token.IsCancellationRequested)
                return results;

            Cleanup(context);

            var handler = new HttpClientHandler { UseProxy = false, AllowAutoRedirect = true };
            using (var client = new HttpClient(handler))
            {
                client.Timeout = TimeSpan.FromSeconds(4);
                try
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("ZAPRET-Control");
                }
                catch
                {
                }

                int index = 0;
                foreach (StrategyItem item in strategies)
                {
                    if (token.IsCancellationRequested)
                        break;

                    index++;
                    if (progress != null)
                        progress(index, strategies.Count, item.Name);

                    var result = new StrategyTestResult { Name = item.Name, Total = Targets.Length };
                    StrategyCommand command;
                    try
                    {
                        command = StrategyBuilder.Build(context, item.Name);
                    }
                    catch (Exception ex)
                    {
                        result.Error = ex.Message;
                        results.Add(result);
                        continue;
                    }

                    Process process = null;
                    try
                    {
                        var startInfo = new ProcessStartInfo(command.ExecutablePath, command.Arguments);
                        startInfo.WorkingDirectory = context.BinPath;
                        startInfo.UseShellExecute = false;
                        startInfo.CreateNoWindow = true;
                        process = Process.Start(startInfo);

                        Thread.Sleep(2200);
                        if (token.IsCancellationRequested)
                            break;
                        if (process == null || process.HasExited)
                        {
                            result.Error = "процесс завершился";
                        }
                        else
                        {
                            result.Passed = CountWorking(client);
                        }
                    }
                    catch (Exception ex)
                    {
                        result.Error = ex.Message;
                    }
                    finally
                    {
                        KillProcess(process);
                        KillBypass();
                        Thread.Sleep(250);
                    }

                    results.Add(result);
                }
            }

            return results;
        }

        private static int CountWorking(HttpClient client)
        {
            var tasks = new List<Task<bool>>();
            foreach (string url in Targets)
                tasks.Add(CheckUrl(client, url));

            try
            {
                Task.WaitAll(tasks.ToArray(), 8000);
            }
            catch
            {
            }

            int passed = 0;
            foreach (Task<bool> task in tasks)
            {
                if (task.Status == TaskStatus.RanToCompletion && task.Result)
                    passed++;
            }
            return passed;
        }

        private static async Task<bool> CheckUrl(HttpClient client, string url)
        {
            try
            {
                using (HttpResponseMessage response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
                    return (int)response.StatusCode < 500;
            }
            catch
            {
                return false;
            }
        }

        public static void Cleanup(ZapretContext context)
        {
            try
            {
                ServiceInfo info = context.GetServiceInfo();
                if (info.Installed && info.State == ServiceState.Running)
                    NativeService.Stop(ZapretContext.ServiceName);
            }
            catch
            {
            }

            KillBypass();
            Thread.Sleep(300);
        }

        private static void KillBypass()
        {
            foreach (string name in new[] { "winws2", "winws" })
            {
                foreach (Process process in Process.GetProcessesByName(name))
                    KillProcess(process);
            }
        }

        private static void KillProcess(Process process)
        {
            if (process == null)
                return;

            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            catch
            {
            }
            finally
            {
                process.Dispose();
            }
        }
    }
}
