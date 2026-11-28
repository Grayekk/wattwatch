using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;
using WattWatch.Devices;
using WattWatch.UI;

namespace WattWatch;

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
    private ToolStripMenuItem _styleMenu = null!, _intervalMenu = null!, _widgetMenu = null!, _languageMenu = null!;
    private ToggleMenuItem _lockItem = null!;
    private readonly List<Action> _texts = new();
    private readonly List<(ToolStripMenuItem Item, string Glyph)> _glyphItems = new();

    public TrayApp()
    {
        L.Set(_settings.Language);
        Autostart.RepairPath();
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
        // Wylogowanie / wyłączenie Windows: zapisz wszystko (m.in. położenie widgetu).
        SystemEvents.SessionEnding += OnSessionEnding;

        _timer.Tick += (_, _) => PollAsync();
        ScheduleNext();
        PollAsync();

        if (!_settings.FirstRunHintShown)
        {
            _settings.FirstRunHintShown = true;
            _settings.Save();
            _icons.Values.First(i => i.Visible).ShowBalloonTip(15000, L.FirstRunTitle, L.FirstRunBody, ToolTipIcon.Info);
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
        Bind(_header, () => L.AppName);
        foreach (var slot in _slots)
            _cards.Add(new DeviceCardItem(slot, () => _palette, (_, _) => PollAsync(force: true)));

        var refresh = GlyphItem(() => L.RefreshNow, Glyphs.Refresh, (_, _) => PollAsync(force: true));

        _widgetItem = Toggle(() => L.ShowWidget, Glyphs.Widget, (_, _) => ToggleWidget());

        // Widget: styl, przezroczystość, położenie (menu zostaje otwarte – podgląd na żywo)
        _widgetMenu = GlyphItem(() => L.WidgetLook, Glyphs.Palette, null);
        foreach (var style in new[] { WidgetStyle.Full, WidgetStyle.Minimal })
        {
            var item = Roomy(new RadioMenuItem("", style, (_, _) =>
            {
                _settings.WidgetStyle = style;
                ApplyWidgetLook();
            }));
            Bind(item, () => style == WidgetStyle.Full ? L.WidgetFull : L.WidgetMinimal);
            _widgetMenu.DropDownItems.Add(item);
        }
        _widgetMenu.DropDownItems.Add(new ToolStripSeparator());
        foreach (int t in Settings.TransparencyOptions)
        {
            var item = Roomy(new RadioMenuItem("", t, (_, _) =>
            {
                _settings.WidgetTransparency = t;
                ApplyWidgetLook();
            }));
            Bind(item, () => L.Transparency(t));
            _widgetMenu.DropDownItems.Add(item);
        }
        _widgetMenu.DropDownItems.Add(new ToolStripSeparator());
        _topMostItem = SubToggle(() => L.AlwaysOnTop, (_, _) =>
        {
            _settings.WidgetTopMost = !_settings.WidgetTopMost;
            _widget?.ApplySettings();
            SaveAndRefreshMenu();
        });
        _lockItem = SubToggle(() => L.LockPosition, (_, _) =>
        {
            _settings.WidgetLocked = !_settings.WidgetLocked;
            _widget?.ApplySettings();
            SaveAndRefreshMenu();
        });
        var resetPos = Roomy(new ToolStripMenuItem("", null, (_, _) =>
        {
            if (_widget is not { Visible: true })
                ShowWidget(true);
            _widget!.ResetPosition();
        }));
        Bind(resetPos, () => L.ResetPosition);
        _widgetMenu.DropDownItems.AddRange([_topMostItem, _lockItem, new ToolStripSeparator(), resetPos]);

        // Ikony na pasku: style z podglądem + które ikony pokazywać
        _styleMenu = GlyphItem(() => L.TrayIcons, Glyphs.Battery, null);
        foreach (var style in new[] { TrayIconStyle.Percent, TrayIconStyle.Symbol })
        {
            var item = Roomy(new RadioMenuItem("", style, (_, _) =>
            {
                _settings.IconStyle = style;
                _iconKeys.Clear();
                UpdateUi();
                SaveAndRefreshMenu();
            }));
            Bind(item, () => style == TrayIconStyle.Percent ? L.StylePercent : L.StyleSymbol);
            _styleMenu.DropDownItems.Add(item);
        }
        _styleMenu.DropDownItems.Add(new ToolStripSeparator());
        _mouseIconItem = Toggle(() => L.ShowMouseIcon, Glyphs.Mouse, (_, _) => ToggleIcon(mouse: true));
        _headsetIconItem = Toggle(() => L.ShowHeadsetIcon, Glyphs.Headset, (_, _) => ToggleIcon(mouse: false));
        _styleMenu.DropDownItems.Add(_mouseIconItem);
        _styleMenu.DropDownItems.Add(_headsetIconItem);
        _styleMenu.DropDownItems.Add(new ToolStripSeparator());
        _styleMenu.DropDownItems.Add(GlyphItem(() => L.PinIcons, Glyphs.Pin, (_, _) => OpenUrl("ms-settings:taskbar")));

        _intervalMenu = GlyphItem(() => L.RefreshEvery(L.Interval(_settings.PollSeconds)), Glyphs.Clock, null);
        foreach (int secs in Settings.PollOptions)
        {
            var item = Roomy(new RadioMenuItem("", secs, (_, _) =>
            {
                _settings.PollSeconds = secs;
                ScheduleNext();
                SaveAndRefreshMenu();
            }));
            Bind(item, () => L.Interval(secs));
            _intervalMenu.DropDownItems.Add(item);
        }

        _notifyItem = Toggle(() => L.LowBatteryNotifications, Glyphs.Bell, (_, _) =>
        {
            _settings.LowBatteryNotifications = !_settings.LowBatteryNotifications;
            SaveAndRefreshMenu();
        });
        _autostartItem = Toggle(() => L.StartWithWindows, Glyphs.Power, (_, _) =>
        {
            try { Autostart.Set(!Autostart.IsEnabled); }
            catch (Exception ex) { Log.Write($"Autostart: {ex.Message}"); }
            RefreshMenuState();
        });

        _languageMenu = GlyphItem(() => L.Language, Glyphs.Globe, null);
        foreach (var lang in new[] { AppLanguage.Auto, AppLanguage.Polish, AppLanguage.English })
        {
            var item = Roomy(new RadioMenuItem("", lang, (_, _) =>
            {
                _settings.Language = lang;
                L.Set(lang);
                ApplyTexts();
                UpdateUi();
                SaveAndRefreshMenu();
            }));
            Bind(item, () => lang switch { AppLanguage.Polish => "Polski", AppLanguage.English => "English", _ => L.LanguageAuto });
            _languageMenu.DropDownItems.Add(item);
        }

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
            _languageMenu,
            new ToolStripSeparator(),
            GlyphItem(() => L.OpenDataFolder, Glyphs.Folder, (_, _) => OpenUrl(AppPaths.DataDir)),
            GlyphItem(() => L.Exit, Glyphs.Close, (_, _) => ExitThread()),
        ]);

        // Wybór opcji nie zamyka menu – od razu widać zmianę. Zamykają tylko akcje, które coś otwierają
        // (folder, ustawienia Windows, wyjście). Menu znika samo, gdy kursor z niego zjedzie (HoverWatch).
        bool KeepOpen(ToolStripItem? i) => i is ToggleMenuItem or RadioMenuItem or DeviceCardItem || i == refresh;
        _menu.ItemClicked += (_, e) => _lastClicked = e.ClickedItem;
        _menu.Closing += (_, e) =>
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && KeepOpen(_lastClicked))
                e.Cancel = true;
            _lastClicked = null;
        };
        foreach (var sub in Submenus)
        {
            sub.DropDown.ItemClicked += (_, e) => _lastClicked = e.ClickedItem;
            sub.DropDown.Closing += (_, e) =>
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && KeepOpen(_lastClicked))
                    e.Cancel = true;
            };
            HookWindowStyle(sub.DropDown);
        }

        _menu.Opening += (_, _) => RefreshMenuState();
        _menu.Opened += (_, _) => StartHoverWatch();
        _menu.Closed += (_, _) => _hoverTimer.Stop();
        _hoverTimer.Interval = 100;
        _hoverTimer.Tick += (_, _) => HoverWatchTick();
        _menu.LayoutCompleted += (_, _) => FixLayout();
        HookWindowStyle(_menu);
        ApplyTexts();
        ApplyMenuTheme();
    }

    // ── Zamykanie menu po zjechaniu kursorem ──
    private readonly System.Windows.Forms.Timer _hoverTimer = new();
    private bool _menuEntered;
    private long _outsideSince;
    private const int LeaveCloseDelayMs = 450;

    private void StartHoverWatch()
    {
        _menuEntered = false;
        _outsideSince = 0;
        _hoverTimer.Start();
    }

    /// <summary>
    /// Gdy kursor raz wjechał na menu (lub podmenu), a potem z niego zjechał na dłużej niż
    /// <see cref="LeaveCloseDelayMs"/>, menu się zamyka. Zanim kursor wjedzie (np. tuż po kliknięciu
    /// ikony w zasobniku), menu zachowuje się normalnie – zamyka je klik obok.
    /// </summary>
    private void HoverWatchTick()
    {
        if (!_menu.Visible)
        {
            _hoverTimer.Stop();
            return;
        }
        var pos = Cursor.Position;
        int margin = (int)(8 * _menu.DeviceDpi / 96f);
        bool inside = new[] { (ToolStripDropDown)_menu }
            .Concat(Submenus.Select(m => m.DropDown).Where(d => d.Visible))
            .Any(d => Rectangle.Inflate(d.Bounds, margin, margin).Contains(pos));

        if (inside)
        {
            _menuEntered = true;
            _outsideSince = 0;
        }
        else if (_menuEntered)
        {
            if (_outsideSince == 0)
                _outsideSince = Environment.TickCount64;
            else if (Environment.TickCount64 - _outsideSince >= LeaveCloseDelayMs)
                _menu.Close(ToolStripDropDownCloseReason.CloseCalled);
        }
    }

    private IEnumerable<ToolStripMenuItem> Submenus => [_styleMenu, _intervalMenu, _widgetMenu, _languageMenu];

    /// <summary>Zapamiętuje, skąd element bierze tekst – przy zmianie języka wystarczy <see cref="ApplyTexts"/>.</summary>
    private void Bind(ToolStripItem item, Func<string> text)
    {
        item.Text = text();
        _texts.Add(() => item.Text = text());
    }

    private void ApplyTexts()
    {
        foreach (var apply in _texts)
            apply();
        _cardWidth = 0;
        foreach (var it in _menu.Items.OfType<ToolStripItem>().Where(i => i is HeaderItem or DeviceCardItem))
            it.AutoSize = true;
        foreach (var card in _cards)
            card.Refresh();
        _widget?.DataChanged();
    }

    private ToggleMenuItem SubToggle(Func<string> text, EventHandler onClick)
    {
        var item = Roomy(new ToggleMenuItem("", "", () => _palette, onClick));
        Bind(item, text);
        return item;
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

    private ToolStripMenuItem GlyphItem(Func<string> text, string glyph, EventHandler? onClick)
    {
        var item = Roomy(onClick is null ? new ToolStripMenuItem("") : new ToolStripMenuItem("", null, onClick));
        Bind(item, text);
        _glyphItems.Add((item, glyph));
        return item;
    }

    private ToggleMenuItem Toggle(Func<string> text, string glyph, EventHandler onClick)
    {
        var item = Roomy(new ToggleMenuItem("", glyph, () => _palette, onClick));
        Bind(item, text);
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

        foreach (var strip in new ToolStrip[] { _menu }.Concat(Submenus.Select(m => (ToolStrip)m.DropDown)))
        {
            strip.BackColor = _palette.Background;
            strip.ForeColor = _palette.Text;
            strip.ImageScalingSize = scaling;
            if (strip is ToolStripDropDownMenu dm && strip != _menu)
            {
                // Podmenu: znacznik ✓; style ikon dodatkowo z podglądem ikony.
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
        _header.RightText = _polling == 1 ? L.Refreshing : _lastPoll is DateTime t ? L.ReadAt(t) : "";
        _header.Invalidate();
        foreach (var card in _cards)
            card.Refresh();

        _widgetItem.On = _widget is { Visible: true };
        _topMostItem.On = _settings.WidgetTopMost;
        _mouseIconItem.On = _settings.ShowMouseIcon;
        _headsetIconItem.On = _settings.ShowHeadsetIcon;
        _notifyItem.On = _settings.LowBatteryNotifications;
        _autostartItem.On = Autostart.IsEnabled;
        _lockItem.On = _settings.WidgetLocked;
        foreach (var item in _languageMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = (AppLanguage)item.Tag! == _settings.Language;

        foreach (var item in _styleMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = (TrayIconStyle)item.Tag! == _settings.IconStyle;
        foreach (var item in _widgetMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = item.Tag is WidgetStyle ws ? ws == _settings.WidgetStyle : (int)item.Tag! == _settings.WidgetTransparency;
        foreach (var item in _intervalMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = (int)item.Tag! == _settings.PollSeconds;
        _intervalMenu.Text = L.RefreshEvery(L.Interval(_settings.PollSeconds));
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
            icon.ShowBalloonTip(8000, L.LowBatteryTitle, L.LowBatteryBody(slot.Name, p), ToolTipIcon.Warning);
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

    private void OnSessionEnding(object? sender, SessionEndingEventArgs e) => _settings.Save();

    protected override void ExitThreadCore()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemEvents.SessionEnding -= OnSessionEnding;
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
