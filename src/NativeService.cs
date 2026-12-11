using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace ZapretControlCenter
{
    public static class NativeService
    {
        private const uint SC_MANAGER_ALL_ACCESS = 0xF003F;
        private const uint SC_MANAGER_CONNECT = 0x0001;
        private const uint SERVICE_ALL_ACCESS = 0xF01FF;
        private const uint SERVICE_WIN32_OWN_PROCESS = 0x00000010;
        private const uint SERVICE_AUTO_START = 0x00000002;
        private const uint SERVICE_ERROR_NORMAL = 0x00000001;
        private const uint SERVICE_CONFIG_DESCRIPTION = 1;
        private const uint DELETE = 0x00010000;
        private const int ERROR_SERVICE_MARKED_FOR_DELETE = 1072;

        [StructLayout(LayoutKind.Sequential)]
        private struct SERVICE_DESCRIPTION
        {
            public IntPtr lpDescription;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManager(string machineName, string databaseName, uint access);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenService(IntPtr scManager, string serviceName, uint access);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateService(
            IntPtr scManager,
            string serviceName,
            string displayName,
            uint desiredAccess,
            uint serviceType,
            uint startType,
            uint errorControl,
            string binaryPathName,
            string loadOrderGroup,
            IntPtr tagId,
            string dependencies,
            string serviceStartName,
            string password);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DeleteService(IntPtr service);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool ChangeServiceConfig2(IntPtr service, uint infoLevel, ref SERVICE_DESCRIPTION info);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool CloseServiceHandle(IntPtr handle);

        public static bool IsInstalled(string serviceName)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + serviceName, false))
                    return key != null;
            }
            catch
            {
                try
                {
                    using (var service = new ServiceController(serviceName))
                    {
                        ServiceControllerStatus status = service.Status;
                        return true;
                    }
                }
                catch
                {
                    return false;
                }
            }
        }

        public static void Install(ZapretContext context, StrategyCommand command)
        {
            if (context == null)
                throw new ArgumentNullException("context");
            if (command == null)
                throw new ArgumentNullException("command");

            StopAndDelete(ZapretContext.ServiceName);

            IntPtr scm = OpenSCManager(null, null, SC_MANAGER_ALL_ACCESS);
            if (scm == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Не удалось открыть менеджер служб.");

            IntPtr service = IntPtr.Zero;
            try
            {
                service = CreateService(
                    scm,
                    ZapretContext.ServiceName,
                    "zapret",
                    SERVICE_ALL_ACCESS,
                    SERVICE_WIN32_OWN_PROCESS,
                    SERVICE_AUTO_START,
                    SERVICE_ERROR_NORMAL,
                    command.BinPath,
                    null,
                    IntPtr.Zero,
                    null,
                    null,
                    null);

                if (service == IntPtr.Zero)
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new Win32Exception(error, "Не удалось создать службу zapret (код " + error + ").");
                }

                TrySetDescription(service, "Zapret DPI bypass software");
            }
            finally
            {
                if (service != IntPtr.Zero)
                    CloseServiceHandle(service);
                CloseServiceHandle(scm);
            }

            SetStrategyValue(command.StrategyName);

            try
            {
                Start(ZapretContext.ServiceName);
            }
            catch (Exception)
            {
                // После тестов драйвер WinDivert иногда освобождается не сразу.
                Thread.Sleep(1500);
                try
                {
                    Start(ZapretContext.ServiceName);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(BuildStartError(ex), ex);
                }
            }
        }

        private static string BuildStartError(Exception ex)
        {
            var win32 = ex as Win32Exception;
            if (win32 == null && ex.InnerException != null)
                win32 = ex.InnerException as Win32Exception;

            string reason = ex.Message;
            if (win32 != null)
            {
                string hint;
                switch (win32.NativeErrorCode)
                {
                    case 5:
                        hint = "нет прав администратора";
                        break;
                    case 1053:
                        hint = "служба не ответила вовремя";
                        break;
                    case 1066:
                        hint = "служба завершилась с ошибкой — стратегия не подошла";
                        break;
                    case 1067:
                        hint = "процесс службы неожиданно завершился";
                        break;
                    case 1072:
                        hint = "служба помечена на удаление, нужна перезагрузка";
                        break;
                    default:
                        hint = win32.Message;
                        break;
                }
                reason = "код " + win32.NativeErrorCode + " — " + hint;
            }

            string events = ReadServiceEventLog();
            var text = new StringBuilder();
            text.Append("Служба установлена, но не запустилась (").Append(reason).Append(").");
            if (!String.IsNullOrEmpty(events))
                text.Append("\nЖурнал Windows:\n").Append(events);
            else
                text.Append("\nПроверьте стратегию и журнал Windows.");
            return text.ToString();
        }

        private static string ReadServiceEventLog()
        {
            var result = new StringBuilder();
            try
            {
                using (var log = new EventLog("System"))
                {
                    int count = log.Entries.Count;
                    for (int i = count - 1; i >= 0 && i >= count - 60; i--)
                    {
                        EventLogEntry entry = log.Entries[i];
                        if (entry.TimeGenerated < DateTime.Now.AddMinutes(-10))
                            break;

                        string message = (entry.Message ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                        if (message.IndexOf("zapret", StringComparison.OrdinalIgnoreCase) < 0)
                            continue;

                        if (message.Length > 220)
                            message = message.Substring(0, 220) + "…";
                        result.AppendLine("• " + message);
                        if (result.Length > 700)
                            break;
                    }
                }
            }
            catch
            {
            }
            return result.ToString().Trim();
        }

        private static void TrySetDescription(IntPtr service, string description)
        {
            IntPtr text = IntPtr.Zero;
            try
            {
                text = Marshal.StringToHGlobalUni(description);
                var info = new SERVICE_DESCRIPTION { lpDescription = text };
                ChangeServiceConfig2(service, SERVICE_CONFIG_DESCRIPTION, ref info);
            }
            catch
            {
                // Description is cosmetic.
            }
            finally
            {
                if (text != IntPtr.Zero)
                    Marshal.FreeHGlobal(text);
            }
        }

        private static void SetStrategyValue(string strategyName)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\" + ZapretContext.ServiceName, true))
                {
                    if (key != null)
                        key.SetValue(ZapretContext.StrategyRegistryValue, strategyName, RegistryValueKind.String);
                }
            }
            catch
            {
                // The service itself is installed; the strategy label is informational.
            }
        }

        public static void Start(string serviceName)
        {
            using (var service = new ServiceController(serviceName))
            {
                service.Refresh();
                if (service.Status == ServiceControllerStatus.Running)
                    return;
                if (service.Status == ServiceControllerStatus.StartPending)
                {
                    WaitFor(service, ServiceControllerStatus.Running, 15000);
                    return;
                }

                service.Start();
                WaitFor(service, ServiceControllerStatus.Running, 15000);
            }
        }

        public static void Stop(string serviceName)
        {
            using (var service = new ServiceController(serviceName))
            {
                service.Refresh();
                if (service.Status == ServiceControllerStatus.Stopped)
                    return;
                try
                {
                    service.Stop();
                    WaitFor(service, ServiceControllerStatus.Stopped, 15000);
                }
                catch (InvalidOperationException)
                {
                    // The service disappeared while we were stopping it.
                }
            }
        }

        private static void WaitFor(ServiceController service, ServiceControllerStatus desired, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                service.Refresh();
                if (service.Status == desired)
                    return;
                if (desired == ServiceControllerStatus.Running && service.Status == ServiceControllerStatus.Stopped)
                    throw new InvalidOperationException("Служба завершилась сразу после запуска.");
                Thread.Sleep(250);
            }
            throw new System.TimeoutException("Служба не перешла в состояние " + desired + " за " + (timeoutMs / 1000) + " с.");
        }

        public static void StopAndDelete(string serviceName)
        {
            if (!IsInstalled(serviceName))
                return;

            try
            {
                Stop(serviceName);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Не удалось остановить службу " + serviceName + ": " + ex.Message, ex);
            }

            bool deleted = false;
            for (int attempt = 0; attempt < 20 && !deleted; attempt++)
            {
                IntPtr scm = OpenSCManager(null, null, SC_MANAGER_CONNECT);
                if (scm == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Не удалось открыть менеджер служб.");

                IntPtr service = IntPtr.Zero;
                try
                {
                    service = OpenService(scm, serviceName, DELETE);
                    if (service == IntPtr.Zero)
                    {
                        int openError = Marshal.GetLastWin32Error();
                        if (openError == 1060) // ERROR_SERVICE_DOES_NOT_EXIST
                        {
                            deleted = true;
                            break;
                        }
                        throw new Win32Exception(openError, "Не удалось открыть службу " + serviceName + " для удаления.");
                    }

                    if (DeleteService(service))
                    {
                        deleted = true;
                    }
                    else
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error != ERROR_SERVICE_MARKED_FOR_DELETE)
                            throw new Win32Exception(error, "Не удалось удалить службу " + serviceName + ".");
                    }
                }
                finally
                {
                    if (service != IntPtr.Zero)
                        CloseServiceHandle(service);
                    CloseServiceHandle(scm);
                }

                if (!deleted)
                    Thread.Sleep(400);
            }

            if (!deleted)
                throw new InvalidOperationException("Служба " + serviceName + " не удалилась. Закройте окна, которые могут её использовать, и повторите.");

            DateTime deadline = DateTime.UtcNow.AddSeconds(12);
            while (DateTime.UtcNow < deadline)
            {
                if (!IsInstalled(serviceName))
                    return;
                Thread.Sleep(250);
            }
        }

        public static void RemoveAll()
        {
            StopAndDelete(ZapretContext.ServiceName);
            KillBypassProcesses();
            CleanupWinDivert();
        }

        public static void CleanupWinDivert()
        {
            TryStopAndDelete("WinDivert");
            TryStopAndDelete("WinDivert14");
        }

        private static void TryStopAndDelete(string serviceName)
        {
            try
            {
                if (IsInstalled(serviceName))
                    StopAndDelete(serviceName);
            }
            catch
            {
                // WinDivert is a driver; it may be held by another process. Best effort.
            }
        }

        public static void KillBypassProcesses()
        {
            KillProcesses("winws2");
            KillProcesses("winws");
        }

        private static void KillProcesses(string name)
        {
            try
            {
                foreach (Process process in Process.GetProcessesByName(name))
                {
                    try
                    {
                        process.Kill();
                        process.WaitForExit(3000);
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
            catch
            {
            }
        }
    }
}
