using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;
using WattWatch.Devices;
using WattWatch.UI;

namespace WattWatch;

public sealed class TrayApp : ApplicationContext
{
    private readonly Settings _settings = Settings.Load();
    private readonly LogitechSource _logitech = new();
    private readonly List<IDeviceSource> _sources;
    /// <summary>Wszystkie znane urządzenia (także te teraz wyłączone), klucz = stały identyfikator.</summary>
    private readonly Dictionary<string, DeviceSlot> _slots = new();
    private readonly Dictionary<string, NotifyIcon> _icons = new();
    private readonly Dictionary<string, string> _iconKeys = new();
    /// <summary>Ikona WattWatch, gdy żadne urządzenie nie jest pokazane – inaczej nie byłoby jak otworzyć menu.</summary>
    private NotifyIcon? _appIcon;
    private bool _firstPollDone;
    private long _keepOpenUntil;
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
    private DeviceWatcher? _watcher;

    // ── aktualizacje ──
    private readonly System.Windows.Forms.Timer _updateTimer = new();
    private UpdateBannerItem _banner = null!;
    private ToggleMenuItem _updatesItem = null!;
    private Updater.Release? _available;
    private bool _installing;
    private readonly System.Windows.Forms.Timer _quickTimer = new();
    private long _absentSince;

    private HeaderItem _header = null!;
    private ToggleMenuItem _widgetItem = null!, _topMostItem = null!, _autostartItem = null!, _animationsItem = null!;
    private ToggleMenuItem _lowItem = null!, _chargedItem = null!;
    private ToolStripMenuItem _notifyMenu = null!;
    private ToolStripMenuItem _colorMenu = null!;
    private ToolStripMenuItem _customMenu = null!, _frameColorMenu = null!;
    private ToggleMenuItem _statusItem = null!, _barsItem = null!, _percentBelowItem = null!, _separatorsItem = null!;
    /// <summary>Podmenu wyboru w „Widget – ramka, tło i rozmiar” i odświeżanie ich stanu.</summary>
    private readonly List<ToolStripMenuItem> _choiceMenus = [];
    private readonly List<Action> _choiceRefresh = [];
    private ToolStripMenuItem _styleMenu = null!, _intervalMenu = null!, _widgetMenu = null!, _languageMenu = null!, _devicesMenu = null!;
    private readonly List<ToolStripItem> _cardItems = new();
    private string _cardsKey = "";
    private ToggleMenuItem _lockItem = null!, _hideOnHoverItem = null!;
    private readonly List<Action> _texts = new();
    private readonly List<(ToolStripMenuItem Item, string Glyph)> _glyphItems = new();

