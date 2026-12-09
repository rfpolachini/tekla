using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Tekla
{
    public class TeklaApplication : Application
    {
        private const string MutexName = "Local\\Tekla_SingleInstance_Mutex";
        private const string WakeEventName = "Local\\Tekla_ShowWindow_Event";

        private AppConfig _config;
        private MainWindow _window;
        private GlobalHotkey _hotkey;
        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _menuOpen;
        private Forms.ToolStripMenuItem _menuUpdate;
        private DispatcherTimer _updateTimer;
        private UpdateInfo _lastNotifiedUpdate;
        private EventWaitHandle _wakeEvent;
        private RegisteredWaitHandle _wakeRegistration;
        private bool _startMinimized;
        private bool _justUpdated;

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Signal existing Tekla instance to show its window
                    try
                    {
                        using (EventWaitHandle ev = EventWaitHandle.OpenExisting(WakeEventName))
                        {
                            ev.Set();
                        }
                    }
                    catch { }
                    return;
                }

                TeklaApplication app = new TeklaApplication(args);
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.Run();
            }
        }

        public TeklaApplication(string[] args)
        {
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--minimized", StringComparison.OrdinalIgnoreCase))
                    {
                        _startMinimized = true;
                    }
                    else if (string.Equals(args[i], "--updated", StringComparison.OrdinalIgnoreCase))
                    {
                        _justUpdated = true;
                    }
                }
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _config = ConfigManager.Load();
            _window = new MainWindow(_config);
            _window.HotkeyChanged += OnHotkeyChanged;
            _window.RequestShutdown += ShutdownCleanly;
            _window.UpdateStatusChanged += OnUpdateFound;

            SetupWakeListener();
            SetupTrayIcon();
            RegisterConfiguredHotkey();

            if (!_startMinimized)
            {
                _window.ShowAndFocus();
            }

            if (_justUpdated)
            {
                ShowTrayBalloon(
                    AppInfo.Name + " atualizado",
                    "Você já está usando a versão v" + AppInfo.Version + ".",
                    Forms.ToolTipIcon.Info);
            }

            if (_config.AutoCheckUpdates)
            {
                StartUpdateScheduler();
            }
        }

        private void SetupWakeListener()
        {
            try
            {
                _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName);
                _wakeRegistration = ThreadPool.RegisterWaitForSingleObject(
                    _wakeEvent,
                    delegate
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (_window != null) _window.ShowAndFocus();
                        }));
                    },
                    null,
                    -1,
                    false);
            }
            catch { }
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Icon = IconFactory.CreateTrayIcon(false);
            _trayIcon.Text = AppInfo.Name + " v" + AppInfo.Version;
            _trayIcon.Visible = true;

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();

            _menuOpen = new Forms.ToolStripMenuItem(FormatOpenMenuLabel());
            _menuOpen.Font = new System.Drawing.Font(_menuOpen.Font, System.Drawing.FontStyle.Bold);
            _menuOpen.Click += delegate { _window.ShowAndFocus(); };
            menu.Items.Add(_menuOpen);

            Forms.ToolStripMenuItem menuSettings = new Forms.ToolStripMenuItem("Configurações");
            menuSettings.Click += delegate { _window.OpenSettingsView(); };
            menu.Items.Add(menuSettings);

            _menuUpdate = new Forms.ToolStripMenuItem("Verificar atualizações");
            _menuUpdate.Click += async delegate { await CheckForUpdatesAsync(true); };
            menu.Items.Add(_menuUpdate);

            menu.Items.Add(new Forms.ToolStripSeparator());

            Forms.ToolStripMenuItem menuExit = new Forms.ToolStripMenuItem("Sair");
            menuExit.Click += delegate { ShutdownCleanly(); };
            menu.Items.Add(menuExit);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.MouseClick += delegate(object s, Forms.MouseEventArgs args)
            {
                if (args.Button == Forms.MouseButtons.Left)
                {
                    _window.ToggleWindow();
                }
            };
            _trayIcon.BalloonTipClicked += delegate
            {
                if (_lastNotifiedUpdate != null && _lastNotifiedUpdate.IsAvailable)
                {
                    _window.OpenSettingsView();
                }
                else
                {
                    _window.ShowAndFocus();
                }
            };
        }

        private void RegisterConfiguredHotkey()
        {
            if (_hotkey == null)
            {
                _hotkey = new GlobalHotkey();
            }

            bool ok = _hotkey.Register(_window, _config.HotkeyModifiers, _config.HotkeyKey, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _window.ToggleWindow();
                }));
            });

            if (_menuOpen != null)
            {
                _menuOpen.Text = FormatOpenMenuLabel();
            }

            if (!ok)
            {
                ShowTrayBalloon(
                    "Atalho em uso por outro app",
                    "O atalho " + GlobalHotkey.FormatHotkey(_config.HotkeyModifiers, _config.HotkeyKey) +
                    " já está ocupado. Troque-o nas Configurações do Tekla.",
                    Forms.ToolTipIcon.Warning);
            }
        }

        private void OnHotkeyChanged(uint modifiers, uint key)
        {
            _config.HotkeyModifiers = modifiers;
            _config.HotkeyKey = key;
            RegisterConfiguredHotkey();
        }

        private string FormatOpenMenuLabel()
        {
            return "Abrir Tekla (" + GlobalHotkey.FormatHotkey(_config.HotkeyModifiers, _config.HotkeyKey) + ")";
        }

        private void StartUpdateScheduler()
        {
            // Initial silent check 6 seconds after startup
            DispatcherTimer startupCheck = new DispatcherTimer();
            startupCheck.Interval = TimeSpan.FromSeconds(6);
            startupCheck.Tick += async delegate
            {
                startupCheck.Stop();
                await CheckForUpdatesAsync(false);
            };
            startupCheck.Start();

            // Periodic silent check every 4 hours
            _updateTimer = new DispatcherTimer();
            _updateTimer.Interval = TimeSpan.FromHours(4);
            _updateTimer.Tick += async delegate { await CheckForUpdatesAsync(false); };
            _updateTimer.Start();
        }

        private async Task CheckForUpdatesAsync(bool triggeredByUser)
        {
            UpdateInfo info = await UpdateService.CheckForUpdateAsync(_config.GitHubRepo);
            if (info.IsAvailable)
            {
                OnUpdateFound(info);
            }
            else if (triggeredByUser)
            {
                if (!string.IsNullOrEmpty(info.ErrorMessage))
                {
                    ShowTrayBalloon("Atualizações do Tekla", info.ErrorMessage, Forms.ToolTipIcon.Warning);
                }
                else
                {
                    ShowTrayBalloon(
                        "Tekla atualizado",
                        "Você já está na versão mais recente (v" + AppInfo.Version + ").",
                        Forms.ToolTipIcon.Info);
                }
            }
        }

        private void OnUpdateFound(UpdateInfo info)
        {
            if (info == null || !info.IsAvailable) return;

            bool alreadyNotifiedThisVersion = _lastNotifiedUpdate != null &&
                string.Equals(_lastNotifiedUpdate.LatestVersion, info.LatestVersion, StringComparison.OrdinalIgnoreCase);

            _lastNotifiedUpdate = info;
            _window.SetAvailableUpdate(info);

            if (_trayIcon != null)
            {
                System.Drawing.Icon oldIcon = _trayIcon.Icon;
                _trayIcon.Icon = IconFactory.CreateTrayIcon(true);
                if (oldIcon != null) oldIcon.Dispose();
                _trayIcon.Text = "Tekla — Atualização v" + info.LatestVersion + " disponível";
            }

            if (_menuUpdate != null)
            {
                _menuUpdate.Text = "Atualizar para v" + info.LatestVersion + " ●";
            }

            if (!alreadyNotifiedThisVersion)
            {
                ShowTrayBalloon(
                    "Tekla v" + info.LatestVersion + " disponível",
                    "Clique aqui ou abra as Configurações para atualizar automaticamente.",
                    Forms.ToolTipIcon.Info);
            }
        }

        private void ShowTrayBalloon(string title, string message, Forms.ToolTipIcon icon)
        {
            if (_trayIcon == null) return;
            try
            {
                _trayIcon.BalloonTipTitle = title;
                _trayIcon.BalloonTipText = message;
                _trayIcon.BalloonTipIcon = icon;
                _trayIcon.ShowBalloonTip(5000);
            }
            catch { }
        }

        private void ShutdownCleanly()
        {
            if (_updateTimer != null) _updateTimer.Stop();
            if (_hotkey != null) _hotkey.Dispose();
            if (_wakeRegistration != null) _wakeRegistration.Unregister(null);
            if (_wakeEvent != null) _wakeEvent.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            Shutdown();
        }
    }
}
