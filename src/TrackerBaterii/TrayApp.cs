using System.Diagnostics;
using Microsoft.Win32;
using TrackerBaterii.Devices;
using TrackerBaterii.UI;

namespace TrackerBaterii;

public sealed class TrayApp : ApplicationContext
{
    public const string RepoUrl = "https://github.com/Grayekk/wattwatch";

    private readonly Settings _settings = Settings.Load();
    private readonly List<DeviceSlot> _slots;
    private readonly Dictionary<DeviceSlot, NotifyIcon> _icons = new();
    private readonly ContextMenuStrip _menu = new();
    private readonly SynchronizationContext _ui;
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly Control _invoker = new();
    private int _polling;
    private WidgetForm? _widget;

    private ToolStripMenuItem _statusMouse = null!, _statusHeadset = null!;
    private ToolStripMenuItem _widgetItem = null!, _topMostItem = null!, _mouseIconItem = null!, _headsetIconItem = null!;
    private ToolStripMenuItem _notifyItem = null!, _autostartItem = null!, _intervalItem = null!;

    public TrayApp()
    {
        _invoker.CreateControl();
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        _slots =
        [
            new DeviceSlot(new LogitechProvider(), _settings.LastKnown.GetValueOrDefault(nameof(DeviceKind.Mouse))),
            new DeviceSlot(new RazerHeadsetProvider(), _settings.LastKnown.GetValueOrDefault(nameof(DeviceKind.Headset))),
        ];

        BuildMenu();

        foreach (var slot in _slots)
        {
            var icon = new NotifyIcon { ContextMenuStrip = _menu };
            icon.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left) ToggleWidget();
            };
            _icons[slot] = icon;
        }
        UpdateUi();
        UpdateIconVisibility();

        if (_settings.ShowWidget)
            ShowWidget(true);

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _timer.Tick += (_, _) => PollAsync();
        ApplyInterval();
        PollAsync();

        if (!_settings.FirstRunHintShown)
        {
            _settings.FirstRunHintShown = true;
            _settings.Save();
            _icons.Values.First(i => i.Visible).ShowBalloonTip(15000, "Tracker Baterii działa",
                "Nie widzisz procentów obok zegara? Windows chowa nowe ikony pod strzałką ^. " +
                "Kliknij prawym na ikonę → „Przypnij ikony do paska zadań…” i włącz Tracker Baterii.",
                ToolTipIcon.Info);
        }
    }

    private void BuildMenu()
    {
        _statusMouse = new ToolStripMenuItem { Enabled = false };
        _statusHeadset = new ToolStripMenuItem { Enabled = false };

        _widgetItem = new ToolStripMenuItem("Widget na pulpicie", null, (_, _) => ToggleWidget());
        _topMostItem = new ToolStripMenuItem("Widget zawsze na wierzchu", null, (_, _) =>
        {
            _settings.WidgetTopMost = !_settings.WidgetTopMost;
            _widget?.SetTopMost(_settings.WidgetTopMost);
            SaveAndRefreshMenu();
        });

        _mouseIconItem = new ToolStripMenuItem("Mysz", null, (_, _) => ToggleIcon(mouse: true));
        _headsetIconItem = new ToolStripMenuItem("Słuchawki", null, (_, _) => ToggleIcon(mouse: false));
        var iconsMenu = new ToolStripMenuItem("Ikony na pasku zadań", null, _mouseIconItem, _headsetIconItem);

        _intervalItem = new ToolStripMenuItem("Odświeżanie");
        foreach (var (label, secs) in new[] { ("co 30 sekund", 30), ("co 1 minutę", 60), ("co 2 minuty", 120), ("co 5 minut", 300) })
        {
            var item = new ToolStripMenuItem(label) { Tag = secs };
            item.Click += (_, _) =>
            {
                _settings.PollSeconds = secs;
                ApplyInterval();
                SaveAndRefreshMenu();
            };
            _intervalItem.DropDownItems.Add(item);
        }

        _notifyItem = new ToolStripMenuItem("Powiadomienia o niskiej baterii", null, (_, _) =>
        {
            _settings.LowBatteryNotifications = !_settings.LowBatteryNotifications;
            SaveAndRefreshMenu();
        });

        _autostartItem = new ToolStripMenuItem("Uruchamiaj razem z Windows", null, (_, _) =>
        {
            try { Autostart.Set(!Autostart.IsEnabled); }
            catch (Exception ex) { Log.Write($"Autostart: {ex.Message}"); }
            RefreshMenuChecks();
        });

        _menu.Items.AddRange(
        [
            _statusMouse,
            _statusHeadset,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Odśwież teraz", null, (_, _) => PollAsync()),
            new ToolStripSeparator(),
            _widgetItem,
            _topMostItem,
            iconsMenu,
            _intervalItem,
            _notifyItem,
            _autostartItem,
            new ToolStripMenuItem("Przypnij ikony do paska zadań…", null, (_, _) => OpenUrl("ms-settings:taskbar")),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Otwórz folder z logami", null, (_, _) => OpenUrl(AppPaths.DataDir)),
            new ToolStripMenuItem("Strona projektu (GitHub)", null, (_, _) => OpenUrl(RepoUrl)),
            new ToolStripMenuItem("Zamknij", null, (_, _) => ExitThread()),
        ]);

        _menu.Opening += (_, _) => RefreshMenuChecks();
        RefreshMenuChecks();
    }

    private void RefreshMenuChecks()
    {
        _widgetItem.Checked = _widget is { Visible: true };
        _topMostItem.Checked = _settings.WidgetTopMost;
        _mouseIconItem.Checked = _settings.ShowMouseIcon;
        _headsetIconItem.Checked = _settings.ShowHeadsetIcon;
        _notifyItem.Checked = _settings.LowBatteryNotifications;
        _autostartItem.Checked = Autostart.IsEnabled;
        foreach (ToolStripMenuItem item in _intervalItem.DropDownItems)
            item.Checked = (int)item.Tag! == _settings.PollSeconds;
    }

    private void SaveAndRefreshMenu()
    {
        _settings.Save();
        RefreshMenuChecks();
    }

    /// <summary>
    /// Normalnie odświeża co PollSeconds. Gdy któreś urządzenie śpi (odbiornik jest, ale brak odpowiedzi),
    /// ponawia co 15 s – Superlight 2 zasypia po kilkudziesięciu sekundach bez ruchu.
    /// </summary>
    private void ApplyInterval()
    {
        int secs = Math.Clamp(_settings.PollSeconds, 10, 3600);
        if (_slots.Any(s => s.Reading.State == DeviceState.Offline))
            secs = Math.Min(secs, 15);
        int ms = secs * 1000;
        if (_timer.Interval != ms || !_timer.Enabled)
        {
            _timer.Interval = ms;
            _timer.Start();
        }
    }

    private void ToggleIcon(bool mouse)
    {
        if (mouse) _settings.ShowMouseIcon = !_settings.ShowMouseIcon;
        else _settings.ShowHeadsetIcon = !_settings.ShowHeadsetIcon;

        // Przynajmniej jedna ikona musi zostać – inaczej nie byłoby jak otworzyć menu.
        if (!_settings.ShowMouseIcon && !_settings.ShowHeadsetIcon)
        {
            if (mouse) _settings.ShowHeadsetIcon = true;
            else _settings.ShowMouseIcon = true;
        }
        UpdateIconVisibility();
        SaveAndRefreshMenu();
    }

    private void UpdateIconVisibility()
    {
        foreach (var (slot, icon) in _icons)
            icon.Visible = slot.Provider.Kind == DeviceKind.Mouse ? _settings.ShowMouseIcon : _settings.ShowHeadsetIcon;
    }

    private void ToggleWidget() => ShowWidget(!(_widget is { Visible: true }));

    private void ShowWidget(bool show)
    {
        if (show)
        {
            _widget ??= new WidgetForm(_slots, _settings, _menu);
            _widget.Show();
        }
        else
        {
            _widget?.Hide();
        }
        _settings.ShowWidget = show;
        SaveAndRefreshMenu();
    }

    private void PollAsync()
    {
        if (Interlocked.Exchange(ref _polling, 1) == 1)
            return;

        Task.Run(() =>
        {
            var results = new List<(DeviceSlot, BatteryReading)>();
            foreach (var slot in _slots)
            {
                BatteryReading r;
                try { r = slot.Provider.Read(); }
                catch (Exception ex)
                {
                    Log.Write($"{slot.Name}: {ex}");
                    r = BatteryReading.Offline();
                }
                results.Add((slot, r));
            }
            return results;
        }).ContinueWith(t =>
        {
            _ui.Post(_ =>
            {
                Interlocked.Exchange(ref _polling, 0);
                if (t.IsFaulted) return;
                bool changed = false;
                foreach (var (slot, reading) in t.Result)
                {
                    var before = slot.Reading;
                    slot.Update(reading);
                    if (before.State != reading.State || before.Percent != reading.Percent || before.Charging != reading.Charging)
                    {
                        changed = true;
                        Log.Write($"{slot.Name}: {slot.StatusText}");
                    }
                    if (reading.State == DeviceState.Online && slot.LastKnownPercent is int p && slot.LastSeen is DateTime seen)
                        _settings.LastKnown[slot.Key] = new LastKnown(p, seen, slot.Name);
                    CheckLowBattery(slot);
                }
                if (changed)
                    _settings.Save();
                ApplyInterval();
                UpdateUi();
            }, null);
        }, TaskScheduler.Default);
    }

    private void CheckLowBattery(DeviceSlot slot)
    {
        var r = slot.Reading;
        if (r.State != DeviceState.Online || r.Percent is not int p)
            return;

        if (r.Charging || p > _settings.LowBatteryThreshold + 5)
        {
            slot.LowBatteryNotified = false;
            return;
        }

        if (p <= _settings.LowBatteryThreshold && !slot.LowBatteryNotified && _settings.LowBatteryNotifications)
        {
            slot.LowBatteryNotified = true;
            var icon = _icons[slot].Visible ? _icons[slot] : _icons.Values.First(i => i.Visible);
            icon.ShowBalloonTip(8000, "Niski poziom baterii", $"{slot.Name}: {p}% – czas podładować.", ToolTipIcon.Warning);
        }
    }

    private void UpdateUi()
    {
        bool light = Theme.LightTaskbar;
        foreach (var (slot, icon) in _icons)
        {
            var old = icon.Icon;
            icon.Icon = TrayIconRenderer.Render(slot.Reading, slot.LastKnownPercent, light);
            old?.Dispose();

            string tip = $"{slot.Name}\n{slot.StatusText}";
            icon.Text = tip.Length > 127 ? tip[..127] : tip;
        }

        _statusMouse.Text = StatusLine(DeviceKind.Mouse);
        _statusHeadset.Text = StatusLine(DeviceKind.Headset);
        _widget?.Invalidate();
    }

    private string StatusLine(DeviceKind kind)
    {
        var slot = _slots.First(s => s.Provider.Kind == kind);
        return $"{slot.KindLabel}: {slot.StatusText}";
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            _ui.Post(_ =>
            {
                _widget?.ApplyTheme();
                UpdateUi();
            }, null);
        }
    }

    private static void OpenUrl(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Write($"Nie można otworzyć {target}: {ex.Message}"); }
    }

    protected override void ExitThreadCore()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _timer.Stop();
        _settings.Save();
        foreach (var icon in _icons.Values)
        {
            icon.Visible = false;
            icon.Dispose();
        }
        _widget?.Close();
        foreach (var slot in _slots)
            slot.Provider.Dispose();
        base.ExitThreadCore();
    }
}
