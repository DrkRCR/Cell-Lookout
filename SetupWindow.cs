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

        private List<BatteryDevice> _devices;
        private StackPanel _deviceListPanel;
        private TextBox _searchBox;
        private CheckBox _autoShowNewCheck;
        private CheckBox _showOfflineCheck;
        private CheckBox _alwaysOnTopCheck;
        private CheckBox _compactModeCheck;
        private CheckBox _startupCheck;
        private CheckBox _alertsCheck;
        private ComboBox _refreshCombo;
        private ComboBox _thresholdCombo;
        private Slider _opacitySlider;
        private TextBlock _opacityValueText;
        private TextBlock _countSummaryText;
        private bool _suppressEvents;

        public SetupWindow(
            WidgetSettings settings,
            List<BatteryDevice> initialDevices,
            Func<List<BatteryDevice>> refreshCallback,
            Action settingsChangedCallback)
        {
            _settings = settings;
            _devices = initialDevices != null ? new List<BatteryDevice>(initialDevices) : new List<BatteryDevice>();
            _refreshCallback = refreshCallback;
            _settingsChangedCallback = settingsChangedCallback;

            Title = "Battery Widget — Setup";
            Width = 460;
            Height = 640;
            MinWidth = 400;
            MinHeight = 500;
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
            _alwaysOnTopCheck = CreateCheck("Always on top of other windows", _settings.AlwaysOnTop, delegate
            {
                _settings.AlwaysOnTop = _alwaysOnTopCheck.IsChecked == true;
                ApplyChanges();
            });
            _compactModeCheck = CreateCheck("Compact list layout (horizontal bars)", _settings.CompactMode, delegate
            {
                _settings.CompactMode = _compactModeCheck.IsChecked == true;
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
            prefsStack.Children.Add(_alwaysOnTopCheck);
            prefsStack.Children.Add(_compactModeCheck);
            prefsStack.Children.Add(_startupCheck);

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

            prefsCard.Child = prefsStack;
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

            int totalSelected = 0;
            int shownCount = 0;

            for (int i = 0; i < _devices.Count; i++)
            {
                BatteryDevice dev = _devices[i];
                bool isSelected = _settings.IsDeviceSelected(dev.Id);
                if (isSelected) totalSelected++;

                if (!string.IsNullOrEmpty(filter) && dev.Name.ToLowerInvariant().IndexOf(filter) < 0)
                    continue;

                shownCount++;
                _deviceListPanel.Children.Add(CreateDeviceRow(dev, isSelected));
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

        private Border CreateDeviceRow(BatteryDevice dev, bool isSelected)
        {
            Border row = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(2, 2, 2, 2),
                Background = new SolidColorBrush(Color.FromArgb(isSelected ? (byte)45 : (byte)0, 52, 211, 153))
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Checkbox
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Name & status
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Battery pill

            CheckBox cb = new CheckBox
            {
                IsChecked = isSelected,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(cb, 0);
            g.Children.Add(cb);

            StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = dev.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = dev.IsConnected ? Brushes.White : new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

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
                Margin = new Thickness(8, 0, 0, 0)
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

            row.Child = g;
            row.Cursor = Cursors.Hand;

            Action<bool> toggle = delegate(bool newState)
            {
                _settings.SetDeviceSelected(dev.Id, newState);
                row.Background = new SolidColorBrush(Color.FromArgb(newState ? (byte)45 : (byte)0, 52, 211, 153));
                UpdateSelectedCount();
                ApplyChanges();
            };

            cb.Checked += delegate { if (!_suppressEvents) toggle(true); };
            cb.Unchecked += delegate { if (!_suppressEvents) toggle(false); };
            row.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource != cb)
                {
                    cb.IsChecked = !(cb.IsChecked == true);
                }
            };

            return row;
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
