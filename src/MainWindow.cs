using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tekla
{
    public class MainWindow : Window
    {
        private AppConfig _config;
        private ThemePalette _theme;
        private readonly GeminiClient _gemini;
        private CancellationTokenSource _activeRequestCts;

        private bool _isTranslateMode;
        private RewriteTone _activeTone;
        private TranslateDirection _translateDirection;
        private bool _translateFormal;

        private readonly List<string> _resultHistory;
        private int _historyIndex;
        private string _lastOriginalText;

        private UpdateInfo _availableUpdate;
        private bool _isCapturingHotkey;
        private uint _pendingHotkeyModifiers;
        private uint _pendingHotkeyKey;

        // Callbacks to Program host
        public event Action<uint, uint> HotkeyChanged;
        public event Action RequestShutdown;
        public event Action<UpdateInfo> UpdateStatusChanged;

        // Root visual containers
        private Border _outerCard;
        private Grid _onboardingView;
        private Grid _workspaceView;
        private Grid _settingsView;

        // Header elements
        private Border _headerBar;
        private TextBlock _brandLabel;
        private Path _brandIconPath;
        private Ellipse _brandDot;
        private Border _segmentedTrack;
        private Button _tabRewrite;
        private Button _tabTranslate;
        private Button _btnSettings;
        private Ellipse _settingsUpdateDot;
        private Button _btnClose;

        // Update banner
        private Border _updateBanner;
        private TextBlock _updateBannerText;
        private Button _btnBannerUpdate;

        // Onboarding controls
        private PasswordBox _onboardKeyBox;
        private Button _btnOnboardSave;
        private TextBlock _onboardStatus;

        // Workspace controls
        private Border _inputCard;
        private TextBlock _lblInputTitle;
        private Button _btnPaste;
        private Button _btnClear;
        private TextBox _inputBox;
        private TextBlock _inputPlaceholder;
        private TextBlock _inputHint;
        private Button _btnProcess;

        private StackPanel _rewriteToneBar;
        private Button _btnToneProfissional;
        private Button _btnToneDireto;
        private Button _btnToneLeve;
        private Button _btnToneCorrigir;

        private Grid _translateOptionsBar;
        private Button _btnDirAuto;
        private Button _btnDirPtEn;
        private Button _btnDirEnPt;
        private Button _btnRegNatural;
        private Button _btnRegFormal;

        private Border _resultCard;
        private TextBlock _lblResultTitle;
        private Border _directionBadge;
        private TextBlock _directionBadgeText;
        private StackPanel _historyPanel;
        private Button _btnHistPrev;
        private TextBlock _lblHistCount;
        private Button _btnHistNext;
        private TextBox _resultBox;
        private TextBlock _resultPlaceholder;
        private Border _errorStrip;
        private TextBlock _errorStripText;

        private Grid _refineBar;
        private Border _refineBorder;
        private TextBox _refineBox;
        private TextBlock _refinePlaceholder;
        private Button _btnRefine;

        private Border _shortcutBadge;
        private TextBlock _shortcutBadgeText;
        private Ellipse _statusDot;
        private TextBlock _statusText;
        private Button _btnCopy;
        private TextBlock _btnCopyLabel;
        private TextBlock _btnCopyHint;

        // Settings controls
        private PasswordBox _settingsKeyBox;
        private Button _btnTestKey;
        private TextBlock _settingsKeyStatus;
        private TextBox _settingsStyleBox;
        private TextBlock _settingsHotkeyDisplay;
        private Button _btnCaptureHotkey;
        private Button _btnThemePaper;
        private Button _btnThemeGraphite;
        private Button _btnSpeedFast;
        private Button _btnSpeedBalanced;
        private Button _btnBenchmarkSpeed;
        private CheckBox _chkCloseOnCopy;
        private CheckBox _chkStartup;
        private TextBlock _settingsUpdateStatus;
        private TextBox _settingsReleaseNotes;
        private Button _btnCheckUpdate;
        private Button _btnApplyUpdate;

        private readonly FontFamily _sansFont;
        private readonly FontFamily _monoFont;

        public MainWindow(AppConfig config)
        {
            _config = config;
            _theme = ThemePalette.ForName(_config.Theme);
            _gemini = new GeminiClient();
            _activeTone = RewriteTone.ProfissionalLeve;
            _translateDirection = TranslateDirection.Auto;
            _translateFormal = false;
            _resultHistory = new List<string>();
            _historyIndex = -1;
            _lastOriginalText = "";
            _pendingHotkeyModifiers = _config.HotkeyModifiers;
            _pendingHotkeyKey = _config.HotkeyKey;

            _sansFont = new FontFamily("Segoe UI Variable Text, Segoe UI");
            _monoFont = new FontFamily("Cascadia Mono, Consolas");

            Title = AppInfo.Name;
            Width = 548;
            Height = 610;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = _sansFont;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            BuildUi();
            ApplyTheme();
            UpdateModeVisuals();
            UpdateToneVisuals();
            UpdateTranslateVisuals();
            UpdateShortcutDisplay();

            if (string.IsNullOrWhiteSpace(_config.ApiKey))
            {
                ShowOnboardingView();
            }
            else
            {
                ShowWorkspaceView();
            }

            PreviewKeyDown += OnWindowPreviewKeyDown;
            LocationChanged += OnWindowLocationChanged;
            RestoreWindowPosition();
        }

        public void ShowAndFocus()
        {
            EnsureOnScreen();
            Opacity = 0;
            Show();
            WindowState = WindowState.Normal;
            Activate();
            Focus();

            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130));
            BeginAnimation(OpacityProperty, fade);

            if (string.IsNullOrWhiteSpace(_config.ApiKey))
            {
                ShowOnboardingView();
                _onboardKeyBox.Focus();
            }
            else if (_settingsView.Visibility != Visibility.Visible)
            {
                ShowWorkspaceView();
                RefreshPasteButtonVisibility();
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
                {
                    _inputBox.Focus();
                    _inputBox.CaretIndex = _inputBox.Text.Length;
                }));
            }
        }

        public void ToggleWindow()
        {
            if (IsVisible && IsActive)
            {
                HideToTray();
            }
            else
            {
                ShowAndFocus();
            }
        }

        public void HideToTray()
        {
            SaveWindowPosition();
            _isCapturingHotkey = false;
            Hide();
        }

        public void OpenSettingsView()
        {
            if (!IsVisible)
            {
                ShowAndFocus();
            }
            PopulateSettingsFields();
            _onboardingView.Visibility = Visibility.Collapsed;
            _workspaceView.Visibility = Visibility.Collapsed;
            _settingsView.Visibility = Visibility.Visible;
        }

        public void SetAvailableUpdate(UpdateInfo info)
        {
            _availableUpdate = info;
            bool hasUpdate = info != null && info.IsAvailable;
            _settingsUpdateDot.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;

            if (hasUpdate)
            {
                _updateBannerText.Text = string.Format("Tekla v{0} disponível", info.LatestVersion);
                _updateBanner.Visibility = Visibility.Visible;
                _settingsUpdateStatus.Text = string.Format("Nova versão disponível: v{0}", info.LatestVersion);
                _settingsReleaseNotes.Text = string.IsNullOrWhiteSpace(info.ReleaseNotes)
                    ? "Melhorias e correções nesta versão."
                    : info.ReleaseNotes;
                _settingsReleaseNotes.Visibility = Visibility.Visible;
                _btnApplyUpdate.Visibility = Visibility.Visible;
            }
            else
            {
                _updateBanner.Visibility = Visibility.Collapsed;
                _btnApplyUpdate.Visibility = Visibility.Collapsed;
                _settingsReleaseNotes.Visibility = Visibility.Collapsed;
            }
        }

        private void BuildUi()
        {
            Grid shell = new Grid();
            shell.Margin = new Thickness(18);

            _outerCard = new Border();
            _outerCard.CornerRadius = new CornerRadius(14);
            _outerCard.BorderThickness = new Thickness(1);
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.BlurRadius = 26;
            shadow.ShadowDepth = 8;
            shadow.Direction = 270;
            shadow.Opacity = 0.24;
            shadow.Color = Colors.Black;
            _outerCard.Effect = shadow;

            DockPanel rootDock = new DockPanel();
            rootDock.LastChildFill = true;

            // Header
            _headerBar = BuildHeader();
            DockPanel.SetDock(_headerBar, Dock.Top);
            rootDock.Children.Add(_headerBar);

            // Update Banner
            _updateBanner = BuildUpdateBanner();
            DockPanel.SetDock(_updateBanner, Dock.Top);
            rootDock.Children.Add(_updateBanner);

            // Body container hosting 3 inline views
            Grid bodyHost = new Grid();
            bodyHost.Margin = new Thickness(18, 12, 18, 16);

            _onboardingView = BuildOnboardingView();
            _workspaceView = BuildWorkspaceView();
            _settingsView = BuildSettingsView();

            bodyHost.Children.Add(_onboardingView);
            bodyHost.Children.Add(_workspaceView);
            bodyHost.Children.Add(_settingsView);

            rootDock.Children.Add(bodyHost);
            _outerCard.Child = rootDock;
            shell.Children.Add(_outerCard);
            Content = shell;
        }

        private Border BuildHeader()
        {
            Border bar = new Border();
            bar.Padding = new Thickness(16, 12, 14, 12);
            bar.BorderThickness = new Thickness(0, 0, 0, 1);
            bar.CornerRadius = new CornerRadius(14, 14, 0, 0);
            bar.Background = Brushes.Transparent;
            bar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left: Minimalist typewriter mark + Tekla name
            StackPanel brandPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Canvas logoCanvas = new Canvas { Width = 20, Height = 20, Margin = new Thickness(0, 0, 8, 0) };
            _brandIconPath = new Path();
            _brandIconPath.Data = Geometry.Parse("M 5,2 L 15,2 L 15,8 L 5,8 Z M 2,9 C 2,8.2 2.6,7.8 3.5,7.8 L 16.5,7.8 C 17.4,7.8 18,8.2 18,9 L 18,15.5 C 18,16.5 17.2,17.2 16.2,17.2 L 3.8,17.2 C 2.8,17.2 2,16.5 2,15.5 Z M 5.5,13.5 L 14.5,13.5");
            _brandIconPath.StrokeThickness = 1.4;
            _brandIconPath.StrokeLineJoin = PenLineJoin.Round;
            _brandIconPath.StrokeStartLineCap = PenLineCap.Round;
            _brandIconPath.StrokeEndLineCap = PenLineCap.Round;
            logoCanvas.Children.Add(_brandIconPath);

            _brandDot = new Ellipse { Width = 4.2, Height = 4.2 };
            Canvas.SetLeft(_brandDot, 15.2);
            Canvas.SetTop(_brandDot, 1.4);
            logoCanvas.Children.Add(_brandDot);

            brandPanel.Children.Add(logoCanvas);

            _brandLabel = new TextBlock
            {
                Text = AppInfo.Name,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            brandPanel.Children.Add(_brandLabel);
            Grid.SetColumn(brandPanel, 0);
            grid.Children.Add(brandPanel);

            // Center: Segmented mode switch
            _segmentedTrack = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(3),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            StackPanel segPanel = new StackPanel { Orientation = Orientation.Horizontal };
            _tabRewrite = CreateFlatButton("Reescrever PT-BR", 12.2, new Thickness(11, 5, 11, 5), 7);
            _tabRewrite.Click += delegate
            {
                SwitchMode(false);
            };
            _tabTranslate = CreateFlatButton("Traduzir EN ↔ PT", 12.2, new Thickness(11, 5, 11, 5), 7);
            _tabTranslate.Click += delegate
            {
                SwitchMode(true);
            };
            segPanel.Children.Add(_tabRewrite);
            segPanel.Children.Add(_tabTranslate);
            _segmentedTrack.Child = segPanel;
            Grid.SetColumn(_segmentedTrack, 1);
            grid.Children.Add(_segmentedTrack);

            // Right: Settings + Close
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Grid settingsHost = new Grid { Margin = new Thickness(0, 0, 2, 0) };
            _btnSettings = CreateIconButton("⚙", "Configurações");
            _btnSettings.Click += delegate
            {
                if (_settingsView.Visibility == Visibility.Visible)
                {
                    ReturnFromSettings();
                }
                else
                {
                    OpenSettingsView();
                }
            };
            _settingsUpdateDot = new Ellipse
            {
                Width = 6,
                Height = 6,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 4, 0),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            settingsHost.Children.Add(_btnSettings);
            settingsHost.Children.Add(_settingsUpdateDot);
            actions.Children.Add(settingsHost);

            _btnClose = CreateIconButton("✕", "Minimizar para bandeja (Esc)");
            _btnClose.Click += delegate { HideToTray(); };
            actions.Children.Add(_btnClose);

            Grid.SetColumn(actions, 2);
            grid.Children.Add(actions);

            bar.Child = grid;
            return bar;
        }

        private Border BuildUpdateBanner()
        {
            Border banner = new Border
            {
                Padding = new Thickness(16, 7, 14, 7),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Visibility = Visibility.Collapsed
            };

            DockPanel dock = new DockPanel();
            _btnBannerUpdate = CreateFlatButton("Atualizar agora", 11.5, new Thickness(10, 4, 10, 4), 6);
            _btnBannerUpdate.Click += async delegate { await ApplyAvailableUpdateAsync(); };
            DockPanel.SetDock(_btnBannerUpdate, Dock.Right);
            dock.Children.Add(_btnBannerUpdate);

            _updateBannerText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            dock.Children.Add(_updateBannerText);

            banner.Child = dock;
            return banner;
        }

        private Grid BuildOnboardingView()
        {
            Grid g = new Grid { Visibility = Visibility.Collapsed };
            StackPanel stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 14, 12)
            };

            TextBlock title = new TextBlock
            {
                Text = "Comece com o Tekla",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            title.Tag = "InkPrimary";
            stack.Children.Add(title);

            TextBlock subtitle = new TextBlock
            {
                Text = "Reescreva português rápido em segundos e traduza inglês ↔ português usando sua chave gratuita do Google Gemini.",
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20,
                Margin = new Thickness(0, 0, 0, 20)
            };
            subtitle.Tag = "InkSecondary";
            stack.Children.Add(subtitle);

            TextBlock step1 = new TextBlock
            {
                Text = "1. Crie uma chave gratuita no Google AI Studio (não pede cartão).",
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Margin = new Thickness(0, 0, 0, 8)
            };
            step1.Tag = "InkPrimary";
            stack.Children.Add(step1);

            Button btnOpenStudio = CreateFlatButton("Abrir Google AI Studio ↗", 12.5, new Thickness(14, 8, 14, 8), 8);
            btnOpenStudio.HorizontalAlignment = HorizontalAlignment.Left;
            btnOpenStudio.Margin = new Thickness(0, 0, 0, 18);
            btnOpenStudio.Tag = "ChipButton";
            btnOpenStudio.Click += delegate { OpenUrl(AppInfo.AiStudioUrl); };
            stack.Children.Add(btnOpenStudio);

            TextBlock step2 = new TextBlock
            {
                Text = "2. Cole sua chave da API abaixo:",
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Margin = new Thickness(0, 0, 0, 8)
            };
            step2.Tag = "InkPrimary";
            stack.Children.Add(step2);

            Border keyWrap = new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 14)
            };
            keyWrap.Tag = "InputCard";

            _onboardKeyBox = new PasswordBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                FontSize = 13,
                FontFamily = _monoFont
            };
            _onboardKeyBox.KeyDown += async delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    await SaveOnboardingKeyAsync();
                }
            };
            keyWrap.Child = _onboardKeyBox;
            stack.Children.Add(keyWrap);

            _btnOnboardSave = CreateFlatButton("Testar e começar", 13, new Thickness(18, 10, 18, 10), 8);
            _btnOnboardSave.HorizontalAlignment = HorizontalAlignment.Left;
            _btnOnboardSave.FontWeight = FontWeights.SemiBold;
            _btnOnboardSave.Tag = "AccentButton";
            _btnOnboardSave.Click += async delegate { await SaveOnboardingKeyAsync(); };
            stack.Children.Add(_btnOnboardSave);

            _onboardStatus = new TextBlock
            {
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 0)
            };
            _onboardStatus.Tag = "InkSecondary";
            stack.Children.Add(_onboardStatus);

            TextBlock privacy = new TextBlock
            {
                Text = "Sua chave fica salva apenas neste computador e nunca é enviada ao GitHub.",
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 22, 0, 0)
            };
            privacy.Tag = "InkMuted";
            stack.Children.Add(privacy);

            g.Children.Add(stack);
            return g;
        }

        private Grid BuildWorkspaceView()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(148) }); // Input card
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });     // Tone / translate chips
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Result card
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });     // Refine bar
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });     // Footer bar

            // ROW 0: Input Card
            _inputCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9)
            };
            Grid inputGrid = new Grid();
            inputGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            inputGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            inputGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel inputTop = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            StackPanel inputTools = new StackPanel { Orientation = Orientation.Horizontal };
            _btnPaste = CreateFlatButton("Colar", 11.2, new Thickness(8, 2, 8, 2), 5);
            _btnPaste.Margin = new Thickness(0, 0, 4, 0);
            _btnPaste.Tag = "SubtleButton";
            _btnPaste.Click += delegate
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        _inputBox.Text = Clipboard.GetText().Trim();
                        _inputBox.Focus();
                        _inputBox.CaretIndex = _inputBox.Text.Length;
                    }
                }
                catch { }
            };
            _btnClear = CreateFlatButton("Limpar", 11.2, new Thickness(8, 2, 8, 2), 5);
            _btnClear.Tag = "SubtleButton";
            _btnClear.ToolTip = "Limpar texto e resultado (Ctrl+L)";
            _btnClear.Visibility = Visibility.Collapsed;
            _btnClear.Click += delegate
            {
                ClearWorkspace();
                _inputBox.Focus();
            };
            inputTools.Children.Add(_btnPaste);
            inputTools.Children.Add(_btnClear);
            DockPanel.SetDock(inputTools, Dock.Right);
            inputTop.Children.Add(inputTools);

            _lblInputTitle = new TextBlock
            {
                Text = "Escreva aqui",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            inputTop.Children.Add(_lblInputTitle);
            Grid.SetRow(inputTop, 0);
            inputGrid.Children.Add(inputTop);

            Grid inputTextHost = new Grid();
            _inputPlaceholder = new TextBlock
            {
                Text = "Digite ou cole seu texto rápido aqui...",
                FontSize = 13.5,
                IsHitTestVisible = false,
                Margin = new Thickness(2, 2, 0, 0)
            };
            _inputBox = new TextBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                FontSize = 13.5,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                AcceptsReturn = false,
                Padding = new Thickness(0, 1, 0, 1)
            };
            _inputBox.TextChanged += delegate
            {
                bool empty = string.IsNullOrEmpty(_inputBox.Text);
                _inputPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                if (empty && !string.IsNullOrEmpty(_resultBox.Text))
                {
                    ClearResultOnly();
                }
                UpdateClearButtonVisibility();
            };
            _inputBox.GotKeyboardFocus += delegate
            {
                _inputCard.BorderBrush = _theme.ActiveBorderBrush;
                _inputCard.BorderThickness = new Thickness(1.4);
            };
            _inputBox.LostKeyboardFocus += delegate
            {
                _inputCard.BorderBrush = _theme.BorderBrush;
                _inputCard.BorderThickness = new Thickness(1);
            };
            _inputBox.PreviewKeyDown += async delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
                    {
                        int caret = _inputBox.CaretIndex;
                        _inputBox.Text = _inputBox.Text.Insert(caret, Environment.NewLine);
                        _inputBox.CaretIndex = caret + Environment.NewLine.Length;
                        e.Handled = true;
                    }
                    else if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
                    {
                        e.Handled = true;
                        await ProcessInputAsync();
                    }
                }
            };
            inputTextHost.Children.Add(_inputBox);
            inputTextHost.Children.Add(_inputPlaceholder);
            Grid.SetRow(inputTextHost, 1);
            inputGrid.Children.Add(inputTextHost);

            DockPanel inputBottom = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            _btnProcess = CreateFlatButton("Melhorar", 11.8, new Thickness(12, 4, 12, 4), 6);
            _btnProcess.FontWeight = FontWeights.Medium;
            _btnProcess.Click += async delegate { await ProcessInputAsync(); };
            DockPanel.SetDock(_btnProcess, Dock.Right);
            inputBottom.Children.Add(_btnProcess);

            _inputHint = new TextBlock
            {
                Text = "Enter para melhorar  ·  Shift+Enter nova linha",
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            inputBottom.Children.Add(_inputHint);
            Grid.SetRow(inputBottom, 2);
            inputGrid.Children.Add(inputBottom);

            _inputCard.Child = inputGrid;
            Grid.SetRow(_inputCard, 0);
            g.Children.Add(_inputCard);

            // ROW 1: Tone Keycaps (Rewrite) & Options Bar (Translate)
            Grid chipsRow = new Grid { Margin = new Thickness(0, 10, 0, 10) };

            _rewriteToneBar = new StackPanel { Orientation = Orientation.Horizontal };
            _btnToneProfissional = CreateKeycapChip("Profissional leve");
            _btnToneProfissional.Click += async delegate { await SelectToneAsync(RewriteTone.ProfissionalLeve); };
            _btnToneDireto = CreateKeycapChip("Mais direto");
            _btnToneDireto.Click += async delegate { await SelectToneAsync(RewriteTone.MaisDireto); };
            _btnToneLeve = CreateKeycapChip("Mais leve");
            _btnToneLeve.Click += async delegate { await SelectToneAsync(RewriteTone.MaisLeve); };
            _btnToneCorrigir = CreateKeycapChip("Só corrigir");
            _btnToneCorrigir.Margin = new Thickness(0);
            _btnToneCorrigir.Click += async delegate { await SelectToneAsync(RewriteTone.SoCorrigir); };

            _rewriteToneBar.Children.Add(_btnToneProfissional);
            _rewriteToneBar.Children.Add(_btnToneDireto);
            _rewriteToneBar.Children.Add(_btnToneLeve);
            _rewriteToneBar.Children.Add(_btnToneCorrigir);
            chipsRow.Children.Add(_rewriteToneBar);

            _translateOptionsBar = new Grid { Visibility = Visibility.Collapsed };
            _translateOptionsBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _translateOptionsBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel dirPanel = new StackPanel { Orientation = Orientation.Horizontal };
            _btnDirAuto = CreateKeycapChip("Automático");
            _btnDirAuto.Click += async delegate { await SelectDirectionAsync(TranslateDirection.Auto); };
            _btnDirPtEn = CreateKeycapChip("PT → EN");
            _btnDirPtEn.Click += async delegate { await SelectDirectionAsync(TranslateDirection.PtToEn); };
            _btnDirEnPt = CreateKeycapChip("EN → PT");
            _btnDirEnPt.Margin = new Thickness(0);
            _btnDirEnPt.Click += async delegate { await SelectDirectionAsync(TranslateDirection.EnToPt); };
            dirPanel.Children.Add(_btnDirAuto);
            dirPanel.Children.Add(_btnDirPtEn);
            dirPanel.Children.Add(_btnDirEnPt);
            Grid.SetColumn(dirPanel, 0);
            _translateOptionsBar.Children.Add(dirPanel);

            StackPanel regPanel = new StackPanel { Orientation = Orientation.Horizontal };
            _btnRegNatural = CreateKeycapChip("Natural");
            _btnRegNatural.Click += async delegate { await SelectTranslateRegisterAsync(false); };
            _btnRegFormal = CreateKeycapChip("Mais formal");
            _btnRegFormal.Margin = new Thickness(0);
            _btnRegFormal.Click += async delegate { await SelectTranslateRegisterAsync(true); };
            regPanel.Children.Add(_btnRegNatural);
            regPanel.Children.Add(_btnRegFormal);
            Grid.SetColumn(regPanel, 1);
            _translateOptionsBar.Children.Add(regPanel);

            chipsRow.Children.Add(_translateOptionsBar);
            Grid.SetRow(chipsRow, 1);
            g.Children.Add(chipsRow);

            // ROW 2: Result Card
            _resultCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9)
            };
            Grid resGrid = new Grid();
            resGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            resGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            resGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel resTop = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            _historyPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _btnHistPrev = CreateFlatButton("‹", 13, new Thickness(6, 0, 6, 1), 5);
            _btnHistPrev.Tag = "SubtleButton";
            _btnHistPrev.ToolTip = "Versão anterior";
            _btnHistPrev.Click += delegate { NavigateHistory(-1); };

            _lblHistCount = new TextBlock
            {
                Text = "1/1",
                FontSize = 11,
                FontFamily = _monoFont,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 4, 0)
            };

            _btnHistNext = CreateFlatButton("›", 13, new Thickness(6, 0, 6, 1), 5);
            _btnHistNext.Tag = "SubtleButton";
            _btnHistNext.ToolTip = "Próxima versão";
            _btnHistNext.Click += delegate { NavigateHistory(1); };

            _historyPanel.Children.Add(_btnHistPrev);
            _historyPanel.Children.Add(_lblHistCount);
            _historyPanel.Children.Add(_btnHistNext);
            DockPanel.SetDock(_historyPanel, Dock.Right);
            resTop.Children.Add(_historyPanel);

            StackPanel resTitleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _lblResultTitle = new TextBlock
            {
                Text = "Resultado · pronto para copiar",
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            resTitleStack.Children.Add(_lblResultTitle);

            _directionBadge = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(8, 0, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _directionBadgeText = new TextBlock
            {
                FontSize = 10.5,
                FontFamily = _monoFont,
                FontWeight = FontWeights.Medium
            };
            _directionBadge.Child = _directionBadgeText;
            resTitleStack.Children.Add(_directionBadge);

            resTop.Children.Add(resTitleStack);
            Grid.SetRow(resTop, 0);
            resGrid.Children.Add(resTop);

            Grid resTextHost = new Grid();
            _resultPlaceholder = new TextBlock
            {
                Text = "O texto pronto para enviar aparecerá aqui.",
                FontSize = 13.5,
                IsHitTestVisible = false,
                Margin = new Thickness(2, 2, 0, 0)
            };
            _resultBox = new TextBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                AcceptsReturn = false,
                IsReadOnly = true,
                IsReadOnlyCaretVisible = false,
                Cursor = Cursors.Arrow,
                Padding = new Thickness(0, 1, 0, 1)
            };
            _resultBox.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (string.IsNullOrWhiteSpace(_resultBox.Text))
                {
                    e.Handled = true;
                    _inputBox.Focus();
                }
            };
            _resultBox.TextChanged += delegate
            {
                bool empty = string.IsNullOrWhiteSpace(_resultBox.Text);
                _resultPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                _resultBox.Cursor = empty ? Cursors.Arrow : Cursors.IBeam;
                _refineBar.IsEnabled = !empty;
                _refineBar.Opacity = empty ? 0.55 : 1.0;
                UpdateClearButtonVisibility();
            };
            resTextHost.Children.Add(_resultBox);
            resTextHost.Children.Add(_resultPlaceholder);
            Grid.SetRow(resTextHost, 1);
            resGrid.Children.Add(resTextHost);

            _errorStrip = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _errorStripText = new TextBlock
            {
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap
            };
            _errorStrip.Child = _errorStripText;
            Grid.SetRow(_errorStrip, 2);
            resGrid.Children.Add(_errorStrip);

            _resultCard.Child = resGrid;
            Grid.SetRow(_resultCard, 2);
            g.Children.Add(_resultCard);

            // ROW 3: Refinement bar
            _refineBar = new Grid
            {
                Margin = new Thickness(0, 10, 0, 12),
                IsEnabled = false,
                Opacity = 0.55
            };
            _refineBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _refineBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _refineBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid refineHost = new Grid();
            _refinePlaceholder = new TextBlock
            {
                Text = "Ajustar estilo... (ex: mais curto, sem \"olá\", mais firme)",
                FontSize = 12.2,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _refineBox = new TextBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            _refineBox.TextChanged += delegate
            {
                _refinePlaceholder.Visibility = string.IsNullOrEmpty(_refineBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                UpdateClearButtonVisibility();
            };
            _refineBox.KeyDown += async delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    await RefineCurrentResultAsync();
                }
            };
            refineHost.Children.Add(_refineBox);
            refineHost.Children.Add(_refinePlaceholder);
            _refineBorder.Child = refineHost;
            Grid.SetColumn(_refineBorder, 0);
            _refineBar.Children.Add(_refineBorder);

            _btnRefine = CreateFlatButton("→", 14, new Thickness(12, 5, 12, 6), 8);
            _btnRefine.ToolTip = "Aplicar ajuste";
            _btnRefine.Tag = "ChipButton";
            _btnRefine.Click += async delegate { await RefineCurrentResultAsync(); };
            Grid.SetColumn(_btnRefine, 1);
            _refineBar.Children.Add(_btnRefine);

            Grid.SetRow(_refineBar, 3);
            g.Children.Add(_refineBar);

            // ROW 4: Footer Bar
            Grid footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel leftFooter = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _shortcutBadge = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(0, 0, 10, 0)
            };
            _shortcutBadgeText = new TextBlock
            {
                FontFamily = _monoFont,
                FontSize = 11
            };
            _shortcutBadge.Child = _shortcutBadgeText;
            leftFooter.Children.Add(_shortcutBadge);

            _statusDot = new Ellipse
            {
                Width = 6.5,
                Height = 6.5,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            leftFooter.Children.Add(_statusDot);

            _statusText = new TextBlock
            {
                Text = "Pronto",
                FontSize = 11.8,
                VerticalAlignment = VerticalAlignment.Center
            };
            leftFooter.Children.Add(_statusText);
            Grid.SetColumn(leftFooter, 0);
            footer.Children.Add(leftFooter);

            // Primary Terracotta Copy button
            _btnCopy = CreateFlatButton("", 13, new Thickness(16, 8, 14, 8), 8);
            _btnCopy.Tag = "AccentButton";
            StackPanel copyContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnCopyLabel = new TextBlock
            {
                Text = "Copiar",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _btnCopyHint = new TextBlock
            {
                Text = "Ctrl+↵",
                FontFamily = _monoFont,
                FontSize = 10.5,
                Opacity = 0.82,
                Margin = new Thickness(8, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            copyContent.Children.Add(_btnCopyLabel);
            copyContent.Children.Add(_btnCopyHint);
            _btnCopy.Content = copyContent;
            _btnCopy.Click += delegate { CopyResultAndMaybeHide(); };
            Grid.SetColumn(_btnCopy, 1);
            footer.Children.Add(_btnCopy);

            Grid.SetRow(footer, 4);
            g.Children.Add(footer);

            return g;
        }

        private Grid BuildSettingsView()
        {
            Grid outer = new Grid { Visibility = Visibility.Collapsed };
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Top sub-bar
            DockPanel topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            Button btnBack = CreateFlatButton("← Voltar", 12, new Thickness(10, 5, 10, 5), 6);
            btnBack.Tag = "ChipButton";
            btnBack.Click += delegate { ReturnFromSettings(); };
            DockPanel.SetDock(btnBack, Dock.Left);
            topBar.Children.Add(btnBack);

            TextBlock verLbl = new TextBlock
            {
                Text = "v" + AppInfo.Version,
                FontFamily = _monoFont,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            verLbl.Tag = "InkMuted";
            DockPanel.SetDock(verLbl, Dock.Right);
            topBar.Children.Add(verLbl);

            TextBlock titleLbl = new TextBlock
            {
                Text = "Configurações",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleLbl.Tag = "InkPrimary";
            topBar.Children.Add(titleLbl);

            Grid.SetRow(topBar, 0);
            outer.Children.Add(topBar);

            // Scrollable settings body
            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(0, 0, 4, 0)
            };
            StackPanel body = new StackPanel();

            // 1. Gemini API Key
            body.Children.Add(CreateSectionTitle("Chave da API do Gemini"));
            Grid keyRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border keyBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(0, 0, 6, 0)
            };
            keyBorder.Tag = "InputCard";
            _settingsKeyBox = new PasswordBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                FontSize = 12.5,
                FontFamily = _monoFont
            };
            keyBorder.Child = _settingsKeyBox;
            Grid.SetColumn(keyBorder, 0);
            keyRow.Children.Add(keyBorder);

            _btnTestKey = CreateFlatButton("Testar", 12, new Thickness(12, 6, 12, 6), 7);
            _btnTestKey.Tag = "ChipButton";
            _btnTestKey.Click += async delegate { await TestSettingsApiKeyAsync(); };
            Grid.SetColumn(_btnTestKey, 1);
            keyRow.Children.Add(_btnTestKey);
            body.Children.Add(keyRow);

            DockPanel keyMeta = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            Button btnAiStudio = CreateFlatButton("Abrir AI Studio ↗", 11, new Thickness(6, 2, 6, 2), 5);
            btnAiStudio.Tag = "SubtleButton";
            btnAiStudio.Click += delegate { OpenUrl(AppInfo.AiStudioUrl); };
            DockPanel.SetDock(btnAiStudio, Dock.Right);
            keyMeta.Children.Add(btnAiStudio);

            _settingsKeyStatus = new TextBlock
            {
                Text = "Modelo: " + AppInfo.DefaultPrimaryModel + " (reserva: Flash-Lite)",
                FontSize = 11.2,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            _settingsKeyStatus.Tag = "InkMuted";
            keyMeta.Children.Add(_settingsKeyStatus);
            body.Children.Add(keyMeta);

            // 2. Style profile
            DockPanel styleHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            Button btnResetStyle = CreateFlatButton("Restaurar padrão", 11, new Thickness(6, 2, 6, 2), 5);
            btnResetStyle.Tag = "SubtleButton";
            btnResetStyle.Click += delegate { _settingsStyleBox.Text = AppInfo.DefaultStyleProfile; };
            DockPanel.SetDock(btnResetStyle, Dock.Right);
            styleHeader.Children.Add(btnResetStyle);

            TextBlock styleTitle = CreateSectionTitle("Seu estilo padrão em PT-BR");
            styleTitle.Margin = new Thickness(0);
            styleHeader.Children.Add(styleTitle);
            body.Children.Add(styleHeader);

            Border styleBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(0, 0, 0, 14)
            };
            styleBorder.Tag = "InputCard";
            _settingsStyleBox = new TextBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                FontSize = 12.2,
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                Height = 62,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            styleBorder.Child = _settingsStyleBox;
            body.Children.Add(styleBorder);

            // 3. Hotkey + Theme side by side
            Grid prefsGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            prefsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            prefsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            prefsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel hkCol = new StackPanel();
            hkCol.Children.Add(CreateSectionTitle("Atalho global"));
            StackPanel hkRow = new StackPanel { Orientation = Orientation.Horizontal };
            Border hkBox = new Border
            {
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(0, 0, 6, 0)
            };
            hkBox.Tag = "InputCard";
            _settingsHotkeyDisplay = new TextBlock
            {
                FontFamily = _monoFont,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            hkBox.Child = _settingsHotkeyDisplay;
            hkRow.Children.Add(hkBox);

            _btnCaptureHotkey = CreateFlatButton("Alterar", 11.5, new Thickness(10, 6, 10, 6), 7);
            _btnCaptureHotkey.Tag = "ChipButton";
            _btnCaptureHotkey.Click += delegate
            {
                _isCapturingHotkey = !_isCapturingHotkey;
                _btnCaptureHotkey.Content = _isCapturingHotkey ? "Pressione..." : "Alterar";
                if (_isCapturingHotkey)
                {
                    _settingsHotkeyDisplay.Text = "Aguardando...";
                }
                else
                {
                    _settingsHotkeyDisplay.Text = GlobalHotkey.FormatHotkey(_pendingHotkeyModifiers, _pendingHotkeyKey);
                }
            };
            hkRow.Children.Add(_btnCaptureHotkey);
            hkCol.Children.Add(hkRow);
            Grid.SetColumn(hkCol, 0);
            prefsGrid.Children.Add(hkCol);

            StackPanel themeCol = new StackPanel();
            themeCol.Children.Add(CreateSectionTitle("Aparência"));
            StackPanel themeRow = new StackPanel { Orientation = Orientation.Horizontal };
            _btnThemePaper = CreateKeycapChip("Papel (Claro)");
            _btnThemePaper.Click += delegate
            {
                _config.Theme = "paper";
                _theme = ThemePalette.ForName("paper");
                ApplyTheme();
                UpdateSettingsThemeChips();
            };
            _btnThemeGraphite = CreateKeycapChip("Grafite (Escuro)");
            _btnThemeGraphite.Margin = new Thickness(0);
            _btnThemeGraphite.Click += delegate
            {
                _config.Theme = "graphite";
                _theme = ThemePalette.ForName("graphite");
                ApplyTheme();
                UpdateSettingsThemeChips();
            };
            themeRow.Children.Add(_btnThemePaper);
            themeRow.Children.Add(_btnThemeGraphite);
            themeCol.Children.Add(themeRow);
            Grid.SetColumn(themeCol, 2);
            prefsGrid.Children.Add(themeCol);
            body.Children.Add(prefsGrid);

            // 3b. Speed profile + live speed benchmark
            body.Children.Add(CreateSectionTitle("Velocidade da IA"));
            StackPanel speedRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            _btnSpeedFast = CreateKeycapChip("Ultrarrápido");
            _btnSpeedFast.Click += async delegate { await SelectSpeedProfileAsync("fast"); };
            _btnSpeedBalanced = CreateKeycapChip("Equilibrado");
            _btnSpeedBalanced.Click += async delegate { await SelectSpeedProfileAsync("balanced"); };
            _btnBenchmarkSpeed = CreateFlatButton("Testar mais rápido", 11.5, new Thickness(10, 5, 10, 5), 7);
            _btnBenchmarkSpeed.Tag = "ChipButton";
            _btnBenchmarkSpeed.ToolTip = "Mede a velocidade real dos modelos da sua chave e escolhe o mais rápido";
            _btnBenchmarkSpeed.Click += async delegate { await RunSpeedBenchmarkAsync(); };
            speedRow.Children.Add(_btnSpeedFast);
            speedRow.Children.Add(_btnSpeedBalanced);
            speedRow.Children.Add(_btnBenchmarkSpeed);
            body.Children.Add(speedRow);

            // 4. Behavior checkboxes
            body.Children.Add(CreateSectionTitle("Comportamento"));
            _chkCloseOnCopy = new CheckBox
            {
                Content = "Fechar janela automaticamente após copiar",
                FontSize = 12.2,
                Margin = new Thickness(0, 2, 0, 6)
            };
            _chkStartup = new CheckBox
            {
                Content = "Iniciar Tekla automaticamente com o Windows",
                FontSize = 12.2,
                Margin = new Thickness(0, 0, 0, 14)
            };
            body.Children.Add(_chkCloseOnCopy);
            body.Children.Add(_chkStartup);

            // 5. Updates (GitHub)
            body.Children.Add(CreateSectionTitle("Atualizações via GitHub (" + _config.GitHubRepo + ")"));
            StackPanel updRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            _btnCheckUpdate = CreateFlatButton("Verificar atualizações", 11.8, new Thickness(12, 6, 12, 6), 7);
            _btnCheckUpdate.Tag = "ChipButton";
            _btnCheckUpdate.Margin = new Thickness(0, 0, 8, 0);
            _btnCheckUpdate.Click += async delegate { await ManualCheckUpdateAsync(); };
            updRow.Children.Add(_btnCheckUpdate);

            _btnApplyUpdate = CreateFlatButton("Atualizar agora", 11.8, new Thickness(12, 6, 12, 6), 7);
            _btnApplyUpdate.Tag = "AccentButton";
            _btnApplyUpdate.Visibility = Visibility.Collapsed;
            _btnApplyUpdate.Click += async delegate { await ApplyAvailableUpdateAsync(); };
            updRow.Children.Add(_btnApplyUpdate);
            body.Children.Add(updRow);

            _settingsUpdateStatus = new TextBlock
            {
                Text = "Versão atual: v" + AppInfo.Version,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            };
            _settingsUpdateStatus.Tag = "InkSecondary";
            body.Children.Add(_settingsUpdateStatus);

            _settingsReleaseNotes = new TextBox
            {
                IsReadOnly = true,
                BorderThickness = new Thickness(1),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 74,
                Padding = new Thickness(8, 6, 8, 6),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Visibility = Visibility.Collapsed
            };
            body.Children.Add(_settingsReleaseNotes);

            scroll.Content = body;
            Grid.SetRow(scroll, 1);
            outer.Children.Add(scroll);

            // Bottom Save button
            DockPanel saveFooter = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            Button btnSave = CreateFlatButton("Salvar alterações", 12.8, new Thickness(16, 8, 16, 8), 8);
            btnSave.FontWeight = FontWeights.SemiBold;
            btnSave.Tag = "AccentButton";
            btnSave.Click += delegate { SaveSettingsAndReturn(); };
            DockPanel.SetDock(btnSave, Dock.Right);
            saveFooter.Children.Add(btnSave);

            Button btnQuit = CreateFlatButton("Encerrar Tekla", 11.5, new Thickness(10, 7, 10, 7), 7);
            btnQuit.Tag = "SubtleButton";
            btnQuit.Click += delegate
            {
                if (RequestShutdown != null) RequestShutdown();
            };
            DockPanel.SetDock(btnQuit, Dock.Left);
            saveFooter.Children.Add(btnQuit);

            Grid.SetRow(saveFooter, 2);
            outer.Children.Add(saveFooter);

            return outer;
        }

        private TextBlock CreateSectionTitle(string text)
        {
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            };
            tb.Tag = "InkPrimary";
            return tb;
        }

        private Button CreateFlatButton(string text, double fontSize, Thickness padding, double radius)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = fontSize,
                Padding = padding,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1),
                FocusVisualStyle = null
            };
            btn.Template = BuildRoundedButtonTemplate(radius);
            return btn;
        }

        private Button CreateKeycapChip(string text)
        {
            Button btn = CreateFlatButton(text, 12, new Thickness(11, 5, 11, 5), 7);
            btn.Margin = new Thickness(0, 0, 7, 0);
            return btn;
        }

        private Button CreateIconButton(string glyph, string tooltip)
        {
            Button btn = CreateFlatButton(glyph, 13.5, new Thickness(7, 4, 7, 4), 7);
            btn.BorderThickness = new Thickness(0);
            btn.Background = Brushes.Transparent;
            btn.ToolTip = tooltip;
            btn.Tag = "IconButton";
            return btn;
        }

        private ControlTemplate BuildRoundedButtonTemplate(double radius)
        {
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);

            template.VisualTree = border;

            Trigger hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88));
            template.Triggers.Add(hoverTrigger);

            Trigger pressedTrigger = new Trigger { Property = Button.IsPressedProperty, Value = true };
            pressedTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.74));
            template.Triggers.Add(pressedTrigger);

            Trigger disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
            template.Triggers.Add(disabledTrigger);

            return template;
        }

        private void ApplyTheme()
        {
            _outerCard.Background = _theme.WindowBackground;
            _outerCard.BorderBrush = _theme.BorderBrush;

            _headerBar.BorderBrush = _theme.BorderBrush;
            _brandLabel.Foreground = _theme.InkPrimary;
            _brandIconPath.Stroke = _theme.InkPrimary;
            _brandDot.Fill = _theme.Accent;
            _segmentedTrack.Background = _theme.RecessedBackground;
            _settingsUpdateDot.Fill = _theme.Accent;

            _updateBanner.Background = _theme.BannerBg;
            _updateBanner.BorderBrush = _theme.BorderBrush;
            _updateBannerText.Foreground = _theme.InkPrimary;
            StyleAccentButton(_btnBannerUpdate);

            _inputCard.Background = _theme.CardBackground;
            _inputCard.BorderBrush = _inputBox.IsKeyboardFocused ? _theme.ActiveBorderBrush : _theme.BorderBrush;
            _lblInputTitle.Foreground = _theme.InkPrimary;
            _inputBox.Foreground = _theme.InkPrimary;
            _inputBox.CaretBrush = _theme.InkPrimary;
            _inputBox.SelectionBrush = _theme.SelectionBg;
            _inputPlaceholder.Foreground = _theme.InkMuted;
            _inputHint.Foreground = _theme.InkMuted;
            StylePrimaryInkButton(_btnProcess);

            _resultCard.Background = _theme.ResultCardBackground;
            _resultCard.BorderBrush = _theme.BorderBrush;
            _lblResultTitle.Foreground = _theme.InkSecondary;
            _directionBadge.Background = _theme.RecessedBackground;
            _directionBadgeText.Foreground = _theme.InkSecondary;
            _lblHistCount.Foreground = _theme.InkMuted;
            _resultBox.Foreground = _theme.InkPrimary;
            _resultBox.CaretBrush = _theme.InkPrimary;
            _resultBox.SelectionBrush = _theme.SelectionBg;
            _resultPlaceholder.Foreground = _theme.InkMuted;

            _errorStrip.Background = _theme.BannerBg;
            _errorStripText.Foreground = _theme.StatusError;

            _refineBorder.Background = _theme.CardBackground;
            _refineBorder.BorderBrush = _theme.BorderBrush;
            _refineBox.Foreground = _theme.InkPrimary;
            _refineBox.CaretBrush = _theme.InkPrimary;
            _refinePlaceholder.Foreground = _theme.InkMuted;

            _shortcutBadge.Background = _theme.CardBackground;
            _shortcutBadge.BorderBrush = _theme.BorderBrush;
            _shortcutBadgeText.Foreground = _theme.InkSecondary;
            _statusDot.Fill = _theme.StatusReady;
            _statusText.Foreground = _theme.InkSecondary;

            StyleAccentButton(_btnCopy);
            _btnCopyLabel.Foreground = _theme.AccentFg;
            _btnCopyHint.Foreground = _theme.AccentFg;

            _onboardKeyBox.Foreground = _theme.InkPrimary;
            _onboardKeyBox.CaretBrush = _theme.InkPrimary;
            _settingsKeyBox.Foreground = _theme.InkPrimary;
            _settingsKeyBox.CaretBrush = _theme.InkPrimary;
            _settingsStyleBox.Foreground = _theme.InkPrimary;
            _settingsStyleBox.CaretBrush = _theme.InkPrimary;
            _settingsHotkeyDisplay.Foreground = _theme.InkPrimary;
            _chkCloseOnCopy.Foreground = _theme.InkPrimary;
            _chkStartup.Foreground = _theme.InkPrimary;
            _settingsReleaseNotes.Background = _theme.CardBackground;
            _settingsReleaseNotes.BorderBrush = _theme.BorderBrush;
            _settingsReleaseNotes.Foreground = _theme.InkSecondary;

            ApplyTaggedVisuals(_outerCard);
            UpdateModeVisuals();
            UpdateToneVisuals();
            UpdateTranslateVisuals();
            UpdateSettingsThemeChips();
            UpdateSettingsSpeedChips();
        }

        private void ApplyTaggedVisuals(DependencyObject parent)
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                FrameworkElement fe = child as FrameworkElement;
                if (fe != null && fe.Tag is string)
                {
                    string tag = (string)fe.Tag;
                    if (tag == "InkPrimary" && fe is TextBlock) ((TextBlock)fe).Foreground = _theme.InkPrimary;
                    else if (tag == "InkSecondary" && fe is TextBlock) ((TextBlock)fe).Foreground = _theme.InkSecondary;
                    else if (tag == "InkMuted" && fe is TextBlock) ((TextBlock)fe).Foreground = _theme.InkMuted;
                    else if (tag == "InputCard" && fe is Border)
                    {
                        ((Border)fe).Background = _theme.CardBackground;
                        ((Border)fe).BorderBrush = _theme.BorderBrush;
                    }
                    else if (tag == "ChipButton" && fe is Button) StyleChipButton((Button)fe, false);
                    else if (tag == "AccentButton" && fe is Button) StyleAccentButton((Button)fe);
                    else if (tag == "SubtleButton" && fe is Button) StyleSubtleButton((Button)fe);
                    else if (tag == "IconButton" && fe is Button)
                    {
                        ((Button)fe).Foreground = _theme.InkSecondary;
                        ((Button)fe).Background = Brushes.Transparent;
                    }
                }
                ApplyTaggedVisuals(child);
            }
        }

        private void StyleChipButton(Button btn, bool active)
        {
            if (active)
            {
                btn.Background = _theme.ActiveChipBg;
                btn.Foreground = _theme.ActiveChipFg;
                btn.BorderBrush = _theme.ActiveChipBg;
                btn.FontWeight = FontWeights.Medium;
            }
            else
            {
                btn.Background = _theme.ChipBg;
                btn.Foreground = _theme.InkPrimary;
                btn.BorderBrush = _theme.BorderBrush;
                btn.FontWeight = FontWeights.Normal;
            }
        }

        private void StylePrimaryInkButton(Button btn)
        {
            btn.Background = _theme.ActiveChipBg;
            btn.Foreground = _theme.ActiveChipFg;
            btn.BorderBrush = _theme.ActiveChipBg;
        }

        private void StyleAccentButton(Button btn)
        {
            btn.Background = _theme.Accent;
            btn.Foreground = _theme.AccentFg;
            btn.BorderBrush = _theme.Accent;
        }

        private void StyleSubtleButton(Button btn)
        {
            btn.Background = Brushes.Transparent;
            btn.Foreground = _theme.InkSecondary;
            btn.BorderBrush = Brushes.Transparent;
        }

        private void StyleSegmentTab(Button btn, bool active)
        {
            if (active)
            {
                btn.Background = _theme.CardBackground;
                btn.Foreground = _theme.InkPrimary;
                btn.BorderBrush = _theme.BorderBrush;
                btn.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                btn.Background = Brushes.Transparent;
                btn.Foreground = _theme.InkSecondary;
                btn.BorderBrush = Brushes.Transparent;
                btn.FontWeight = FontWeights.Normal;
            }
        }

        private void SwitchMode(bool translateMode)
        {
            if (_settingsView.Visibility == Visibility.Visible || _onboardingView.Visibility == Visibility.Visible)
            {
                if (!string.IsNullOrWhiteSpace(_config.ApiKey))
                {
                    ShowWorkspaceView();
                }
            }
            _isTranslateMode = translateMode;
            UpdateModeVisuals();
            HideError();
        }

        private void UpdateModeVisuals()
        {
            StyleSegmentTab(_tabRewrite, !_isTranslateMode);
            StyleSegmentTab(_tabTranslate, _isTranslateMode);

            _rewriteToneBar.Visibility = _isTranslateMode ? Visibility.Collapsed : Visibility.Visible;
            _translateOptionsBar.Visibility = _isTranslateMode ? Visibility.Visible : Visibility.Collapsed;

            _btnProcess.Content = _isTranslateMode ? "Traduzir" : "Melhorar";
            _inputHint.Text = _isTranslateMode
                ? "Enter para traduzir  ·  Shift+Enter nova linha"
                : "Enter para melhorar  ·  Shift+Enter nova linha";
            _lblResultTitle.Text = _isTranslateMode ? "Tradução · pronta para copiar" : "Resultado · pronto para copiar";
            _inputPlaceholder.Text = _isTranslateMode
                ? "Cole texto em português ou inglês para traduzir..."
                : "Digite ou cole seu texto rápido aqui...";
            _refinePlaceholder.Text = _isTranslateMode
                ? "Ajustar tradução... (ex: mais casual para Slack)"
                : "Ajustar estilo... (ex: mais curto, sem \"olá\", mais firme)";

            if (!_isTranslateMode)
            {
                _directionBadge.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateToneVisuals()
        {
            StyleChipButton(_btnToneProfissional, _activeTone == RewriteTone.ProfissionalLeve);
            StyleChipButton(_btnToneDireto, _activeTone == RewriteTone.MaisDireto);
            StyleChipButton(_btnToneLeve, _activeTone == RewriteTone.MaisLeve);
            StyleChipButton(_btnToneCorrigir, _activeTone == RewriteTone.SoCorrigir);
        }

        private void UpdateTranslateVisuals()
        {
            StyleChipButton(_btnDirAuto, _translateDirection == TranslateDirection.Auto);
            StyleChipButton(_btnDirPtEn, _translateDirection == TranslateDirection.PtToEn);
            StyleChipButton(_btnDirEnPt, _translateDirection == TranslateDirection.EnToPt);
            StyleChipButton(_btnRegNatural, !_translateFormal);
            StyleChipButton(_btnRegFormal, _translateFormal);
        }

        private void UpdateSettingsThemeChips()
        {
            StyleChipButton(_btnThemePaper, _config.Theme != "graphite");
            StyleChipButton(_btnThemeGraphite, _config.Theme == "graphite");
        }

        private void UpdateSettingsSpeedChips()
        {
            if (_btnSpeedFast == null || _btnSpeedBalanced == null) return;
            bool isBalanced = _config.SpeedProfile == "balanced";
            StyleChipButton(_btnSpeedFast, !isBalanced);
            StyleChipButton(_btnSpeedBalanced, isBalanced);
        }

        private async Task SelectSpeedProfileAsync(string profile)
        {
            if (_config.SpeedProfile == profile) return;
            _config.SpeedProfile = profile;
            _config.PrimaryModel = "";
            _config.FallbackModel = "";
            UpdateSettingsSpeedChips();
            await RunSpeedBenchmarkAsync();
        }

        private async Task RunSpeedBenchmarkAsync()
        {
            string key = _settingsKeyBox.Password != null ? _settingsKeyBox.Password.Trim() : _config.ApiKey;
            if (string.IsNullOrWhiteSpace(key))
            {
                _settingsKeyStatus.Foreground = _theme.StatusError;
                _settingsKeyStatus.Text = "Informe sua chave da API do Gemini antes de testar.";
                return;
            }

            _config.ApiKey = key;
            _btnBenchmarkSpeed.IsEnabled = false;
            _btnTestKey.IsEnabled = false;
            _settingsKeyStatus.Foreground = _theme.InkSecondary;
            _settingsKeyStatus.Text = "Testando velocidade dos modelos ativos na sua chave...";

            SpeedBenchmarkResult bench = await _gemini.FindFastestModelAsync(_config, CancellationToken.None);

            _btnBenchmarkSpeed.IsEnabled = true;
            _btnTestKey.IsEnabled = true;

            if (bench.Success)
            {
                _settingsKeyStatus.Foreground = _theme.StatusReady;
                _settingsKeyStatus.Text = bench.Summary + " · reserva: " + _config.FallbackModel;
            }
            else
            {
                _settingsKeyStatus.Foreground = _theme.StatusError;
                _settingsKeyStatus.Text = bench.Summary;
            }
        }

        private void UpdateShortcutDisplay()
        {
            string formatted = GlobalHotkey.FormatHotkey(_config.HotkeyModifiers, _config.HotkeyKey);
            _shortcutBadgeText.Text = formatted;
        }

        private void ShowOnboardingView()
        {
            _onboardingView.Visibility = Visibility.Visible;
            _workspaceView.Visibility = Visibility.Collapsed;
            _settingsView.Visibility = Visibility.Collapsed;
            _segmentedTrack.IsEnabled = false;
            _segmentedTrack.Opacity = 0.45;
        }

        private void ShowWorkspaceView()
        {
            _onboardingView.Visibility = Visibility.Collapsed;
            _workspaceView.Visibility = Visibility.Visible;
            _settingsView.Visibility = Visibility.Collapsed;
            _segmentedTrack.IsEnabled = true;
            _segmentedTrack.Opacity = 1.0;
        }

        private void ReturnFromSettings()
        {
            _isCapturingHotkey = false;
            if (string.IsNullOrWhiteSpace(_config.ApiKey))
            {
                ShowOnboardingView();
            }
            else
            {
                ShowWorkspaceView();
                _inputBox.Focus();
            }
        }

        private async Task SelectToneAsync(RewriteTone tone)
        {
            _activeTone = tone;
            UpdateToneVisuals();
            if (!string.IsNullOrWhiteSpace(_inputBox.Text))
            {
                await ProcessInputAsync();
            }
        }

        private async Task SelectDirectionAsync(TranslateDirection dir)
        {
            _translateDirection = dir;
            UpdateTranslateVisuals();
            if (!string.IsNullOrWhiteSpace(_inputBox.Text))
            {
                await ProcessInputAsync();
            }
        }

        private async Task SelectTranslateRegisterAsync(bool formal)
        {
            _translateFormal = formal;
            UpdateTranslateVisuals();
            if (!string.IsNullOrWhiteSpace(_inputBox.Text))
            {
                await ProcessInputAsync();
            }
        }

        private async Task ProcessInputAsync()
        {
            string input = _inputBox.Text != null ? _inputBox.Text.Trim() : "";
            if (string.IsNullOrEmpty(input))
            {
                _inputBox.Focus();
                return;
            }

            CancelActiveRequest();
            _activeRequestCts = new CancellationTokenSource();
            CancellationToken ct = _activeRequestCts.Token;

            HideError();
            SetBusyState(true, _isTranslateMode ? "Traduzindo..." : "Escrevendo...");

            if (!string.Equals(_lastOriginalText, input, StringComparison.Ordinal))
            {
                _lastOriginalText = input;
                _resultHistory.Clear();
                _historyIndex = -1;
                _resultBox.Text = "";
                UpdateHistoryUi();
            }

            _directionBadge.Visibility = Visibility.Collapsed;

            Action<string> onPartial = delegate(string partial)
            {
                if (ct.IsCancellationRequested) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!ct.IsCancellationRequested)
                    {
                        _resultBox.Text = partial;
                    }
                }));
            };

            Action<string> onDir = delegate(string dir)
            {
                if (ct.IsCancellationRequested) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!ct.IsCancellationRequested && !string.IsNullOrEmpty(dir))
                    {
                        _directionBadgeText.Text = dir;
                        _directionBadge.Visibility = Visibility.Visible;
                    }
                }));
            };

            GeminiResult res;
            if (_isTranslateMode)
            {
                res = await _gemini.TranslateAsync(_config, input, _translateDirection, _translateFormal, onPartial, onDir, ct);
            }
            else
            {
                res = await _gemini.RewritePortugueseAsync(_config, input, _activeTone, onPartial, ct);
            }

            if (ct.IsCancellationRequested) return;

            SetBusyState(false, "Pronto");

            if (res.Success)
            {
                PushResultHistory(res.Text);
                if (_isTranslateMode && !string.IsNullOrEmpty(res.DetectedDirection))
                {
                    _directionBadgeText.Text = res.DetectedDirection;
                    _directionBadge.Visibility = Visibility.Visible;
                }
                else
                {
                    _directionBadge.Visibility = Visibility.Collapsed;
                }

                string timeTag = string.Format(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), "{0:0.0}s", res.ElapsedSeconds);
                SetStatus("Pronto · " + timeTag, false);
                if (!string.IsNullOrEmpty(res.ModelUsed))
                {
                    _statusText.ToolTip = "Modelo: " + res.ModelUsed;
                }
            }
            else
            {
                ShowError(res.ErrorMessage);
                SetStatus("Erro", true);
            }
        }

        private async Task RefineCurrentResultAsync()
        {
            string instruction = _refineBox.Text != null ? _refineBox.Text.Trim() : "";
            string current = _resultBox.Text != null ? _resultBox.Text.Trim() : "";
            if (string.IsNullOrEmpty(instruction) || string.IsNullOrEmpty(current)) return;

            CancelActiveRequest();
            _activeRequestCts = new CancellationTokenSource();
            CancellationToken ct = _activeRequestCts.Token;

            HideError();
            SetBusyState(true, "Ajustando...");

            Action<string> onPartial = delegate(string partial)
            {
                if (ct.IsCancellationRequested) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!ct.IsCancellationRequested)
                    {
                        _resultBox.Text = partial;
                    }
                }));
            };

            string original = string.IsNullOrWhiteSpace(_lastOriginalText) ? _inputBox.Text.Trim() : _lastOriginalText;
            GeminiResult res = await _gemini.RefineResultAsync(_config, original, current, instruction, _isTranslateMode, onPartial, ct);

            if (ct.IsCancellationRequested) return;

            SetBusyState(false, "Pronto");

            if (res.Success)
            {
                PushResultHistory(res.Text);
                _refineBox.Text = "";
                string timeTag = string.Format(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), "{0:0.0}s", res.ElapsedSeconds);
                SetStatus("Ajustado · " + timeTag, false);
                if (!string.IsNullOrEmpty(res.ModelUsed))
                {
                    _statusText.ToolTip = "Modelo: " + res.ModelUsed;
                }
            }
            else
            {
                ShowError(res.ErrorMessage);
                SetStatus("Erro", true);
            }
        }

        private void PushResultHistory(string text)
        {
            if (_historyIndex >= 0 && _historyIndex < _resultHistory.Count - 1)
            {
                _resultHistory.RemoveRange(_historyIndex + 1, _resultHistory.Count - _historyIndex - 1);
            }
            _resultHistory.Add(text);
            _historyIndex = _resultHistory.Count - 1;
            _resultBox.Text = text;
            UpdateHistoryUi();
        }

        private void NavigateHistory(int delta)
        {
            int next = _historyIndex + delta;
            if (next < 0 || next >= _resultHistory.Count) return;
            _historyIndex = next;
            _resultBox.Text = _resultHistory[_historyIndex];
            UpdateHistoryUi();
        }

        private void UpdateHistoryUi()
        {
            if (_resultHistory.Count > 1)
            {
                _historyPanel.Visibility = Visibility.Visible;
                _lblHistCount.Text = string.Format("{0}/{1}", _historyIndex + 1, _resultHistory.Count);
                _btnHistPrev.IsEnabled = _historyIndex > 0;
                _btnHistNext.IsEnabled = _historyIndex < _resultHistory.Count - 1;
            }
            else
            {
                _historyPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void ClearResultOnly()
        {
            CancelActiveRequest();
            _resultBox.Text = "";
            _refineBox.Text = "";
            _lastOriginalText = "";
            _resultHistory.Clear();
            _historyIndex = -1;
            _directionBadge.Visibility = Visibility.Collapsed;
            UpdateHistoryUi();
            HideError();
            UpdateClearButtonVisibility();
        }

        private void ClearWorkspace()
        {
            CancelActiveRequest();
            _inputBox.Text = "";
            ClearResultOnly();
            SetStatus("Limpo", false);
        }

        private void UpdateClearButtonVisibility()
        {
            bool hasContent = !string.IsNullOrEmpty(_inputBox.Text) ||
                              !string.IsNullOrEmpty(_resultBox.Text) ||
                              !string.IsNullOrEmpty(_refineBox.Text);
            _btnClear.Visibility = hasContent ? Visibility.Visible : Visibility.Collapsed;
        }

        private void CopyResultAndMaybeHide()
        {
            string text = _resultBox.Text != null ? _resultBox.Text.Trim() : "";
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            try
            {
                Clipboard.SetText(text);
                _btnCopyLabel.Text = "Copiado";
                SetStatus("Copiado para a área de transferência", false);

                DispatcherTimer timer = new DispatcherTimer();
                timer.Interval = TimeSpan.FromMilliseconds(_config.CloseOnCopy ? 360 : 1200);
                timer.Tick += delegate
                {
                    timer.Stop();
                    _btnCopyLabel.Text = "Copiar";
                    if (_config.CloseOnCopy)
                    {
                        HideToTray();
                    }
                };
                timer.Start();
            }
            catch
            {
                ShowError("Não foi possível acessar a área de transferência. Tente copiar com Ctrl+C.");
            }
        }

        private void SetBusyState(bool busy, string status)
        {
            _btnProcess.IsEnabled = !busy;
            _btnRefine.IsEnabled = !busy;
            _btnToneProfissional.IsEnabled = !busy;
            _btnToneDireto.IsEnabled = !busy;
            _btnToneLeve.IsEnabled = !busy;
            _btnToneCorrigir.IsEnabled = !busy;
            _btnDirAuto.IsEnabled = !busy;
            _btnDirPtEn.IsEnabled = !busy;
            _btnDirEnPt.IsEnabled = !busy;
            _btnRegNatural.IsEnabled = !busy;
            _btnRegFormal.IsEnabled = !busy;

            _statusDot.Fill = busy ? _theme.Accent : _theme.StatusReady;
            _statusText.Text = status;
        }

        private void SetStatus(string text, bool isError)
        {
            _statusDot.Fill = isError ? _theme.StatusError : _theme.StatusReady;
            _statusText.Text = text;
        }

        private void ShowError(string msg)
        {
            _errorStripText.Text = msg;
            _errorStrip.Visibility = Visibility.Visible;
        }

        private void HideError()
        {
            _errorStrip.Visibility = Visibility.Collapsed;
            _errorStripText.Text = "";
        }

        private void CancelActiveRequest()
        {
            if (_activeRequestCts != null)
            {
                try { _activeRequestCts.Cancel(); } catch { }
                _activeRequestCts.Dispose();
                _activeRequestCts = null;
            }
        }

        private void RefreshPasteButtonVisibility()
        {
            try
            {
                _btnPaste.Visibility = Clipboard.ContainsText() ? Visibility.Visible : Visibility.Collapsed;
            }
            catch
            {
                _btnPaste.Visibility = Visibility.Collapsed;
            }
        }

        private async Task SaveOnboardingKeyAsync()
        {
            string key = _onboardKeyBox.Password != null ? _onboardKeyBox.Password.Trim() : "";
            if (string.IsNullOrEmpty(key))
            {
                _onboardStatus.Text = "Cole sua chave da API do Gemini antes de continuar.";
                _onboardStatus.Foreground = _theme.StatusError;
                return;
            }

            _btnOnboardSave.IsEnabled = false;
            _onboardStatus.Foreground = _theme.InkSecondary;
            _onboardStatus.Text = "Detectando modelos ativos e testando chave...";

            GeminiResult test = await _gemini.TestApiKeyAsync(_config, key, CancellationToken.None);
            _btnOnboardSave.IsEnabled = true;

            if (test.Success)
            {
                _config.ApiKey = key;
                ConfigManager.Save(_config);
                _onboardStatus.Text = "";
                ShowWorkspaceView();
                _inputBox.Focus();
            }
            else
            {
                _onboardStatus.Foreground = _theme.StatusError;
                _onboardStatus.Text = test.ErrorMessage;
            }
        }

        private void PopulateSettingsFields()
        {
            _settingsKeyBox.Password = _config.ApiKey ?? "";
            _settingsStyleBox.Text = _config.StyleProfile ?? AppInfo.DefaultStyleProfile;
            _pendingHotkeyModifiers = _config.HotkeyModifiers;
            _pendingHotkeyKey = _config.HotkeyKey;
            _settingsHotkeyDisplay.Text = GlobalHotkey.FormatHotkey(_pendingHotkeyModifiers, _pendingHotkeyKey);
            _btnCaptureHotkey.Content = "Alterar";
            _isCapturingHotkey = false;
            _chkCloseOnCopy.IsChecked = _config.CloseOnCopy;
            _chkStartup.IsChecked = ConfigManager.IsStartupEnabled();
            _settingsKeyStatus.Foreground = _theme.InkMuted;
            _settingsKeyStatus.Text = string.IsNullOrWhiteSpace(_config.PrimaryModel)
                ? "Modelo: detecção automática (mais rápido)"
                : "Modelo ativo: " + _config.PrimaryModel + " (reserva: " + _config.FallbackModel + ")";
            UpdateSettingsThemeChips();
            UpdateSettingsSpeedChips();
        }

        private async Task TestSettingsApiKeyAsync()
        {
            string key = _settingsKeyBox.Password != null ? _settingsKeyBox.Password.Trim() : "";
            if (string.IsNullOrEmpty(key))
            {
                _settingsKeyStatus.Foreground = _theme.StatusError;
                _settingsKeyStatus.Text = "Informe uma chave da API para testar.";
                return;
            }

            _btnTestKey.IsEnabled = false;
            _settingsKeyStatus.Foreground = _theme.InkSecondary;
            _settingsKeyStatus.Text = "Detectando modelos ativos e testando chave...";

            GeminiResult test = await _gemini.TestApiKeyAsync(_config, key, CancellationToken.None);
            _btnTestKey.IsEnabled = true;

            if (test.Success)
            {
                _settingsKeyStatus.Foreground = _theme.StatusReady;
                _settingsKeyStatus.Text = "Conexão confirmada (" + test.ModelUsed + ").";
            }
            else
            {
                _settingsKeyStatus.Foreground = _theme.StatusError;
                _settingsKeyStatus.Text = test.ErrorMessage;
            }
        }

        private void SaveSettingsAndReturn()
        {
            _config.ApiKey = _settingsKeyBox.Password != null ? _settingsKeyBox.Password.Trim() : "";
            _config.StyleProfile = string.IsNullOrWhiteSpace(_settingsStyleBox.Text)
                ? AppInfo.DefaultStyleProfile
                : _settingsStyleBox.Text.Trim();
            _config.CloseOnCopy = _chkCloseOnCopy.IsChecked == true;

            bool hotkeyChanged = _config.HotkeyModifiers != _pendingHotkeyModifiers || _config.HotkeyKey != _pendingHotkeyKey;
            _config.HotkeyModifiers = _pendingHotkeyModifiers;
            _config.HotkeyKey = _pendingHotkeyKey;

            ConfigManager.Save(_config);
            ConfigManager.SetStartupEnabled(_chkStartup.IsChecked == true);
            UpdateShortcutDisplay();

            if (hotkeyChanged && HotkeyChanged != null)
            {
                HotkeyChanged(_config.HotkeyModifiers, _config.HotkeyKey);
            }

            ReturnFromSettings();
        }

        private async Task ManualCheckUpdateAsync()
        {
            _btnCheckUpdate.IsEnabled = false;
            _settingsUpdateStatus.Foreground = _theme.InkSecondary;
            _settingsUpdateStatus.Text = "Consultando GitHub Releases...";

            UpdateInfo info = await UpdateService.CheckForUpdateAsync(_config.GitHubRepo);
            _btnCheckUpdate.IsEnabled = true;

            if (info.IsAvailable)
            {
                SetAvailableUpdate(info);
                if (UpdateStatusChanged != null) UpdateStatusChanged(info);
            }
            else if (!string.IsNullOrEmpty(info.ErrorMessage))
            {
                _settingsUpdateStatus.Foreground = _theme.StatusError;
                _settingsUpdateStatus.Text = info.ErrorMessage;
            }
            else
            {
                _settingsUpdateStatus.Foreground = _theme.StatusReady;
                _settingsUpdateStatus.Text = "Você já está na versão mais recente (v" + AppInfo.Version + ").";
            }
        }

        private async Task ApplyAvailableUpdateAsync()
        {
            if (_availableUpdate == null || !_availableUpdate.IsAvailable) return;

            _btnBannerUpdate.IsEnabled = false;
            _btnApplyUpdate.IsEnabled = false;

            string err = await UpdateService.DownloadAndApplyUpdateAsync(_availableUpdate, delegate(string msg)
            {
                Dispatcher.Invoke(new Action(delegate
                {
                    _updateBannerText.Text = msg;
                    _settingsUpdateStatus.Text = msg;
                    SetStatus(msg, false);
                }));
            });

            if (err == null)
            {
                if (RequestShutdown != null) RequestShutdown();
            }
            else
            {
                _btnBannerUpdate.IsEnabled = true;
                _btnApplyUpdate.IsEnabled = true;
                _settingsUpdateStatus.Foreground = _theme.StatusError;
                _settingsUpdateStatus.Text = err;
                ShowError(err);
            }
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_isCapturingHotkey)
            {
                Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;
                if (key == Key.Escape)
                {
                    _isCapturingHotkey = false;
                    _btnCaptureHotkey.Content = "Alterar";
                    _settingsHotkeyDisplay.Text = GlobalHotkey.FormatHotkey(_pendingHotkeyModifiers, _pendingHotkeyKey);
                    e.Handled = true;
                    return;
                }

                bool isModifierOnly = key == Key.LeftCtrl || key == Key.RightCtrl ||
                                      key == Key.LeftAlt || key == Key.RightAlt ||
                                      key == Key.LeftShift || key == Key.RightShift ||
                                      key == Key.LWin || key == Key.RWin;
                if (isModifierOnly)
                {
                    e.Handled = true;
                    return;
                }

                uint mods = 0;
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) mods |= GlobalHotkey.MOD_CONTROL;
                if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) mods |= GlobalHotkey.MOD_ALT;
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) mods |= GlobalHotkey.MOD_SHIFT;
                if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) mods |= GlobalHotkey.MOD_WIN;

                if (mods == 0)
                {
                    _settingsHotkeyDisplay.Text = "Use Ctrl, Alt ou Shift + tecla";
                    e.Handled = true;
                    return;
                }

                int vk = KeyInterop.VirtualKeyFromKey(key);
                if (vk > 0)
                {
                    _pendingHotkeyModifiers = mods;
                    _pendingHotkeyKey = (uint)vk;
                    _settingsHotkeyDisplay.Text = GlobalHotkey.FormatHotkey(mods, (uint)vk);
                    _isCapturingHotkey = false;
                    _btnCaptureHotkey.Content = "Alterar";
                }
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Escape)
            {
                if (_settingsView.Visibility == Visibility.Visible)
                {
                    ReturnFromSettings();
                }
                else
                {
                    HideToTray();
                }
                e.Handled = true;
                return;
            }

            if (_workspaceView.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    CopyResultAndMaybeHide();
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.Tab && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    SwitchMode(!_isTranslateMode);
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.L && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    ClearWorkspace();
                    _inputBox.Focus();
                    e.Handled = true;
                    return;
                }
            }
        }

        private void OnWindowLocationChanged(object sender, EventArgs e)
        {
            if (IsVisible && WindowState == WindowState.Normal)
            {
                _config.WindowLeft = Left;
                _config.WindowTop = Top;
            }
        }

        private void RestoreWindowPosition()
        {
            if (!double.IsNaN(_config.WindowLeft) && !double.IsNaN(_config.WindowTop))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = _config.WindowLeft;
                Top = _config.WindowTop;
                EnsureOnScreen();
            }
        }

        private void SaveWindowPosition()
        {
            if (!double.IsNaN(Left) && !double.IsNaN(Top))
            {
                _config.WindowLeft = Left;
                _config.WindowTop = Top;
                ConfigManager.Save(_config);
            }
        }

        private void EnsureOnScreen()
        {
            double vLeft = SystemParameters.VirtualScreenLeft;
            double vTop = SystemParameters.VirtualScreenTop;
            double vWidth = SystemParameters.VirtualScreenWidth;
            double vHeight = SystemParameters.VirtualScreenHeight;

            if (double.IsNaN(Left) || double.IsNaN(Top) ||
                Left < vLeft - 100 || Left > vLeft + vWidth - 120 ||
                Top < vTop - 40 || Top > vTop + vHeight - 120)
            {
                Left = (SystemParameters.PrimaryScreenWidth - Width) / 2.0;
                Top = (SystemParameters.PrimaryScreenHeight - Height) / 2.0;
            }
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { }
        }
    }
}