    /// <param name="updateNow">„WattWatch.exe --update”: sprawdź i od razu zainstaluj nową wersję.</param>
    public TrayApp(bool updateNow = false)
    {
        Theme.Accent = _settings.Accent;
        Anim.Enabled = _settings.Animations;
        _sources = [_logitech, new RazerSource(), new RazerHeadsetSource(), new HyperXSource(), new MchoseSource(),
                    new SteelSeriesSource(), new CorsairSource(), new PlayStationSource(), new SwitchSource(), new EightBitDoSource(),
                    new XInputSource(), new BluetoothSource()];
        L.Set(_settings.Language);
        Autostart.RepairPath();
        _invoker.CreateControl();
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        foreach (var (id, known) in _settings.Devices)
            _slots[id] = new DeviceSlot(id, known);

        BuildMenu();
        // Ikona WattWatch tworzona ZAWSZE jako pierwsza: Windows rozpoznaje ikony zasobnika po numerze
        // w programie (1, 2, 3…), więc dzięki temu to zawsze ten sam wpis w „Inne ikony na pasku zadań”
        // (przypięcie obok zegara nie ginie, a lista nie zapełnia się kopiami WattWatch).
        _appIcon = NewIcon();
        UpdateUi();

        if (_settings.ShowWidget)
            ShowWidget(true);

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        // Wylogowanie / wyłączenie Windows: zapisz wszystko (m.in. położenie widgetu).
        SystemEvents.SessionEnding += OnSessionEnding;

        _timer.Tick += (_, _) => PollAsync();
        ScheduleNext();
        PollAsync();

        // Wpięcie / odpięcie urządzenia, Bluetooth, wybudzenie ze snu → odczyt od razu, nie przy następnym terminie.
        _watcher = new DeviceWatcher(() => PollAsync(force: true));
        _quickTimer.Tick += (_, _) => QuickCheck();

        _updateTimer.Interval = 20_000;
        _updateTimer.Tick += (_, _) =>
        {
            _updateTimer.Interval = 6 * 3600_000;
            _ = CheckForUpdatesAsync();
        };
        if (_settings.CheckUpdates)
            _updateTimer.Start();
        if (updateNow)
            _ = UpdateNowAsync();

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
        _banner = Roomy(new UpdateBannerItem(() => _palette));
        _banner.Click += (_, _) => _ = InstallUpdateAsync();

        var refresh = _refreshItem = GlyphItem(() => L.RefreshNow, Glyphs.Refresh, (_, _) => PollAsync(force: true));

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
        foreach (var orientation in new[] { WidgetOrientation.Vertical, WidgetOrientation.Horizontal })
        {
            var item = Roomy(new RadioMenuItem("", orientation, (_, _) =>
            {
                _settings.WidgetOrientation = orientation;
                ApplyWidgetLook();
            }));
            Bind(item, () => orientation == WidgetOrientation.Vertical ? L.WidgetVertical : L.WidgetHorizontal);
            _widgetMenu.DropDownItems.Add(item);
        }
        _percentBelowItem = SubToggle(() => L.WidgetPercentBelow, (_, _) =>
        {
            _settings.WidgetPercentBelow = !_settings.WidgetPercentBelow;
            ApplyWidgetLook();
        });
        _widgetMenu.DropDownItems.Add(_percentBelowItem);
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
        _hideOnHoverItem = SubToggle(() => L.HideOnHover, (_, _) =>
        {
            _settings.WidgetHideOnHover = !_settings.WidgetHideOnHover;
            _widget?.ApplySettings();
            SaveAndRefreshMenu();
        });
        var resetPos = Roomy(new ToolStripMenuItem("", null, (_, _) =>
        {
            if (_widget is not { IsOpen: true })
                ShowWidget(true);
            _widget!.ResetPosition();
        }));
        Bind(resetPos, () => L.ResetPosition);
        _widgetMenu.DropDownItems.AddRange([_topMostItem, _lockItem, _hideOnHoverItem, new ToolStripSeparator(), resetPos]);

        // Widget pod siebie: ramka, rogi, tło, rozmiar, zawartość (podgląd na żywo)
        _customMenu = GlyphItem(() => L.WidgetCustomize, Glyphs.Edit, null);
        _frameColorMenu = WidgetChoice(() => L.WidgetFrameColorTitle, Enum.GetValues<WidgetFrameColor>(), L.FrameColorName,
            () => _settings.WidgetFrameColor, v =>
            {
                _settings.WidgetFrameColor = v;
                if (_settings.WidgetFrame == WidgetFrame.None)
                    _settings.WidgetFrame = WidgetFrame.Thin; // wybór koloru bez ramki nic by nie zmienił
            });
        _statusItem = SubToggle(() => L.WidgetShowStatus, (_, _) =>
        {
            _settings.WidgetShowStatus = !_settings.WidgetShowStatus;
            ApplyWidgetLook();
        });
        _barsItem = SubToggle(() => L.WidgetShowBars, (_, _) =>
        {
            _settings.WidgetShowBars = !_settings.WidgetShowBars;
            ApplyWidgetLook();
        });
        _separatorsItem = SubToggle(() => L.WidgetSeparators, (_, _) =>
        {
            _settings.WidgetSeparators = !_settings.WidgetSeparators;
            ApplyWidgetLook();
        });
        var resetLook = Roomy(new ToolStripMenuItem("", null, (_, _) =>
        {
            _settings.ResetWidgetLook();
            ApplyWidgetLook();
        }));
        Bind(resetLook, () => L.WidgetResetLook);
        _customMenu.DropDownItems.AddRange(
        [
            WidgetChoice(() => L.WidgetFrameTitle, Enum.GetValues<WidgetFrame>(), L.FrameName,
                () => _settings.WidgetFrame, v => _settings.WidgetFrame = v),
            _frameColorMenu,
            WidgetChoice(() => L.WidgetCornersTitle, Enum.GetValues<WidgetCorners>(), L.CornersName,
                () => _settings.WidgetCorners, v => _settings.WidgetCorners = v),
            WidgetChoice(() => L.WidgetBackgroundTitle, Enum.GetValues<WidgetBackground>(), L.BackgroundName,
                () => _settings.WidgetBackground, v =>
                {
                    if (v == WidgetBackground.None && _settings.WidgetBackground != v)
                        _settings.WidgetFrame = WidgetFrame.None; // „brak” = naprawdę nic; ramkę można potem włączyć
                    _settings.WidgetBackground = v;
                }),
            WidgetChoice(() => L.WidgetSizeTitle, Settings.WidgetScaleOptions, v => $"{v}%",
                () => _settings.WidgetScale, v => _settings.WidgetScale = v),
            new ToolStripSeparator(), _separatorsItem, _statusItem, _barsItem, new ToolStripSeparator(), resetLook,
        ]);

        // Ikony na pasku: jedna zbiorcza albo osobne + styl (z podglądem)
        _styleMenu = GlyphItem(() => L.TrayIcons, Glyphs.Battery, null);
        foreach (var mode in new[] { TrayMode.LogoOnly, TrayMode.Single, TrayMode.PerDevice })
        {
            var item = Roomy(new RadioMenuItem("", mode, (_, _) =>
            {
                _settings.TrayMode = mode;
                UpdateUi();
                SaveAndRefreshMenu();
            }));
            Bind(item, () => mode switch
            {
                TrayMode.Single => L.TrayModeSingle,
                TrayMode.PerDevice => L.TrayModePerDevice,
                _ => L.TrayModeLogo,
            });
            _styleMenu.DropDownItems.Add(item);
        }
        _styleMenu.DropDownItems.Add(new ToolStripSeparator());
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
        _styleMenu.DropDownItems.Add(GlyphItem(() => L.PinIcons, Glyphs.Pin, (_, _) => OpenUrl("ms-settings:taskbar")));

        // Kolor aplikacji: kolory tęczy + biały – zmiana od razu (menu zostaje otwarte)
        _colorMenu = GlyphItem(() => L.AppColor, "", null);
        foreach (var c in Enum.GetValues<AccentColor>())
        {
            var item = Roomy(new RadioMenuItem("", c, (_, _) =>
            {
                _settings.Accent = c;
                Theme.Accent = c;
                ApplyColor();
            }));
            Bind(item, () => L.ColorName(c));
            _colorMenu.DropDownItems.Add(item);
        }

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

        // Powiadomienia: niski poziom (próg) i „naładowano” (do ilu %)
        _notifyMenu = GlyphItem(() => L.Notifications, Glyphs.Bell, null);
        _lowItem = SubToggle(() => L.NotifyLow, (_, _) =>
        {
            _settings.LowBatteryNotifications = !_settings.LowBatteryNotifications;
            SaveAndRefreshMenu();
        });
        _notifyMenu.DropDownItems.Add(_lowItem);
        foreach (int t in Settings.LowThresholdOptions)
        {
            var item = Roomy(new RadioMenuItem("", $"low:{t}", (_, _) =>
            {
                _settings.LowBatteryThreshold = t;
                foreach (var slot in _slots.Values)
                    slot.LowBatteryNotified = false;
                SaveAndRefreshMenu();
            }));
            Bind(item, () => L.LowAt(t));
            _notifyMenu.DropDownItems.Add(item);
        }
        _notifyMenu.DropDownItems.Add(new ToolStripSeparator());
        _chargedItem = SubToggle(() => L.NotifyCharged, (_, _) =>
        {
            _settings.ChargedNotifications = !_settings.ChargedNotifications;
            SaveAndRefreshMenu();
        });
        _notifyMenu.DropDownItems.Add(_chargedItem);
        foreach (int t in Settings.ChargedTargetOptions)
        {
            var item = Roomy(new RadioMenuItem("", $"full:{t}", (_, _) =>
            {
                _settings.ChargedTarget = t;
                foreach (var slot in _slots.Values)
                    slot.ChargedNotified = false;
                SaveAndRefreshMenu();
            }));
            Bind(item, () => L.ChargedAt(t));
            _notifyMenu.DropDownItems.Add(item);
        }
        _updatesItem = Toggle(() => L.CheckUpdates, Glyphs.Refresh, (_, _) =>
        {
            _settings.CheckUpdates = !_settings.CheckUpdates;
            if (_settings.CheckUpdates)
                _ = CheckForUpdatesAsync();
            else
            {
                _updateTimer.Stop();
                ShowBanner(null);
            }
            SaveAndRefreshMenu();
        });
        _autostartItem = Toggle(() => L.StartWithWindows, Glyphs.Power, (_, _) =>
        {
            try { Autostart.Set(!Autostart.IsEnabled); }
            catch (Exception ex) { Log.Write($"Autostart: {ex.Message}"); }
            RefreshMenuState();
        });

        // Niezależne od „Efektów animacji” Windows – aplikacja rysuje animacje sama.
        _animationsItem = Toggle(() => L.Animations, Glyphs.Play, (_, _) =>
        {
            _settings.Animations = !_settings.Animations;
            Anim.Enabled = true; // sam przełącznik jeszcze płynnie zmienia położenie
            SaveAndRefreshMenu();
            Anim.Enabled = _settings.Animations;
        });

        // Urządzenia: które pokazywać (lista budowana przy każdym otwarciu)
        _devicesMenu = GlyphItem(() => L.Devices, Glyphs.Devices, null);
        _devicesMenu.DropDown.Opening += (_, _) => RebuildDevicesMenu();
        _devicesMenu.DropDownItems.Add(new ToolStripMenuItem("…")); // żeby była strzałka podmenu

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
        _menu.Items.AddRange(
        [
            new ToolStripSeparator(),
            refresh,
            _devicesMenu,
            new ToolStripSeparator(),
            _widgetItem,
            _widgetMenu,
            _customMenu,
            _styleMenu,
            _colorMenu,
            _intervalMenu,
            _notifyMenu,
            _animationsItem,
            _autostartItem,
            _updatesItem,
            _languageMenu,
            new ToolStripSeparator(),
            GlyphItem(() => L.OpenDataFolder, Glyphs.Folder, (_, _) => OpenUrl(AppPaths.DataDir)),
            GlyphItem(() => L.Exit, Glyphs.Close, (_, _) => ExitThread()),
        ]);

        // Wybór opcji nie zamyka menu – od razu widać zmianę. Zamykają tylko akcje, które coś otwierają
        // (folder, ustawienia Windows, wyjście). Menu znika samo, gdy kursor z niego zjedzie (HoverWatch).
        _menu.ItemClicked += (_, e) => Clicked(e);
        _menu.Closing += (_, e) =>
        {
            if (MustStayOpen(e))
                e.Cancel = true;
            _lastClicked = null;
        };
        foreach (var sub in Submenus)
        {
            HookSubmenu(sub.DropDown);
            // Podmenu zawsze w lewo: menu stoi przy prawej krawędzi ekranu (obok zegara), więc w prawo
            // Windows wysuwał je na sąsiedni monitor albo poza widok.
            sub.DropDownDirection = ToolStripDropDownDirection.Left;
        }

        _menu.Opening += (_, _) =>
        {
            RefreshMenuState();
        };
        _menu.Opened += (_, _) =>
        {
            StartHoverWatch();
            foreach (var card in _cardItems.OfType<DeviceCardItem>())
                card.AnimateIn();   // paski baterii rosną do swojego poziomu
        };
        _menu.Closed += (_, _) => _hoverTimer.Stop();
        _hoverTimer.Interval = 100;
        _hoverTimer.Tick += (_, _) => HoverWatchTick();
        HookWindowStyle(_menu);
        ApplyTexts();
        ApplyMenuTheme();
    }

