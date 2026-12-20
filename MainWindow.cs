using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace BatteryWidget
{
    public class MainWindow : Window
    {
        private WidgetSettings _settings;
        private List<BatteryDevice> _allDevices;
        private DispatcherTimer _pollTimer;
        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _alwaysOnTopMenuItem;
        private Forms.ToolStripMenuItem _visibilityMenuItem;
        private HashSet<string> _alertedLowIds;
        private bool _isExiting;
        private bool _isScanning;
        private SetupWindow _setupWindow;

        private Border _cardBorder;
        private Panel _devicesContainer;
        private TextBlock _countPillText;
        private TextBlock _updatedText;
        private StackPanel _actionButtons;
        private Path _pinPath;

        public MainWindow()
        {
            _settings = SettingsStore.Load();
            _allDevices = new List<BatteryDevice>();
            _alertedLowIds = new HashSet<string>();

            Title = "Battery Widget";
            AllowsTransparency = true;
            WindowStyle = WindowStyle.None;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            ShowInTaskbar = false;
            Topmost = _settings.AlwaysOnTop;
            Opacity = _settings.Opacity;
            FontFamily = new FontFamily("Segoe UI");

            BuildUi();
            InitTrayIcon();
            RestorePosition();

            Loaded += delegate
            {
                RefreshDevicesAsync();
                StartTimer();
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
                    Hide();
                    UpdateTrayMenuLabels();
                    return;
                }
                SettingsStore.Save(_settings);
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
            };
        }

        private void BuildUi()
        {
            // Outer margin for drop shadow
            Grid outer = new Grid { Margin = new Thickness(14) };

            _cardBorder = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush(Color.FromArgb(232, 16, 22, 34)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 12, 14, 12),
                MinWidth = 220,
                MaxWidth = 520,
                Effect = new DropShadowEffect
                {
                    BlurRadius = 22,
                    ShadowDepth = 6,
                    Opacity = 0.55,
                    Color = Colors.Black
                }
            };

            _cardBorder.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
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
            _cardBorder.MouseLeave += delegate { _actionButtons.Opacity = 0.45; };

            StackPanel mainStack = new StackPanel();

            // Header bar
            Grid header = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleRow.Children.Add(new TextBlock
            {
                Text = "Batteries",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
                VerticalAlignment = VerticalAlignment.Center
            });

            Border countPill = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(40, 52, 211, 153)),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _countPillText = new TextBlock
            {
                Text = "0",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153))
            };
            countPill.Child = _countPillText;
            titleRow.Children.Add(countPill);
            Grid.SetColumn(titleRow, 0);
            header.Children.Add(titleRow);

            // Header action icons
            _actionButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.45
            };

            _actionButtons.Children.Add(CreateHeaderIconButton(IconFactory.GetRefreshGeometry(), "Refresh now", delegate
            {
                RefreshDevicesAsync();
            }));

            Button pinBtn = CreateHeaderIconButton(IconFactory.GetPinGeometry(), "Toggle always on top", delegate
            {
                _settings.AlwaysOnTop = !_settings.AlwaysOnTop;
                Topmost = _settings.AlwaysOnTop;
                UpdatePinAppearance();
                UpdateTrayMenuLabels();
                SettingsStore.Save(_settings);
            });
            _pinPath = (Path)pinBtn.Content;
            UpdatePinAppearance();
            _actionButtons.Children.Add(pinBtn);

            _actionButtons.Children.Add(CreateHeaderIconButton(IconFactory.GetSettingsGeometry(), "Battery Setup (choose devices)", delegate
            {
                OpenSetupWindow();
            }));

            _actionButtons.Children.Add(CreateHeaderIconButton(IconFactory.GetCloseGeometry(), "Hide to system tray", delegate
            {
                Hide();
                UpdateTrayMenuLabels();
            }));

            Grid.SetColumn(_actionButtons, 1);
            header.Children.Add(_actionButtons);
            mainStack.Children.Add(header);

            // Devices container (swapped dynamically between WrapPanel / StackPanel)
            _devicesContainer = new WrapPanel { Orientation = Orientation.Horizontal };
            mainStack.Children.Add(_devicesContainer);

            // Footer timestamp
            _updatedText = new TextBlock
            {
                Text = "Scanning devices...",
                FontSize = 9.5,
                Foreground = new SolidColorBrush(Color.FromArgb(145, 148, 163, 184)),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(2, 8, 2, 0)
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
                Stroke = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                StrokeThickness = 1.9,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 12,
                Height = 12,
                Stretch = Stretch.Uniform
            };

            Button btn = new Button
            {
                Content = icon,
                Width = 22,
                Height = 22,
                Margin = new Thickness(2, 0, 0, 0),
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
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), "bd"));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            btn.Click += onClick;
            return btn;
        }

        private void UpdatePinAppearance()
        {
            if (_pinPath == null) return;
            _pinPath.Stroke = _settings.AlwaysOnTop
                ? new SolidColorBrush(Color.FromRgb(52, 211, 153))
                : new SolidColorBrush(Color.FromRgb(203, 213, 225));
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
            _visibilityMenuItem = new Forms.ToolStripMenuItem("Hide Widget", null, delegate { ToggleVisibility(); });
            Forms.ToolStripMenuItem setupItem = new Forms.ToolStripMenuItem("Battery Setup...", null, delegate { OpenSetupWindow(); });
            Forms.ToolStripMenuItem refreshItem = new Forms.ToolStripMenuItem("Refresh Now", null, delegate { RefreshDevicesAsync(); });
            _alwaysOnTopMenuItem = new Forms.ToolStripMenuItem("Always on Top", null, delegate
            {
                _settings.AlwaysOnTop = !_settings.AlwaysOnTop;
                Topmost = _settings.AlwaysOnTop;
                UpdatePinAppearance();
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
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_alwaysOnTopMenuItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += delegate { ToggleVisibility(); };
            UpdateTrayMenuLabels();
        }

        private void UpdateTrayMenuLabels()
        {
            if (_visibilityMenuItem != null)
                _visibilityMenuItem.Text = IsVisible ? "Hide Widget" : "Show Widget";
            if (_alwaysOnTopMenuItem != null)
                _alwaysOnTopMenuItem.Checked = _settings.AlwaysOnTop;
        }

        public void BringToFront()
        {
            if (!IsVisible) Show();
            WindowState = WindowState.Normal;
            Activate();
            UpdateTrayMenuLabels();
        }

        private void ToggleVisibility()
        {
            if (IsVisible) Hide();
            else BringToFront();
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
                double top = Math.Max(workArea.Top, Math.Min(workArea.Bottom - 100, _settings.WindowTop));
                Left = left;
                Top = top;
            }
            else
            {
                // Default to top-right corner with tidy margin
                Left = workArea.Right - 280;
                Top = workArea.Top + 28;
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

        private void RefreshDevicesAsync()
        {
            if (_isScanning) return;
            _isScanning = true;

            Task.Run(delegate
            {
                List<BatteryDevice> scanned = BatteryScanner.ScanAll();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _allDevices = scanned;
                    _isScanning = false;
                    RenderDevices();
                    CheckLowBatteryAlerts();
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

            _countPillText.Text = displayList.Count.ToString();

            // Replace container depending on layout mode
            StackPanel parent = (StackPanel)_cardBorder.Child;
            int idx = parent.Children.IndexOf(_devicesContainer);
            if (_settings.CompactMode)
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
                    Background = new SolidColorBrush(Color.FromArgb(40, 148, 163, 184)),
                    Padding = new Thickness(14, 12, 14, 12),
                    Margin = new Thickness(2),
                    Cursor = Cursors.Hand
                };
                StackPanel es = new StackPanel();
                es.Children.Add(new TextBlock
                {
                    Text = "No devices displayed",
                    FontSize = 12,
                    FontWeight = FontWeights.Medium,
                    Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240))
                });
                es.Children.Add(new TextBlock
                {
                    Text = "Click here to open Battery Setup",
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)),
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
                    if (_settings.CompactMode)
                        _devicesContainer.Children.Add(CreateCompactRow(displayList[i]));
                    else
                        _devicesContainer.Children.Add(CreateRingTile(displayList[i]));
                }
            }

            _updatedText.Text = string.Format("{0} connected · Updated {1:HH:mm}", connectedCount, DateTime.Now);
        }

        private Border CreateRingTile(BatteryDevice dev)
        {
            Border tile = new Border
            {
                Width = 96,
                CornerRadius = new CornerRadius(13),
                Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 10, 8, 8),
                Margin = new Thickness(4),
                ToolTip = BuildTooltip(dev)
            };

            StackPanel stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            BatteryRingControl ring = new BatteryRingControl
            {
                Width = 54,
                Height = 54,
                StrokeThickness = 4.8,
                Percentage = dev.BatteryPercent,
                IsCharging = dev.IsCharging,
                IsConnected = dev.IsConnected,
                Kind = dev.Kind,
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
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(dev.IsConnected ? Colors.White : levelColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 1)
            });

            stack.Children.Add(new TextBlock
            {
                Text = ShortenName(dev.Name, 14),
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromRgb(186, 198, 214)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 82,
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
                Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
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
                Kind = dev.Kind,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 9, 0)
            };
            Grid.SetColumn(miniRing, 0);
            g.Children.Add(miniRing);

            StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock
            {
                Text = dev.Name,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = dev.IsConnected ? Brushes.White : new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            // Thin horizontal battery bar
            Border barTrack = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)),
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
                Foreground = new SolidColorBrush(dev.IsConnected ? Colors.White : Color.FromRgb(148, 163, 184)),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(pctBlock, 2);
            g.Children.Add(pctBlock);

            row.Child = g;
            return row;
        }

        private string BuildTooltip(BatteryDevice dev)
        {
            string pct = dev.BatteryPercent.HasValue ? dev.BatteryPercent.Value + "%" : "Battery level not reported";
            string status = string.IsNullOrEmpty(dev.StatusText) ? (dev.IsConnected ? "Connected" : "Offline") : dev.StatusText;
            return string.Format("{0}\n{1} · {2}", dev.Name, pct, status);
        }

        private static string ShortenName(string name, int maxLen)
        {
            if (string.IsNullOrEmpty(name)) return "Device";
            if (name.Length <= maxLen) return name;
            return name.Substring(0, maxLen - 1).TrimEnd() + "…";
        }

        private void CheckLowBatteryAlerts()
        {
            if (!_settings.LowBatteryAlerts || _trayIcon == null) return;

            for (int i = 0; i < _allDevices.Count; i++)
            {
                BatteryDevice d = _allDevices[i];
                if (!d.IsConnected || !d.BatteryPercent.HasValue || d.IsCharging)
                    continue;

                if (!_settings.IsDeviceSelected(d.Id))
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
                    RenderDevices();
                    UpdateTrayIcon();
                    return _allDevices;
                },
                delegate
                {
                    Topmost = _settings.AlwaysOnTop;
                    Opacity = _settings.Opacity;
                    UpdatePinAppearance();
                    UpdateTrayMenuLabels();
                    StartTimer();
                    RenderDevices();
                });

            _setupWindow.Closed += delegate { _setupWindow = null; };
            _setupWindow.Show();
        }
    }
}
