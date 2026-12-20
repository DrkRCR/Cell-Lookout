using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BatteryWidget
{
    public class SetupWindow : Window
    {
        private readonly WidgetSettings _settings;
        private readonly Func<List<BatteryDevice>> _refreshCallback;
        private readonly Action _settingsChangedCallback;
        private readonly Action<string> _snapCallback;

        private List<BatteryDevice> _devices;
        private StackPanel _deviceListPanel;
        private TextBox _searchBox;
        private CheckBox _autoShowNewCheck;
        private CheckBox _showOfflineCheck;
        private ComboBox _placementCombo;
        private CheckBox _showInTaskbarCheck;
        private CheckBox _lockPosCheck;
        private CheckBox _autoHideFullCheck;
        private CheckBox _hotkeyCheck;
        private CheckBox _startupCheck;
        private CheckBox _alertsCheck;
        private CheckBox _fullChargeCheck;
        private ComboBox _layoutCombo;
        private ComboBox _themeCombo;
        private ComboBox _refreshCombo;
        private ComboBox _thresholdCombo;
        private ComboBox _fullThresholdCombo;
        private Slider _opacitySlider;
        private TextBlock _opacityValueText;
        private TextBlock _countSummaryText;
        private bool _suppressEvents;

        public SetupWindow(
            WidgetSettings settings,
            List<BatteryDevice> initialDevices,
            Func<List<BatteryDevice>> refreshCallback,
            Action settingsChangedCallback,
            Action<string> snapCallback)
        {
            _settings = settings;
            _devices = initialDevices != null ? new List<BatteryDevice>(initialDevices) : new List<BatteryDevice>();
            _refreshCallback = refreshCallback;
            _settingsChangedCallback = settingsChangedCallback;
            _snapCallback = snapCallback;

            Title = "Battery Widget — Setup";
            Icon = IconFactory.GetAppWindowIcon();
            Width = 540;
            Height = 720;
            MinWidth = 460;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(15, 20, 30));
            Foreground = new SolidColorBrush(Color.FromRgb(241, 245, 249));
            FontFamily = new FontFamily("Segoe UI");
            ResizeMode = ResizeMode.CanResizeWithGrip;

            BuildUi();
            PopulateDeviceList();
        }

        private void BuildUi()
        {
            Grid root = new Grid();
            root.Margin = new Thickness(18);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search & quick buttons
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Device list
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Preferences card
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer buttons

            // Header
            StackPanel header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            TextBlock title = new TextBlock
            {
                Text = "Battery Setup",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            TextBlock subtitle = new TextBlock
            {
                Text = "Choose which devices appear on your floating widget and customize how it behaves.",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            };
            header.Children.Add(title);
            header.Children.Add(subtitle);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Search + quick action bar
            StackPanel controlsBar = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };

            Border searchBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(26, 34, 49)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(47, 59, 82)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 8)
            };
            _searchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                FontSize = 12.5
            };
            _searchBox.TextChanged += delegate { PopulateDeviceList(); };
            searchBorder.Child = _searchBox;
            Grid searchWrap = new Grid();
            searchWrap.Children.Add(searchBorder);
            TextBlock placeholder = new TextBlock
            {
                Text = "Filter devices...",
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 8),
                IsHitTestVisible = false
            };
            _searchBox.TextChanged += delegate
            {
                placeholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            searchWrap.Children.Add(placeholder);
            controlsBar.Children.Add(searchWrap);

            WrapPanel btnRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            btnRow.Children.Add(CreatePillButton("Connected Only", delegate { SelectPreset(true, false); }));
            btnRow.Children.Add(CreatePillButton("Select All", delegate { SelectPreset(false, true); }));
            btnRow.Children.Add(CreatePillButton("Clear All", delegate { SelectPreset(false, false); }));
            btnRow.Children.Add(CreatePillButton("Rescan", delegate
            {
                _devices = _refreshCallback();
                PopulateDeviceList();
            }));

            _countSummaryText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 2, 0, 0)
            };
            btnRow.Children.Add(_countSummaryText);
            controlsBar.Children.Add(btnRow);

            Grid.SetRow(controlsBar, 1);
            root.Children.Add(controlsBar);

            // Scrollable device checklist
            Border listCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(22, 29, 43)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(42, 53, 74)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 0, 12)
            };
            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            _deviceListPanel = new StackPanel();
            scroll.Content = _deviceListPanel;
            listCard.Child = scroll;
            Grid.SetRow(listCard, 2);
            root.Children.Add(listCard);

            // Preferences section
            Border prefsCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(22, 29, 43)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(42, 53, 74)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 12)
            };

            StackPanel prefsStack = new StackPanel();
            prefsStack.Children.Add(new TextBlock
            {
                Text = "Widget Preferences",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                Margin = new Thickness(0, 0, 0, 8)
            });

            _autoShowNewCheck = CreateCheck("Auto-show newly connected devices", _settings.AutoShowNewDevices, delegate
            {
                OnAutoShowNewChanged();
            });
            _showOfflineCheck = CreateCheck("Show disconnected / paired devices on widget", _settings.ShowOfflineDevices, delegate
            {
                _settings.ShowOfflineDevices = _showOfflineCheck.IsChecked == true;
                ApplyChanges();
            });
            _showInTaskbarCheck = CreateCheck("Show in taskbar & Alt+Tab", _settings.ShowInTaskbar, delegate
            {
                _settings.ShowInTaskbar = _showInTaskbarCheck.IsChecked == true;
                ApplyChanges();
            });
            _lockPosCheck = CreateCheck("Lock widget position (prevent dragging)", _settings.LockPosition, delegate
            {
                _settings.LockPosition = _lockPosCheck.IsChecked == true;
                ApplyChanges();
            });
            _autoHideFullCheck = CreateCheck("Auto-hide during full-screen games/videos", _settings.AutoHideFullscreen, delegate
            {
                _settings.AutoHideFullscreen = _autoHideFullCheck.IsChecked == true;
                ApplyChanges();
            });
            _hotkeyCheck = CreateCheck("Global hotkey Ctrl+Alt+B to toggle widget", _settings.HotkeyEnabled, delegate
            {
                _settings.HotkeyEnabled = _hotkeyCheck.IsChecked == true;
                ApplyChanges();
            });
            _startupCheck = CreateCheck("Start automatically with Windows", _settings.StartWithWindows, delegate
            {
                bool enable = _startupCheck.IsChecked == true;
                _settings.StartWithWindows = enable;
                SettingsStore.SetStartupEnabled(enable);
                ApplyChanges();
            });

            prefsStack.Children.Add(_autoShowNewCheck);
            prefsStack.Children.Add(_showOfflineCheck);
            prefsStack.Children.Add(_showInTaskbarCheck);
            prefsStack.Children.Add(_lockPosCheck);
            prefsStack.Children.Add(_autoHideFullCheck);
            prefsStack.Children.Add(_hotkeyCheck);
            prefsStack.Children.Add(_startupCheck);

            // Window Placement row (On Desktop / Normal / Always on Top)
            Grid placeRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            placeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            placeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            placeRow.Children.Add(new TextBlock
            {
                Text = "Window placement",
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });
            string curPlace = _settings.Placement == PlacementMode.AlwaysOnTop ? "Always on Top"
                : (_settings.Placement == PlacementMode.Normal ? "Normal Window" : "On Desktop");
            _placementCombo = CreateDarkCombo(new[] { "On Desktop", "Normal Window", "Always on Top" }, curPlace);
            _placementCombo.Width = 115;
            _placementCombo.SelectionChanged += delegate
            {
                if (_suppressEvents) return;
                string txt = _placementCombo.SelectedItem as string;
                if (txt == "Always on Top") { _settings.Placement = PlacementMode.AlwaysOnTop; _settings.AlwaysOnTop = true; }
                else if (txt == "Normal Window") { _settings.Placement = PlacementMode.Normal; _settings.AlwaysOnTop = false; }
                else { _settings.Placement = PlacementMode.Desktop; _settings.AlwaysOnTop = false; }
                ApplyChanges();
            };
            Grid.SetColumn(_placementCombo, 1);
            placeRow.Children.Add(_placementCombo);
            prefsStack.Children.Add(placeRow);

            // Layout + Theme rows
            Grid layoutRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            layoutRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layoutRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layoutRow.Children.Add(new TextBlock
            {
                Text = "Layout style",
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });
            string curLayout = _settings.Layout == LayoutMode.Pill ? "Mini Pill" : (_settings.Layout == LayoutMode.Compact ? "Compact List" : "Grid Rings");
            _layoutCombo = CreateDarkCombo(new[] { "Grid Rings", "Compact List", "Mini Pill" }, curLayout);
            _layoutCombo.Width = 115;
            _layoutCombo.SelectionChanged += delegate
            {
                if (_suppressEvents) return;
                string txt = _layoutCombo.SelectedItem as string;
                if (txt == "Mini Pill") _settings.Layout = LayoutMode.Pill;
                else if (txt == "Compact List") { _settings.Layout = LayoutMode.Compact; _settings.CompactMode = true; }
                else { _settings.Layout = LayoutMode.Grid; _settings.CompactMode = false; }
                ApplyChanges();
            };
            Grid.SetColumn(_layoutCombo, 1);
            layoutRow.Children.Add(_layoutCombo);
            prefsStack.Children.Add(layoutRow);

            Grid themeRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            themeRow.Children.Add(new TextBlock
            {
                Text = "Theme",
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });
            string curTheme = _settings.Theme == ThemeMode.AmoledBlack ? "AMOLED Black"
                : (_settings.Theme == ThemeMode.LightFrost ? "Light Frost"
                : (_settings.Theme == ThemeMode.AccentSync ? "Windows Accent" : "Dark Glass"));
            _themeCombo = CreateDarkCombo(new[] { "Dark Glass", "AMOLED Black", "Light Frost", "Windows Accent" }, curTheme);
            _themeCombo.Width = 115;
            _themeCombo.SelectionChanged += delegate
            {
                if (_suppressEvents) return;
                string txt = _themeCombo.SelectedItem as string;
                if (txt == "AMOLED Black") _settings.Theme = ThemeMode.AmoledBlack;
                else if (txt == "Light Frost") _settings.Theme = ThemeMode.LightFrost;
                else if (txt == "Windows Accent") _settings.Theme = ThemeMode.AccentSync;
                else _settings.Theme = ThemeMode.DarkGlass;
                ApplyChanges();
            };
            Grid.SetColumn(_themeCombo, 1);
            themeRow.Children.Add(_themeCombo);
            prefsStack.Children.Add(themeRow);

            // Corner Snap presets row
            WrapPanel snapRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4), VerticalAlignment = VerticalAlignment.Center };
            snapRow.Children.Add(new TextBlock
            {
                Text = "Snap: ",
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 4)
            });
            snapRow.Children.Add(CreatePillButton("Top-Left", delegate { if (_snapCallback != null) _snapCallback("TL"); }));
            snapRow.Children.Add(CreatePillButton("Top-Right", delegate { if (_snapCallback != null) _snapCallback("TR"); }));
            snapRow.Children.Add(CreatePillButton("Bottom-Left", delegate { if (_snapCallback != null) _snapCallback("BL"); }));
            snapRow.Children.Add(CreatePillButton("Bottom-Right", delegate { if (_snapCallback != null) _snapCallback("BR"); }));
            snapRow.Children.Add(CreatePillButton("Center", delegate { if (_snapCallback != null) _snapCallback("C"); }));
            prefsStack.Children.Add(snapRow);

            // Full-charge health alert row
            Grid fullRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            fullRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fullRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _fullChargeCheck = new CheckBox
            {
                Content = "Laptop unplug health alert at",
                IsChecked = _settings.FullChargeAlert,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            _fullChargeCheck.Checked += delegate { _settings.FullChargeAlert = true; ApplyChanges(); };
            _fullChargeCheck.Unchecked += delegate { _settings.FullChargeAlert = false; ApplyChanges(); };
            Grid.SetColumn(_fullChargeCheck, 0);
            fullRow.Children.Add(_fullChargeCheck);
            _fullThresholdCombo = CreateDarkCombo(new[] { "80%", "85%", "90%", "95%", "100%" }, _settings.FullChargeThreshold + "%");
            _fullThresholdCombo.SelectionChanged += delegate
            {
                if (_suppressEvents) return;
                string txt = _fullThresholdCombo.SelectedItem as string;
                if (!string.IsNullOrEmpty(txt))
                {
                    int val;
                    if (int.TryParse(txt.Replace("%", ""), out val))
                    {
                        _settings.FullChargeThreshold = val;
                        ApplyChanges();
                    }
                }
            };
            Grid.SetColumn(_fullThresholdCombo, 1);
            fullRow.Children.Add(_fullThresholdCombo);
            prefsStack.Children.Add(fullRow);

            // Low battery alert row
            Grid alertRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            alertRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            alertRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _alertsCheck = new CheckBox
            {
                Content = "Low battery notification at",
                IsChecked = _settings.LowBatteryAlerts,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            _alertsCheck.Checked += delegate { _settings.LowBatteryAlerts = true; ApplyChanges(); };
            _alertsCheck.Unchecked += delegate { _settings.LowBatteryAlerts = false; ApplyChanges(); };
            Grid.SetColumn(_alertsCheck, 0);
            alertRow.Children.Add(_alertsCheck);

            _thresholdCombo = CreateDarkCombo(new[] { "10%", "15%", "20%", "25%", "30%" }, _settings.LowBatteryThreshold + "%");
            _thresholdCombo.SelectionChanged += delegate
            {
                if (_suppressEvents) return;
                string txt = _thresholdCombo.SelectedItem as string;
                if (!string.IsNullOrEmpty(txt))
                {
                    int val;
                    if (int.TryParse(txt.Replace("%", ""), out val))
                    {
                        _settings.LowBatteryThreshold = val;
                        ApplyChanges();
                    }
                }
            };
            Grid.SetColumn(_thresholdCombo, 1);
            alertRow.Children.Add(_thresholdCombo);
            prefsStack.Children.Add(alertRow);

            // Refresh interval row
            Grid refreshRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            refreshRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            refreshRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            refreshRow.Children.Add(new TextBlock
            {
                Text = "Refresh interval",
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });
            _refreshCombo = CreateDarkCombo(new[] { "5s", "10s", "15s", "30s", "60s" }, _settings.RefreshSeconds + "s");
            _refreshCombo.SelectionChanged += delegate
            {
                if (_suppressEvents) return;
                string txt = _refreshCombo.SelectedItem as string;
                if (!string.IsNullOrEmpty(txt))
                {
                    int val;
                    if (int.TryParse(txt.Replace("s", ""), out val))
                    {
                        _settings.RefreshSeconds = val;
                        ApplyChanges();
                    }
                }
            };
            Grid.SetColumn(_refreshCombo, 1);
            refreshRow.Children.Add(_refreshCombo);
            prefsStack.Children.Add(refreshRow);

            // Opacity slider row
            Grid opRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            opRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            opRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            opRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });

            opRow.Children.Add(new TextBlock
            {
                Text = "Opacity",
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            });

            _opacitySlider = new Slider
            {
                Minimum = 0.50,
                Maximum = 1.00,
                Value = _settings.Opacity,
                TickFrequency = 0.05,
                VerticalAlignment = VerticalAlignment.Center
            };
            _opacitySlider.ValueChanged += delegate
            {
                if (_suppressEvents) return;
                _settings.Opacity = _opacitySlider.Value;
                _opacityValueText.Text = string.Format("{0:0}%", _settings.Opacity * 100);
                ApplyChanges();
            };
            Grid.SetColumn(_opacitySlider, 1);
            opRow.Children.Add(_opacitySlider);

            _opacityValueText = new TextBlock
            {
                Text = string.Format("{0:0}%", _settings.Opacity * 100),
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_opacityValueText, 2);
            opRow.Children.Add(_opacityValueText);
            prefsStack.Children.Add(opRow);

            ScrollViewer prefsScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 310,
                Content = prefsStack
            };
            prefsCard.Child = prefsScroll;
            Grid.SetRow(prefsCard, 3);
            root.Children.Add(prefsCard);

            // Footer
            Grid footer = new Grid();
            TextBlock hint = new TextBlock
            {
                Text = "Changes save automatically",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                VerticalAlignment = VerticalAlignment.Center
            };
            footer.Children.Add(hint);

            Button doneBtn = new Button
            {
                Content = "Done",
                Padding = new Thickness(20, 7, 20, 7),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush(Color.FromRgb(52, 211, 153)),
                Foreground = new SolidColorBrush(Color.FromRgb(10, 20, 18)),
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            doneBtn.Click += delegate { Close(); };
            footer.Children.Add(doneBtn);

            Grid.SetRow(footer, 4);
            root.Children.Add(footer);

            Content = root;
        }

        private void OnAutoShowNewChanged()
        {
            if (_suppressEvents) return;
            bool newVal = _autoShowNewCheck.IsChecked == true;
            if (newVal == _settings.AutoShowNewDevices) return;

            // Preserve currently selected state when switching mode
            HashSet<string> currentlySelected = new HashSet<string>();
            for (int i = 0; i < _devices.Count; i++)
            {
                if (_settings.IsDeviceSelected(_devices[i].Id))
                    currentlySelected.Add(_devices[i].Id);
            }

            _settings.AutoShowNewDevices = newVal;
            _settings.HiddenDeviceIds.Clear();
            _settings.VisibleDeviceIds.Clear();

            for (int i = 0; i < _devices.Count; i++)
            {
                _settings.SetDeviceSelected(_devices[i].Id, currentlySelected.Contains(_devices[i].Id));
            }

            ApplyChanges();
        }

        private void SelectPreset(bool connectedOnly, bool selectAll)
        {
            _suppressEvents = true;
            for (int i = 0; i < _devices.Count; i++)
            {
                BatteryDevice d = _devices[i];
                bool selected;
                if (connectedOnly) selected = d.IsConnected;
                else selected = selectAll;
                _settings.SetDeviceSelected(d.Id, selected);
            }
            _suppressEvents = false;
            ApplyChanges();
            PopulateDeviceList();
        }

        private void PopulateDeviceList()
        {
            _deviceListPanel.Children.Clear();
            string filter = _searchBox != null ? _searchBox.Text.Trim().ToLowerInvariant() : string.Empty;

            // Keep list sorted by user's custom DeviceOrder
            _devices.Sort(delegate(BatteryDevice a, BatteryDevice b)
            {
                int ia = _settings.GetOrderIndex(a.Id);
                int ib = _settings.GetOrderIndex(b.Id);
                if (ia != ib) return ia.CompareTo(ib);
                if (a.IsConnected != b.IsConnected) return a.IsConnected ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            int totalSelected = 0;
            int shownCount = 0;

            for (int i = 0; i < _devices.Count; i++)
            {
                BatteryDevice dev = _devices[i];
                bool isSelected = _settings.IsDeviceSelected(dev.Id);
                if (isSelected) totalSelected++;

                string dispName = _settings.GetDisplayName(dev);
                if (!string.IsNullOrEmpty(filter) &&
                    dev.Name.ToLowerInvariant().IndexOf(filter) < 0 &&
                    dispName.ToLowerInvariant().IndexOf(filter) < 0)
                    continue;

                shownCount++;
                _deviceListPanel.Children.Add(CreateDeviceRow(dev, i, isSelected));
            }

            if (shownCount == 0)
            {
                _deviceListPanel.Children.Add(new TextBlock
                {
                    Text = _devices.Count == 0 ? "No battery or Bluetooth devices found." : "No devices match your filter.",
                    Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                    FontSize = 12,
                    Margin = new Thickness(12, 20, 12, 20),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }

            _countSummaryText.Text = string.Format("{0}/{1} selected", totalSelected, _devices.Count);
        }

        private void MoveDevice(int index, int delta)
        {
            int target = index + delta;
            if (target < 0 || target >= _devices.Count) return;

            // Materialize current order into DeviceOrder
            _settings.DeviceOrder.Clear();
            for (int i = 0; i < _devices.Count; i++)
            {
                _settings.DeviceOrder.Add(_devices[i].Id);
            }

            string tmp = _settings.DeviceOrder[index];
            _settings.DeviceOrder[index] = _settings.DeviceOrder[target];
            _settings.DeviceOrder[target] = tmp;

            ApplyChanges();
            PopulateDeviceList();
        }

        private Border CreateDeviceRow(BatteryDevice dev, int index, bool isSelected)
        {
            Border row = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(2, 2, 2, 2),
                Background = new SolidColorBrush(Color.FromArgb(isSelected ? (byte)38 : (byte)12, 52, 211, 153))
            };

            StackPanel outer = new StackPanel();

            // Top line: checkbox + name/status + battery pill + reorder arrows
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Checkbox
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Name & status
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Battery pill
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Up/Down

            CheckBox cb = new CheckBox
            {
                IsChecked = isSelected,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(cb, 0);
            g.Children.Add(cb);

            StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock nameBlock = new TextBlock
            {
                Text = _settings.GetDisplayName(dev),
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = dev.IsConnected ? Brushes.White : new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            info.Children.Add(nameBlock);

            string sub = dev.StatusText;
            if (string.IsNullOrEmpty(sub)) sub = dev.IsConnected ? "Connected" : "Offline";
            info.Children.Add(new TextBlock
            {
                Text = sub,
                FontSize = 11,
                Foreground = dev.IsConnected
                    ? new SolidColorBrush(Color.FromRgb(52, 211, 153))
                    : new SolidColorBrush(Color.FromRgb(100, 116, 139))
            });
            Grid.SetColumn(info, 1);
            g.Children.Add(info);

            // Battery % pill
            string pillText = dev.BatteryPercent.HasValue ? dev.BatteryPercent.Value + "%" : (dev.IsConnected ? "—" : "Off");
            Color pillColor = BatteryRingControl.GetLevelColor(dev.BatteryPercent, dev.IsConnected);
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                Background = new SolidColorBrush(Color.FromArgb(40, pillColor.R, pillColor.G, pillColor.B)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 6, 0)
            };
            pill.Child = new TextBlock
            {
                Text = pillText,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(pillColor)
            };
            Grid.SetColumn(pill, 2);
            g.Children.Add(pill);

            // Reorder arrows
            StackPanel orderPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button upBtn = CreateMiniButton("▲", "Move up", delegate { MoveDevice(index, -1); });
            Button downBtn = CreateMiniButton("▼", "Move down", delegate { MoveDevice(index, 1); });
            upBtn.IsEnabled = index > 0;
            downBtn.IsEnabled = index < _devices.Count - 1;
            orderPanel.Children.Add(upBtn);
            orderPanel.Children.Add(downBtn);
            Grid.SetColumn(orderPanel, 3);
            g.Children.Add(orderPanel);

            outer.Children.Add(g);

            // Second line: compact nickname input + icon override picker
            Grid customRow = new Grid { Margin = new Thickness(24, 5, 0, 0) };
            customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string existingNick = string.Empty;
            if (_settings.CustomNames != null)
                _settings.CustomNames.TryGetValue(dev.Id, out existingNick);

            TextBox nickBox = new TextBox
            {
                Text = existingNick ?? string.Empty,
                ToolTip = "Custom nickname (leave empty to use '" + dev.Name + "')",
                Background = new SolidColorBrush(Color.FromRgb(18, 24, 36)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(47, 59, 82)),
                BorderThickness = new Thickness(1),
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                FontSize = 11,
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 6, 0)
            };
            nickBox.LostFocus += delegate
            {
                if (_settings.CustomNames == null) _settings.CustomNames = new Dictionary<string, string>();
                string val = nickBox.Text.Trim();
                if (string.IsNullOrEmpty(val)) _settings.CustomNames.Remove(dev.Id);
                else _settings.CustomNames[dev.Id] = val;
                nameBlock.Text = _settings.GetDisplayName(dev);
                ApplyChanges();
            };
            nickBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    if (_settings.CustomNames == null) _settings.CustomNames = new Dictionary<string, string>();
                    string val = nickBox.Text.Trim();
                    if (string.IsNullOrEmpty(val)) _settings.CustomNames.Remove(dev.Id);
                    else _settings.CustomNames[dev.Id] = val;
                    nameBlock.Text = _settings.GetDisplayName(dev);
                    ApplyChanges();
                }
            };
            Grid.SetColumn(nickBox, 0);
            customRow.Children.Add(nickBox);

            string existingIcon = "Auto";
            if (_settings.CustomIcons != null)
            {
                string found;
                if (_settings.CustomIcons.TryGetValue(dev.Id, out found) && !string.IsNullOrEmpty(found))
                    existingIcon = found;
            }
            string[] iconOptions = new[] { "Auto", "Laptop", "Headphones", "Earbuds", "Speaker", "Mouse", "Keyboard", "Gamepad", "Phone", "Other" };
            ComboBox iconCombo = CreateDarkCombo(iconOptions, existingIcon);
            iconCombo.Width = 96;
            iconCombo.ToolTip = "Choose custom device icon";
            iconCombo.SelectionChanged += delegate
            {
                if (_suppressEvents) return;
                if (_settings.CustomIcons == null) _settings.CustomIcons = new Dictionary<string, string>();
                string sel = iconCombo.SelectedItem as string;
                if (string.IsNullOrEmpty(sel) || sel == "Auto") _settings.CustomIcons.Remove(dev.Id);
                else _settings.CustomIcons[dev.Id] = sel;
                ApplyChanges();
            };
            Grid.SetColumn(iconCombo, 1);
            customRow.Children.Add(iconCombo);

            outer.Children.Add(customRow);
            row.Child = outer;

            Action<bool> toggle = delegate(bool newState)
            {
                _settings.SetDeviceSelected(dev.Id, newState);
                row.Background = new SolidColorBrush(Color.FromArgb(newState ? (byte)38 : (byte)12, 52, 211, 153));
                UpdateSelectedCount();
                ApplyChanges();
            };

            cb.Checked += delegate { if (!_suppressEvents) toggle(true); };
            cb.Unchecked += delegate { if (!_suppressEvents) toggle(false); };

            return row;
        }

        private Button CreateMiniButton(string text, string tooltip, RoutedEventHandler onClick)
        {
            Button btn = new Button
            {
                Content = text,
                Width = 22,
                Height = 20,
                Margin = new Thickness(2, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                BorderThickness = new Thickness(1),
                FontSize = 9,
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Padding = new Thickness(0)
            };
            btn.Click += onClick;
            return btn;
        }

        private void UpdateSelectedCount()
        {
            int count = 0;
            for (int i = 0; i < _devices.Count; i++)
            {
                if (_settings.IsDeviceSelected(_devices[i].Id)) count++;
            }
            _countSummaryText.Text = string.Format("{0}/{1} selected", count, _devices.Count);
        }

        private CheckBox CreateCheck(string text, bool isChecked, RoutedEventHandler onChanged)
        {
            CheckBox cb = new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 6)
            };
            cb.Checked += onChanged;
            cb.Unchecked += onChanged;
            return cb;
        }

        private Button CreatePillButton(string text, RoutedEventHandler onClick)
        {
            Button btn = new Button
            {
                Content = text,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 4),
                Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                BorderThickness = new Thickness(1),
                FontSize = 11.5,
                Cursor = Cursors.Hand
            };
            btn.Click += onClick;
            return btn;
        }

        private ComboBox CreateDarkCombo(string[] items, string selected)
        {
            ComboBox combo = new ComboBox
            {
                Width = 74,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            int selIdx = 0;
            for (int i = 0; i < items.Length; i++)
            {
                combo.Items.Add(items[i]);
                if (items[i] == selected) selIdx = i;
            }
            combo.SelectedIndex = selIdx;
            return combo;
        }

        private void ApplyChanges()
        {
            SettingsStore.Save(_settings);
            if (_settingsChangedCallback != null)
            {
                _settingsChangedCallback();
            }
        }
    }
}