    private ToolStripItem? _refreshItem;

    private bool KeepOpen(ToolStripItem? i) => i is ToggleMenuItem or RadioMenuItem or DeviceCardItem or UpdateBannerItem || (i is not null && i == _refreshItem);

    private void Clicked(ToolStripItemClickedEventArgs e)
    {
        _lastClicked = e.ClickedItem;
        // Opcja może pokazać okno (widget) – Windows zamknąłby wtedy menu jako „utratę fokusu”.
        if (KeepOpen(e.ClickedItem))
            _keepOpenUntil = Environment.TickCount64 + 700;
    }

    private bool MustStayOpen(ToolStripDropDownClosingEventArgs e) =>
        (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && KeepOpen(_lastClicked))
        || (e.CloseReason == ToolStripDropDownCloseReason.AppFocusChange && Environment.TickCount64 < _keepOpenUntil);

    /// <summary>Podmenu (także zagnieżdżone): wygląd, niezamykanie po wyborze opcji.</summary>
    private void HookSubmenu(ToolStripDropDown dd)
    {
        dd.ItemClicked += (_, e) => Clicked(e);
        dd.Closing += (_, e) =>
        {
            if (MustStayOpen(e))
                e.Cancel = true;
        };
        HookWindowStyle(dd);
    }

