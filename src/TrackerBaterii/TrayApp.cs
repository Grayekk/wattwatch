using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;
using TrackerBaterii.Devices;
using TrackerBaterii.UI;

namespace TrackerBaterii;

public sealed class TrayApp : ApplicationContext
{
    private readonly Settings _settings = Settings.Load();
    private readonly List<DeviceSlot> _slots;
    private readonly Dictionary<DeviceSlot, NotifyIcon> _icons = new();
    private readonly Dictionary<DeviceSlot, string> _iconKeys = new();
    private readonly ContextMenuStrip _menu = new();
    private readonly SynchronizationContext _ui;
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly Control _invoker = new();
    private MenuPalette _palette = MenuPalette.Current;
    private int _polling;
    private int _failStreak;
    private DateTime? _lastPoll;
    private WidgetForm? _widget;
    private ToolStripItem? _lastClicked;

    private HeaderItem _header = null!;
    private readonly List<DeviceCardItem> _cards = new();
    private ToggleMenuItem _widgetItem = null!, _topMostItem = null!, _notifyItem = null!, _autostartItem = null!;
    private ToggleMenuItem _mouseIconItem = null!, _headsetIconItem = null!;
    private ToolStripMenuItem _styleMenu = null!, _intervalMenu = null!, _widgetMenu = null!;
    private readonly List<(ToolStripMenuItem Item, string Glyph)> _glyphItems = new();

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
            icon.MouseUp += (_, e) =>
            {
                if (e.Button == MouseButtons.Left) ShowMenu(icon);
            };
            _icons[slot] = icon;
        }
        UpdateUi();
        UpdateIconVisibility();

        if (_settings.ShowWidget)
            ShowWidget(true);

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _timer.Tick += (_, _) => PollAsync();
        ScheduleNext();
        PollAsync();

        if (!_settings.FirstRunHintShown)
        {
            _settings.FirstRunHintShown = true;
            _settings.Save();
            _icons.Values.First(i => i.Visible).ShowBalloonTip(15000, "Tracker Baterii działa",
                "Nie widzisz procentów obok zegara? Windows chowa nowe ikony pod strzałką ^. " +
                "Kliknij ikonę → „Przypnij ikony obok zegara” i włącz Tracker Baterii.",
                ToolTipIcon.Info);
        }
    }

    // ───────────────────────────── Menu ─────────────────────────────

    private void BuildMenu()
    {
        _menu.Renderer = new FluentMenuRenderer(() => _palette);
        _menu.ShowImageMargin = false; // glify rysuje renderer – karty mogą zająć całą szerokość
        _menu.ShowCheckMargin = false;
        _menu.Font = new Font(FluentMenu.UiFamily, 9.75f);
        _menu.Padding = new Padding(0, 4, 0, 4);

        _header = new HeaderItem(() => _palette);
        foreach (var slot in _slots)
            _cards.Add(new DeviceCardItem(slot, () => _palette, (_, _) => PollAsync(force: true)));

        var refresh = GlyphItem("Odśwież teraz", Glyphs.Refresh, (_, _) => PollAsync(force: true));

        _widgetItem = Toggle("Widget na pulpicie", Glyphs.Widget, (_, _) => ToggleWidget());

        // Wygląd widgetu: styl, przezroczystość, zawsze na wierzchu (menu zostaje otwarte – podgląd na żywo)
        _widgetMenu = GlyphItem("Wygląd widgetu", Glyphs.Palette, null);
        foreach (var (style, label) in new[]
                 {
                     (WidgetStyle.Full, "Pełny – nazwy, stan i paski"),
                     (WidgetStyle.Minimal, "Minimalny – ikona i procent"),
                 })
        {
            _widgetMenu.DropDownItems.Add(Roomy(new RadioMenuItem(label, style, (_, _) =>
            {
                _settings.WidgetStyle = style;
                ApplyWidgetLook();
            })));
        }
        _widgetMenu.DropDownItems.Add(new ToolStripSeparator());
        foreach (int t in Settings.TransparencyOptions)
        {
            _widgetMenu.DropDownItems.Add(Roomy(new RadioMenuItem(t == 0 ? "Bez przezroczystości" : $"Przezroczystość {t}%", t, (_, _) =>
            {
                _settings.WidgetTransparency = t;
                ApplyWidgetLook();
            })));
        }
        _widgetMenu.DropDownItems.Add(new ToolStripSeparator());
        _topMostItem = Roomy(new ToggleMenuItem("Zawsze na wierzchu", Glyphs.Pin, () => _palette, (_, _) =>
        {
            _settings.WidgetTopMost = !_settings.WidgetTopMost;
            _widget?.ApplySettings();
            SaveAndRefreshMenu();
        }));
        _widgetMenu.DropDownItems.Add(_topMostItem);

        // Wygląd ikon: style z podglądem + które ikony pokazywać
        _styleMenu = GlyphItem("Ikony na pasku zadań", Glyphs.Battery, null);
        foreach (var (style, label) in new[]
                 {
                     (TrayIconStyle.Percent, "Procent"),
                     (TrayIconStyle.Symbol, "Ikona urządzenia wypełniona jak bateria"),
                 })
        {
            _styleMenu.DropDownItems.Add(Roomy(new RadioMenuItem(label, style, (_, _) =>
            {
                _settings.IconStyle = style;
                _iconKeys.Clear();
                UpdateUi();
                SaveAndRefreshMenu();
            })));
        }
        _styleMenu.DropDownItems.Add(new ToolStripSeparator());
        _mouseIconItem = Toggle("Pokaż ikonę myszy", Glyphs.Mouse, (_, _) => ToggleIcon(mouse: true));
        _headsetIconItem = Toggle("Pokaż ikonę słuchawek", Glyphs.Headset, (_, _) => ToggleIcon(mouse: false));
        _styleMenu.DropDownItems.Add(_mouseIconItem);
        _styleMenu.DropDownItems.Add(_headsetIconItem);
        _styleMenu.DropDownItems.Add(new ToolStripSeparator());
        _styleMenu.DropDownItems.Add(GlyphItem("Przypnij ikony obok zegara…", Glyphs.Pin, (_, _) => OpenUrl("ms-settings:taskbar")));

        _intervalMenu = GlyphItem("Odświeżaj co", Glyphs.Clock, null);
        foreach (var (secs, label) in Settings.PollOptions)
        {
            _intervalMenu.DropDownItems.Add(Roomy(new RadioMenuItem(label, secs, (_, _) =>
            {
                _settings.PollSeconds = secs;
                ScheduleNext();
                SaveAndRefreshMenu();
            })));
        }

        _notifyItem = Toggle("Powiadomienia o niskiej baterii", Glyphs.Bell, (_, _) =>
        {
            _settings.LowBatteryNotifications = !_settings.LowBatteryNotifications;
            SaveAndRefreshMenu();
        });
        _autostartItem = Toggle("Uruchamiaj razem z Windows", Glyphs.Power, (_, _) =>
        {
            try { Autostart.Set(!Autostart.IsEnabled); }
            catch (Exception ex) { Log.Write($"Autostart: {ex.Message}"); }
            RefreshMenuState();
        });

        _menu.Items.Add(_header);
        foreach (var card in _cards)
            _menu.Items.Add(card);
        _menu.Items.AddRange(
        [
            new ToolStripSeparator(),
            refresh,
            new ToolStripSeparator(),
            _widgetItem,
            _widgetMenu,
            _styleMenu,
            _intervalMenu,
            _notifyItem,
            _autostartItem,
            new ToolStripSeparator(),
            GlyphItem("Folder z ustawieniami i logami", Glyphs.Folder, (_, _) => OpenUrl(AppPaths.DataDir)),
            GlyphItem("Zamknij Tracker Baterii", Glyphs.Close, (_, _) => ExitThread()),
        ]);

        // Przełączniki i opcje wyglądu nie zamykają menu – od razu widać zmianę.
        bool KeepOpen(ToolStripItem? i) => i is ToggleMenuItem || (i is RadioMenuItem && i.Owner == _widgetMenu.DropDown);
        _menu.ItemClicked += (_, e) => _lastClicked = e.ClickedItem;
        _menu.Closing += (_, e) =>
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && KeepOpen(_lastClicked))
                e.Cancel = true;
            _lastClicked = null;
        };
        foreach (var sub in new[] { _styleMenu, _intervalMenu, _widgetMenu })
        {
            sub.DropDown.ItemClicked += (_, e) => _lastClicked = e.ClickedItem;
            sub.DropDown.Closing += (_, e) =>
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && KeepOpen(_lastClicked))
                    e.Cancel = true;
            };
        }

        _menu.Opening += (_, _) => RefreshMenuState();
        _menu.LayoutCompleted += (_, _) => FixLayout();
        HookWindowStyle(_menu);
        HookWindowStyle(_styleMenu.DropDown);
        HookWindowStyle(_intervalMenu.DropDown);
        HookWindowStyle(_widgetMenu.DropDown);
        ApplyMenuTheme();
    }

    /// <summary>
    /// Karty i nagłówek na całą szerokość menu – ToolStripDropDownMenu domyślnie stawia
    /// elementy inne niż ToolStripMenuItem dopiero za marginesem ikon.
    /// </summary>
    private void FixLayout()
    {
        if (_fixingLayout) return;
        _fixingLayout = true;
        try
        {
            int inset = (int)(2 * _menu.DeviceDpi / 96f);
            // Szerokość liczona raz (z menu wyznaczonego przez zwykłe pozycje) – inaczej karta
            // poszerzałaby menu, a menu kartę, w nieskończoność.
            if (_cardWidth == 0)
                _cardWidth = _menu.ClientSize.Width - 2 * inset;
            foreach (var it in _menu.Items.OfType<ToolStripItem>().Where(i => i is HeaderItem or DeviceCardItem))
            {
                int left = it.Margin.Left - it.Bounds.X + inset;
                if (it.Margin.Left != left)
                    it.Margin = new Padding(left, it.Margin.Top, 0, it.Margin.Bottom);
                if (it.AutoSize || it.Width != _cardWidth)
                {
                    it.AutoSize = false;
                    it.Size = new Size(_cardWidth, it.Height);
                }
            }
        }
        finally { _fixingLayout = false; }
    }

    private bool _fixingLayout;
    private int _cardWidth;

    /// <summary>Wiersze ≈32 px jak w menu Windows 11 (domyślnie WinForms daje 22 px).</summary>
    private static T Roomy<T>(T item) where T : ToolStripMenuItem
    {
        item.Padding = new Padding(0, 5, 0, 5);
        return item;
    }

    private ToolStripMenuItem GlyphItem(string text, string glyph, EventHandler? onClick)
    {
        var item = Roomy(onClick is null ? new ToolStripMenuItem(text) : new ToolStripMenuItem(text, null, onClick));
        _glyphItems.Add((item, glyph));
        return item;
    }

    private ToggleMenuItem Toggle(string text, string glyph, EventHandler onClick)
    {
        var item = Roomy(new ToggleMenuItem(text, glyph, () => _palette, onClick));
        _glyphItems.Add((item, glyph));
        return item;
    }

    private void HookWindowStyle(ToolStripDropDown dd)
    {
        dd.HandleCreated += (_, _) => FluentMenu.ApplyWindowStyle(dd, _palette);
        dd.Opening += (_, _) => FluentMenu.ApplyWindowStyle(dd, _palette);
    }

    /// <summary>Kolory, glify i podglądy dopasowane do aktualnego motywu i DPI.</summary>
    private void ApplyMenuTheme()
    {
        _palette = MenuPalette.Current;
        _cardWidth = 0;
        foreach (var it in _menu.Items.OfType<ToolStripItem>().Where(i => i is HeaderItem or DeviceCardItem))
            it.AutoSize = true;
        int px =(int)Math.Round(16 * _menu.DeviceDpi / 96.0);
        var scaling = new Size(px, px);

        foreach (var strip in new ToolStrip[] { _menu, _styleMenu.DropDown, _intervalMenu.DropDown, _widgetMenu.DropDown })
        {
            strip.BackColor = _palette.Background;
            strip.ForeColor = _palette.Text;
            strip.ImageScalingSize = scaling;
            if (strip is ToolStripDropDownMenu dm && strip != _menu)
            {
                // Interwały: sam znacznik ✓. Style ikon: znacznik ✓ + podgląd ikony.
                dm.ShowCheckMargin = true;
                dm.ShowImageMargin = strip == _styleMenu.DropDown;
            }
            if (strip != _menu)
                strip.Renderer = _menu.Renderer;
            strip.Font = _menu.Font;
            if (strip is ToolStripDropDown dd)
                FluentMenu.ApplyWindowStyle(dd, _palette);
        }

        foreach (var (item, glyph) in _glyphItems)
        {
            var img = FluentMenu.GlyphImage(glyph, _palette.Secondary, px);
            if (item.Owner is ToolStripDropDownMenu { ShowImageMargin: true })
            {
                var old = item.Image;
                item.Image = img;
                item.ImageScaling = ToolStripItemImageScaling.None;
                old?.Dispose();
            }
            else
            {
                FluentMenu.SetGlyph(item, img);
            }
        }

        // Podgląd każdego stylu ikony – tak, jak będzie wyglądał na pasku.
        var sample = _slots[0];
        foreach (var item in _styleMenu.DropDownItems.OfType<RadioMenuItem>())
        {
            var old = item.Image;
            item.Image = TrayIconRenderer.Draw(DeviceKind.Mouse, new BatteryReading(DeviceState.Online, sample.LastKnownPercent ?? 72),
                null, _palette.Light, (TrayIconStyle)item.Tag!, px);
            item.ImageScaling = ToolStripItemImageScaling.None;
            old?.Dispose();
        }
        _menu.Invalidate();
    }

    private void RefreshMenuState()
    {
        _header.RightText = _polling == 1 ? "odświeżanie…" : _lastPoll is DateTime t ? $"odczyt {t:HH:mm}" : "";
        _header.Invalidate();
        foreach (var card in _cards)
            card.Refresh();

        _widgetItem.On = _widget is { Visible: true };
        _topMostItem.On = _settings.WidgetTopMost;
        _mouseIconItem.On = _settings.ShowMouseIcon;
        _headsetIconItem.On = _settings.ShowHeadsetIcon;
        _notifyItem.On = _settings.LowBatteryNotifications;
        _autostartItem.On = Autostart.IsEnabled;

        foreach (var item in _styleMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = (TrayIconStyle)item.Tag! == _settings.IconStyle;
        foreach (var item in _widgetMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = item.Tag is WidgetStyle ws ? ws == _settings.WidgetStyle : (int)item.Tag! == _settings.WidgetTransparency;
        foreach (var item in _intervalMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = (int)item.Tag! == _settings.PollSeconds;
        string interval = Settings.PollOptions.FirstOrDefault(o => o.Seconds == _settings.PollSeconds).Label
            ?? $"{_settings.PollSeconds} s";
        _intervalMenu.Text = $"Odświeżaj co: {interval}";
    }

    private void SaveAndRefreshMenu()
    {
        _settings.Save();
        RefreshMenuState();
    }

    /// <summary>Lewy klik otwiera to samo menu co prawy (jak większość aplikacji w zasobniku Windows 11).</summary>
    private void ShowMenu(NotifyIcon icon)
    {
        var method = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method is not null)
            method.Invoke(icon, null);
        else
            _menu.Show(Cursor.Position);
    }

    // ───────────────────────────── Ikony / widget ─────────────────────────────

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

    /// <summary>Zmiana wyglądu widgetu – pokazuje go, żeby od razu było widać efekt.</summary>
    private void ApplyWidgetLook()
    {
        if (_widget is not { Visible: true })
            ShowWidget(true);
        _widget!.ApplySettings();
        SaveAndRefreshMenu();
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

    // ───────────────────────────── Odczyty ─────────────────────────────

    /// <summary>
    /// Następny odczyt po wybranym interwale. Gdy któreś urządzenie nie odpowiada (wyłączone), ponawiamy
    /// szybciej, ale coraz rzadziej: 15 s, 30 s, 1 min, 2 min… aż do zwykłego interwału.
    /// </summary>
    private void ScheduleNext()
    {
        int secs = Math.Clamp(_settings.PollSeconds, 10, 3600);
        if (_failStreak > 0)
            secs = Math.Min(secs, 15 << Math.Min(_failStreak - 1, 8));
        _timer.Stop();
        _timer.Interval = secs * 1000;
        _timer.Start();
    }

    private void PollAsync(bool force = false)
    {
        if (Interlocked.Exchange(ref _polling, 1) == 1)
            return;
        if (force)
            _failStreak = 0;
        RefreshMenuState();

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
                _lastPoll = DateTime.Now;
                if (!t.IsFaulted)
                    ApplyResults(t.Result);
                ScheduleNext();
                UpdateUi();
                RefreshMenuState();
            }, null);
        }, TaskScheduler.Default);
    }

    private void ApplyResults(List<(DeviceSlot Slot, BatteryReading Reading)> results)
    {
        bool changed = false;
        foreach (var (slot, reading) in results)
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

        // Szybsze ponawianie tylko gdy odbiornik jest, ale urządzenie nie odpowiada.
        _failStreak = results.Any(r => r.Reading.State == DeviceState.Offline) ? _failStreak + 1 : 0;
        if (changed)
            _settings.Save();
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

    /// <summary>Odświeża ikony (tylko gdy coś się zmieniło), dymki i widget.</summary>
    private void UpdateUi()
    {
        bool light = Theme.LightTaskbar;
        int size = TrayIconRenderer.IconSize;
        foreach (var (slot, icon) in _icons)
        {
            var r = slot.Reading;
            string key = $"{r.State}|{r.Percent}|{r.Charging}|{slot.LastKnownPercent}|{light}|{_settings.IconStyle}|{size}";
            if (!_iconKeys.TryGetValue(slot, out var oldKey) || oldKey != key)
            {
                var old = icon.Icon;
                icon.Icon = TrayIconRenderer.Render(slot.Provider.Kind, r, slot.LastKnownPercent, light, _settings.IconStyle);
                old?.Dispose();
                _iconKeys[slot] = key;
            }

            // Dymek zaczyna się od rodzaju urządzenia – od razu wiadomo, która ikona jest która.
            string tip = $"{slot.KindLabel}: {slot.StatusText}\n{slot.Name}";
            icon.Text = tip.Length > 127 ? tip[..127] : tip;
        }
        _widget?.DataChanged();
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            _ui.Post(_ =>
            {
                _widget?.ApplyTheme();
                ApplyMenuTheme();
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
