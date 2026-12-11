using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ZapretControlCenter
{
    public sealed class MainController
    {
        private sealed class YoutubeChoice
        {
            public string Key { get; set; }
            public string Label { get; set; }

            public override string ToString()
            {
                return Label;
            }
        }

        private readonly Window _window;
        private readonly AppConfig _config;
        private readonly ObservableCollection<LogEntry> _log = new ObservableCollection<LogEntry>();
        private readonly List<YoutubeChoice> _youtubeChoices = new List<YoutubeChoice>();
        private string _overridePath;
        private ZapretContext _ctx;
        private bool _busy;
        private bool _suppress;
        private bool _initialized;
        private bool _pending;
        private GameFilterSettings _lastGameFilter;
        private string _lastYoutube = "ws-disorder";
        private DispatcherTimer _timer;

        private Border _adminBadge;
        private TextBlock _adminBadgeText;
        private Border _adminBar;
        private TextBlock _adminBarText;
        private Button _btnElevate;
        private Button _btnTheme;
        private Button _btnUpdateNow;
        private Button _btnDiscord;
        private Button _btnGitHub;
        private string _remoteVersion;
        private StackPanel _leftStack;
        private Grid _rightColumn;
        private Canvas _effectsLayer;
        private EffectsOverlay _effects;
        private Border _headerStrategyPill;
        private TextBlock _headerStrategy;
        private Border _headerStatusPill;
        private Ellipse _headerStatusDot;
        private TextBlock _headerStatusText;
        private Border _pendingBar;
        private TextBlock _pendingBarText;
        private Button _btnApplyPending;
        private Border _updateBar;
        private TextBlock _updateBarText;
        private Button _btnOpenRelease;
        private Border _serviceStateChip;
        private Ellipse _serviceStateChipDot;
        private TextBlock _serviceStateChipText;
        private TextBlock _serviceTitle;
        private TextBlock _serviceSubtitle;
        private Ellipse _statBypassDot;
        private TextBlock _statBypassText;
        private Ellipse _statWindivertDot;
        private TextBlock _statWindivertText;
        private TextBlock _statStrategyText;
        private Button _btnStartStop;
        private TextBlock _btnStartStopIcon;
        private TextBlock _btnStartStopText;
        private Button _btnInstall;
        private TextBlock _btnInstallText;
        private Button _btnRemove;
        private ComboBox _strategyCombo;
        private TextBlock _currentStrategyLabel;
        private Button _btnApplyStrategy;
        private TextBlock _btnApplyStrategyText;
        private ToggleButton _chkGameFilter;
        private TextBlock _gameFilterValue;
        private Button _btnGameFilterExpand;
        private Border _gameFilterPanel;
        private RadioButton _segGfOff;
        private RadioButton _segGfAll;
        private RadioButton _segGfTcp;
        private RadioButton _segGfUdp;
        private TextBox _txtGfTcp;
        private TextBox _txtGfUdp;
        private TextBlock _gfValidation;
        private Button _btnSaveGf;
        private RadioButton _segIpsetAny;
        private RadioButton _segIpsetNone;
        private RadioButton _segIpsetLoaded;
        private TextBlock _ipsetHint;
        private ComboBox _youtubeCombo;
        private ToggleButton _chkAutoUpdate;
        private TextBlock _fakesHint;
        private Button _btnFakes;
        private TextBlock _ipsetUpdateStatus;
        private Button _btnUpdateIpset;
        private TextBlock _hostsUpdateStatus;
        private Button _btnUpdateHosts;
        private TextBlock _versionText;
        private Button _btnCheckUpdates;
        private TextBlock _updateCheckStatus;
        private Button _btnDiagnostics;
        private Button _btnTests;
        private Button _btnOpenFolder;
        private Button _btnCopyLog;
        private Ellipse _statusServiceDot;
        private TextBlock _statusServiceText;
        private Ellipse _statusBypassDot;
        private TextBlock _statusBypassText;
        private Ellipse _statusWindivertDot;
        private TextBlock _statusWindivertText;
        private TextBlock _statusStrategyText;
        private TextBlock _statusIpsetText;
        private TextBlock _statusGfText;
        private TextBlock _statusYoutubeText;
        private TextBlock _lastRefreshText;
        private Button _btnRefreshStatus;
        private ListBox _logList;
        private TextBlock _logEmpty;
        private Button _btnClearLog;
        private TextBlock _footerVersion;
        private TextBlock _footerZapret;
        private Button _btnFooterFolder;
        private TextBlock _busyText;
        private Border _appUpdateBar;
        private TextBlock _appUpdateText;
        private Button _btnAppUpdate;
        private Button _btnAppUpdateLater;
        private Button _btnAutoPickStrategy;
        private Button _btnQuickCheck;
        private TextBlock _quickCheckStatus;
        private bool _quickCheckRunning;
        private DispatcherTimer _appUpdateTimer;
        private AppUpdater.AppUpdateInfo _appUpdateInfo;
        private bool _appUpdateRunning;
        private int _appUpdateCountdown;
        private Button _btnCancelAutopick;
        private CancellationTokenSource _autoPickCancel;
        private bool _autoPickActive;

        public MainController(Window window, string overridePath)
        {
            _window = window;
            _overridePath = overridePath;
            _config = new AppConfig();
        }

        public void Start()
        {
            BindControls();

            _logList.ItemsSource = _log;
            _youtubeChoices.Add(new YoutubeChoice { Key = "disabled", Label = "Выключено" });
            _youtubeChoices.Add(new YoutubeChoice { Key = "ws-fake", Label = "WS Fake" });
            _youtubeChoices.Add(new YoutubeChoice { Key = "ws-disorder", Label = "WS Disorder" });
            _youtubeChoices.Add(new YoutubeChoice { Key = "ws-disorder2", Label = "WS Disorder 2" });
            _youtubeCombo.ItemsSource = _youtubeChoices;

            WireEvents();
            UpdateAdminState();

            _effects = new EffectsOverlay(_effectsLayer);
            _effects.SetEffect(_config.Effect);

            if (!InitializeContext())
            {
                Application.Current.Shutdown();
                return;
            }

            _initialized = true;
            RefreshState();
            PlayEntranceAnimation();
            Log("ZAPRET Control запущен.", LogLevel.Info);

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(15);
            _timer.Tick += delegate { LiveRefresh(); };
            _timer.Start();

            _window.StateChanged += delegate
            {
                if (_window.WindowState == WindowState.Minimized)
                {
                    if (_timer != null)
                        _timer.Stop();
                }
                else
                {
                    RefreshState();
                    if (_timer != null)
                        _timer.Start();
                }
            };

            _window.Closing += delegate
            {
                if (!_autoPickActive)
                    return;

                try
                {
                    if (_autoPickCancel != null)
                        _autoPickCancel.Cancel();
                    StrategyTester.Cleanup(_ctx);
                }
                catch
                {
                }
            };

            _window.Dispatcher.BeginInvoke(new Action(async delegate { await CheckAppUpdateAsync(); }));

            if (_ctx.ReadAutoUpdate())
            {
                Log("Автопроверка обновлений включена.", LogLevel.Info);
                _window.Dispatcher.BeginInvoke(new Action(async delegate { await CheckUpdatesAsync(true); }));
            }
        }

        private void BindControls()
        {
            _adminBadge = Find<Border>("AdminBadge");
            _adminBadgeText = Find<TextBlock>("AdminBadgeText");
            _adminBar = Find<Border>("AdminBar");
            _adminBarText = Find<TextBlock>("AdminBarText");
            _btnElevate = Find<Button>("BtnElevate");
            _btnTheme = Find<Button>("BtnTheme");
            _btnUpdateNow = Find<Button>("BtnUpdateNow");
            _btnDiscord = Find<Button>("BtnDiscord");
            _btnGitHub = Find<Button>("BtnGitHub");
            _leftStack = Find<StackPanel>("LeftStack");
            _rightColumn = Find<Grid>("RightColumn");
            _effectsLayer = Find<Canvas>("EffectsLayer");
            _headerStrategyPill = Find<Border>("HeaderStrategyPill");
            _headerStrategy = Find<TextBlock>("HeaderStrategy");
            _headerStatusPill = Find<Border>("HeaderStatusPill");
            _headerStatusDot = Find<Ellipse>("HeaderStatusDot");
            _headerStatusText = Find<TextBlock>("HeaderStatusText");
            _pendingBar = Find<Border>("PendingBar");
            _pendingBarText = Find<TextBlock>("PendingBarText");
            _btnApplyPending = Find<Button>("BtnApplyPending");
            _updateBar = Find<Border>("UpdateBar");
            _updateBarText = Find<TextBlock>("UpdateBarText");
            _btnOpenRelease = Find<Button>("BtnOpenRelease");
            _serviceStateChip = Find<Border>("ServiceStateChip");
            _serviceStateChipDot = Find<Ellipse>("ServiceStateChipDot");
            _serviceStateChipText = Find<TextBlock>("ServiceStateChipText");
            _serviceTitle = Find<TextBlock>("ServiceTitle");
            _serviceSubtitle = Find<TextBlock>("ServiceSubtitle");
            _statBypassDot = Find<Ellipse>("StatBypassDot");
            _statBypassText = Find<TextBlock>("StatBypassText");
            _statWindivertDot = Find<Ellipse>("StatWindivertDot");
            _statWindivertText = Find<TextBlock>("StatWindivertText");
            _statStrategyText = Find<TextBlock>("StatStrategyText");
            _btnStartStop = Find<Button>("BtnStartStop");
            _btnStartStopIcon = Find<TextBlock>("BtnStartStopIcon");
            _btnStartStopText = Find<TextBlock>("BtnStartStopText");
            _btnInstall = Find<Button>("BtnInstall");
            _btnInstallText = Find<TextBlock>("BtnInstallText");
            _btnRemove = Find<Button>("BtnRemove");
            _strategyCombo = Find<ComboBox>("StrategyCombo");
            _currentStrategyLabel = Find<TextBlock>("CurrentStrategyLabel");
            _btnApplyStrategy = Find<Button>("BtnApplyStrategy");
            _btnApplyStrategyText = Find<TextBlock>("BtnApplyStrategyText");
            _chkGameFilter = Find<ToggleButton>("ChkGameFilter");
            _gameFilterValue = Find<TextBlock>("GameFilterValue");
            _btnGameFilterExpand = Find<Button>("BtnGameFilterExpand");
            _gameFilterPanel = Find<Border>("GameFilterPanel");
            _segGfOff = Find<RadioButton>("SegGFOff");
            _segGfAll = Find<RadioButton>("SegGFAll");
            _segGfTcp = Find<RadioButton>("SegGFTcp");
            _segGfUdp = Find<RadioButton>("SegGFUdp");
            _txtGfTcp = Find<TextBox>("TxtGfTcp");
            _txtGfUdp = Find<TextBox>("TxtGfUdp");
            _gfValidation = Find<TextBlock>("GfValidation");
            _btnSaveGf = Find<Button>("BtnSaveGf");
            _segIpsetAny = Find<RadioButton>("SegIpsetAny");
            _segIpsetNone = Find<RadioButton>("SegIpsetNone");
            _segIpsetLoaded = Find<RadioButton>("SegIpsetLoaded");
            _ipsetHint = Find<TextBlock>("IpsetHint");
            _youtubeCombo = Find<ComboBox>("YoutubeCombo");
            _chkAutoUpdate = Find<ToggleButton>("ChkAutoUpdate");
            _fakesHint = Find<TextBlock>("FakesHint");
            _btnFakes = Find<Button>("BtnFakes");
            _ipsetUpdateStatus = Find<TextBlock>("IpsetUpdateStatus");
            _btnUpdateIpset = Find<Button>("BtnUpdateIpset");
            _hostsUpdateStatus = Find<TextBlock>("HostsUpdateStatus");
            _btnUpdateHosts = Find<Button>("BtnUpdateHosts");
            _versionText = Find<TextBlock>("VersionText");
            _btnCheckUpdates = Find<Button>("BtnCheckUpdates");
            _updateCheckStatus = Find<TextBlock>("UpdateCheckStatus");
            _btnDiagnostics = Find<Button>("BtnDiagnostics");
            _btnTests = Find<Button>("BtnTests");
            _btnQuickCheck = Find<Button>("BtnQuickCheck");
            _quickCheckStatus = Find<TextBlock>("QuickCheckStatus");
            _btnOpenFolder = Find<Button>("BtnOpenFolder");
            _btnCopyLog = Find<Button>("BtnCopyLog");
            _statusServiceDot = Find<Ellipse>("StatusServiceDot");
            _statusServiceText = Find<TextBlock>("StatusServiceText");
            _statusBypassDot = Find<Ellipse>("StatusBypassDot");
            _statusBypassText = Find<TextBlock>("StatusBypassText");
            _statusWindivertDot = Find<Ellipse>("StatusWindivertDot");
            _statusWindivertText = Find<TextBlock>("StatusWindivertText");
            _statusStrategyText = Find<TextBlock>("StatusStrategyText");
            _statusIpsetText = Find<TextBlock>("StatusIpsetText");
            _statusGfText = Find<TextBlock>("StatusGfText");
            _statusYoutubeText = Find<TextBlock>("StatusYoutubeText");
            _lastRefreshText = Find<TextBlock>("LastRefreshText");
            _btnRefreshStatus = Find<Button>("BtnRefreshStatus");
            _logList = Find<ListBox>("LogList");
            _logEmpty = Find<TextBlock>("LogEmpty");
            _btnClearLog = Find<Button>("BtnClearLog");
            _footerVersion = Find<TextBlock>("FooterVersion");
            _footerZapret = Find<TextBlock>("FooterZapret");
            _btnFooterFolder = Find<Button>("BtnFooterFolder");
            _busyText = Find<TextBlock>("BusyText");
            _appUpdateBar = Find<Border>("AppUpdateBar");
            _appUpdateText = Find<TextBlock>("AppUpdateText");
            _btnAppUpdate = Find<Button>("BtnAppUpdate");
            _btnAppUpdateLater = Find<Button>("BtnAppUpdateLater");
            _btnAutoPickStrategy = Find<Button>("BtnAutoPickStrategy");
            _btnCancelAutopick = Find<Button>("BtnCancelAutopick");
        }

        private T Find<T>(string name) where T : class
        {
            T element = _window.FindName(name) as T;
            if (element == null)
                throw new InvalidOperationException("Не найден элемент интерфейса: " + name);
            return element;
        }

        private void WireEvents()
        {
            _btnElevate.Click += delegate { RelaunchElevated(); };
            _btnTheme.Click += delegate { ShowThemeDialog(); };
            _btnUpdateNow.Click += delegate { StartAutoUpdate(); };
            _btnDiscord.Click += delegate { OpenUrl("https://discord.gg/Zpj6SAgg8F"); };
            _btnGitHub.Click += delegate { OpenUrl("https://github.com/Capybarey/zapret-control"); };
            _btnApplyPending.Click += delegate { InstallService(true); };
            _btnOpenRelease.Click += delegate { UpdatesService.OpenReleasePage(); };
            _btnStartStop.Click += delegate { StartOrStop(); };
            _btnInstall.Click += delegate { InstallService(false); };
            _btnRemove.Click += delegate { RemoveService(); };
            _btnApplyStrategy.Click += delegate { InstallService(false); };
            _btnGameFilterExpand.Click += delegate { ToggleGameFilterPanel(); };
            _btnSaveGf.Click += delegate { SaveGameFilterFromUi(); };
            _btnFakes.Click += delegate { ShowFakesDialog(); };
            _btnUpdateIpset.Click += delegate { UpdateIpset(); };
            _btnUpdateHosts.Click += delegate { CheckHosts(); };
            _btnCheckUpdates.Click += async delegate { await CheckUpdatesAsync(false); await CheckAppUpdateAsync(); };
            _btnDiagnostics.Click += delegate { ShowDiagnostics(); };
            _btnTests.Click += delegate { RunTests(); };
            _btnQuickCheck.Click += async delegate { await RunQuickConnectivityCheckAsync(); };
            _btnAutoPickStrategy.Click += delegate { AutoPickStrategy(); };
            _btnCancelAutopick.Click += delegate { CancelAutoPick(); };
            _btnAppUpdate.Click += delegate { BeginAppUpdate(); };
            _btnAppUpdateLater.Click += delegate { PostponeAppUpdate(); };
            _btnOpenFolder.Click += delegate { OpenFolder(_ctx == null ? null : _ctx.RootPath); };
            _btnFooterFolder.Click += delegate { OpenFolder(_ctx == null ? null : _ctx.RootPath); };
            _btnCopyLog.Click += delegate { CopyLog(); };
            _btnClearLog.Click += delegate { _log.Clear(); _logEmpty.Visibility = Visibility.Visible; };
            _btnRefreshStatus.Click += delegate { RefreshState(true); };

            _chkGameFilter.Checked += delegate { GameFilterToggle(true); };
            _chkGameFilter.Unchecked += delegate { GameFilterToggle(false); };
            _segGfOff.Checked += delegate { GameFilterModeChanged(); };
            _segGfAll.Checked += delegate { GameFilterModeChanged(); };
            _segGfTcp.Checked += delegate { GameFilterModeChanged(); };
            _segGfUdp.Checked += delegate { GameFilterModeChanged(); };

            _segIpsetAny.Checked += delegate { IpsetModeChanged(IpsetMode.Any); };
            _segIpsetNone.Checked += delegate { IpsetModeChanged(IpsetMode.None); };
            _segIpsetLoaded.Checked += delegate { IpsetModeChanged(IpsetMode.Loaded); };

            _youtubeCombo.SelectionChanged += delegate { YoutubeModeChanged(); };
            _chkAutoUpdate.Checked += delegate { AutoUpdateChanged(true); };
            _chkAutoUpdate.Unchecked += delegate { AutoUpdateChanged(false); };
        }

        private bool InitializeContext()
        {
            while (true)
            {
                _ctx = ZapretContext.Locate(_overridePath, _config);
                if (_ctx != null)
                {
                    _overridePath = null;
                    Log("Папка zapret: " + _ctx.RootPath, LogLevel.Info);
                    return true;
                }

                bool choose = DarkDialog.Show(
                    _window,
                    "Папка zapret не найдена",
                    "Не удалось найти zapret рядом с приложением. Укажите папку, в которой находятся service.bat, bin\\winws2.exe и папка lists.",
                    DialogKind.Question,
                    "Выбрать папку",
                    "Выйти");

                if (!choose)
                    return false;

                using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dialog.Description = "Выберите папку zapret (в ней есть service.bat)";
                    dialog.ShowNewFolderButton = false;
                    if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                        continue;

                    var candidate = new ZapretContext(dialog.SelectedPath);
                    if (!candidate.IsValid)
                    {
                        DarkDialog.Show(
                            _window,
                            "Неверная папка",
                            "В выбранной папке нет service.bat или bin\\winws2.exe. Выберите папку zapret.",
                            DialogKind.Error);
                        continue;
                    }

                    _ctx = candidate;
                    _config.SetZapretPath(candidate.RootPath);
                    Log("Папка zapret: " + candidate.RootPath, LogLevel.Info);
                    return true;
                }
            }
        }

        private void UpdateAdminState()
        {
            bool admin = ZapretContext.IsAdmin();
            if (admin)
            {
                _adminBadge.Background = Ui.Brush("SuccessSoftBrush");
                _adminBadge.BorderBrush = Ui.Brush("SuccessLineBrush");
                _adminBadgeText.Text = "Администратор";
                _adminBadgeText.Foreground = Ui.Brush("SuccessBrush");
                _adminBar.Visibility = Visibility.Collapsed;
            }
            else
            {
                _adminBadge.Background = Ui.Brush("WarningSoftBrush");
                _adminBadge.BorderBrush = Ui.Brush("WarningLineBrush");
                _adminBadgeText.Text = "Без прав администратора";
                _adminBadgeText.Foreground = Ui.Brush("WarningBrush");
                _adminBar.Visibility = Visibility.Visible;
            }
        }

        private void RelaunchElevated()
        {
            try
            {
                var info = new ProcessStartInfo();
                info.FileName = Process.GetCurrentProcess().MainModule.FileName;
                info.UseShellExecute = true;
                info.Verb = "runas";
                string arguments = "--elevated";
                if (_ctx != null)
                    arguments += " --zapret \"" + _ctx.RootPath + "\"";
                info.Arguments = arguments;
                Process.Start(info);
                Application.Current.Shutdown();
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // The user declined the UAC prompt.
            }
            catch (Exception ex)
            {
                DarkDialog.Show(_window, "Не удалось перезапустить", ex.Message, DialogKind.Error);
            }
        }

        private bool EnsureAdmin()
        {
            if (ZapretContext.IsAdmin())
                return true;

            bool confirmed = DarkDialog.Show(
                _window,
                "Нужны права администратора",
                "Для управления службой zapret приложение нужно перезапустить с правами администратора.",
                DialogKind.Question,
                "Перезапустить",
                "Отмена");

            if (confirmed)
                RelaunchElevated();
            return false;
        }

        private void ShowThemeDialog()
        {
            ThemeSelection selection = ThemeDialog.Show(_window, _config);
            if (selection == null)
                return;

            bool themeChanged = !(String.Equals(_config.Theme, selection.Key, StringComparison.OrdinalIgnoreCase)
                && String.Equals(_config.ThemeBackground, selection.Background, StringComparison.OrdinalIgnoreCase)
                && String.Equals(_config.ThemeCard, selection.Card, StringComparison.OrdinalIgnoreCase)
                && String.Equals(_config.ThemeAccent, selection.Accent, StringComparison.OrdinalIgnoreCase)
                && String.Equals(_config.ThemeText, selection.Text, StringComparison.OrdinalIgnoreCase));

            bool effectChanged = !String.Equals(_config.Effect, selection.Effect, StringComparison.OrdinalIgnoreCase);
            bool logoChanged = !(String.Equals(_config.LogoStart, selection.LogoStart, StringComparison.OrdinalIgnoreCase)
                && String.Equals(_config.LogoEnd, selection.LogoEnd, StringComparison.OrdinalIgnoreCase));

            if (!themeChanged && !effectChanged && !logoChanged)
                return;

            if (effectChanged)
            {
                _config.SetEffect(selection.Effect);
                if (_effects != null)
                    _effects.SetEffect(selection.Effect);
                Log("Эффект оформления: " + EffectName(selection.Effect) + ".", LogLevel.Info);
            }

            if (themeChanged)
            {
                _config.SetTheme(selection.Key, selection.Background, selection.Card, selection.Accent, selection.Text);
                ThemePreset preset = ThemeManager.Resolve(_config);
                ThemeManager.ApplyToApplication(preset);
                ThemeManager.ApplyLogoGradient(_config, preset);
                DarkTitleBar.Apply(_window, ThemeManager.IsLight(preset));
                UpdateAdminState();
                RefreshState();
                RecolorLog();
                if (_effects != null)
                    _effects.SetEffect(_effects.CurrentEffect);
                Log("Тема применена: " + preset.Name + ".", LogLevel.Info);
            }

            if (logoChanged)
            {
                _config.SetLogoColors(selection.LogoStart, selection.LogoEnd);
                ThemeManager.ApplyLogoGradient(_config, ThemeManager.Resolve(_config));
                Log("Логотип: обновлён градиент.", LogLevel.Info);
            }
        }

        private Brush BrushForLevel(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Success: return Ui.Brush("SuccessBrush");
                case LogLevel.Warning: return Ui.Brush("WarningBrush");
                case LogLevel.Error: return Ui.Brush("DangerBrush");
                case LogLevel.Command: return Ui.Brush("Accent2Brush");
                default: return Ui.Brush("MutedBrush");
            }
        }

        private void RecolorLog()
        {
            for (int i = 0; i < _log.Count; i++)
            {
                LogEntry entry = _log[i];
                _log[i] = new LogEntry
                {
                    Time = entry.Time,
                    Message = entry.Message,
                    Level = entry.Level,
                    Brush = BrushForLevel(entry.Level)
                };
            }
        }

        private static string EffectName(string effect)
        {
            switch (effect)
            {
                case "snow": return "снег";
                case "newyear": return "Новый год";
                case "halloween": return "Хэллоуин";
                case "rain": return "дождь";
                default: return "без эффекта";
            }
        }

        private void PlayEntranceAnimation()
        {
            if (Program.SuppressAnimations || !SystemParameters.ClientAreaAnimation)
                return;
            AnimateIn(_leftStack, 0.06);
            AnimateIn(_rightColumn, 0.14);
        }

        private void AnimateIn(UIElement element, double delaySeconds)
        {
            if (element == null)
                return;

            element.Opacity = 0;
            var translate = new TranslateTransform(0, 16);
            element.RenderTransform = translate;

            var duration = TimeSpan.FromSeconds(0.38);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var begin = TimeSpan.FromSeconds(delaySeconds);

            var fade = new DoubleAnimation(0, 1, duration);
            fade.BeginTime = begin;
            fade.EasingFunction = ease;
            var slide = new DoubleAnimation(16, 0, duration);
            slide.BeginTime = begin;
            slide.EasingFunction = ease;

            element.BeginAnimation(UIElement.OpacityProperty, fade);
            translate.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        private void RefreshState()
        {
            RefreshState(false);
        }

        private void RefreshState(bool manual)
        {
            if (_ctx == null)
                return;

            ServiceInfo info = _ctx.GetServiceInfo();
            bool bypass = _ctx.IsBypassRunning();
            ServiceState windivert = ZapretContext.GetServiceState("WinDivert");

            _lastGameFilter = _ctx.ReadGameFilter();
            _lastYoutube = _ctx.ReadYoutubeWs();

            UpdateRuntimeUi(info, bypass, windivert);
            UpdateGameFilterUi(_lastGameFilter);
            SelectYoutube(_lastYoutube);

            IpsetMode ipset = _ctx.GetIpsetMode();
            _suppress = true;
            _segIpsetAny.IsChecked = ipset == IpsetMode.Any;
            _segIpsetNone.IsChecked = ipset == IpsetMode.None;
            _segIpsetLoaded.IsChecked = ipset == IpsetMode.Loaded;
            _suppress = false;
            _ipsetHint.Text = "Текущий режим: " + IpsetName(ipset) + " · any — пусто · none — заглушка · loaded — список";

            _fakesHint.Text = "Discord: " + FakeNameDisplay("ACTIVE_DISCORD_UDP.bin") + "  ·  Game: " + FakeNameDisplay("ACTIVE_GAME_UDP.bin");

            _versionText.Text = _ctx.Version;
            _footerZapret.Text = "zapret " + _ctx.Version;
            _footerVersion.Text = "ZAPRET Control 1.0.2.17";

            _suppress = true;
            _chkAutoUpdate.IsChecked = _ctx.ReadAutoUpdate();
            _suppress = false;

            EnsureStrategyList(info.Strategy);
            UpdatePendingBar();
            _lastRefreshText.Text = "Обновлено в " + DateTime.Now.ToString("HH:mm:ss");

            if (manual)
                Log("Состояние обновлено.", LogLevel.Info);
        }

        private void LiveRefresh()
        {
            if (!_initialized || _busy || _ctx == null || !_window.IsVisible || _window.WindowState == WindowState.Minimized)
                return;

            try
            {
                ServiceInfo info = _ctx.GetServiceInfo();
                bool bypass = _ctx.IsBypassRunning();
                ServiceState windivert = ZapretContext.GetServiceState("WinDivert");
                UpdateRuntimeUi(info, bypass, windivert);
                UpdatePendingBar();
            }
            catch
            {
                // Status polling must never break the UI.
            }
        }

        private void UpdateRuntimeUi(ServiceInfo info, bool bypass, ServiceState windivert)
        {
            bool installed = info.Installed;
            bool running = info.State == ServiceState.Running;

            _serviceTitle.Text = installed ? "Служба zapret" : "Служба не установлена";

            if (!installed)
                _serviceSubtitle.Text = "Установите службу, чтобы включить обход блокировок.";
            else if (running)
                _serviceSubtitle.Text = "Служба работает и применяет выбранную стратегию.";
            else
                _serviceSubtitle.Text = "Служба установлена, но сейчас остановлена.";

            string chipText;
            if (!installed)
                chipText = "НЕ УСТАНОВЛЕНА";
            else if (running)
                chipText = "РАБОТАЕТ";
            else if (info.State == ServiceState.StartPending)
                chipText = "ЗАПУСК…";
            else if (info.State == ServiceState.StopPending)
                chipText = "ОСТАНОВКА…";
            else
                chipText = "ОСТАНОВЛЕНА";

            _serviceStateChipText.Text = chipText;
            _headerStatusText.Text = chipText;
            _statusServiceText.Text = ServiceStateText(info.State);

            Brush tone = !installed ? Ui.Brush("DimBrush") : running ? Ui.Brush("SuccessBrush") : Ui.Brush("WarningBrush");
            Brush soft = !installed ? Ui.Brush("NeutralSoftBrush") : running ? Ui.Brush("SuccessSoftBrush") : Ui.Brush("WarningSoftBrush");
            Brush line = !installed ? Ui.Brush("NeutralLineBrush") : running ? Ui.Brush("SuccessLineBrush") : Ui.Brush("WarningLineBrush");

            _serviceStateChip.Background = soft;
            _serviceStateChip.BorderBrush = line;
            _serviceStateChipText.Foreground = tone;
            _serviceStateChipDot.Fill = tone;

            _headerStatusPill.Background = soft;
            _headerStatusPill.BorderBrush = line;
            _headerStatusText.Foreground = tone;
            _headerStatusDot.Fill = tone;

            _statusServiceDot.Fill = tone;

            _statBypassText.Text = bypass ? "Активен" : "Нет";
            _statBypassDot.Fill = bypass ? Ui.Brush("SuccessBrush") : Ui.Brush("DimBrush");
            _statusBypassText.Text = bypass ? "Активен" : "Не запущен";
            _statusBypassDot.Fill = bypass ? Ui.Brush("SuccessBrush") : Ui.Brush("DimBrush");

            string windivertText;
            Brush windivertTone;
            switch (windivert)
            {
                case ServiceState.Running:
                    windivertText = "Работает";
                    windivertTone = Ui.Brush("SuccessBrush");
                    break;
                case ServiceState.NotInstalled:
                    windivertText = "Не установлен";
                    windivertTone = Ui.Brush("DimBrush");
                    break;
                case ServiceState.Unknown:
                    windivertText = "Неизвестно";
                    windivertTone = Ui.Brush("DimBrush");
                    break;
                default:
                    windivertText = "Остановлен";
                    windivertTone = Ui.Brush("WarningBrush");
                    break;
            }
            _statWindivertText.Text = windivertText;
            _statWindivertDot.Fill = windivertTone;
            _statusWindivertText.Text = windivertText;
            _statusWindivertDot.Fill = windivertTone;

            string strategy = String.IsNullOrEmpty(info.Strategy) ? "—" : info.Strategy;
            _statStrategyText.Text = strategy;
            _headerStrategy.Text = strategy;
            _statusStrategyText.Text = strategy;
            _currentStrategyLabel.Text = "Текущая стратегия: " + strategy;

            bool canManage = installed && !_busy;
            _btnStartStop.IsEnabled = canManage;
            _btnRemove.IsEnabled = canManage;
            _btnInstall.IsEnabled = !_busy;
            _btnApplyStrategy.IsEnabled = !_busy;
            _btnStartStopText.Text = running ? "Остановить" : "Запустить";
            _btnStartStopIcon.Text = running ? "\uE71A" : "\uE768";
            _btnStartStop.ToolTip = running ? "Остановить службу zapret" : "Запустить службу zapret";

            _btnInstallText.Text = installed ? "Переустановить" : "Установить";

            IpsetMode ipset = _ctx.GetIpsetMode();
            _statusIpsetText.Text = IpsetShort(ipset);
            GameFilterSettings gf = _lastGameFilter ?? _ctx.ReadGameFilter();
            _statusGfText.Text = GameFilterShort(gf);
            _statusYoutubeText.Text = YoutubeLabel(_lastYoutube);
            _busyText.Text = _busy ? "Выполняется…" : "";
        }

        private static string ServiceStateText(ServiceState state)
        {
            switch (state)
            {
                case ServiceState.Running: return "Работает";
                case ServiceState.Stopped: return "Остановлена";
                case ServiceState.StartPending: return "Запускается";
                case ServiceState.StopPending: return "Останавливается";
                case ServiceState.Paused: return "Приостановлена";
                case ServiceState.NotInstalled: return "Не установлена";
                default: return "Неизвестно";
            }
        }

        private static string IpsetName(IpsetMode mode)
        {
            switch (mode)
            {
                case IpsetMode.None: return "none";
                case IpsetMode.Loaded: return "loaded";
                default: return "any";
            }
        }

        private static string IpsetShort(IpsetMode mode)
        {
            switch (mode)
            {
                case IpsetMode.None: return "none (заглушка)";
                case IpsetMode.Loaded: return "loaded (список)";
                default: return "any (пусто)";
            }
        }

        private static string GameFilterShort(GameFilterSettings settings)
        {
            switch (settings.Mode)
            {
                case GameFilterMode.All:
                    return "TCP+UDP · " + settings.TcpRange;
                case GameFilterMode.Tcp:
                    return "TCP · " + settings.TcpRange;
                case GameFilterMode.Udp:
                    return "UDP · " + settings.UdpRange;
                default:
                    return "Выключен";
            }
        }

        private static string GameFilterLabel(GameFilterSettings settings)
        {
            switch (settings.Mode)
            {
                case GameFilterMode.All:
                    return "Включён · TCP + UDP";
                case GameFilterMode.Tcp:
                    return "Включён · только TCP";
                case GameFilterMode.Udp:
                    return "Включён · только UDP";
                default:
                    return "Выключен";
            }
        }

        private string YoutubeLabel(string mode)
        {
            for (int i = 0; i < _youtubeChoices.Count; i++)
            {
                if (_youtubeChoices[i].Key == mode)
                    return _youtubeChoices[i].Label;
            }
            return mode;
        }

        private void EnsureStrategyList(string activeStrategy)
        {
            List<StrategyItem> strategies = _ctx.GetStrategies();
            bool needsReload = _strategyCombo.Items.Count != strategies.Count;
            if (!needsReload)
            {
                for (int i = 0; i < strategies.Count; i++)
                {
                    var current = _strategyCombo.Items[i] as StrategyItem;
                    if (current == null || current.FileName != strategies[i].FileName)
                    {
                        needsReload = true;
                        break;
                    }
                }
            }

            if (needsReload)
            {
                object previous = _strategyCombo.SelectedItem;
                string previousName = previous is StrategyItem ? ((StrategyItem)previous).Name : null;

                _suppress = true;
                _strategyCombo.ItemsSource = strategies;
                StrategyItem selection = null;
                if (!String.IsNullOrEmpty(previousName))
                {
                    foreach (StrategyItem item in strategies)
                    {
                        if (String.Equals(item.Name, previousName, StringComparison.OrdinalIgnoreCase))
                        {
                            selection = item;
                            break;
                        }
                    }
                }
                if (selection == null && !String.IsNullOrEmpty(activeStrategy))
                {
                    foreach (StrategyItem item in strategies)
                    {
                        if (String.Equals(item.Name, activeStrategy, StringComparison.OrdinalIgnoreCase))
                        {
                            selection = item;
                            break;
                        }
                    }
                }
                if (selection == null && strategies.Count > 0)
                    selection = strategies[0];
                _strategyCombo.SelectedItem = selection;
                _suppress = false;
            }
            else if (_strategyCombo.SelectedItem == null && strategies.Count > 0)
            {
                _suppress = true;
                StrategyItem selection = strategies[0];
                if (!String.IsNullOrEmpty(activeStrategy))
                {
                    foreach (StrategyItem item in strategies)
                    {
                        if (String.Equals(item.Name, activeStrategy, StringComparison.OrdinalIgnoreCase))
                        {
                            selection = item;
                            break;
                        }
                    }
                }
                _strategyCombo.SelectedItem = selection;
                _suppress = false;
            }
        }

        private void UpdatePendingBar()
        {
            if (_ctx == null)
            {
                _pendingBar.Visibility = Visibility.Collapsed;
                return;
            }

            ServiceInfo info = _ctx.GetServiceInfo();
            _pendingBar.Visibility = _pending && info.Installed ? Visibility.Visible : Visibility.Collapsed;
            _pendingBarText.Text = "Настройки изменены. Чтобы применить их, переустановите службу zapret.";
        }

        private void MarkPending()
        {
            _pending = true;
            UpdatePendingBar();
        }

        private void ToggleGameFilterPanel()
        {
            _gameFilterPanel.Visibility = _gameFilterPanel.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
            if (_gameFilterPanel.Visibility == Visibility.Visible)
                ScrollToGameFilter();
        }

        private void ScrollToGameFilter()
        {
            _window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                _gameFilterPanel.BringIntoView();
            }));
        }

        private void UpdateGameFilterUi(GameFilterSettings settings)
        {
            _suppress = true;
            _chkGameFilter.IsChecked = settings.Mode != GameFilterMode.Disabled;
            _segGfOff.IsChecked = settings.Mode == GameFilterMode.Disabled;
            _segGfAll.IsChecked = settings.Mode == GameFilterMode.All;
            _segGfTcp.IsChecked = settings.Mode == GameFilterMode.Tcp;
            _segGfUdp.IsChecked = settings.Mode == GameFilterMode.Udp;
            _txtGfTcp.Text = settings.TcpRange;
            _txtGfUdp.Text = settings.UdpRange;
            _txtGfTcp.IsEnabled = settings.Mode == GameFilterMode.All || settings.Mode == GameFilterMode.Tcp;
            _txtGfUdp.IsEnabled = settings.Mode == GameFilterMode.All || settings.Mode == GameFilterMode.Udp;
            _gfValidation.Visibility = Visibility.Collapsed;
            _suppress = false;
            _gameFilterValue.Text = GameFilterLabel(settings) + (settings.Mode == GameFilterMode.Disabled ? "" : " · " + settings.TcpRange + " / " + settings.UdpRange);
            _statusGfText.Text = GameFilterShort(settings);
        }

        private void GameFilterToggle(bool enabled)
        {
            if (_suppress || _ctx == null || _lastGameFilter == null)
                return;

            GameFilterMode mode = enabled ? GameFilterMode.All : GameFilterMode.Disabled;
            string tcp;
            string udp;
            string error;
            if (!TryReadGameFilterRanges(mode, out tcp, out udp, out error))
            {
                UpdateGameFilterUi(_lastGameFilter);
                _gfValidation.Text = error;
                _gfValidation.Visibility = Visibility.Visible;
                _gameFilterPanel.Visibility = Visibility.Visible;
                ScrollToGameFilter();
                return;
            }

            var settings = new GameFilterSettings();
            settings.Mode = mode;
            settings.TcpRange = tcp;
            settings.UdpRange = udp;

            try
            {
                _ctx.SaveGameFilter(settings);
                _lastGameFilter = settings;
                UpdateGameFilterUi(settings);
                if (enabled)
                {
                    _gameFilterPanel.Visibility = Visibility.Visible;
                    ScrollToGameFilter();
                }
                MarkPending();
                Log(enabled ? "Game Filter включён (TCP + UDP)." : "Game Filter выключен.", LogLevel.Success);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось сохранить Game Filter", ex.Message);
                UpdateGameFilterUi(_lastGameFilter);
            }
        }

        private bool TryReadGameFilterRanges(GameFilterMode mode, out string tcp, out string udp, out string error)
        {
            tcp = ZapretContext.NormalizePortRange(_txtGfTcp.Text);
            udp = ZapretContext.NormalizePortRange(_txtGfUdp.Text);
            error = null;

            if (mode == GameFilterMode.All && (tcp == null || udp == null))
            {
                error = "Некорректные порты. Пример: 1024-65535 или 1024-1934,1936-65535.";
                return false;
            }
            if (mode == GameFilterMode.Tcp && tcp == null)
            {
                error = "Некорректный диапазон TCP-портов. Пример: 1024-65535.";
                return false;
            }
            if (mode == GameFilterMode.Udp && udp == null)
            {
                error = "Некорректный диапазон UDP-портов. Пример: 1024-65535.";
                return false;
            }

            if (tcp == null)
                tcp = _lastGameFilter.TcpRange;
            if (udp == null)
                udp = _lastGameFilter.UdpRange;
            return true;
        }

        private static string NormalizeOr(string value, string fallback)
        {
            string normalized = ZapretContext.NormalizePortRange(value);
            return normalized ?? fallback;
        }

        private void GameFilterModeChanged()
        {
            if (_suppress || _ctx == null || _lastGameFilter == null)
                return;

            GameFilterMode mode = GameFilterMode.Disabled;
            if (_segGfAll.IsChecked == true) mode = GameFilterMode.All;
            else if (_segGfTcp.IsChecked == true) mode = GameFilterMode.Tcp;
            else if (_segGfUdp.IsChecked == true) mode = GameFilterMode.Udp;

            _suppress = true;
            _chkGameFilter.IsChecked = mode != GameFilterMode.Disabled;
            _txtGfTcp.IsEnabled = mode == GameFilterMode.All || mode == GameFilterMode.Tcp;
            _txtGfUdp.IsEnabled = mode == GameFilterMode.All || mode == GameFilterMode.Udp;
            _suppress = false;

            string tcp;
            string udp;
            string error;
            if (!TryReadGameFilterRanges(mode, out tcp, out udp, out error))
            {
                ShowError("Проверьте порты", error);
                UpdateGameFilterUi(_lastGameFilter);
                return;
            }

            var settings = new GameFilterSettings { Mode = mode, TcpRange = tcp, UdpRange = udp };
            try
            {
                _ctx.SaveGameFilter(settings);
                _lastGameFilter = settings;
                UpdateGameFilterUi(settings);
                MarkPending();
                Log("Game Filter: " + GameFilterLabel(settings) + ".", LogLevel.Success);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось сохранить Game Filter", ex.Message);
                UpdateGameFilterUi(_lastGameFilter);
            }
        }

        private void SaveGameFilterFromUi()
        {
            if (_ctx == null || _lastGameFilter == null || _busy)
                return;

            GameFilterMode mode = GameFilterMode.Disabled;
            if (_segGfAll.IsChecked == true) mode = GameFilterMode.All;
            else if (_segGfTcp.IsChecked == true) mode = GameFilterMode.Tcp;
            else if (_segGfUdp.IsChecked == true) mode = GameFilterMode.Udp;

            string tcp;
            string udp;
            string error;
            if (!TryReadGameFilterRanges(mode, out tcp, out udp, out error))
            {
                _gfValidation.Text = error;
                _gfValidation.Visibility = Visibility.Visible;
                return;
            }

            var settings = new GameFilterSettings { Mode = mode, TcpRange = tcp, UdpRange = udp };
            try
            {
                _ctx.SaveGameFilter(settings);
                _lastGameFilter = settings;
                UpdateGameFilterUi(settings);
                MarkPending();
                Log("Настройки Game Filter сохранены (" + GameFilterLabel(settings) + ", TCP " + tcp + ", UDP " + udp + ").", LogLevel.Success);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось сохранить Game Filter", ex.Message);
            }
        }

        private void IpsetModeChanged(IpsetMode target)
        {
            if (_suppress || _ctx == null || _busy)
                return;

            IpsetMode current = _ctx.GetIpsetMode();
            if (current == target)
                return;

            try
            {
                _ctx.SetIpsetMode(target);
                Log("IPSet переключён в режим " + IpsetName(target) + ".", LogLevel.Success);
                MarkPending();
                RefreshState();
            }
            catch (Exception ex)
            {
                ShowError("Не удалось переключить IPSet", ex.Message);
                RefreshState();
            }
        }

        private void SelectYoutube(string key)
        {
            _suppress = true;
            YoutubeChoice selection = null;
            for (int i = 0; i < _youtubeChoices.Count; i++)
            {
                if (_youtubeChoices[i].Key == key)
                {
                    selection = _youtubeChoices[i];
                    break;
                }
            }
            _youtubeCombo.SelectedItem = selection;
            _suppress = false;
        }

        private void YoutubeModeChanged()
        {
            if (_suppress || _ctx == null || _busy)
                return;

            var choice = _youtubeCombo.SelectedItem as YoutubeChoice;
            if (choice == null || choice.Key == _lastYoutube)
                return;

            try
            {
                _ctx.SaveYoutubeWs(choice.Key);
                _lastYoutube = choice.Key;
                _statusYoutubeText.Text = choice.Label;
                MarkPending();
                Log("YouTube WS: " + choice.Label + ".", LogLevel.Success);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось сохранить YouTube WS", ex.Message);
                SelectYoutube(_lastYoutube);
            }
        }

        private void AutoUpdateChanged(bool enabled)
        {
            if (_suppress || _ctx == null || _busy)
                return;

            try
            {
                _ctx.SetAutoUpdate(enabled);
                Log(enabled ? "Автопроверка обновлений включена." : "Автопроверка обновлений выключена.", LogLevel.Success);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось сохранить настройку", ex.Message);
            }
        }

        private void StartOrStop()
        {
            if (_busy || !EnsureAdmin())
                return;

            ServiceInfo info = _ctx.GetServiceInfo();
            if (!info.Installed)
                return;

            bool running = info.State == ServiceState.Running;
            if (running)
            {
                RunBusy(
                    "Останавливаю службу…",
                    delegate
                    {
                        NativeService.Stop(ZapretContext.ServiceName);
                    },
                    delegate
                    {
                        Log("Служба zapret остановлена.", LogLevel.Success);
                    });
                return;
            }

            RunBusy(
                "Запускаю службу…",
                delegate
                {
                    NativeService.Start(ZapretContext.ServiceName);
                },
                delegate
                {
                    Log("Служба zapret запущена.", LogLevel.Success);
                    VerifyBypassStarted();
                },
                delegate(Exception error)
                {
                    LogStartCauses("Почему служба zapret не запустилась");
                });
        }

        private void InstallService(bool fromPending)
        {
            if (_busy || _ctx == null || !EnsureAdmin())
                return;

            var item = _strategyCombo.SelectedItem as StrategyItem;
            if (item == null)
            {
                ShowError("Не выбрана стратегия", "В папке zapret не найдены .bat-файлы стратегий. Проверьте установку zapret.");
                return;
            }

            ServiceInfo info = _ctx.GetServiceInfo();
            bool reinstall = info.Installed;
            string action = reinstall ? "Переустановить службу" : "Установить службу";
            string message = action + " zapret со стратегией «" + item.Name + "»?\n\nСлужба будет остановлена, а затем запущена с новыми параметрами.";
            if (!DarkDialog.Show(_window, action, message, DialogKind.Question, action, "Отмена"))
                return;

            StrategyCommand command;
            try
            {
                command = StrategyBuilder.Build(_ctx, item.Name);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось подготовить стратегию", ex.Message);
                return;
            }

            RunBusy(
                reinstall ? "Переустанавливаю службу…" : "Устанавливаю службу…",
                delegate
                {
                    NativeService.Install(_ctx, command);
                },
                delegate
                {
                    Log("Служба zapret установлена. Стратегия: " + item.Name + ".", LogLevel.Success);
                    Log("Команда: " + System.IO.Path.GetFileName(command.ExecutablePath) + " " + Shorten(command.Arguments, 220), LogLevel.Command);
                    _pending = false;
                    _strategyCombo.SelectedItem = item;
                    if (!fromPending)
                        _pendingBar.Visibility = Visibility.Collapsed;
                    VerifyBypassStarted();
                });
        }

        private void RemoveService()
        {
            if (_busy || _ctx == null || !EnsureAdmin())
                return;

            if (!DarkDialog.Show(
                _window,
                "Удалить службу zapret?",
                "Служба будет остановлена и удалена, процессы winws2 завершены, а драйвер WinDivert очищен. Стратегии и настройки останутся на месте.",
                DialogKind.Warning,
                "Удалить",
                "Отмена",
                true))
                return;

            RunBusy(
                "Удаляю службу…",
                delegate
                {
                    NativeService.RemoveAll();
                },
                delegate
                {
                    _pending = false;
                    Log("Служба zapret и драйвер WinDivert удалены.", LogLevel.Success);
                });
        }

        private void RunBusy(string status, Action work, Action after, Action<Exception> onError = null)
        {
            if (_busy)
                return;

            _busy = true;
            SetBusyUi(status);

            Task.Run(delegate
            {
                Exception error = null;
                try
                {
                    work();
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _busy = false;
                    SetBusyUi(null);

                    if (error != null)
                    {
                        Log("Ошибка: " + error.Message, LogLevel.Error);
                        if (onError != null)
                        {
                            try
                            {
                                onError(error);
                            }
                            catch
                            {
                            }
                        }
                        ShowError("Операция не выполнена", error.Message);
                    }
                    else
                    {
                        try
                        {
                            after();
                        }
                        catch (Exception ex)
                        {
                            Log("Ошибка: " + ex.Message, LogLevel.Error);
                            ShowError("Ошибка", ex.Message);
                        }
                    }

                    RefreshState();
                }));
            });
        }

        private void SetBusyUi(string status)
        {
            _busyText.Text = String.IsNullOrEmpty(status) ? "" : status;
            bool enabled = !_busy;
            _btnStartStop.IsEnabled = enabled;
            _btnInstall.IsEnabled = enabled;
            _btnRemove.IsEnabled = enabled;
            _btnApplyStrategy.IsEnabled = enabled;
            _btnFakes.IsEnabled = enabled;
            _btnDiagnostics.IsEnabled = enabled;
            _btnTests.IsEnabled = enabled;
            _btnQuickCheck.IsEnabled = enabled && !_quickCheckRunning;
            _btnUpdateIpset.IsEnabled = enabled;
            _btnUpdateHosts.IsEnabled = enabled;
            _btnCheckUpdates.IsEnabled = enabled;
            _btnSaveGf.IsEnabled = enabled;
            _btnRefreshStatus.IsEnabled = enabled;
            _btnAutoPickStrategy.IsEnabled = enabled;
            if (_busy)
            {
                _btnStartStop.IsEnabled = false;
                _btnRemove.IsEnabled = false;
            }
        }

        private void ShowFakesDialog()
        {
            if (_ctx == null || _busy)
                return;

            List<string> fakes = _ctx.GetFakeFiles();
            if (fakes.Count == 0)
            {
                ShowError("Fakes не найдены", "В папке bin нет файлов *.bin, кроме активных ACTIVE_*.bin.");
                return;
            }

            string currentDiscord = _ctx.GetActiveFakeName("ACTIVE_DISCORD_UDP.bin");
            string currentGame = _ctx.GetActiveFakeName("ACTIVE_GAME_UDP.bin");

            var content = new StackPanel();

            content.Children.Add(Ui.Label("Discord UDP", 12, Ui.Brush("TextBrush"), FontWeights.SemiBold));
            ComboBox discordCombo = Ui.Combo(fakes, currentDiscord, 430);
            discordCombo.Margin = new Thickness(0, 6, 0, 0);
            content.Children.Add(discordCombo);
            content.Children.Add(Ui.Muted("Текущий файл: " + (currentDiscord ?? "не найден")));
            ((TextBlock)content.Children[content.Children.Count - 1]).Margin = new Thickness(0, 4, 0, 14);

            content.Children.Add(Ui.Label("Game Filter UDP", 12, Ui.Brush("TextBrush"), FontWeights.SemiBold));
            ComboBox gameCombo = Ui.Combo(fakes, currentGame, 430);
            gameCombo.Margin = new Thickness(0, 6, 0, 0);
            content.Children.Add(gameCombo);
            content.Children.Add(Ui.Muted("Текущий файл: " + (currentGame ?? "не найден")));
            ((TextBlock)content.Children[content.Children.Count - 1]).Margin = new Thickness(0, 4, 0, 0);

            bool confirmed = DarkDialog.ShowCustom(
                _window,
                "Замена активных fakes",
                "Выберите fake-файлы для Discord и Game Filter. Файлы ACTIVE_*.bin будут перезаписаны.",
                content,
                "Заменить",
                "Отмена",
                DialogKind.Question,
                false,
                560);

            if (!confirmed)
                return;

            string discord = discordCombo.SelectedItem as string;
            string game = gameCombo.SelectedItem as string;
            if (String.IsNullOrEmpty(discord) && String.IsNullOrEmpty(game))
                return;

            try
            {
                if (!String.IsNullOrEmpty(discord))
                    _ctx.ReplaceActiveFake("ACTIVE_DISCORD_UDP.bin", discord);
                if (!String.IsNullOrEmpty(game))
                    _ctx.ReplaceActiveFake("ACTIVE_GAME_UDP.bin", game);

                Log("Активные fakes заменены. Discord: " + (discord ?? "без изменений") + ", Game: " + (game ?? "без изменений") + ".", LogLevel.Success);
                if (_ctx.GetServiceInfo().State == ServiceState.Running)
                    Log("Чтобы fake применился, перезапустите службу zapret.", LogLevel.Warning);
                RefreshState();
            }
            catch (Exception ex)
            {
                ShowError("Не удалось заменить fake", ex.Message);
            }
        }

        private async void UpdateIpset()
        {
            if (_busy || _ctx == null)
                return;

            IpsetMode current = _ctx.GetIpsetMode();
            string message = current == IpsetMode.Loaded
                ? "Скачать актуальный список IPSet и заменить текущий?"
                : "Скачать актуальный список IPSet? Режим сменится с «" + IpsetName(current) + "» на «loaded».";
            if (!DarkDialog.Show(_window, "Обновить IPSet", message, DialogKind.Question, "Обновить", "Отмена"))
                return;

            _busy = true;
            SetBusyUi("Скачиваю IPSet…");
            _ipsetUpdateStatus.Text = "Загрузка…";
            _ipsetUpdateStatus.Foreground = Ui.Brush("AccentLightBrush");

            try
            {
                byte[] data = await UpdatesService.DownloadIpsetAsync();
                string path = _ctx.GetIpsetPath();
                Directory.CreateDirectory(_ctx.ListsPath);
                string temp = path + ".tmp";
                File.WriteAllBytes(temp, data);
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(temp, path);

                _ipsetUpdateStatus.Text = "Обновлён " + DateTime.Now.ToString("HH:mm");
                _ipsetUpdateStatus.Foreground = Ui.Brush("SuccessBrush");
                Log("IPSet обновлён. Режим: loaded.", LogLevel.Success);
                MarkPending();
            }
            catch (Exception ex)
            {
                _ipsetUpdateStatus.Text = "Ошибка обновления";
                _ipsetUpdateStatus.Foreground = Ui.Brush("DangerBrush");
                Log("Не удалось обновить IPSet: " + ex.Message, LogLevel.Error);
                ShowError("Не удалось обновить IPSet", ex.Message);
            }
            finally
            {
                _busy = false;
                SetBusyUi(null);
                RefreshState();
            }
        }

        private async void CheckHosts()
        {
            if (_busy || _ctx == null)
                return;

            _busy = true;
            SetBusyUi("Проверяю hosts…");
            _hostsUpdateStatus.Text = "Проверка…";
            _hostsUpdateStatus.Foreground = Ui.Brush("AccentLightBrush");

            try
            {
                HostsCheckResult result = await UpdatesService.DownloadHostsAsync(_ctx.GetHostsPath());
                if (!String.IsNullOrEmpty(result.Error))
                    throw new InvalidOperationException(result.Error);

                if (!result.NeedsUpdate)
                {
                    _hostsUpdateStatus.Text = "Актуален";
                    _hostsUpdateStatus.Foreground = Ui.Brush("SuccessBrush");
                    Log("Файл hosts уже актуален.", LogLevel.Success);
                    DarkDialog.Show(_window, "Hosts актуален", "В файле hosts уже есть актуальные записи Telegram и Discord.", DialogKind.Success);
                    return;
                }

                _hostsUpdateStatus.Text = "Требуется обновление";
                _hostsUpdateStatus.Foreground = Ui.Brush("WarningBrush");
                Log("Файл hosts требует обновления.", LogLevel.Warning);

                bool open = DarkDialog.Show(
                    _window,
                    "Hosts требует обновления",
                    "Автоматически изменять hosts небезопасно. Открыть скачанный файл в Блокноте и папку с hosts, чтобы перенести записи вручную?",
                    DialogKind.Warning,
                    "Открыть",
                    "Отмена");

                if (open)
                {
                    string temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zapret_hosts.txt");
                    File.WriteAllText(temp, result.Content, new UTF8Encoding(false));
                    Process.Start(new ProcessStartInfo { FileName = "notepad.exe", Arguments = "\"" + temp + "\"", UseShellExecute = true });
                    Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "/select,\"" + _ctx.GetHostsPath() + "\"", UseShellExecute = true });
                    Log("Открыт файл hosts и скачанный шаблон в Блокноте.", LogLevel.Info);
                }
            }
            catch (Exception ex)
            {
                _hostsUpdateStatus.Text = "Ошибка проверки";
                _hostsUpdateStatus.Foreground = Ui.Brush("DangerBrush");
                Log("Не удалось проверить hosts: " + ex.Message, LogLevel.Error);
                ShowError("Не удалось проверить hosts", ex.Message);
            }
            finally
            {
                _busy = false;
                SetBusyUi(null);
                RefreshState();
            }
        }

        private async Task CheckUpdatesAsync(bool automatic)
        {
            if (_ctx == null)
                return;
            if (!automatic && _busy)
                return;

            if (!automatic)
            {
                _busy = true;
                SetBusyUi("Проверяю обновления…");
            }
            _updateCheckStatus.Visibility = Visibility.Visible;
            _updateCheckStatus.Text = "Проверяю версию…";
            _updateCheckStatus.Foreground = Ui.Brush("MutedBrush");

            try
            {
                UpdateCheckResult result = await UpdatesService.CheckVersionAsync(_ctx.Version);
                if (!String.IsNullOrEmpty(result.Error))
                {
                    _updateCheckStatus.Text = "Не удалось проверить обновления";
                    _updateCheckStatus.Foreground = Ui.Brush("WarningBrush");
                    Log("Проверка обновлений не удалась: " + result.Error, LogLevel.Warning);
                    if (!automatic)
                        ShowError("Не удалось проверить обновления", result.Error);
                    return;
                }

                if (result.IsNewer)
                {
                    _remoteVersion = result.RemoteVersion;
                    _updateBar.Visibility = Visibility.Visible;
                    _updateBarText.Text = "Доступна новая версия zapret: " + result.RemoteVersion + " (у вас " + result.LocalVersion + ").";
                    _updateCheckStatus.Text = "Доступна версия " + result.RemoteVersion;
                    _updateCheckStatus.Foreground = Ui.Brush("SuccessBrush");
                    Log("Доступна новая версия zapret: " + result.RemoteVersion + ".", LogLevel.Success);
                }
                else
                {
                    _remoteVersion = null;
                    _updateBar.Visibility = Visibility.Collapsed;
                    _updateCheckStatus.Text = "Установлена последняя версия (" + result.LocalVersion + ")";
                    _updateCheckStatus.Foreground = Ui.Brush("SuccessBrush");
                    Log("Проверка обновлений: установлена последняя версия " + result.LocalVersion + ".", LogLevel.Success);
                }
            }
            catch (Exception ex)
            {
                _updateCheckStatus.Text = "Не удалось проверить обновления";
                _updateCheckStatus.Foreground = Ui.Brush("WarningBrush");
                Log("Проверка обновлений не удалась: " + ex.Message, LogLevel.Warning);
            }
            finally
            {
                if (!automatic)
                {
                    _busy = false;
                    SetBusyUi(null);
                }
            }
        }

        private void StartAutoUpdate()
        {
            if (_busy || _ctx == null || !EnsureAdmin())
                return;

            if (String.IsNullOrEmpty(_remoteVersion))
            {
                _window.Dispatcher.BeginInvoke(new Action(async delegate
                {
                    await CheckUpdatesAsync(false);
                    if (!String.IsNullOrEmpty(_remoteVersion))
                        StartAutoUpdate();
                }));
                return;
            }

            string version = _remoteVersion;
            if (!DarkDialog.Show(
                _window,
                "Обновить zapret до " + version + "?",
                "Приложение скачает релиз, сохранит ваши настройки (IPSet, Game Filter, YouTube WS, fakes), сделает резервную копию и переустановит службу.",
                DialogKind.Question,
                "Обновить",
                "Отмена"))
                return;

            AutoUpdateResult result = null;
            RunBusy(
                "Обновляю zapret…",
                delegate
                {
                    result = AutoUpdater.Update(_ctx, version, delegate(string message)
                    {
                        Log(message, LogLevel.Info);
                    });
                    _ctx = new ZapretContext(_ctx.RootPath);
                    _remoteVersion = null;
                },
                delegate
                {
                    _updateBar.Visibility = Visibility.Collapsed;
                    _updateCheckStatus.Text = "Обновлено до " + _ctx.Version;
                    _updateCheckStatus.Foreground = Ui.Brush("SuccessBrush");
                    Log("zapret обновлён до " + _ctx.Version + ". Служба переустановлена. Стратегия: "
                        + (result == null ? "—" : result.Strategy) + ".", LogLevel.Success);
                    DarkDialog.Show(
                        _window,
                        "Обновление завершено",
                        "zapret обновлён до версии " + _ctx.Version + ".\nСлужба переустановлена и запущена."
                        + (result == null ? "" : "\nРезервная копия: " + result.BackupPath),
                        DialogKind.Success);
                });
        }

        private void AutoPickStrategy()
        {
            if (_busy || _ctx == null || !EnsureAdmin())
                return;

            if (!DarkDialog.Show(
                    _window,
                    "Автоподбор стратегии",
                    "Приложение по очереди запустит все стратегии, проверит доступ к Discord, YouTube и Google и установит лучшую.\n\nОбход будет временно остановлен на 1–3 минуты. Продолжить?",
                    DialogKind.Question,
                    "Проверить",
                    "Отмена"))
                return;

            List<StrategyTestResult> results = null;
            StrategyTestResult best = null;
            _autoPickCancel = new CancellationTokenSource();
            CancellationToken token = _autoPickCancel.Token;
            _autoPickActive = true;
            _btnCancelAutopick.Visibility = Visibility.Visible;
            _btnCancelAutopick.IsEnabled = true;
            _btnAutoPickStrategy.Visibility = Visibility.Collapsed;

            RunBusy(
                "Проверяю стратегии…",
                delegate
                {
                    results = StrategyTester.Run(_ctx, delegate(int index, int total, string name)
                    {
                        _window.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            _busyText.Text = "Проверяю стратегии " + index + "/" + total + ": " + name;
                        }));
                    }, token);

                    if (token.IsCancellationRequested)
                        return;

                    best = PickBestStrategy(results);
                    if (best == null)
                        throw new InvalidOperationException("Ни одна стратегия не прошла проверку. Проверьте интернет и попробуйте снова.");

                    StrategyCommand command = StrategyBuilder.Build(_ctx, best.Name);
                    NativeService.Install(_ctx, command);
                },
                delegate
                {
                    _btnCancelAutopick.Visibility = Visibility.Collapsed;
                    _btnAutoPickStrategy.Visibility = Visibility.Visible;
                    _autoPickActive = false;

                    if (token.IsCancellationRequested)
                    {
                        StrategyTester.Cleanup(_ctx);
                        Log("Автоподбор отменён. Служба и обход остановлены.", LogLevel.Warning);
                        return;
                    }

                    LogAutoPickResult(results, best);

                    if (best != null)
                    {
                        SelectStrategyInCombo(best.Name);
                        _pending = false;
                        _pendingBar.Visibility = Visibility.Collapsed;
                        VerifyBypassStarted();
                    }
                },
                delegate(Exception error)
                {
                    _btnCancelAutopick.Visibility = Visibility.Collapsed;
                    _btnAutoPickStrategy.Visibility = Visibility.Visible;
                    _autoPickActive = false;

                    if (token.IsCancellationRequested)
                    {
                        StrategyTester.Cleanup(_ctx);
                        Log("Автоподбор отменён. Служба и обход остановлены.", LogLevel.Warning);
                        return;
                    }

                    if (best == null)
                    {
                        LogAutoPickResult(results, null);
                        LogStartCauses("Почему не удалось подобрать стратегию");
                    }
                    else
                    {
                        Log("Автоподбор: стратегия «" + best.Name + "» не установилась.", LogLevel.Error);
                        LogStartCauses("Почему стратегия не установилась");
                    }
                });
        }

        private void CancelAutoPick()
        {
            if (_autoPickCancel == null || _autoPickCancel.IsCancellationRequested)
                return;

            _autoPickCancel.Cancel();
            _btnCancelAutopick.IsEnabled = false;
            _busyText.Text = "Отменяю автоподбор…";
            Log("Отмена автоподбора…", LogLevel.Warning);

            ZapretContext context = _ctx;
            if (context != null)
            {
                Task.Run(delegate { StrategyTester.Cleanup(context); });
            }
        }

        private void LogAutoPickResult(List<StrategyTestResult> results, StrategyTestResult best)
        {
            if (results == null || results.Count == 0)
            {
                Log("Автоподбор: стратегии не найдены в папке zapret.", LogLevel.Error);
                return;
            }

            int working = 0;
            int broken = 0;
            int exited = 0;
            int unreachable = 0;
            var failedNames = new List<string>();

            foreach (StrategyTestResult item in results)
            {
                if (item.Passed > 0)
                {
                    working++;
                    continue;
                }

                if (String.Equals(item.Error, "процесс завершился", StringComparison.OrdinalIgnoreCase))
                    exited++;
                else if (!String.IsNullOrEmpty(item.Error))
                    broken++;
                else
                    unreachable++;

                if (failedNames.Count < 5)
                    failedNames.Add(item.Name);
            }

            if (best != null)
            {
                Log("Автоподбор: проверено " + results.Count + ", рабочих " + working + ". Выбрана «" + best.Name + "» (" + best.Passed + "/" + best.Total + ").", LogLevel.Success);
                return;
            }

            Log("Автоподбор: проверено " + results.Count + ", рабочих нет.", LogLevel.Warning);

            if (broken > 0)
                Log("• не удалось собрать команду: " + broken, LogLevel.Warning);
            if (exited > 0)
                Log("• завершились сразу после старта: " + exited, LogLevel.Warning);
            if (unreachable > 0)
                Log("• запустились, но Discord/YouTube/Google недоступны: " + unreachable, LogLevel.Warning);

            if (failedNames.Count > 0)
            {
                Log("Не сработали: " + String.Join(", ", failedNames.ToArray())
                    + (results.Count > failedNames.Count ? " и ещё " + (results.Count - failedNames.Count) : "") + ".",
                    LogLevel.Info);
            }

            Log("Причина: интернет без обхода не работает, провайдер сменил блокировки или нужна нестандартная стратегия.", LogLevel.Info);
        }

        private static StrategyTestResult PickBestStrategy(List<StrategyTestResult> results)
        {
            StrategyTestResult best = null;
            foreach (StrategyTestResult item in results)
            {
                if (item.Passed <= 0)
                    continue;
                if (best == null || item.Passed > best.Passed)
                    best = item;
            }
            return best;
        }

        private void SelectStrategyInCombo(string name)
        {
            for (int i = 0; i < _strategyCombo.Items.Count; i++)
            {
                var item = _strategyCombo.Items[i] as StrategyItem;
                if (item != null && String.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    _strategyCombo.SelectedItem = item;
                    return;
                }
            }
        }

        private async Task CheckAppUpdateAsync()
        {
            if (_appUpdateRunning || (_appUpdateInfo != null && _appUpdateBar.Visibility == Visibility.Visible))
                return;

            AppUpdater.AppUpdateInfo info = await AppUpdater.CheckAsync();
            if (info == null || !String.IsNullOrEmpty(info.Error) || String.IsNullOrEmpty(info.Version))
                return;

            if (!AppUpdater.IsNewer(info.Version, AppUpdater.CurrentVersion))
                return;

            _appUpdateInfo = info;
            Log("Доступно обновление приложения: " + info.Version + " (установлена " + AppUpdater.CurrentVersion + ").", LogLevel.Success);
            ShowAppUpdateBar("Доступна версия " + info.Version + ". Обновление начнётся через 10 секунд.", true);
        }

        private void ShowAppUpdateBar(string text, bool auto)
        {
            _appUpdateBar.Visibility = Visibility.Visible;
            _appUpdateText.Text = text;
            _btnAppUpdateLater.Visibility = auto ? Visibility.Visible : Visibility.Collapsed;
            _btnAppUpdate.IsEnabled = true;

            if (_appUpdateTimer == null)
            {
                _appUpdateTimer = new DispatcherTimer();
                _appUpdateTimer.Interval = TimeSpan.FromSeconds(1);
                _appUpdateTimer.Tick += delegate
                {
                    if (_appUpdateCountdown <= 1)
                    {
                        _appUpdateTimer.Stop();
                        BeginAppUpdate();
                        return;
                    }
                    _appUpdateCountdown--;
                    _appUpdateText.Text = "Доступна версия " + _appUpdateInfo.Version + ". Обновление начнётся через " + _appUpdateCountdown + " с.";
                };
            }

            if (auto)
            {
                _appUpdateCountdown = 10;
                _appUpdateTimer.Start();
            }
            else
            {
                _appUpdateTimer.Stop();
            }
        }

        private void PostponeAppUpdate()
        {
            if (_appUpdateTimer != null)
                _appUpdateTimer.Stop();

            if (_appUpdateInfo != null)
                ShowAppUpdateBar("Доступна версия " + _appUpdateInfo.Version + ". Можно обновить, когда удобно.", false);
        }

        private async void BeginAppUpdate()
        {
            if (_appUpdateRunning || _appUpdateInfo == null)
                return;

            _appUpdateRunning = true;
            if (_appUpdateTimer != null)
                _appUpdateTimer.Stop();
            _btnAppUpdate.IsEnabled = false;
            _btnAppUpdateLater.Visibility = Visibility.Collapsed;

            try
            {
                Action<string> status = delegate(string text) { _appUpdateText.Text = text; };
                string payload = await AppUpdater.PrepareAsync(_appUpdateInfo.DownloadUrl, _appUpdateInfo.IsExe, status);
                if (!_appUpdateInfo.IsExe)
                {
                    status("Останавливаю обход перед копированием файлов…");
                    StrategyTester.Cleanup(_ctx);
                }
                AppUpdater.Apply(payload, _appUpdateInfo.IsExe, status);
                Log("Обновление " + _appUpdateInfo.Version + " готово. Приложение перезапустится.", LogLevel.Success);
                await Task.Delay(500);
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                _appUpdateRunning = false;
                _appUpdateText.Text = "Не удалось обновить приложение: " + ex.Message;
                _btnAppUpdate.IsEnabled = true;
                Log("Не удалось обновить приложение: " + ex.Message, LogLevel.Error);
            }
        }

        private void VerifyBypassStarted()
        {
            if (_ctx == null)
                return;

            Task.Run(delegate
            {
                for (int i = 0; i < 12; i++)
                {
                    Thread.Sleep(250);
                    if (_ctx.IsBypassRunning())
                        return;
                }

                Log("Обход не работает: процесс winws2.exe не найден.", LogLevel.Warning);
                LogStartCauses("Почему обход не запустился");
            });
        }

        private void LogStartCauses(string title)
        {
            if (_ctx == null)
                return;

            Task.Run(delegate
            {
                List<DiagnosticResult> causes;
                try
                {
                    causes = DiagnosticsService.RunStartFailure(_ctx);
                }
                catch (Exception ex)
                {
                    Log("Не удалось определить причины: " + ex.Message, LogLevel.Warning);
                    return;
                }

                Log(title + " — вероятные причины:", LogLevel.Warning);
                foreach (DiagnosticResult cause in causes)
                {
                    LogLevel level = cause.Severity == DiagnosticSeverity.Error
                        ? LogLevel.Error
                        : cause.Severity == DiagnosticSeverity.Warning ? LogLevel.Warning : LogLevel.Info;
                    Log("• " + cause.Title + ": " + cause.Detail, level);
                }
            });
        }

        private async Task RunQuickConnectivityCheckAsync()
        {
            if (_quickCheckRunning || _busy)
                return;

            _quickCheckRunning = true;
            _btnQuickCheck.IsEnabled = false;
            _quickCheckStatus.Text = "Проверяю Discord, YouTube, Google и общий UDP-маршрут…";
            Log("Быстрая проверка соединения запущена.", LogLevel.Info);

            try
            {
                List<ConnectivityCheckResult> results = await ConnectivityChecker.RunAsync();
                int httpPassed = 0;

                foreach (ConnectivityCheckResult result in results)
                {
                    if (result.Success)
                    {
                        if (!result.IsInformational)
                            httpPassed++;
                    }

                    string line = result.Name + " — "
                        + (result.Success ? "доступен" : "недоступен")
                        + " (" + result.Milliseconds + " мс): " + result.Detail;

                    Log(line, result.Success
                        ? (result.IsInformational ? LogLevel.Info : LogLevel.Success)
                        : (result.IsInformational ? LogLevel.Warning : LogLevel.Error));
                }

                _quickCheckStatus.Text = "Сайты: " + httpPassed + "/3 доступны. UDP — отдельный общий тест; он не проверяет напрямую голосовой сервер Discord.";
                Log("Быстрая проверка завершена: доступно " + httpPassed + "/3 веб-ресурсов; UDP-тест "
                    + (results.Count > 3 && results[3].Success ? "пройден." : "не пройден."),
                    httpPassed == 3 ? LogLevel.Success : LogLevel.Warning);
            }
            catch (Exception ex)
            {
                _quickCheckStatus.Text = "Не удалось выполнить проверку: " + ex.Message;
                Log("Быстрая проверка не выполнена: " + ex.Message, LogLevel.Error);
            }
            finally
            {
                _quickCheckRunning = false;
                _btnQuickCheck.IsEnabled = !_busy;
            }
        }

        private async void ShowDiagnostics()
        {
            if (_busy || _ctx == null)
                return;

            _busy = true;
            SetBusyUi("Выполняю диагностику…");

            List<DiagnosticResult> results = null;
            Exception error = null;
            try
            {
                results = await Task.Run(delegate { return DiagnosticsService.Run(_ctx); });
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                _busy = false;
                SetBusyUi(null);
            }

            if (error != null)
            {
                ShowError("Диагностика не выполнена", error.Message);
                return;
            }

            int ok = 0;
            int warnings = 0;
            int errors = 0;
            var panel = new StackPanel();
            foreach (DiagnosticResult item in results)
            {
                if (item.Severity == DiagnosticSeverity.Ok) ok++;
                else if (item.Severity == DiagnosticSeverity.Warning) warnings++;
                else if (item.Severity == DiagnosticSeverity.Error) errors++;
                panel.Children.Add(Ui.DiagnosticRow(item));
            }

            var scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.MaxHeight = 420;
            scroll.Content = panel;

            string summary = "Всё в порядке: " + ok + " · предупреждений: " + warnings + " · ошибок: " + errors;
            Log("Диагностика завершена. " + summary + ".", errors > 0 ? LogLevel.Error : warnings > 0 ? LogLevel.Warning : LogLevel.Success);

            DarkDialog.ShowCustom(
                _window,
                "Диагностика",
                summary,
                scroll,
                "Закрыть",
                null,
                errors > 0 ? DialogKind.Error : warnings > 0 ? DialogKind.Warning : DialogKind.Success,
                false,
                600);
        }

        private void RunTests()
        {
            if (_busy || _ctx == null || !EnsureAdmin())
                return;

            try
            {
                string script = System.IO.Path.Combine(_ctx.UtilsPath, "test zapret.ps1");
                if (!File.Exists(script))
                {
                    ShowError("Тест не найден", "Файл не найден: " + script);
                    return;
                }

                var info = new ProcessStartInfo();
                info.FileName = "powershell.exe";
                info.Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"";
                info.WorkingDirectory = _ctx.RootPath;
                info.UseShellExecute = true;
                Process.Start(info);
                Log("Тесты запущены в отдельном окне PowerShell.", LogLevel.Info);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось запустить тесты", ex.Message);
            }
        }

        private void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("Не удалось открыть ссылку", ex.Message);
            }
        }

        private void OpenFolder(string path)
        {
            if (String.IsNullOrEmpty(path))
                return;
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + path + "\"", UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("Не удалось открыть папку", ex.Message);
            }
        }

        private void CopyLog()
        {
            try
            {
                if (_log.Count == 0)
                {
                    _logEmpty.Visibility = Visibility.Visible;
                    return;
                }

                var builder = new StringBuilder();
                for (int i = _log.Count - 1; i >= 0; i--)
                    builder.AppendLine(_log[i].Time + "  " + _log[i].Message);
                Clipboard.SetText(builder.ToString());
                Log("Журнал скопирован в буфер обмена.", LogLevel.Info);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось скопировать журнал", ex.Message);
            }
        }

        private void ShowError(string title, string message)
        {
            DarkDialog.Show(_window, title, message, DialogKind.Error);
        }

        private void Log(string message, LogLevel level)
        {
            if (!_window.Dispatcher.CheckAccess())
            {
                _window.Dispatcher.BeginInvoke(new Action(delegate { Log(message, level); }));
                return;
            }

            Brush brush;
            switch (level)
            {
                case LogLevel.Success: brush = Ui.Brush("SuccessBrush"); break;
                case LogLevel.Warning: brush = Ui.Brush("WarningBrush"); break;
                case LogLevel.Error: brush = Ui.Brush("DangerBrush"); break;
                case LogLevel.Command: brush = Ui.Brush("Accent2Brush"); break;
                default: brush = Ui.Brush("MutedBrush"); break;
            }

            _log.Insert(0, new LogEntry
            {
                Time = DateTime.Now.ToString("HH:mm:ss"),
                Message = message,
                Brush = brush,
                Level = level
            });
            while (_log.Count > 400)
                _log.RemoveAt(_log.Count - 1);
            _logEmpty.Visibility = Visibility.Collapsed;
        }

        private string FakeNameDisplay(string activeFile)
        {
            string name = _ctx.GetActiveFakeName(activeFile);
            return name ?? "не найден";
        }

        private static string Shorten(string text, int max)
        {
            if (String.IsNullOrEmpty(text) || text.Length <= max)
                return text ?? "";
            return text.Substring(0, max) + "…";
        }
    }
}