    /// <summary>Wszystkie otwarte podmenu, na każdym poziomie zagnieżdżenia.</summary>
    private static IEnumerable<ToolStripDropDown> OpenDropDowns(ToolStrip strip)
    {
        foreach (var item in strip.Items.OfType<ToolStripDropDownItem>())
        {
            if (!item.HasDropDownItems || !item.DropDown.Visible)
                continue;
            yield return item.DropDown;
            foreach (var nested in OpenDropDowns(item.DropDown))
                yield return nested;
        }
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
            .Concat(OpenDropDowns(_menu))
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

    private IEnumerable<ToolStripMenuItem> Submenus => [_styleMenu, _intervalMenu, _widgetMenu, _languageMenu, _devicesMenu, _notifyMenu, _colorMenu, _customMenu, .. _choiceMenus];

    /// <summary>Nowy kolor aplikacji – menu, widget, ikony na pasku i logo przerysowane od razu.</summary>
    private void ApplyColor()
    {
        _appIconCache?.Dispose();
        _appIconCache = null;
        _appIconKey = "";
        _iconKeys.Clear();
        ApplyMenuTheme();
        foreach (var dd in new ToolStripDropDown[] { _menu }.Concat(Submenus.Select(m => m.DropDown)))
            dd.Invalidate(true);
        _widget?.ApplyTheme();
        UpdateUi();
        SaveAndRefreshMenu();
    }

    /// <summary>Urządzenia widoczne na pasku / w widgecie / na kartach menu – w stałej kolejności.</summary>
    private List<DeviceSlot> VisibleSlots => OrderedSlots
        .Where(s => !s.Known.Hidden && (s.Online || (!_settings.HideOffline && s.LastSeen is not null)))
        .ToList();

    /// <summary>Wszystkie urządzenia w kolejności użytkownika (Przesuń wyżej / niżej), potem rodzaj i nazwa.</summary>
    private List<DeviceSlot> OrderedSlots => _slots.Values
        .OrderBy(s => s.Known.Order).ThenBy(s => s.Kind).ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    /// <summary>Przesuwa urządzenie o jedną pozycję na liście (menu, widget, pasek).</summary>
    private void Move(DeviceSlot slot, int delta)
    {
        var list = OrderedSlots;
        int i = list.IndexOf(slot), j = i + delta;
        if (i < 0 || j < 0 || j >= list.Count)
            return;
        (list[i], list[j]) = (list[j], list[i]);
        for (int k = 0; k < list.Count; k++)
            list[k].Known.Order = k;
        _cardsKey = "";
        UpdateUi();
        _settings.Save();
    }

    /// <summary>Karty urządzeń pod nagłówkiem menu – przebudowywane, gdy zmienia się zestaw widocznych urządzeń.</summary>
    private void RebuildCards()
    {
        var visible = VisibleSlots;
        string key = string.Join("|", visible.Select(s => s.Id)) + $"#{_slots.Count}";
        if (key == _cardsKey)
        {
            foreach (var card in _cardItems.OfType<DeviceCardItem>())
                card.Refresh();
            return;
        }
        _cardsKey = key;

        _menu.SuspendLayout();
        foreach (var item in _cardItems)
        {
            _menu.Items.Remove(item);
            item.Dispose();
        }
        _cardItems.Clear();
        if (visible.Count == 0)
        {
            var empty = Roomy(new ToolStripMenuItem(_slots.Count == 0 ? L.NoDevicesYet : L.NoActiveDevices) { Enabled = false });
            _cardItems.Add(empty);
        }
        else
        {
            foreach (var slot in visible)
                _cardItems.Add(new DeviceCardItem(slot, () => _palette, (_, _) => PollAsync(force: true)));
        }
        int start = (_banner.Owner == _menu ? _menu.Items.IndexOf(_banner) : _menu.Items.IndexOf(_header)) + 1;
        for (int i = 0; i < _cardItems.Count; i++)
            _menu.Items.Insert(start + i, _cardItems[i]);
        foreach (var card in _cardItems.OfType<DeviceCardItem>())
            card.Refresh();
        _menu.ResumeLayout();
    }

    /// <summary>Podmenu „Urządzenia”: przełącznik pokazywania każdego znanego urządzenia + opcje.</summary>
    private void RebuildDevicesMenu()
    {
        var dd = _devicesMenu.DropDown;
        int px = (int)Math.Round(16 * _menu.DeviceDpi / 96.0);
        foreach (ToolStripItem old in dd.Items.Cast<ToolStripItem>().ToList())
            DisposeTree(old);
        dd.Items.Clear();

        var all = OrderedSlots;
        if (all.Count == 0)
        {
            dd.Items.Add(Roomy(new ToolStripMenuItem(L.NoDevicesYet) { Enabled = false }));
            dd.Items.Add(Roomy(new ToolStripMenuItem(L.SupportedHint) { Enabled = false }));
        }
        foreach (var slot in all)
            dd.Items.Add(DeviceSubmenu(slot, px));
        dd.Items.Add(new ToolStripSeparator());
        var hideOffline = Roomy(new ToggleMenuItem(L.HideOffline, "", () => _palette, (_, _) => { }));
        hideOffline.On = _settings.HideOffline;
        hideOffline.Click += (_, _) =>
        {
            _settings.HideOffline = !_settings.HideOffline;
            hideOffline.On = _settings.HideOffline;
            UpdateUi();
            _settings.Save();
        };
        dd.Items.Add(hideOffline);
        var forget = Roomy(new ToolStripMenuItem(L.ForgetOffline, null, (_, _) => ForgetOffline()) { Enabled = all.Any(s => !s.Online) });
        dd.Items.Add(forget);
        dd.Items.Add(new ToolStripSeparator());
        dd.Items.Add(Roomy(new ToolStripMenuItem(L.ReportDevices, null, (_, _) => ReportDevices())));
        if (dd is ToolStripDropDownMenu m)
        {
            m.ShowImageMargin = true;
            m.ShowCheckMargin = false;
        }
    }

    /// <summary>Zwalnia pozycję razem z podmenu i obrazkami (WinForms nie zwalnia obrazków sam).</summary>
    private static void DisposeTree(ToolStripItem item)
    {
        if (item is ToolStripDropDownItem { HasDropDownItems: true } dd)
            foreach (ToolStripItem child in dd.DropDownItems.Cast<ToolStripItem>().ToList())
                DisposeTree(child);
        var image = item.Image;
        item.Image = null;
        image?.Dispose();
        item.Dispose();
    }

    /// <summary>Podmenu jednego urządzenia: pokazuj / ukryj i wybór ikony (automatycznie lub ręcznie).</summary>
    private ToolStripMenuItem DeviceSubmenu(DeviceSlot slot, int px)
    {
        var color = slot.Online ? _palette.Secondary : _palette.Disabled;
        var item = Roomy(new ToolStripMenuItem($"{slot.Name}  ·  {(slot.Online ? slot.PercentText : L.Off)}")
        {
            Image = TrayIconRenderer.KindImage(slot.Kind, color, px),
            ImageScaling = ToolStripItemImageScaling.None,
        });
        item.DropDownDirection = ToolStripDropDownDirection.Left;
        var dd = (ToolStripDropDownMenu)item.DropDown;
        dd.Renderer = _menu.Renderer;
        dd.BackColor = _palette.Background;
        dd.Font = _menu.Font;
        dd.ImageScalingSize = new Size(px, px);
        dd.ShowImageMargin = true;
        dd.ShowCheckMargin = true;
        HookSubmenu(dd);

        var show = Roomy(new ToggleMenuItem(L.ShowDevice, "", () => _palette, (_, _) => { }));
        show.On = !slot.Known.Hidden;
        show.Click += (_, _) =>
        {
            slot.Known.Hidden = !slot.Known.Hidden;
            show.On = !slot.Known.Hidden;
            UpdateUi();
            _settings.Save();
        };
        item.DropDownItems.Add(show);
        item.DropDownItems.Add(Roomy(new ToolStripMenuItem(L.Rename, null, (_, _) => RenameDevice(slot))));
        var up = Roomy(new RadioMenuItem(L.MoveUp, "move", (_, _) => Move(slot, -1)));
        var down = Roomy(new RadioMenuItem(L.MoveDown, "move", (_, _) => Move(slot, +1)));
        item.DropDownItems.Add(up);
        item.DropDownItems.Add(down);
        item.DropDownItems.Add(new ToolStripSeparator());

        // własny próg niskiej baterii
        var lows = new List<RadioMenuItem>();
        foreach (int? t in new int?[] { null }.Concat(Settings.LowThresholdOptions.Select(x => (int?)x)))
        {
            var radio = Roomy(new RadioMenuItem(t is int v ? L.LowCustom(v) : L.LowDefault(_settings.LowBatteryThreshold), $"dl:{t}", (_, _) => { })
            {
                Checked = slot.Known.LowThreshold == t,
            });
            radio.Click += (_, _) =>
            {
                slot.Known.LowThreshold = t;
                slot.LowBatteryNotified = false;
                foreach (var r in lows)
                    r.Checked = r == radio;
                _settings.Save();
            };
            lows.Add(radio);
            item.DropDownItems.Add(radio);
        }
        item.DropDownItems.Add(new ToolStripSeparator());

        var kinds = new List<(DeviceKind? Kind, string Text, DeviceKind Shape)>
        {
            (null, L.IconAuto(L.KindName(slot.DetectedKind)), slot.DetectedKind),
        };
        foreach (var k in Enum.GetValues<DeviceKind>())
            kinds.Add((k, L.IconOf(L.KindName(k)), k));
        var radios = new List<RadioMenuItem>();
        foreach (var (kind, text, shape) in kinds)
        {
            var radio = Roomy(new RadioMenuItem(text, kind?.ToString() ?? "auto", (_, _) => { })
            {
                Image = TrayIconRenderer.KindImage(shape, _palette.Secondary, px),
                ImageScaling = ToolStripItemImageScaling.None,
                Checked = slot.Known.KindOverride == kind,
            });
            radio.Click += (_, _) =>
            {
                slot.Known.KindOverride = kind;
                foreach (var r in radios)
                    r.Checked = r == radio;
                item.Image?.Dispose();
                item.Image = TrayIconRenderer.KindImage(slot.Kind, color, px);
                _iconKeys.Remove(slot.Id);
                _cardsKey = "";
                UpdateUi();
                _settings.Save();
            };
            radios.Add(radio);
            item.DropDownItems.Add(radio);
        }
        return item;
    }

    /// <summary>Kopiuje do schowka opis urządzeń HID (bez numerów seryjnych / adresów) i otwiera zgłoszenie na GitHubie.</summary>
    private void ReportDevices()
    {
        try
        {
            Clipboard.SetText(DeviceInfoReport.Build(_slots.Values));
            (_icons.Values.FirstOrDefault(i => i.Visible) ?? _appIcon)?.ShowBalloonTip(8000, L.ReportCopiedTitle, L.ReportCopiedBody, ToolTipIcon.Info);
            OpenUrl("https://github.com/Grayekk/wattwatch/issues/new?title=Device%20support%3A%20");
        }
        catch (Exception ex)
        {
            Log.Write($"Raport urządzeń: {ex.Message}");
        }
    }

    /// <summary>Okno zmiany nazwy; pusta nazwa = przywrócenie oryginalnej.</summary>
    private void RenameDevice(DeviceSlot slot)
    {
        using var dlg = new RenameDialog(slot.Name, slot.DetectedName);
        if (dlg.ShowDialog() != DialogResult.OK)
            return;
        slot.Known.CustomName = string.IsNullOrWhiteSpace(dlg.Value) || dlg.Value == slot.DetectedName ? null : dlg.Value;
        _cardsKey = "";
        UpdateUi();
        _settings.Save();
    }

    // ───────────── Aktualizacje ─────────────

    private async Task CheckForUpdatesAsync()
    {
        if (!_settings.CheckUpdates || _installing)
            return;
        var release = await Updater.CheckAsync();
        if (release is not null && (_available is null || release.Version > _available.Version))
            Log.Write($"Aktualizacje: dostępna wersja {release.Version} (teraz {Updater.CurrentVersion})");
        if (!_installing)
            ShowBanner(release);
        if (_settings.CheckUpdates && !_updateTimer.Enabled)
            _updateTimer.Start();
    }

    /// <summary>Baner na górze menu (pod nagłówkiem) – albo jego usunięcie, gdy nie ma aktualizacji.</summary>
    private void ShowBanner(Updater.Release? release, string? text = null, int? progress = null)
    {
        _available = release;
        if (release is null)
        {
            if (_banner.Owner == _menu)
                _menu.Items.Remove(_banner);
            return;
        }
        _banner.Text = text ?? L.UpdateAvailable(release.Version.ToString());
        _banner.Progress = progress;
        _banner.Enabled = !_installing;
        if (_banner.Owner != _menu)
            _menu.Items.Insert(_menu.Items.IndexOf(_header) + 1, _banner);
        _banner.Invalidate();
    }

    private async Task UpdateNowAsync()
    {
        var release = await Updater.CheckAsync();
        if (release is null)
        {
            Log.Write($"--update: brak nowszej wersji niż {Updater.CurrentVersion}");
            return;
        }
        ShowBanner(release);
        await InstallUpdateAsync();
    }

    private async Task InstallUpdateAsync()
    {
        if (_available is not { } release || _installing)
            return;
        _installing = true;
        ShowBanner(release, L.UpdateDownloading(0), 0);
        try
        {
            var progress = new Progress<int>(pct => ShowBanner(release, L.UpdateDownloading(pct), pct));
            await Task.Run(() => Updater.InstallAsync(release, progress));
            ShowBanner(release, L.UpdateInstalling, 100);
            _settings.Save();
            ExitThread(); // nowa wersja już startuje i czeka na zamknięcie tej
        }
        catch (Exception ex)
        {
            Log.Write($"Aktualizacja nie powiodła się: {ex.Message}");
            _installing = false;
            ShowBanner(release, L.UpdateFailed);
        }
    }

    private void ForgetOffline()
    {
        foreach (var slot in _slots.Values.Where(s => !s.Online).ToList())
        {
            _slots.Remove(slot.Id);
            _settings.Devices.Remove(slot.Id);
            if (_icons.Remove(slot.Id, out var icon))
            {
                icon.Visible = false;
                icon.Dispose();
            }
            _iconKeys.Remove(slot.Id);
        }
        _settings.Save();
        UpdateUi();
    }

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
        if (_available is not null && !_installing)
            ShowBanner(_available);
        _cardsKey = "";
        RebuildCards();
        _menu.PerformLayout();
        _widget?.DataChanged();
    }

