using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ZapretControlCenter
{
    internal static class Program
    {
        internal static Assembly Assembly = Assembly.GetExecutingAssembly();
        internal static bool NoElevate;
        internal static bool SuppressAnimations;
        private static bool _debug;

        internal static void LogStartup(string message)
        {
            if (!_debug)
                return;
            WriteLog(message);
        }

        internal static void LogError(string message)
        {
            WriteLog(message);
        }

        private static void WriteLog(string message)
        {
            try
            {
                string path = Path.Combine(Path.GetTempPath(), "zapret-control-center.log");
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + "\r\n", Encoding.UTF8);
            }
            catch
            {
            }
        }

        [STAThread]
        private static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                LogError("AppDomain unhandled: " + e.ExceptionObject);
            };

            bool noElevate = false;
            bool elevated = false;
            string zapretPath = null;
            string previewPath = null;
            double previewHeight = 0;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (String.Equals(arg, "--no-elevate", StringComparison.OrdinalIgnoreCase))
                {
                    noElevate = true;
                }
                else if (String.Equals(arg, "--elevated", StringComparison.OrdinalIgnoreCase))
                {
                    elevated = true;
                }
                else if (String.Equals(arg, "--zapret", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    zapretPath = args[++i];
                }
                else if (String.Equals(arg, "--preview", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    previewPath = args[++i];
                }
                else if (String.Equals(arg, "--preview-height", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    double.TryParse(args[++i], out previewHeight);
                }
                else if (String.Equals(arg, "--debug", StringComparison.OrdinalIgnoreCase))
                {
                    _debug = true;
                }
            }

            if (!_debug && String.Equals(Environment.GetEnvironmentVariable("ZCC_DEBUG"), "1", StringComparison.Ordinal))
                _debug = true;

            LogStartup("Main args: " + String.Join(" | ", args));

            if (!noElevate && !elevated && !ZapretContext.IsAdmin())
            {
                if (TryStartElevated(zapretPath))
                    return;
            }

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
            {
                LogError("Dispatcher unhandled: " + e.Exception);
            };

            NoElevate = noElevate;
            var launchConfig = new AppConfig();
            ThemePreset launchTheme = ThemeManager.Resolve(launchConfig);
            app.Resources.MergedDictionaries.Add(ThemeManager.Build(launchTheme));
            app.Resources["LogoGradient"] = ThemeManager.BuildLogoGradient(launchConfig, launchTheme);
            LogStartup("Theme loaded.");

            var window = (Window)XamlReader.Parse(LoadText("main.xaml"));
            window.SourceInitialized += delegate { DarkTitleBar.Apply(window, ThemeManager.IsLight(launchTheme)); };
            TrySetIcon(window);
            if (previewHeight > 0)
                window.Height = previewHeight;
            else
            {
                double maxWidth = Math.Max(1000, SystemParameters.WorkArea.Width - 40);
                double maxHeight = Math.Max(640, SystemParameters.WorkArea.Height - 40);
                if (window.Width > maxWidth)
                    window.Width = maxWidth;
                if (window.Height > maxHeight)
                    window.Height = maxHeight;
            }
            LogStartup("Window parsed.");

            var controller = new MainController(window, zapretPath);
            SuppressAnimations = !String.IsNullOrEmpty(previewPath);
            window.Loaded += delegate
            {
                LogStartup("Window loaded, starting controller.");
                controller.Start();
                LogStartup("Controller started.");

                if (String.IsNullOrEmpty(previewPath))
                {
                    var fade = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.34));
                    fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                    window.BeginAnimation(UIElement.OpacityProperty, fade);
                }
                else
                {
                    window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
                    {
                        try
                        {
                            SavePreview(window, previewPath);
                            LogStartup("Preview saved: " + previewPath);
                        }
                        catch (Exception ex)
                        {
                            LogStartup("Preview failed: " + ex);
                        }
                        app.Shutdown();
                    }));
                }
            };

            app.MainWindow = window;
            app.Run(window);
        }

        private static void SavePreview(Window window, string path)
        {
            window.UpdateLayout();
            int width = (int)Math.Round(window.ActualWidth);
            int height = (int)Math.Round(window.ActualHeight);
            if (width <= 0)
                width = 1240;
            if (height <= 0)
                height = 800;

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!String.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            using (FileStream stream = File.Create(path))
                encoder.Save(stream);
        }

        private static bool TryStartElevated(string zapretPath)
        {
            try
            {
                var info = new ProcessStartInfo();
                info.FileName = Process.GetCurrentProcess().MainModule.FileName;
                info.UseShellExecute = true;
                info.Verb = "runas";
                string arguments = "--elevated";
                if (!String.IsNullOrEmpty(zapretPath))
                    arguments += " --zapret \"" + zapretPath + "\"";
                info.Arguments = arguments;
                Process.Start(info);
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // The user declined the UAC prompt; continue in restricted mode.
                return false;
            }
            catch
            {
                return false;
            }
        }

        internal static string LoadText(string resourceName)
        {
            using (Stream stream = Assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException("Resource not found: " + resourceName);
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                    return reader.ReadToEnd();
            }
        }

        internal static ResourceDictionary LoadDictionary(string resourceName)
        {
            var text = LoadText(resourceName);
            return (ResourceDictionary)XamlReader.Parse(text);
        }

        private static void TrySetIcon(Window window)
        {
            try
            {
                using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.Location))
                {
                    if (icon == null)
                        return;
                    window.Icon = Imaging.CreateBitmapSourceFromHIcon(
                        icon.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch
            {
                // Icon is cosmetic; ignore any failure.
            }
        }
    }

    internal static class DarkTitleBar
    {
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static void Apply(Window window)
        {
            Apply(window, false);
        }

        public static void Apply(Window window, bool light)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero)
                    return;

                int enabled = light ? 0 : 1;
                DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int));

                // Windows 11: caption, text and border color (COLORREF = 0x00BBGGRR).
                int caption = light ? 0x00FAF5F3 : 0x00120C0A;
                int text = light ? 0x00261B16 : 0x00FAF4F1;
                int border = light ? 0x00EADFD7 : 0x00392A22;
                DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
                DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
                DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int));
            }
            catch
            {
                // Older Windows versions simply keep the default title bar.
            }
        }
    }
}
