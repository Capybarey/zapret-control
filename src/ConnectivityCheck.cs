using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace ZapretControlCenter
{
    public sealed class ConnectivityCheckResult
    {
        public string Name { get; set; }
        public bool Success { get; set; }
        public long Milliseconds { get; set; }
        public string Detail { get; set; }
        public bool IsInformational { get; set; }
    }

    public static class ConnectivityChecker
    {
        private sealed class HttpTarget
        {
            public string Name;
            public string Url;
        }

        private static readonly HttpTarget[] HttpTargets =
        {
            new HttpTarget { Name = "Discord", Url = "https://discord.com/api/v10/gateway" },
            new HttpTarget { Name = "YouTube", Url = "https://www.youtube.com/" },
            new HttpTarget { Name = "Google", Url = "https://www.google.com/generate_204" }
        };

        public static async Task<List<ConnectivityCheckResult>> RunAsync()
        {
            var results = new List<ConnectivityCheckResult>();
            var tasks = new List<Task<ConnectivityCheckResult>>();

            foreach (HttpTarget target in HttpTargets)
                tasks.Add(CheckHttpAsync(target));

            Task<ConnectivityCheckResult> udpTask = Task.Run(delegate { return CheckUdpStun(); });
            ConnectivityCheckResult[] httpResults = await Task.WhenAll(tasks);
            results.AddRange(httpResults);
            results.Add(await udpTask);
            return results;
        }

        private static async Task<ConnectivityCheckResult> CheckHttpAsync(HttpTarget target)
        {
            var result = new ConnectivityCheckResult { Name = target.Name };
            var watch = Stopwatch.StartNew();

            try
            {
                using (var handler = new HttpClientHandler { AllowAutoRedirect = true })
                using (var client = new HttpClient(handler))
                {
                    client.Timeout = TimeSpan.FromSeconds(6);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("ZAPRET-Control connectivity check");
                    using (HttpResponseMessage response = await client.GetAsync(target.Url, HttpCompletionOption.ResponseHeadersRead))
                    {
                        result.Success = (int)response.StatusCode < 500;
                        result.Detail = result.Success
                            ? "доступен (HTTP " + (int)response.StatusCode + ")"
                            : "ошибка HTTP " + (int)response.StatusCode;
                    }
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Detail = ShortError(ex);
            }

            watch.Stop();
            result.Milliseconds = watch.ElapsedMilliseconds;
            return result;
        }

        private static ConnectivityCheckResult CheckUdpStun()
        {
            var result = new ConnectivityCheckResult
            {
                Name = "UDP (общая проверка)",
                IsInformational = true
            };
            var watch = Stopwatch.StartNew();

            try
            {
                IPAddress[] addresses = Dns.GetHostAddresses("stun.l.google.com");
                IPAddress address = null;
                foreach (IPAddress candidate in addresses)
                {
                    if (candidate.AddressFamily == AddressFamily.InterNetwork)
                    {
                        address = candidate;
                        break;
                    }
                }

                if (address == null)
                {
                    result.Success = false;
                    result.Detail = "не удалось разрешить адрес STUN-сервера";
                    return result;
                }

                byte[] request = new byte[20];
                request[0] = 0x00;
                request[1] = 0x01; // Binding Request
                request[4] = 0x21;
                request[5] = 0x12;
                request[6] = 0xA4;
                request[7] = 0x42;
                byte[] transaction = Guid.NewGuid().ToByteArray();
                Array.Copy(transaction, 0, request, 8, 12);

                using (var udp = new UdpClient(AddressFamily.InterNetwork))
                {
                    udp.Client.ReceiveTimeout = 2500;
                    udp.Client.SendTimeout = 2500;
                    udp.Connect(address, 19302);
                    udp.Send(request, request.Length);

                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] response = udp.Receive(ref remote);
                    result.Success = response != null
                        && response.Length >= 20
                        && response[0] == 0x01
                        && response[1] == 0x01
                        && response[4] == 0x21
                        && response[5] == 0x12
                        && response[6] == 0xA4
                        && response[7] == 0x42;
                    if (result.Success)
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            if (response[8 + i] != request[8 + i])
                            {
                                result.Success = false;
                                break;
                            }
                        }
                    }
                    result.Detail = result.Success
                        ? "UDP отвечает; общий тест пройден"
                        : "получен неожиданный ответ STUN";
                }
            }
            catch (SocketException ex)
            {
                result.Success = false;
                result.Detail = ex.SocketErrorCode == SocketError.TimedOut
                    ? "нет ответа по UDP (возможна блокировка UDP или STUN)"
                    : "ошибка UDP: " + ex.SocketErrorCode;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Detail = ShortError(ex);
            }

            watch.Stop();
            result.Milliseconds = watch.ElapsedMilliseconds;
            return result;
        }

        private static string ShortError(Exception ex)
        {
            var timeout = ex as TaskCanceledException;
            if (timeout != null)
                return "тайм-аут";

            string message = ex.Message ?? "неизвестная ошибка";
            if (message.Length > 90)
                message = message.Substring(0, 90) + "…";
            return message;
        }
    }
}
