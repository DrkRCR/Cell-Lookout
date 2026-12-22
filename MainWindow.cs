using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace BatteryWidget
{
    public class MainWindow : Window
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TRANSPARENT = 0x00000020;

        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 9001;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint VK_B = 0x42;

        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        private WidgetSettings _settings;
        private ThemePalette _palette;
        private List<BatteryDevice> _allDevices;
        private DispatcherTimer _pollTimer;
        private DispatcherTimer _fullscreenTimer;
        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _alwaysOnTopMenuItem;
        private Forms.ToolStripMenuItem _desktopModeMenuItem;
        private Forms.ToolStripMenuItem _normalModeMenuItem;
        private Forms.ToolStripMenuItem _visibilityMenuItem;
        private Forms.ToolStripMenuItem _lockPosMenuItem;
        private Forms.ToolStripMenuItem _clickThroughMenuItem;
        private HashSet<string> _alertedLowIds;
        private bool _alertedFullCharge;
        private bool _isExiting;
        private bool _isScanning;
        private bool _hiddenForFullscreen;
        private bool _userHidden;
        private bool _hotkeyRegistered;
        private SetupWindow _setupWindow;
        private HistoryPopupWindow _detailWindow;
        private HwndSource _hwndSource;

        private Border _cardBorder;
        private Border _countPillBorder;
        private Grid _headerGrid;
        private TextBlock _titleText;
        private Panel _devicesContainer;
        private TextBlock _countPillText;
        private TextBlock _updatedText;
        private StackPanel _actionButtons;
        private Path _pinPath;
        private List<Path> _headerIconPaths;

        public MainWindow()
        {
            _settings = SettingsStore.Load();
            _palette = ThemePalette.Resolve(_settings.Theme);
            _allDevices = new List<BatteryDevice>();
            _alertedLowIds = new HashSet<string>();
            _headerIconPaths = new List<Path>();

            Title = "Battery Widget";
            Icon = IconFactory.GetAppWindowIcon();
            AllowsTransparency = false;
            WindowStyle = WindowStyle.None;
            Background = new SolidColorBrush(_palette.WindowBg);
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            ShowInTaskbar = _settings.ShowInTaskbar;
            Topmost = _settings.AlwaysOnTop;
            Opacity = _settings.Opacity;
            FontFamily = new FontFamily("Segoe UI");

            BuildUi();
            InitTrayIcon();
            RestorePosition();

            SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(this).Handle;
                    ApplyDwmAttributes(hwnd);
                    ApplyClickThroughFlag(_settings.ClickThrough);

                    _hwndSource = HwndSource.FromHwnd(hwnd);
                    if (_hwndSource != null)
                    {
                        _hwndSource.AddHook(WndProc);
                    }
                    UpdateHotkeyRegistration();
                }
                catch { }
            };

            Loaded += delegate
            {
                RestorePosition();
                ApplyPlacement(_settings.Placement);
                SettingsStore.Save(_settings);
                WriteRuntimeStatus("Loaded");
                RefreshDevicesAsync();
                StartTimer();
                StartFullscreenMonitor();
            };

            LocationChanged += delegate
            {
                if (IsLoaded && WindowState == WindowState.Normal)
                {
                    _settings.WindowLeft = Left;
                    _settings.WindowTop = Top;
                    _settings.HasSavedPosition = true;
                }
            };

            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (!_isExiting)
                {
                    e.Cancel = true;
                    _userHidden = true;
                    Hide();
                    UpdateTrayMenuLabels();
                    return;
                }
                UnregisterGlobalHotkey();
                SettingsStore.Save(_settings);
                HistoryStore.Save();
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
            };
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                ToggleVisibility();
                handled = true;
            }
            else if (msg == WM_WINDOWPOSCHANGING && _settings.Placement == PlacementMode.Desktop && lParam != IntPtr.Zero)
            {
                // Keep widget pinned behind normal windows on the desktop
                WINDOWPOS wp = (WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(WINDOWPOS));
                wp.hwndInsertAfter = HWND_BOTTOM;
                wp.flags &= ~SWP_NOZORDER;
                Marshal.StructureToPtr(wp, lParam, true);
            }
            return IntPtr.Zero;
        }

        private void UpdateHotkeyRegistration()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            if (_settings.HotkeyEnabled)
            {
                if (!_hotkeyRegistered)
                {
                    _hotkeyRegistered = RegisterHotKey(hwnd, HOTKEY_ID, MOD_CONTROL | MOD_ALT, VK_B);
                }
            }
            else
            {
                UnregisterGlobalHotkey();
            }
        }

        private void UnregisterGlobalHotkey()
        {
            if (!_hotkeyRegistered) return;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    UnregisterHotKey(hwnd, HOTKEY_ID);
                }
            }
            catch { }
            _hotkeyRegistered = false;
        }

        private void ApplyDwmAttributes(IntPtr hwnd)
        {
            int dark = _palette.IsLight ? 0 : 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            int round = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }

        private void ApplyClickThroughFlag(bool enable)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                if (enable)
                {
                    SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT);
                }
                else
                {
                    SetWindowLong(hwnd, GWL_EXSTYLE, exStyle & ~WS_EX_TRANSPARENT);
                }
            }
            catch { }
        }

        private void ApplyTheme()
        {
            _palette = ThemePalette.Resolve(_settings.Theme);
            Brush cardBg = BuildCardBackgroundBrush();
            Background = new SolidColorBrush(_palette.WindowBg);
            _cardBorder.Background = cardBg;
            _cardBorder.BorderBrush = new SolidColorBrush(_palette.CardBorder);
            _titleText.Foreground = new SolidColorBrush(_palette.PrimaryText);
            _countPillBorder.Background = new SolidColorBrush(_palette.Accent);
            _countPillText.Foreground = new SolidColorBrush(_palette.IsLight ? Colors.White : Color.FromRgb(10, 22, 16));
            _updatedText.Foreground = new SolidColorBrush(_palette.MutedText);

            for (int i = 0; i < _headerIconPaths.Count; i++)
            {
                _headerIconPaths[i].Stroke = new SolidColorBrush(_palette.SecondaryText);
            }
            UpdatePinAppearance();

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                try { ApplyDwmAttributes(hwnd); } catch { }
            }
        }

        private Brush BuildCardBackgroundBrush()
        {
            if (_settings.Theme == ThemeMode.AmoledBlack)
                return new SolidColorBrush(Color.FromRgb(0, 0, 0));
            if (_settings.Theme == ThemeMode.LightFrost)
                return new LinearGradientBrush(
                    Color.FromRgb(246, 249, 253),
                    Color.FromRgb(230, 237, 246),
                    new Point(0, 0), new Point(1, 1));
            if (_settings.Theme == ThemeMode.AccentSync)
                return new LinearGradientBrush(
                    Color.FromRgb(20, 26, 36),
                    Color.FromRgb(12, 17, 26),
                    new Point(0, 0), new Point(1, 1));

            // Sleek diagonal dark frosted slate-glass gradient matched to the showcase image
            LinearGradientBrush grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            grad.GradientStops.Add(new GradientStop(Color.FromRgb(30, 36, 44), 0.0));
            grad.GradientStops.Add(new GradientStop(Color.FromRgb(24, 30, 37), 0.45));
            grad.GradientStops.Add(new GradientStop(Color.FromRgb(31, 41, 52), 1.0));
            return grad;
        }

        private Brush BuildTileBackgroundBrush()
        {
            if (_settings.Theme == ThemeMode.LightFrost)
                return new LinearGradientBrush(
                    Color.FromArgb(190, 255, 255, 255),
                    Color.FromArgb(150, 238, 243, 250),
                    new Point(0, 0), new Point(0, 1));
            if (_settings.Theme == ThemeMode.AmoledBlack)
                return new LinearGradientBrush(
                    Color.FromRgb(20, 20, 22),
                    Color.FromRgb(12, 12, 14),
                    new Point(0, 0), new Point(0, 1));

            LinearGradientBrush grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            grad.GradientStops.Add(new GradientStop(Color.FromArgb(145, 58, 66, 76), 0.0));
            grad.GradientStops.Add(new GradientStop(Color.FromArgb(135, 39, 46, 54), 1.0));
            return grad;
        }

        private void BuildUi()
        {
            Grid outer = new Grid();

            _cardBorder = new Border
            {
                Background = BuildCardBackgroundBrush(),
                BorderBrush = new SolidColorBrush(_palette.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(22, 18, 22, 16),
                MinWidth = 240,
                MaxWidth = 760
            };

            _cardBorder.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (_settings.LockPosition) return;
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try
                    {
                        DragMove();
                        SettingsStore.Save(_settings);
                    }
                    catch { }
                }
            };

            _cardBorder.MouseEnter += delegate { _actionButtons.Opacity = 1.0; };
            _cardBorder.MouseLeave += delegate { _actionButtons.Opacity = 0.8; };

            StackPanel mainStack = new StackPanel();

            // Header bar (matched to reference: bold "Batteries" + solid green pill badge + crisp icons)
            _headerGrid = new Grid { Margin = new Thickness(2, 0, 2, 16) };
            _headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _titleText = new TextBlock
            {
                Text = "Batteries",
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_palette.PrimaryText),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(_titleText);

            _countPillBorder = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = new SolidColorBrush(_palette.Accent),
                Padding = new Thickness(10, 2, 10, 2),
                Margin = new Thickness(10, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _countPillText = new TextBlock
            {
                Text = "0",
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(_palette.IsLight ? Colors.White : Color.FromRgb(10, 22, 16))
            };
            _countPillBorder.Child = _countPillText;
            titleRow.Children.Add(_countPillBorder);
            Grid.SetColumn(titleRow, 0);
            _headerGrid.Children.Add(titleRow);

            // Header action icons
            _actionButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.8
            };

            _actionButtons.Children.Add(CreateHeaderIconButton(IconFactory.GetBluetoothGeometry(), "Open Bluetooth Settings", delegate
            {
                try { Process.Start("ms-settings:bluetooth"); } catch { }
            }));

            _actionButtons.Children.Add(CreateHeaderIconButton(IconFactory.GetRefreshGeometry(), "Refresh now", delegate
            {
                RefreshDevicesAsync();
            }));

            Button pinBtn = CreateHeaderIconButton(IconFactory.GetPinGeometry(), "Switch placement (On Desktop / Always on Top)", delegate
            {
                PlacementMode next = _settings.Placement == PlacementMode.AlwaysOnTop
                    ? PlacementMode.Desktop
                    : PlacementMode.AlwaysOnTop;
                _settings.Placement = next;
                _settings.AlwaysOnTop = (next == PlacementMode.AlwaysOnTop);
                ApplyPlacement(next);
                UpdatePinAppearance();
                UpdateTrayMenuLabels();
                SettingsStore.Save(_settings);
            });
            _pinPath = (Path)pinBtn.Content;
            UpdatePinAppearance();
            _actionButtons.Children.Add(pinBtn);

            _actionButtons.Children.Add(CreateHeaderIconButton(IconFactory.GetSettingsGeometry(), "Battery Setup (Ctrl+Alt+B toggles widget)", delegate
            {
                OpenSetupWindow();
            }));

            _actionButtons.Children.Add(CreateHeaderIconButton(IconFactory.GetCloseGeometry(), "Hide to system tray", delegate
            {
                _userHidden = true;
                Hide();
                UpdateTrayMenuLabels();
            }));

            Grid.SetColumn(_actionButtons, 1);
            _headerGrid.Children.Add(_actionButtons);
            mainStack.Children.Add(_headerGrid);

            // Devices container
            _devicesContainer = new WrapPanel { Orientation = Orientation.Horizontal };
            mainStack.Children.Add(_devicesContainer);

            // Footer timestamp
            _updatedText = new TextBlock
            {
                Text = "Scanning devices...",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(_palette.MutedText),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(2, 12, 4, 0)
            };
            mainStack.Children.Add(_updatedText);

            _cardBorder.Child = mainStack;
            outer.Children.Add(_cardBorder);
            Content = outer;
        }

        private Button CreateHeaderIconButton(Geometry geo, string tooltip, RoutedEventHandler onClick)
        {
            Path icon = new Path
            {
                Data = geo,
                Stroke = new SolidColorBrush(_palette.SecondaryText),
                StrokeThickness = 1.65,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 16,
                Height = 16,
                Stretch = Stretch.Uniform
            };
            _headerIconPaths.Add(icon);

            Button btn = new Button
            {
                Content = icon,
                Width = 30,
                Height = 30,
                Margin = new Thickness(5, 0, 0, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            border.Name = "bd";
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            tpl.VisualTree = border;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(40, 148, 163, 184)), "bd"));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            btn.Click += onClick;
            return btn;
        }

        private void InitTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon
            {
                Icon = IconFactory.CreateTrayIcon(null),
                Text = "Battery Widget",
                Visible = true
            };

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            _visibilityMenuItem = new Forms.ToolStripMenuItem("Hide Widget (Ctrl+Alt+B)", null, delegate { ToggleVisibility(); });
            Forms.ToolStripMenuItem setupItem = new Forms.ToolStripMenuItem("Battery Setup...", null, delegate { OpenSetupWindow(); });
            Forms.ToolStripMenuItem refreshItem = new Forms.ToolStripMenuItem("Refresh Now", null, delegate { RefreshDevicesAsync(); });
            Forms.ToolStripMenuItem btItem = new Forms.ToolStripMenuItem("Open Bluetooth Settings", null, delegate
            {
                try { Process.Start("ms-settings:bluetooth"); } catch { }
            });

            Forms.ToolStripMenuItem snapMenu = new Forms.ToolStripMenuItem("Snap Position");
            snapMenu.DropDownItems.Add("Top-Left", null, delegate { SnapToCorner("TL"); });
            snapMenu.DropDownItems.Add("Top-Right", null, delegate { SnapToCorner("TR"); });
            snapMenu.DropDownItems.Add("Bottom-Left", null, delegate { SnapToCorner("BL"); });
            snapMenu.DropDownItems.Add("Bottom-Right", null, delegate { SnapToCorner("BR"); });
            snapMenu.DropDownItems.Add("Center", null, delegate { SnapToCorner("C"); });

            Forms.ToolStripMenuItem placementMenu = new Forms.ToolStripMenuItem("Window Placement");
            _desktopModeMenuItem = new Forms.ToolStripMenuItem("On Desktop (Behind Apps)", null, delegate
            {
                SetPlacementMode(PlacementMode.Desktop);
            });
            _normalModeMenuItem = new Forms.ToolStripMenuItem("Normal Window", null, delegate
            {
                SetPlacementMode(PlacementMode.Normal);
            });
            _alwaysOnTopMenuItem = new Forms.ToolStripMenuItem("Always on Top", null, delegate
            {
                SetPlacementMode(PlacementMode.AlwaysOnTop);
            });
            placementMenu.DropDownItems.Add(_desktopModeMenuItem);
            placementMenu.DropDownItems.Add(_normalModeMenuItem);
            placementMenu.DropDownItems.Add(_alwaysOnTopMenuItem);

            _lockPosMenuItem = new Forms.ToolStripMenuItem("Lock Position", null, delegate
            {
                _settings.LockPosition = !_settings.LockPosition;
                UpdateTrayMenuLabels();
                SettingsStore.Save(_settings);
            });
            _clickThroughMenuItem = new Forms.ToolStripMenuItem("Click-Through Mode", null, delegate
            {
                _settings.ClickThrough = !_settings.ClickThrough;
                ApplyClickThroughFlag(_settings.ClickThrough);
                UpdateTrayMenuLabels();
                SettingsStore.Save(_settings);
            });

            Forms.ToolStripMenuItem exitItem = new Forms.ToolStripMenuItem("Exit", null, delegate
            {
                _isExiting = true;
                Close();
            });

            menu.Items.Add(_visibilityMenuItem);
            menu.Items.Add(setupItem);
            menu.Items.Add(refreshItem);
            menu.Items.Add(btItem);
            menu.Items.Add(snapMenu);
            menu.Items.Add(placementMenu);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_lockPosMenuItem);
            menu.Items.Add(_clickThroughMenuItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += delegate { ToggleVisibility(); };
            _trayIcon.MouseClick += delegate(object s, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left)
                {
                    BringToFront();
                }
            };
            UpdateTrayMenuLabels();
        }

        public void SnapToCorner(string corner)
        {
            Rect wa = SystemParameters.WorkArea;
            double w = Math.Max(220, ActualWidth);
            double h = Math.Max(70, ActualHeight);
            double m = 18;

            switch (corner)
            {
                case "TL":
                    Left = wa.Left + m;
                    Top = wa.Top + m;
                    break;
                case "TR":
                    Left = wa.Right - w - m;
                    Top = wa.Top + m;
                    break;
                case "BL":
                    Left = wa.Left + m;
                    Top = wa.Bottom - h - m;
                    break;
                case "BR":
                    Left = wa.Right - w - m;
                    Top = wa.Bottom - h - m;
                    break;
                default: // Center
                    Left = wa.Left + (wa.Width - w) / 2.0;
                    Top = wa.Top + (wa.Height - h) / 2.0;
                    break;
            }

            _settings.WindowLeft = Left;
            _settings.WindowTop = Top;
            _settings.HasSavedPosition = true;
            SettingsStore.Save(_settings);
            BringToFront();
        }

        private void SetPlacementMode(PlacementMode mode)
        {
            _settings.Placement = mode;
            _settings.AlwaysOnTop = (mode == PlacementMode.AlwaysOnTop);
            ApplyPlacement(mode);
            UpdatePinAppearance();
            UpdateTrayMenuLabels();
            SettingsStore.Save(_settings);
        }

        private void ApplyPlacement(PlacementMode mode)
        {
            Topmost = (mode == PlacementMode.AlwaysOnTop);
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    IntPtr target = mode == PlacementMode.AlwaysOnTop
                        ? HWND_TOPMOST
                        : (mode == PlacementMode.Desktop ? HWND_BOTTOM : HWND_NOTOPMOST);
                    SetWindowPos(
                        hwnd,
                        target,
                        0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
                }
            }
            catch { }
        }

        private void UpdatePinAppearance()
        {
            if (_pinPath == null) return;
            _pinPath.Stroke = _settings.Placement == PlacementMode.AlwaysOnTop
                ? new SolidColorBrush(_palette.Accent)
                : new SolidColorBrush(_palette.SecondaryText);
        }

        private void UpdateTrayMenuLabels()
        {
            if (_visibilityMenuItem != null)
                _visibilityMenuItem.Text = IsVisible ? "Hide Widget (Ctrl+Alt+B)" : "Show Widget (Ctrl+Alt+B)";
            if (_desktopModeMenuItem != null)
                _desktopModeMenuItem.Checked = _settings.Placement == PlacementMode.Desktop;
            if (_normalModeMenuItem != null)
                _normalModeMenuItem.Checked = _settings.Placement == PlacementMode.Normal;
            if (_alwaysOnTopMenuItem != null)
                _alwaysOnTopMenuItem.Checked = _settings.Placement == PlacementMode.AlwaysOnTop;
            if (_lockPosMenuItem != null)
                _lockPosMenuItem.Checked = _settings.LockPosition;
            if (_clickThroughMenuItem != null)
                _clickThroughMenuItem.Checked = _settings.ClickThrough;
        }

        public void BringToFront()
        {
            _userHidden = false;
            _hiddenForFullscreen = false;
            if (!IsVisible) Show();
            WindowState = WindowState.Normal;
            RestorePosition();
            if (_settings.Placement == PlacementMode.Desktop)
            {
                ApplyPlacement(PlacementMode.Desktop);
            }
            else
            {
                ApplyPlacement(PlacementMode.AlwaysOnTop);
                Activate();
                Focus();
                if (_settings.Placement != PlacementMode.AlwaysOnTop)
                {
                    ApplyPlacement(_settings.Placement);
                }
            }
            UpdateTrayMenuLabels();
            WriteRuntimeStatus("BringToFront");
        }

        private void ToggleVisibility()
        {
            if (IsVisible)
            {
                _userHidden = true;
                Hide();
            }
            else
            {
                BringToFront();
            }
            UpdateTrayMenuLabels();
        }

        private void RestorePosition()
        {
            Rect workArea = SystemParameters.WorkArea;
            if (_settings.HasSavedPosition &&
                !double.IsNaN(_settings.WindowLeft) &&
                !double.IsNaN(_settings.WindowTop))
            {
                double left = Math.Max(workArea.Left, Math.Min(workArea.Right - 140, _settings.WindowLeft));
                double top = Math.Max(workArea.Top, Math.Min(workArea.Bottom - 60, _settings.WindowTop));
                Left = left;
                Top = top;
            }
            else
            {
                Left = workArea.Right - 360;
                Top = workArea.Top + 40;
            }
        }

        private void StartTimer()
        {
            if (_pollTimer != null) _pollTimer.Stop();
            _pollTimer = new DispatcherTimer();
            _pollTimer.Interval = TimeSpan.FromSeconds(Math.Max(5, _settings.RefreshSeconds));
            _pollTimer.Tick += delegate { RefreshDevicesAsync(); };
            _pollTimer.Start();
        }

        private void StartFullscreenMonitor()
        {
            if (_fullscreenTimer != null) _fullscreenTimer.Stop();
            _fullscreenTimer = new DispatcherTimer();
            _fullscreenTimer.Interval = TimeSpan.FromSeconds(2);
            _fullscreenTimer.Tick += delegate { CheckFullscreenAutoHide(); };
            _fullscreenTimer.Start();
        }

        private void CheckFullscreenAutoHide()
        {
            if (!_settings.AutoHideFullscreen)
            {
                if (_hiddenForFullscreen && !_userHidden)
                {
                    _hiddenForFullscreen = false;
                    Show();
                    ApplyPlacement(_settings.Placement);
                    UpdateTrayMenuLabels();
                }
                return;
            }

            if (_userHidden) return;

            bool isFullscreen = IsForegroundFullscreen();
            if (isFullscreen && IsVisible)
            {
                _hiddenForFullscreen = true;
                Hide();
            }
            else if (!isFullscreen && _hiddenForFullscreen)
            {
                _hiddenForFullscreen = false;
                Show();
                ApplyPlacement(_settings.Placement);
            }
        }

        private bool IsForegroundFullscreen()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                IntPtr self = new WindowInteropHelper(this).Handle;
                if (fg == self) return false;

                // Only a full-screen window on this widget's own display counts
                IntPtr monitor = MonitorFromWindow(fg, 2); // MONITOR_DEFAULTTONEAREST
                if (monitor != MonitorFromWindow(self, 2)) return false;

                // The desktop and the taskbars are not full-screen apps (the desktop window spans every display)
                System.Text.StringBuilder cls = new System.Text.StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return false;

                // An ordinary maximized window (it has a title bar) covers a whole display that has no taskbar
                const int GWL_STYLE = -16, WS_CAPTION = 0x00C00000;
                if (IsZoomed(fg) && (GetWindowLong(fg, GWL_STYLE) & WS_CAPTION) == WS_CAPTION) return false;

                RECT winRect;
                if (!GetWindowRect(fg, out winRect)) return false;
                MONITORINFO mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(monitor, ref mi)) return false;
                return winRect.Left <= mi.rcMonitor.Left && winRect.Top <= mi.rcMonitor.Top &&
                       winRect.Right >= mi.rcMonitor.Right && winRect.Bottom >= mi.rcMonitor.Bottom;
            }
            catch
            {
                return false;
            }
        }

        private void RefreshDevicesAsync()
        {
            if (_isScanning) return;
            _isScanning = true;

            Task.Run(delegate
            {
                List<BatteryDevice> scanned = BatteryScanner.ScanAll();
                HistoryStore.RecordBatch(scanned);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _allDevices = scanned;
                    _isScanning = false;
                    RenderDevices();
                    CheckAlerts();
                    UpdateTrayIcon();
                }));
            });
        }

        private void RenderDevices()
        {
            List<BatteryDevice> displayList = new List<BatteryDevice>();
            int connectedCount = 0;

            for (int i = 0; i < _allDevices.Count; i++)
            {
                BatteryDevice d = _allDevices[i];
                if (d.IsConnected) connectedCount++;
                if (!_settings.IsDeviceSelected(d.Id)) continue;
                if (!_settings.ShowOfflineDevices && !d.IsConnected) continue;
                displayList.Add(d);
            }

            displayList.Sort(delegate(BatteryDevice a, BatteryDevice b)
            {
                int ia = _settings.GetOrderIndex(a.Id);
                int ib = _settings.GetOrderIndex(b.Id);
                if (ia != ib) return ia.CompareTo(ib);
                return 0;
            });

            _countPillText.Text = displayList.Count.ToString();

            bool isPill = _settings.Layout == LayoutMode.Pill;
            bool isCompact = _settings.Layout == LayoutMode.Compact;

            _headerGrid.Visibility = isPill ? Visibility.Collapsed : Visibility.Visible;
            _updatedText.Visibility = isPill ? Visibility.Collapsed : Visibility.Visible;
            _cardBorder.Padding = isPill ? new Thickness(10, 7, 10, 7) : new Thickness(22, 18, 22, 16);

            StackPanel parent = (StackPanel)_cardBorder.Child;
            int idx = parent.Children.IndexOf(_devicesContainer);
            if (isCompact)
            {
                if (!(_devicesContainer is StackPanel))
                {
                    _devicesContainer = new StackPanel { Orientation = Orientation.Vertical };
                    parent.Children.RemoveAt(idx);
                    parent.Children.Insert(idx, _devicesContainer);
                }
            }
            else
            {
                if (!(_devicesContainer is WrapPanel))
                {
                    _devicesContainer = new WrapPanel { Orientation = Orientation.Horizontal };
                    parent.Children.RemoveAt(idx);
                    parent.Children.Insert(idx, _devicesContainer);
                }
            }

            _devicesContainer.Children.Clear();

            if (displayList.Count == 0)
            {
                Border emptyCard = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Background = new SolidColorBrush(_palette.TileBg),
                    Padding = new Thickness(14, 10, 14, 10),
                    Margin = new Thickness(2),
                    Cursor = Cursors.Hand
                };
                StackPanel es = new StackPanel();
                es.Children.Add(new TextBlock
                {
                    Text = "No devices displayed",
                    FontSize = 12,
                    FontWeight = FontWeights.Medium,
                    Foreground = new SolidColorBrush(_palette.PrimaryText)
                });
                es.Children.Add(new TextBlock
                {
                    Text = "Click here to open Battery Setup",
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(_palette.Accent),
                    Margin = new Thickness(0, 2, 0, 0)
                });
                emptyCard.Child = es;
                emptyCard.MouseLeftButtonUp += delegate { OpenSetupWindow(); };
                _devicesContainer.Children.Add(emptyCard);
            }
            else
            {
                for (int i = 0; i < displayList.Count; i++)
                {
                    BatteryDevice dev = displayList[i];
                    Border item;
                    if (isPill) item = CreatePillItem(dev);
                    else if (isCompact) item = CreateCompactRow(dev);
                    else item = CreateRingTile(dev);

                    item.Cursor = Cursors.Hand;
                    item.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                    {
                        OpenDetailPopup(dev);
                    };
                    _devicesContainer.Children.Add(item);
                }
            }

            _updatedText.Text = string.Format("{0} connected · Updated {1:HH:mm}", connectedCount, DateTime.Now);
            WriteRuntimeStatus("Rendered count=" + displayList.Count + " layout=" + _settings.Layout);
        }

        private Border CreatePillItem(BatteryDevice dev)
        {
            Color levelColor = BatteryRingControl.GetLevelColor(dev.BatteryPercent, dev.IsConnected);
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(_palette.TileBg),
                BorderBrush = new SolidColorBrush(_palette.TileBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 4, 9, 4),
                Margin = new Thickness(3, 0, 3, 0),
                ToolTip = BuildTooltip(dev)
            };

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Ellipse dot = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = new SolidColorBrush(levelColor),
                Margin = new Thickness(0, 0, 5, 0)
            };
            row.Children.Add(dot);

            string pct = dev.BatteryPercent.HasValue ? dev.BatteryPercent.Value + "%" : (dev.IsConnected ? "On" : "Off");
            row.Children.Add(new TextBlock
            {
                Text = pct,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_palette.PrimaryText)
            });

            pill.Child = row;
            return pill;
        }

        private Border CreateRingTile(BatteryDevice dev)
        {
            Border tile = new Border
            {
                Width = 148,
                CornerRadius = new CornerRadius(14),
                Background = BuildTileBackgroundBrush(),
                BorderBrush = new SolidColorBrush(_palette.TileBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 18, 12, 16),
                Margin = new Thickness(6),
                ToolTip = BuildTooltip(dev)
            };

            StackPanel stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            BatteryRingControl ring = new BatteryRingControl
            {
                Width = 82,
                Height = 82,
                StrokeThickness = 6.8,
                Percentage = dev.BatteryPercent,
                IsCharging = dev.IsCharging,
                IsConnected = dev.IsConnected,
                Kind = _settings.GetDisplayKind(dev),
                TrackColor = _palette.TrackColor,
                IconColor = _palette.PrimaryText,
                InnerFillColor = Color.FromArgb(0, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stack.Children.Add(ring);

            Color levelColor = BatteryRingControl.GetLevelColor(dev.BatteryPercent, dev.IsConnected);
            string pctText = dev.BatteryPercent.HasValue
                ? dev.BatteryPercent.Value + "%"
                : (dev.IsConnected ? "On" : "Off");

            stack.Children.Add(new TextBlock
            {
                Text = pctText,
                FontSize = 21,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(dev.IsConnected ? _palette.PrimaryText : levelColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 12, 0, 2)
            });

            stack.Children.Add(new TextBlock
            {
                Text = ShortenName(_settings.GetDisplayName(dev), 16),
                FontSize = 12.5,
                Foreground = new SolidColorBrush(_palette.SecondaryText),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 128,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            tile.Child = stack;
            return tile;
        }

        private Border CreateCompactRow(BatteryDevice dev)
        {
            Border row = new Border
            {
                Width = 236,
                CornerRadius = new CornerRadius(11),
                Background = new SolidColorBrush(_palette.TileBg),
                BorderBrush = new SolidColorBrush(_palette.TileBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(2, 3, 2, 3),
                ToolTip = BuildTooltip(dev)
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            BatteryRingControl miniRing = new BatteryRingControl
            {
                Width = 30,
                Height = 30,
                StrokeThickness = 3.2,
                Percentage = dev.BatteryPercent,
                IsCharging = dev.IsCharging,
                IsConnected = dev.IsConnected,
                Kind = _settings.GetDisplayKind(dev),
                TrackColor = _palette.TrackColor,
                IconColor = _palette.PrimaryText,
                InnerFillColor = Color.FromArgb(_palette.IsLight ? (byte)20 : (byte)80, 15, 23, 42),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 9, 0)
            };
            Grid.SetColumn(miniRing, 0);
            g.Children.Add(miniRing);

            StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock
            {
                Text = _settings.GetDisplayName(dev),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(dev.IsConnected ? _palette.PrimaryText : _palette.MutedText),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            Border barTrack = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(_palette.TrackColor),
                Margin = new Thickness(0, 4, 8, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            if (dev.BatteryPercent.HasValue && dev.IsConnected)
            {
                Color accent = BatteryRingControl.GetLevelColor(dev.BatteryPercent, dev.IsConnected);
                Grid barFillWrap = new Grid();
                barFillWrap.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(2, dev.BatteryPercent.Value), GridUnitType.Star) });
                barFillWrap.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 100 - dev.BatteryPercent.Value), GridUnitType.Star) });
                Border fill = new Border
                {
                    CornerRadius = new CornerRadius(2),
                    Background = new SolidColorBrush(accent)
                };
                Grid.SetColumn(fill, 0);
                barFillWrap.Children.Add(fill);
                barTrack.Child = barFillWrap;
            }
            mid.Children.Add(barTrack);
            Grid.SetColumn(mid, 1);
            g.Children.Add(mid);

            string pct = dev.BatteryPercent.HasValue ? dev.BatteryPercent.Value + "%" : (dev.IsConnected ? "On" : "Off");
            TextBlock pctBlock = new TextBlock
            {
                Text = pct,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(dev.IsConnected ? _palette.PrimaryText : _palette.MutedText),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(pctBlock, 2);
            g.Children.Add(pctBlock);

            row.Child = g;
            return row;
        }

        private string BuildTooltip(BatteryDevice dev)
        {
            string name = _settings.GetDisplayName(dev);
            string pct = dev.BatteryPercent.HasValue ? dev.BatteryPercent.Value + "%" : "Battery level not reported";
            string status = string.IsNullOrEmpty(dev.StatusText) ? (dev.IsConnected ? "Connected" : "Offline") : dev.StatusText;
            DeviceTrend trend = HistoryStore.EstimateTrend(dev.Id, dev);
            if (trend.HasEnoughData)
                return string.Format("{0}\n{1} · {2}\n{3}\nClick for 24h chart & actions", name, pct, status, trend.SummaryText);
            return string.Format("{0}\n{1} · {2}\nClick for 24h chart & actions", name, pct, status);
        }

        private static string ShortenName(string name, int maxLen)
        {
            if (string.IsNullOrEmpty(name)) return "Device";
            if (name.Length <= maxLen) return name;
            return name.Substring(0, maxLen - 1).TrimEnd() + "…";
        }

        private void CheckAlerts()
        {
            if (_trayIcon == null) return;

            for (int i = 0; i < _allDevices.Count; i++)
            {
                BatteryDevice d = _allDevices[i];
                if (!d.IsConnected || !d.BatteryPercent.HasValue) continue;

                // Full-charge / battery health alert (Laptop only)
                if (d.Id == BatteryScanner.LaptopId && _settings.FullChargeAlert)
                {
                    if (d.IsCharging && d.BatteryPercent.Value >= _settings.FullChargeThreshold)
                    {
                        if (!_alertedFullCharge)
                        {
                            _alertedFullCharge = true;
                            _trayIcon.ShowBalloonTip(
                                4500,
                                "Charge Limit Reached",
                                string.Format("Your laptop is at {0}% (target: {1}%). Unplugging helps preserve battery health.",
                                    d.BatteryPercent.Value, _settings.FullChargeThreshold),
                                Forms.ToolTipIcon.Info);
                        }
                    }
                    else if (!d.IsCharging && d.BatteryPercent.Value <= _settings.FullChargeThreshold - 5)
                    {
                        _alertedFullCharge = false;
                    }
                }

                // Low battery alert
                if (!_settings.LowBatteryAlerts || d.IsCharging || !_settings.IsDeviceSelected(d.Id))
                    continue;

                if (d.BatteryPercent.Value <= _settings.LowBatteryThreshold)
                {
                    if (!_alertedLowIds.Contains(d.Id))
                    {
                        _alertedLowIds.Add(d.Id);
                        _trayIcon.ShowBalloonTip(
                            4500,
                            "Low Battery: " + d.Name,
                            string.Format("{0} is at {1}%.", d.Name, d.BatteryPercent.Value),
                            Forms.ToolTipIcon.Warning);
                    }
                }
                else if (d.BatteryPercent.Value > _settings.LowBatteryThreshold + 5)
                {
                    _alertedLowIds.Remove(d.Id);
                }
            }
        }

        private void UpdateTrayIcon()
        {
            if (_trayIcon == null) return;
            int? laptopPct = null;
            for (int i = 0; i < _allDevices.Count; i++)
            {
                if (_allDevices[i].Id == BatteryScanner.LaptopId)
                {
                    laptopPct = _allDevices[i].BatteryPercent;
                    break;
                }
            }

            System.Drawing.Icon oldIcon = _trayIcon.Icon;
            _trayIcon.Icon = IconFactory.CreateTrayIcon(laptopPct);
            if (oldIcon != null) oldIcon.Dispose();

            string tip = laptopPct.HasValue
                ? string.Format("Battery Widget · Laptop {0}%", laptopPct.Value)
                : "Battery Widget";
            _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        private void OpenDetailPopup(BatteryDevice dev)
        {
            if (_detailWindow != null)
            {
                try { _detailWindow.Close(); } catch { }
                _detailWindow = null;
            }
            _detailWindow = new HistoryPopupWindow(dev, _palette, _settings.GetDisplayName(dev), _settings.GetDisplayKind(dev));
            _detailWindow.Closed += delegate { _detailWindow = null; };
            _detailWindow.Show();
        }

        private void OpenSetupWindow()
        {
            if (_setupWindow != null)
            {
                _setupWindow.Activate();
                return;
            }

            _setupWindow = new SetupWindow(
                _settings,
                _allDevices,
                delegate
                {
                    _allDevices = BatteryScanner.ScanAll();
                    HistoryStore.RecordBatch(_allDevices);
                    RenderDevices();
                    UpdateTrayIcon();
                    return _allDevices;
                },
                delegate
                {
                    ShowInTaskbar = _settings.ShowInTaskbar;
                    ApplyPlacement(_settings.Placement);
                    ApplyClickThroughFlag(_settings.ClickThrough);
                    Opacity = _settings.Opacity;
                    ApplyTheme();
                    UpdateHotkeyRegistration();
                    UpdateTrayMenuLabels();
                    StartTimer();
                    RenderDevices();
                },
                delegate(string corner)
                {
                    SnapToCorner(corner);
                });

            _setupWindow.Closed += delegate { _setupWindow = null; };
            _setupWindow.Show();
        }

        private void WriteRuntimeStatus(string tag)
        {
            try
            {
                if (!System.IO.Directory.Exists(SettingsStore.SettingsDirectory))
                    System.IO.Directory.CreateDirectory(SettingsStore.SettingsDirectory);
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                string line = string.Format("[{0:HH:mm:ss}] {1} | HWND=0x{2:X} | Visible={3} | Topmost={4} | Pos=({5:0},{6:0}) | Size=({7:0}x{8:0}){9}",
                    DateTime.Now, tag, hwnd.ToInt64(), IsVisible, Topmost, Left, Top, ActualWidth, ActualHeight, Environment.NewLine);
                System.IO.File.AppendAllText(System.IO.Path.Combine(SettingsStore.SettingsDirectory, "runtime.log"), line);
            }
            catch { }
        }
    }
}