    /// <summary>Podmenu wyboru jednej z wartości wyglądu widgetu; bieżąca wartość jest w tytule („Ramka: Cienka”).</summary>
    private ToolStripMenuItem WidgetChoice<T>(Func<string> title, IEnumerable<T> values, Func<T, string> text, Func<T> get, Action<T> set)
        where T : notnull
    {
        var menu = Roomy(new ToolStripMenuItem(""));
        foreach (var v in values)
        {
            var item = Roomy(new RadioMenuItem("", v, (_, _) =>
            {
                set(v);
                ApplyWidgetLook();
            }));
            Bind(item, () => text(v));
            menu.DropDownItems.Add(item);
        }
        Bind(menu, () => $"{title()}: {text(get())}");
        _choiceMenus.Add(menu);
        _choiceRefresh.Add(() =>
        {
            menu.Text = $"{title()}: {text(get())}";
            foreach (var item in menu.DropDownItems.OfType<RadioMenuItem>())
                item.Checked = get().Equals(item.Tag);
        });
        return menu;
    }

    private ToggleMenuItem SubToggle(Func<string> text, EventHandler onClick)
    {
        var item = Roomy(new ToggleMenuItem("", "", () => _palette, onClick));
        Bind(item, text);
        return item;
    }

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
        dd.Opening += (_, _) =>
        {
            FluentMenu.ApplyWindowStyle(dd, _palette);
            if (Anim.Enabled)
                dd.Opacity = 0;   // płynne pojawienie się – start od przezroczystego
        };
        dd.Opened += (_, _) => SlideIn(dd);
        dd.Closed += (_, _) => Hover.Reset(dd);
    }

    /// <summary>Menu pojawia się i dojeżdża kilka pikseli: główne od paska zadań w górę, podmenu od strony menu.</summary>
    private void SlideIn(ToolStripDropDown dd)
    {
        bool main = dd == _menu;
        var target = dd.Location;
        var last = target;
        int distance = (int)Math.Round(8 * dd.DeviceDpi / 96f);
        Anim.Run(main ? 180 : 140, t =>
        {
            if (dd.IsDisposed || !dd.Visible)
                return;
            dd.Opacity = Math.Min(1, t * 1.25);
            if (dd.Location != last)
                return; // układ sam przesunął menu (np. doszło urządzenie) – nie walczymy z nim
            int offset = (int)Math.Round(distance * (1 - t));
            last = main ? new Point(target.X, target.Y + offset) : new Point(target.X + offset, target.Y);
            if (dd.Location != last)
                dd.Location = last;
        });
    }

    /// <summary>Kolory, glify i podglądy dopasowane do aktualnego motywu i DPI.</summary>
    private void ApplyMenuTheme()
    {
        _palette = MenuPalette.Current;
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
                dm.ShowImageMargin = strip == _styleMenu.DropDown || strip == _colorMenu.DropDown || strip == _frameColorMenu.DropDown;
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

        // Kropka w kolorze przy każdej opcji koloru (odcień na bieżące tło menu).
        foreach (var item in _colorMenu.DropDownItems.OfType<RadioMenuItem>().Concat(_frameColorMenu.DropDownItems.OfType<RadioMenuItem>()))
        {
            Color? color = item.Tag switch
            {
                AccentColor a => Theme.AccentFor(_palette.Light, a),
                WidgetFrameColor.Neutral => _palette.Border,
                WidgetFrameColor.App => _palette.Accent,
                WidgetFrameColor.Battery => null, // trzy kolory poziomu
                _ => Theme.AccentFor(_palette.Light, Enum.Parse<AccentColor>(item.Tag!.ToString()!)),
            };
            var old = item.Image;
            var dot = new Bitmap(px, px);
            using (var g = Graphics.FromImage(dot))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color[] parts = color is Color one ? [one] : [_palette.Level(100, false), _palette.Level(25, false), _palette.Level(5, false)];
                for (int i = 0; i < parts.Length; i++)
                {
                    using var b = new SolidBrush(parts[i]);
                    g.FillPie(b, px * 0.15f, px * 0.15f, px * 0.7f, px * 0.7f, -90 + i * 360f / parts.Length, 360f / parts.Length);
                }
                using var ring = new Pen(_palette.Border, 1);
                g.DrawEllipse(ring, px * 0.15f, px * 0.15f, px * 0.7f, px * 0.7f);
            }
            item.Image = dot;
            item.ImageScaling = ToolStripItemImageScaling.None;
            old?.Dispose();
        }

        // Podgląd każdego stylu ikony – tak, jak będzie wyglądał na pasku.
        foreach (var item in _styleMenu.DropDownItems.OfType<RadioMenuItem>().Where(i => i.Tag is TrayIconStyle))
        {
            var old = item.Image;
            item.Image = TrayIconRenderer.Draw(DeviceKind.Mouse, new BatteryReading(DeviceState.Online, 72),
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
        RebuildCards();

        _widgetItem.On = _widget is { IsOpen: true };
        _topMostItem.On = _settings.WidgetTopMost;
        _lowItem.On = _settings.LowBatteryNotifications;
        _chargedItem.On = _settings.ChargedNotifications;
        foreach (var item in _notifyMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = item.Tag is string tag && (tag == $"low:{_settings.LowBatteryThreshold}" || tag == $"full:{_settings.ChargedTarget}");
        _autostartItem.On = Autostart.IsEnabled;
        _animationsItem.On = _settings.Animations;
        _updatesItem.On = _settings.CheckUpdates;
        _lockItem.On = _settings.WidgetLocked;
        _hideOnHoverItem.On = _settings.WidgetHideOnHover;
        _statusItem.On = _settings.WidgetShowStatus;
        _barsItem.On = _settings.WidgetShowBars;
        _separatorsItem.On = _settings.WidgetSeparators;
        _percentBelowItem.On = _settings.WidgetPercentBelow;
        _percentBelowItem.Enabled = _settings.WidgetStyle == WidgetStyle.Minimal;
        _statusItem.Enabled = _barsItem.Enabled = _settings.WidgetStyle == WidgetStyle.Full; // w minimalnym ich nie ma
        foreach (var refresh in _choiceRefresh)
            refresh();
        foreach (var item in _languageMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = (AppLanguage)item.Tag! == _settings.Language;

        foreach (var item in _styleMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = item.Tag is TrayMode m ? m == _settings.TrayMode : (TrayIconStyle)item.Tag! == _settings.IconStyle;
        foreach (var item in _widgetMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = item.Tag switch
            {
                WidgetStyle ws => ws == _settings.WidgetStyle,
                WidgetOrientation wo => wo == _settings.WidgetOrientation,
                _ => (int)item.Tag! == _settings.WidgetTransparency,
            };
        foreach (var item in _intervalMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = (int)item.Tag! == _settings.PollSeconds;
        foreach (var item in _colorMenu.DropDownItems.OfType<RadioMenuItem>())
            item.Checked = (AccentColor)item.Tag! == _settings.Accent;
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

    private NotifyIcon NewIcon()
    {
        var icon = new NotifyIcon { ContextMenuStrip = _menu };
        icon.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowMenu(icon);
        };
        return icon;
    }

    /// <summary>Zmiana wyglądu widgetu – pokazuje go, żeby od razu było widać efekt.</summary>
    private void ApplyWidgetLook()
    {
        if (_widget is not { IsOpen: true })
            ShowWidget(true);
        _widget!.ApplySettings();
        SaveAndRefreshMenu();
    }

    /// <summary>Ctrl + kółko nad widgetem: następny / poprzedni rozmiar z listy.</summary>
    private void StepWidgetScale(int direction)
    {
        var options = Settings.WidgetScaleOptions;
        int next = direction > 0
            ? options.FirstOrDefault(o => o > _settings.WidgetScale, options[^1])
            : options.LastOrDefault(o => o < _settings.WidgetScale, options[0]);
        if (next == _settings.WidgetScale)
            return;
        _settings.WidgetScale = next;
        ApplyWidgetLook();
    }

    private void ToggleWidget() => ShowWidget(!(_widget is { IsOpen: true }));

    private void ShowWidget(bool show)
    {
        if (show)
        {
            if (_widget is null)
            {
                _widget = new WidgetForm(() => VisibleSlots, _settings, _menu);
                _widget.ScaleStep += StepWidgetScale;
            }
            _widget.FadeIn();
        }
        else
        {
            _widget?.FadeOut();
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
        try { RefreshMenuState(); }
        catch (Exception ex) { Log.Write($"Menu: {ex.Message}"); }

        Task.Run(() =>
        {
            // To samo urządzenie może przyjść z dwóch dróg (mysz: odbiornik + kabel) – wygrywa ta, która odpowiada.
            var merged = new Dictionary<string, DeviceReport>();
            foreach (var source in _sources)
            {
                try
                {
                    foreach (var r in source.Poll())
                        if (!merged.TryGetValue(r.Id, out var prev) || r.Reading.State > prev.Reading.State)
                            merged[r.Id] = r;
                }
                catch (Exception ex)
                {
                    Log.Write($"{source.GetType().Name}: {ex}");
                }
            }
            return merged.Values.ToList();
        }).ContinueWith(t =>
        {
            _ui.Post(_ =>
            {
                // Flaga „trwa odczyt” zdejmowana zawsze – inaczej jeden wyjątek zatrzymałby odczyty na stałe.
                Interlocked.Exchange(ref _polling, 0);
                try
                {
                    _lastPoll = DateTime.Now;
                    if (!t.IsFaulted)
                        ApplyResults(t.Result);
                    _firstPollDone = true;
                    UpdateUi();
                    RefreshMenuState();
                    ShowFirstRunHint();
                }
                catch (Exception ex)
                {
                    Log.Write($"Aktualizacja po odczycie: {ex}");
                }
                finally
                {
                    ScheduleNext();
                    UpdateQuickCheck();
                }
            }, null);
        }, TaskScheduler.Default);
    }

    private void ApplyResults(List<DeviceReport> reports)
    {
        bool changed = false;
        var seen = new HashSet<string>();
        foreach (var report in reports)
        {
            seen.Add(report.Id);
            if (!_slots.TryGetValue(report.Id, out var slot))
            {
                var known = new KnownDevice { Name = report.Name, Kind = report.Kind };
                _settings.Devices[report.Id] = known;
                _slots[report.Id] = slot = new DeviceSlot(report.Id, known);
                Log.Write($"Nowe urządzenie: {report.Name} ({report.Kind}, {report.Id})");
                changed = true;
            }
            var before = slot.Reading;
            slot.Update(report.Reading, report.Name, report.Kind);
            if (before.State != report.Reading.State || before.Percent != report.Reading.Percent || before.Charging != report.Reading.Charging)
            {
                changed = true;
                Log.Write($"{slot.Name}: {slot.StatusText}");
            }
            CheckLowBattery(slot);
        }
        foreach (var slot in _slots.Values.Where(s => !seen.Contains(s.Id) && s.Reading.State != DeviceState.NotFound))
        {
            slot.MarkNotFound();
            Log.Write($"{slot.Name}: {slot.StatusText}");
            changed = true;
        }

        // Szybsze ponawianie tylko gdy odbiornik jest, ale urządzenie nie odpowiada (np. uśpiona mysz).
        _failStreak = reports.Any(r => r.Reading.State == DeviceState.Offline && !r.Id.StartsWith("bt:")) ? _failStreak + 1 : 0;
        if (changed)
            _settings.Save();
    }

    /// <summary>
    /// Wyłączona mysz Logitech (odbiornik mówi „niepodłączona”) nie wywołuje zmiany urządzeń w Windows –
    /// odbiornik cały czas jest wpięty. Pytamy więc odbiornik co kilka sekund (odpowiada z pamięci, bez radia,
    /// więc nie zużywa baterii myszy), żeby wykryć włączenie od razu, a nie przy następnym odczycie.
    /// Przez pierwsze 10 min co 3 s, potem co 10 s.
    /// </summary>
    private void UpdateQuickCheck()
    {
        if (!_logitech.HasAbsentDevices)
        {
            _quickTimer.Stop();
            _absentSince = 0;
            return;
        }
        if (_absentSince == 0)
            _absentSince = Environment.TickCount64;
        int interval = Environment.TickCount64 - _absentSince < 10 * 60_000 ? 3000 : 10_000;
        if (!_quickTimer.Enabled || _quickTimer.Interval != interval)
        {
            _quickTimer.Interval = interval;
            _quickTimer.Start();
        }
    }

    private void QuickCheck()
    {
        if (Interlocked.Exchange(ref _polling, 1) == 1)
            return; // trwa pełny odczyt
        Task.Run(() =>
        {
            try { return _logitech.Poll(); }
            catch (Exception ex) { Log.Write($"Logitech (szybkie sprawdzenie): {ex.Message}"); return []; }
        }).ContinueWith(t =>
        {
            _ui.Post(_ =>
            {
                Interlocked.Exchange(ref _polling, 0);
                bool appeared = t.Result.Any(r => r.Reading.State == DeviceState.Online
                                                  && (!_slots.TryGetValue(r.Id, out var s) || !s.Online));
                if (appeared)
                    PollAsync(force: true);   // urządzenie się włączyło – pełny odczyt i odświeżenie wszystkiego
                else
                    UpdateQuickCheck();
            }, null);
        }, TaskScheduler.Default);
    }

    private void ShowFirstRunHint()
    {
        if (_settings.FirstRunHintShown)
            return;
        _settings.FirstRunHintShown = true;
        _settings.Save();
        var icon = _icons.Values.FirstOrDefault(i => i.Visible) ?? _appIcon;
        icon?.ShowBalloonTip(15000, L.FirstRunTitle, L.FirstRunBody, ToolTipIcon.Info);
    }

    private void CheckLowBattery(DeviceSlot slot)
    {
        var r = slot.Reading;
        if (r.State != DeviceState.Online || r.Percent is not int p)
            return;

        var icon = _icons.GetValueOrDefault(slot.Id) is { Visible: true } own ? own
            : _icons.Values.FirstOrDefault(i => i.Visible) ?? _appIcon;

        // „Naładowano” – raz na jedno ładowanie, gdy na ładowarce dojdzie do wybranego poziomu.
        if (!r.Charging)
            slot.ChargedNotified = false;
        else if (p >= _settings.ChargedTarget && !slot.ChargedNotified)
        {
            slot.ChargedNotified = true;
            if (_settings.ChargedNotifications)
                icon?.ShowBalloonTip(8000, L.ChargedTitle, L.ChargedBody(slot.Name, p), ToolTipIcon.Info);
        }

        // Niski poziom – raz, aż poziom wzrośnie o 5 pkt ponad próg albo urządzenie trafi na ładowarkę.
        int threshold = slot.Known.LowThreshold ?? _settings.LowBatteryThreshold;
        if (r.Charging || p > threshold + 5)
        {
            slot.LowBatteryNotified = false;
            return;
        }
        if (p <= threshold && !slot.LowBatteryNotified && _settings.LowBatteryNotifications)
        {
            slot.LowBatteryNotified = true;
            icon?.ShowBalloonTip(8000, L.LowBatteryTitle, L.LowBatteryBody(slot.Name, p), ToolTipIcon.Warning);
        }
    }

    /// <summary>
    /// Ikony na pasku: jedna na każde widoczne (włączone) urządzenie, przerysowywana tylko przy zmianie.
    /// Wyłączone urządzenia znikają. Gdy nie ma żadnego – zostaje ikona WattWatch.
    /// </summary>
    private void UpdateUi()
    {
        bool light = Theme.LightTaskbar;
        int size = TrayIconRenderer.IconSize;
        var visible = VisibleSlots;
        var visibleIds = visible.Select(s => s.Id).ToHashSet();

        // „jedna ikona” i „tylko logo” – na pasku jest wyłącznie ikona WattWatch
        bool single = _settings.TrayMode != TrayMode.PerDevice;

        // ── Tryb „osobna ikona dla każdego urządzenia” ──
        if (!single)
        {
            foreach (var slot in visible)
            {
                if (!_icons.TryGetValue(slot.Id, out var icon))
                    _icons[slot.Id] = icon = NewIcon();
                var r = slot.Reading;
                string key = $"{r.State}|{r.Percent}|{r.Charging}|{slot.LastKnownPercent}|{slot.Kind}|{light}|{_settings.IconStyle}|{size}|{Theme.Accent}";
                if (!_iconKeys.TryGetValue(slot.Id, out var oldKey) || oldKey != key)
                {
                    var old = icon.Icon;
                    icon.Icon = TrayIconRenderer.Render(slot.Kind, r, slot.LastKnownPercent, light, _settings.IconStyle);
                    old?.Dispose();
                    _iconKeys[slot.Id] = key;
                }
                // Dymek zaczyna się od rodzaju urządzenia – od razu wiadomo, która ikona jest która.
                string tip = $"{slot.KindLabel}: {slot.StatusText}\n{slot.Name}";
                icon.Text = tip.Length > 127 ? tip[..127] : tip;
                icon.Visible = true;
            }
        }
        foreach (var (id, icon) in _icons)
            if (single || !visibleIds.Contains(id))
                icon.Visible = false;

        // ── Ikona WattWatch: zawsze w trybie „jedna ikona”, w drugim – tylko gdy nie ma żadnego urządzenia ──
        bool needAppIcon = single || (_firstPollDone && visible.Count == 0);
        if (needAppIcon && _appIcon is null)
            _appIcon = NewIcon();
        if (_appIcon is not null)
        {
            if (needAppIcon)
                UpdateAppIcon(visible, single, light, size);
            _appIcon.Visible = needAppIcon;
        }

        RebuildCards();
        _widget?.DataChanged();
    }

    private string _appIconKey = "";

    /// <summary>
    /// Ikona zbiorcza: najniższy poziom spośród włączonych urządzeń (liczba albo bateria – wg stylu),
    /// w dymku lista wszystkich. Bez urządzeń – zwykła ikona aplikacji.
    /// </summary>
    private void UpdateAppIcon(List<DeviceSlot> visible, bool single, bool light, int size)
    {
        var lowest = _settings.TrayMode == TrayMode.Single
            ? visible.Where(s => s.Online && s.Reading.Percent is not null).MinBy(s => s.Reading.Percent)
            : null; // „tylko logo” albo brak urządzeń – samo logo

        string key = lowest is null ? $"app|{Theme.Accent}"
            : $"{lowest.Reading.Percent}|{lowest.Reading.Charging}|{light}|{_settings.IconStyle}|{size}|{Theme.Accent}";
        if (key != _appIconKey)
        {
            var old = _appIcon!.Icon;
            _appIcon.Icon = lowest is null
                ? AppIcon
                : TrayIconRenderer.Render(TrayIconRenderer.BatteryShape, lowest.Reading, null, light, _settings.IconStyle);
            if (old is not null && !ReferenceEquals(old, AppIcon))
                old.Dispose();
            _appIconKey = key;
        }

        string tip;
        if (visible.Count == 0)
            tip = $"{L.AppName} – {(_slots.Count == 0 ? L.NoDevicesYet : L.NoActiveDevices)}";
        else
        {
            // Nazwy urządzeń (dwie pary słuchawek się nie pomylą); gdy się nie mieszczą (limit 127 znaków) – rodzaje.
            string Line(DeviceSlot s, string label) =>
                $"{label}: {s.PercentText}{(s.Online && s.Reading.Charging && s.Reading.Percent is not null ? " ⚡" : "")}";
            tip = string.Join("\n", visible.Select(s => Line(s, s.Name)));
            if (tip.Length > 127)
                tip = string.Join("\n", visible.Select(s => Line(s, s.KindLabel)));
        }
        _appIcon!.Text = tip.Length > 127 ? tip[..127] : tip;
    }

    private static Icon? _appIconCache;

    /// <summary>
    /// Logo WattWatch (błyskawica) – pokazywane, gdy nie ma żadnego włączonego urządzenia.
    /// Wczytywane z wbudowanego app.ico w dokładnym rozmiarze ikony paska (ostre, bez skalowania).
    /// </summary>
    private static Icon AppIcon => _appIconCache ??= TrayIconRenderer.RenderLogo(Theme.AccentFor(false));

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
        _quickTimer.Stop();
        _updateTimer.Stop();
        _watcher?.Dispose();
        _settings.Save();
        foreach (var icon in _icons.Values.Append(_appIcon).OfType<NotifyIcon>())
        {
            icon.Visible = false;
            icon.Dispose();
        }
        _widget?.Close();
        foreach (var source in _sources)
            source.Dispose();
        base.ExitThreadCore();
    }
}
