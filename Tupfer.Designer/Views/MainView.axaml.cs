using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.GestureRecognizers;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Tupfer.Designer.ViewModels;

namespace Tupfer.Designer.Views;

public partial class MainView : UserControl
{
    /// <summary>Unter dieser Breite (Handy) wird das kompakte Layout verwendet.</summary>
    const double CompactWidth = 760;

    public MainView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(MainWindowViewModel.LogText))
                        LogBox.CaretIndex = LogBox.Text?.Length ?? 0;
                    else if (e.PropertyName == nameof(MainWindowViewModel.ShowLog))
                        UpdateLogRow();
                    else if (e.PropertyName == nameof(MainWindowViewModel.IsNamingPersons) && vm.IsNamingPersons)
                        // Gleich den ersten Namen eingeben können
                        Dispatcher.UIThread.Post(() => PersonNameList.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.Focus(),
                            DispatcherPriority.Background);
                };
                UpdateLogRow();
            }
        };
        // Vor dem ScrollViewer abfangen, damit Strg+Mausrad nicht zusätzlich scrollt
        PageScroll.AddHandler(PointerWheelChangedEvent, OnPageWheel, RoutingStrategies.Tunnel);
        PageScroll.AddHandler(PointerPressedEvent, OnPanStart, RoutingStrategies.Tunnel);
        PageScroll.AddHandler(PointerMovedEvent, OnPanMove, RoutingStrategies.Tunnel);
        PageScroll.AddHandler(PointerReleasedEvent, OnPanEnd, RoutingStrategies.Tunnel);
        PageScroll.AddHandler(PointerCaptureLostEvent, (_, e) => RemoveTouch(e.Pointer));
        PageScroll.TemplateApplied += (_, _) => Dispatcher.UIThread.Post(DisableTouchScrolling);
        // Wächst die Zeichenfläche nach links oder oben (Objekt über den Rand gezogen), Ansicht nachführen
        PageView.PageOriginShifted += shift => Dispatcher.UIThread.Post(() =>
        {
            PageScroll.UpdateLayout();
            PageScroll.Offset += shift;
        });
        // Strg+Z/Y für die Seiten am Fenster abfangen: Nach Touch-Bedienung hat oft kein Element den Fokus,
        // dann kommen Tastendrücke nur dort an
        AttachedToVisualTree += (_, _) => TopLevel.GetTopLevel(this)?.AddHandler(KeyDownEvent, OnUndoKey);
        DetachedFromVisualTree += (_, _) => TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, OnUndoKey);
        // Tunnel: vor dem Scrollen per Touch im Seiten-Bereich
        foreach (var list in new[] { AreaLayerList, LayerList })
        {
            list.AddHandler(PointerPressedEvent, OnLayerDragStart, RoutingStrategies.Tunnel);
            list.AddHandler(PointerMovedEvent, OnLayerDragMove, RoutingStrategies.Tunnel);
            list.AddHandler(PointerReleasedEvent, (_, _) => EndLayerDrag(), RoutingStrategies.Tunnel);
            list.AddHandler(PointerCaptureLostEvent, (_, _) => EndLayerDrag());
        }

        // Mehrfachauswahl der Seitenliste an das Projekt geben
        PageList.SelectionChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                vm.Project.SetSelectedPages(PageList.SelectedItems?.OfType<PageViewModel>() ?? []);
        };

        InitializeMenuBar();
        FitButton.Click += (_, _) => FitPage();
        // Zoomfeld: Eingabetaste übernimmt, Esc verwirft; beim Betreten alles markieren
        ZoomBox.KeyDown += (_, e) =>
        {
            if (DataContext is not MainWindowViewModel vm || e.Key is not (Key.Enter or Key.Escape))
                return;
            if (e.Key == Key.Enter)
                vm.ZoomText = ZoomBox.Text ?? "";
            else
                ZoomBox.Text = vm.ZoomText;
            ZoomBox.SelectAll();
            e.Handled = true;
        };
        ZoomBox.GotFocus += (_, _) => Dispatcher.UIThread.Post(ZoomBox.SelectAll);
        ShowCanvas.Click += (_, _) => ShowPagesPanel(CanvasPanel);
        ShowPages.Click += (_, _) => ShowPagesPanel(PagesPanel);
        ShowProperties.Click += (_, _) => ShowPagesPanel(PropertiesPanel);
        // Nur auf dem Desktop sichtbar: schließt das Hauptfenster
        QuitItem.Click += (_, _) => (TopLevel.GetTopLevel(this) as Window)?.Close();
        // Im Browser schließt Strg+W den Tab (lässt sich dort nicht abfangen): Kürzel nur am Desktop anzeigen
        if (!MainWindowViewModel.IsDesktop)
            CloseItem.InputGesture = null;
        // Felder, die erst beim Verlassen übernehmen (Klasse „commit“): Eingabetaste übernimmt sofort
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter && (e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true) is { } box
                && box.Classes.Contains("commit"))
            {
                BindingOperations.GetBindingExpressionBase(box, TextBox.TextProperty)?.UpdateSource();
                box.SelectAll();
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
    }

    // ---------- Titelleiste ----------

    bool _isTitleBar;

    /// <summary>
    /// Desktop: Die Kopfzeile ersetzt die Titelleiste des Fensters. Freie Flächen verschieben das Fenster,
    /// Menü und Knöpfe bleiben bedienbar; der Dateiname steht dann in der Kopfzeile.
    /// </summary>
    public void UseAsTitleBar(Window window)
    {
        _isTitleBar = true;
        FileTitle.IsVisible = true;
        if (OperatingSystem.IsLinux())
        {
            // Selbst gezeichnete Rahmen: Klicks auf eine Titelleisten-Fläche kommen nicht an, ein Doppelklick
            // maximiert dort also nicht. Verschieben und Maximieren deshalb selbst erledigen.
            HeaderBar.AddHandler(PointerPressedEvent, (_, e) =>
            {
                if (!e.GetCurrentPoint(HeaderBar).Properties.IsLeftButtonPressed
                    || e.Source is Visual source && (HeaderMenu.IsVisualAncestorOf(source) || HeaderTabs.IsVisualAncestorOf(source)
                                                  || HeaderButtons.IsVisualAncestorOf(source)))
                    return;
                if (e.ClickCount == 2)
                    window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                else
                    window.BeginMoveDrag(e);
                e.Handled = true;
            });
        }
        else
        {
            WindowDecorationProperties.SetElementRole(HeaderBar, WindowDecorationsElementRole.TitleBar);
            WindowDecorationProperties.SetElementRole(HeaderMenu, WindowDecorationsElementRole.User);
            WindowDecorationProperties.SetElementRole(HeaderTabs, WindowDecorationsElementRole.User);
            WindowDecorationProperties.SetElementRole(HeaderButtons, WindowDecorationsElementRole.User);
        }
        // Titelleiste so hoch wie die Kopfzeile, damit die Fensterknöpfe darin sitzen
        HeaderBar.SizeChanged += (_, e) =>
        {
            if (e.HeightChanged)
                window.ExtendClientAreaTitleBarHeightHint = e.NewSize.Height;
        };
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowDecorationMarginProperty || e.Property == Window.WindowStateProperty)
                Dispatcher.UIThread.Post(() => UpdateTitleBarSpace(window), DispatcherPriority.Background);
        };
        window.Opened += (_, _) => Dispatcher.UIThread.Post(() => UpdateTitleBarSpace(window), DispatcherPriority.Background);
    }

    /// <summary>Platz für Rahmen und Fensterknöpfe lassen und den doppelten Fenstertitel ausblenden.</summary>
    void UpdateTitleBarSpace(Window window)
    {
        // Oben nur der Rahmen: Die Kopfzeile liegt selbst in der Titelleiste
        var m = window.WindowDecorationMargin;
        Margin = new Thickness(m.Left, m.Left, m.Right, m.Bottom);

        // Selbst gezeichnete Fensterrahmen (Linux): Knöpfe rechts, Titeltext überflüssig
        Visual root = window;
        while (root.GetVisualParent() is { } parent)
            root = parent;
        Control? buttons = null;
        foreach (var part in root.GetVisualDescendants().OfType<Control>())
        {
            if (part.Name == "PART_OverlayPanel")
                buttons = part;
            else if (part.Name is "PART_TitleTextPanel" or "PART_FullScreenButton")
                part.IsVisible = false;
        }
        (root as Layoutable)?.UpdateLayout();
        double right = buttons?.Bounds.Width ?? 0;
        // macOS: Ampelknöpfe links
        double left = OperatingSystem.IsMacOS() && window.WindowState != WindowState.FullScreen ? 70 : 0;
        HeaderBar.Padding = new Thickness(12 + left, 6, 12 + right, 6);
    }

    // ---------- Menüleiste ----------

    /// <summary>
    /// Menüs der ersten Ebene, je einmal im Burger-Menü und in der Kopfzeile. Die Einträge gibt es nur einmal, sie wandern
    /// mit: Die Menüs selbst zu verschieben, geht nicht, weil Avalonia sie in Leiste und Untermenü verschieden aufbaut.
    /// </summary>
    readonly List<(MenuItem Burger, MenuItem Bar)> _mainMenus = [];

    /// <summary>Innenabstand der Menüs in der Kopfzeile.</summary>
    static readonly Thickness MenuPadding = new(8, 6);

    /// <summary>Breite der Knöpfe für Darstellung und Sprache, auch wenn sie gerade ausgeblendet sind.</summary>
    double _viewButtonsWidth;

    void InitializeMenuBar()
    {
        foreach (var menu in BurgerItem.Items.OfType<MenuItem>())
        {
            var bar = new MenuItem { Padding = MenuPadding, IsVisible = false };
            bar.Bind(HeaderedSelectingItemsControl.HeaderProperty, menu.GetObservable(HeaderedSelectingItemsControl.HeaderProperty));
            bar.PropertyChanged += (_, e) =>
            {
                if (e.Property == HeaderedSelectingItemsControl.HeaderProperty)
                    Dispatcher.UIThread.Post(UpdateMenuBar);
            };
            HeaderMenu.Items.Add(bar);
            _mainMenus.Add((menu, bar));
        }
        // Alles, was den Platz verändert: Fensterbreite, Dateiname, Knöpfe und (mit der Sprache) die Beschriftungen
        foreach (var part in new Control[] { HeaderBar, HeaderLogo, HeaderTabStrip, HeaderButtons })
            part.SizeChanged += (_, _) => Dispatcher.UIThread.Post(UpdateMenuBar);
        HeaderBar.PropertyChanged += (_, e) =>
        {
            if (e.Property == Border.PaddingProperty)
                Dispatcher.UIThread.Post(UpdateMenuBar);
        };
    }

    /// <summary>
    /// Menüs direkt in der Kopfzeile zeigen, wenn sie neben Reitern und Knöpfen Platz haben – notfalls ohne die Knöpfe für
    /// Darstellung und Sprache (beides steht auch im Menü Ansicht) –, sonst im Burger-Menü.
    /// </summary>
    void UpdateMenuBar()
    {
        if (HeaderBar.Bounds.Width <= 0)
            return;
        double buttons = HeaderButtons.DesiredSize.Width;
        if (ThemeButton.IsVisible && ThemeButton.DesiredSize.Width > 0)
        {
            _viewButtonsWidth = ThemeButton.DesiredSize.Width + LanguageButton.DesiredSize.Width + 2 * HeaderButtons.Spacing;
            buttons -= _viewButtonsWidth;
        }
        // Breite berechnen statt messen: So müssen die Menüs dafür nicht erst sichtbar sein
        var typeface = new Typeface(HeaderMenu.FontFamily);
        double menus = _mainMenus.Where(m => m.Burger.IsVisible).Sum(m =>
        {
            using var text = new TextLayout((m.Bar.Header as string ?? "").Replace("_", ""), typeface, HeaderMenu.FontSize, null);
            return Math.Ceiling(text.Width) + MenuPadding.Left + MenuPadding.Right;
        });
        double free = HeaderBar.Bounds.Width - HeaderBar.Padding.Left - HeaderBar.Padding.Right - HeaderLogo.DesiredSize.Width
                      - HeaderTabStrip.DesiredSize.Width - HeaderTabs.Margin.Left - HeaderTabs.Margin.Right - buttons - menus;
        bool bar = _compact != true && free >= 0;
        ThemeButton.IsVisible = LanguageButton.IsVisible = _compact != true && (!bar || free >= _viewButtonsWidth);
        if (bar != BurgerItem.IsVisible)
            return;

        HeaderMenu.Close();
        foreach (var (burgerMenu, barMenu) in _mainMenus)
        {
            var (from, to) = bar ? (burgerMenu, barMenu) : (barMenu, burgerMenu);
            var items = from.Items.ToList();
            from.Items.Clear();
            foreach (var item in items)
                to.Items.Add(item);
            barMenu.IsVisible = bar && burgerMenu.IsVisible;
        }
        BurgerItem.IsVisible = !bar;
    }

    // ---------- Kompaktes Layout ----------

    bool? _compact;

    /// <summary>Im kompakten Layout sichtbarer Bereich des Tabs „Seiten“.</summary>
    Control? _pagesPanel;

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        SetCompact(e.NewSize.Width < CompactWidth);
    }

    /// <summary>
    /// Rückgängig/Wiederholen (Strg+Z, Strg+Y, Strg+Umschalt+Z) und Kopieren/Ausschneiden/Einfügen (Strg+C/X/V) der
    /// Seiten, macOS auch mit Cmd, nur im Tab „Seiten“. Textfelder behandeln die Tasten selbst (dann ist das Ereignis schon erledigt).
    /// </summary>
    void OnUndoKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || DataContext is not MainWindowViewModel { SelectedTab: 0 } vm)
            return;
        var mods = e.KeyModifiers & ~KeyModifiers.Shift;
        if (mods != KeyModifiers.Control && mods != KeyModifiers.Meta)
            return;
        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (e.Key == Key.Z && !shift)
            vm.UndoCommand.Execute(null);
        else if (e.Key == Key.Y && !shift || e.Key == Key.Z && shift)
            vm.RedoCommand.Execute(null);
        // Kopieren, Ausschneiden, Einfügen von Flächen und Elementen (in Textfeldern erledigt das Feld selbst)
        else if (e.Key == Key.C && !shift)
            vm.CopyCommand.Execute(null);
        else if (e.Key == Key.X && !shift)
            vm.CutCommand.Execute(null);
        else if (e.Key == Key.V && !shift && vm.PasteCommand.CanExecute(null))
            vm.PasteCommand.Execute(null);
        else
            return;
        e.Handled = true;
    }

    // ---------- Ebenen-Liste: Umsortieren per Drag & Drop ----------
    // Zwei Listen: OID-Flächen und darunter Bilder, Texte und Farbflächen. Gezogen wird nur innerhalb
    // einer Liste, denn OID-Flächen liegen immer über allen Bildern und Texten.

    /// <summary>Ab dieser Strecke (Pixel) wird aus einem Klick auf einen Eintrag ein Ziehen.</summary>
    const double LayerDragDistance = 4;

    (ItemsControl List, object Item)? _layerDrag;
    (ItemsControl List, object Item, Point Start)? _layerPress;

    static bool IsLayerItem(object? item) => item is AreaViewModel or ElementViewModel;

    void OnLayerDragStart(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not ItemsControl list || e.Source is not Visual source
            || !e.GetCurrentPoint(list).Properties.IsLeftButtonPressed || DataContext is not MainWindowViewModel vm)
            return;
        var row = source.GetSelfAndVisualAncestors().OfType<StyledElement>().FirstOrDefault(v => IsLayerItem(v.DataContext));
        if (row?.DataContext is not { } item)
            return;
        bool onHandle = source.GetSelfAndVisualAncestors().OfType<Border>().Any(b => b.Classes.Contains("draghandle"));
        if (!onHandle && (vm.MultiSelect || (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta | KeyModifiers.Shift)) != 0))
        {
            // Strg-/Umschalt-Klick bzw. „Mehrere wählen“: in die Auswahl aufnehmen oder daraus entfernen
            vm.ToggleLayerSelection(item);
            e.Handled = true;
        }
        else if (onHandle)
        {
            BeginLayerDrag(list, item, e.Pointer);
            e.Handled = true;
        }
        else if (e.Pointer.Type != PointerType.Touch)
        {
            // Maus und Stift: der ganze Eintrag, sobald er ein Stück gezogen wird (sonst ist es ein Klick).
            // Per Finger nur am Griff, damit Wischen über die Liste weiter den Bereich scrollt.
            _layerPress = (list, item, e.GetPosition(list));
        }
    }

    void BeginLayerDrag(ItemsControl list, object item, IPointer pointer)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        if (item is AreaViewModel area)
            vm.SelectAreaCommand.Execute(area);
        else
            vm.SelectElementCommand.Execute(item);
        _layerDrag = (list, item);
        _layerPress = null;
        vm.Project.History.BeginChange();
        // Die Liste selbst fängt den Zeiger: Die Einträge werden beim Umsortieren neu erzeugt
        pointer.Capture(list);
        list.Classes.Add("dragging");
    }

    void OnLayerDragMove(object? sender, PointerEventArgs e)
    {
        if (_layerDrag == null && _layerPress is { } press)
        {
            var p = e.GetPosition(press.List);
            if (Math.Abs(p.Y - press.Start.Y) < LayerDragDistance && Math.Abs(p.X - press.Start.X) < LayerDragDistance)
                return;
            BeginLayerDrag(press.List, press.Item, e.Pointer);
        }
        if (_layerDrag is not { } drag || DataContext is not MainWindowViewModel { Project.SelectedPage: { } page })
            return;
        int count = drag.Item is AreaViewModel ? page.AreaLayers.Count : page.Layers.Count;
        if (count == 0)
            return;
        e.Handled = true;
        // Alle Einträge sind gleich hoch. Nicht die Positionen der Einträge nehmen: Nach dem Verschieben
        // werden sie neu angelegt und haben bis zum nächsten Layout keine gültige Position.
        var pos = e.GetPosition(drag.List);
        double rowHeight = drag.List.Bounds.Height / count;
        page.MoveLayer(drag.Item, (int)Math.Floor(pos.Y / rowHeight));
    }

    void EndLayerDrag()
    {
        _layerPress = null;
        if (_layerDrag is not { } drag)
            return;
        _layerDrag = null;
        drag.List.Classes.Remove("dragging");
        if (DataContext is MainWindowViewModel vm)
            vm.Project.History.EndChange();
    }

    /// <summary>
    /// Schmale Bildschirme: Kopfzeile nur mit Menü und GME-Knopf, im Tab „Seiten“ ist immer nur
    /// ein Bereich zu sehen (Umschalter darüber), die Spalten der übrigen Tabs stehen untereinander.
    /// </summary>
    void SetCompact(bool compact)
    {
        if (_compact == compact)
            return;
        bool first = _compact == null;
        _compact = compact;
        Classes.Set("compact", compact);

        // Handy: Logo und Titel weglassen, damit die Reiter in die Kopfzeile passen
        HeaderLogo.IsVisible = !compact;
        if (compact)
            ToolTip.SetTip(BurgerItem, MainWindowViewModel.AppName);
        else // gebunden, damit der Text einem Sprachwechsel folgt
            BurgerItem.Bind(ToolTip.TipProperty, (Avalonia.Data.BindingBase)new TrExtension("Menü").ProvideValue(null!));
        HeaderFileButtons.IsVisible = !compact;
        CompactBar.IsVisible = compact;
        UpdateMenuBar();
        UpdateLogRow(compact ? 80 : 140);

        StackColumns(ScriptsGrid, compact, "250,12,*,12,340", "180,8,*,0,0", hideLast: true);
        StackColumns(ProjectGrid, compact, "*,12,*", "Auto,12,Auto");
        ShowPagesPanel(_pagesPanel ?? CanvasPanel);

        // Auf dem Handy passt eine ganze Seite bei 100 % nicht auf den Bildschirm
        if (compact && first)
            Dispatcher.UIThread.Post(FitPage, DispatcherPriority.Background);
    }

    /// <summary>Höhe des Protokolls, wenn es angezeigt wird (merkt sich das Verschieben mit dem Trenner).</summary>
    double _logHeight = 140;

    void UpdateLogRow(double? height = null)
    {
        var rows = RootGrid.RowDefinitions;
        if (height != null)
            _logHeight = height.Value;
        else if (rows[3].Height.Value > 0)
            _logHeight = rows[3].Height.Value;
        bool show = DataContext is MainWindowViewModel { ShowLog: true };
        rows[2].Height = new GridLength(show ? 6 : 0);
        rows[3].Height = new GridLength(show ? _logHeight : 0);
    }

    /// <summary>Spalten 0, 2, 4 … eines Grids im kompakten Layout als Zeilen untereinander.</summary>
    static void StackColumns(Grid grid, bool compact, string columns, string rows, bool hideLast = false)
    {
        grid.ColumnDefinitions = ColumnDefinitions.Parse(compact ? "*" : columns);
        grid.RowDefinitions = compact ? RowDefinitions.Parse(rows) : new RowDefinitions();
        var panels = grid.Children.Where(c => c.Classes.Contains("card")).ToList();
        for (int i = 0; i < panels.Count; i++)
        {
            Grid.SetColumn(panels[i], compact ? 0 : 2 * i);
            Grid.SetRow(panels[i], compact ? 2 * i : 0);
            panels[i].IsVisible = !(compact && hideLast && i == panels.Count - 1);
        }
    }

    void ShowPagesPanel(Control panel)
    {
        _pagesPanel = panel;
        bool compact = _compact == true;
        PagesGrid.ColumnDefinitions = ColumnDefinitions.Parse(compact ? "*" : "265,12,*,12,290");
        Control[] panels = [PagesPanel, CanvasPanel, PropertiesPanel];
        ToggleButton[] buttons = [ShowPages, ShowCanvas, ShowProperties];
        for (int i = 0; i < panels.Length; i++)
        {
            Grid.SetColumn(panels[i], compact ? 0 : 2 * i);
            panels[i].IsVisible = !compact || panels[i] == panel;
            buttons[i].IsChecked = panels[i] == panel;
        }
    }

    /// <summary>Zoomt so, dass die Seite in die Breite der Ansicht passt.</summary>
    void FitPage()
    {
        if (DataContext is not MainWindowViewModel { Project.SelectedPage: { } page } vm)
            return;
        double available = PageScroll.Bounds.Width - 48 - 8; // Rand um die Seite und Bildlaufleiste
        if (available > 0)
            vm.Zoom = Math.Clamp(available / (page.WidthMm * 96 / 25.4), MainWindowViewModel.MinZoom, MainWindowViewModel.MaxZoom);
    }

    // ---------- Ansicht verschieben und zoomen ----------

    /// <summary>
    /// Wischen mit dem Finger würde die Seite sonst verschieben und zugleich auf der Seite zeichnen bzw. ziehen.
    /// Verschoben wird nur bei eingeschaltetem „Ansicht verschieben“ (siehe <see cref="OnPanStart"/>).
    /// </summary>
    void DisableTouchScrolling()
    {
        if (PageScroll.Presenter is not InputElement presenter)
            return;
        foreach (var scroll in presenter.GestureRecognizers.OfType<ScrollGestureRecognizer>())
            scroll.ScrollStartDistance = int.MaxValue;
    }

    static readonly Cursor PanCursor = new(StandardCursorType.SizeAll);

    /// <summary>Mauszeiger und Bildlaufposition beim Beginn des Panens, null = es wird nicht gepant.</summary>
    (Point Pointer, Vector Offset)? _panStart;

    /// <summary>Beim Verschieben aufliegende Finger (Position in PageScroll).</summary>
    readonly Dictionary<IPointer, Point> _touches = new();

    /// <summary>Beginn des Zoomens mit zwei Fingern: Abstand, Zoom und Seitenpunkt (bei Zoom 1) unter der Mitte.</summary>
    (double Distance, double Zoom, Point PageAt1)? _pinch;

    bool PanMode => PanToggle.IsChecked == true;

    /// <summary>
    /// Mittlere Maustaste gedrückt halten verschiebt die Ansicht, ebenso Ziehen mit Maus oder Finger,
    /// wenn „Ansicht verschieben“ an ist. Dann zoomen zwei Finger.
    /// </summary>
    void OnPanStart(object? sender, PointerPressedEventArgs e)
    {
        var props = e.GetCurrentPoint(PageScroll).Properties;
        if (!props.IsMiddleButtonPressed && !(PanMode && props.IsLeftButtonPressed))
            return;
        var pos = e.GetPosition(PageScroll);
        _touches[e.Pointer] = pos;
        e.Pointer.Capture(PageScroll);
        e.Handled = true;
        if (_touches.Count == 2)
            StartPinch();
        else if (_touches.Count == 1)
        {
            _panStart = (pos, PageScroll.Offset);
            PageScroll.Cursor = PanCursor;
        }
    }

    void OnPanMove(object? sender, PointerEventArgs e)
    {
        if (!_touches.ContainsKey(e.Pointer))
            return;
        var pos = e.GetPosition(PageScroll);
        _touches[e.Pointer] = pos;
        e.Handled = true;
        if (_pinch != null)
            UpdatePinch();
        else if (_panStart is { } start)
            PageScroll.Offset = start.Offset - (pos - start.Pointer);
    }

    void OnPanEnd(object? sender, PointerReleasedEventArgs e)
    {
        if (!_touches.ContainsKey(e.Pointer))
            return;
        e.Pointer.Capture(null);
        RemoveTouch(e.Pointer);
        e.Handled = true;
    }

    void RemoveTouch(IPointer pointer)
    {
        if (!_touches.Remove(pointer))
            return;
        _pinch = null;
        if (_touches.Count == 1)
        {
            // Mit dem verbliebenen Finger weiterschieben
            _panStart = (_touches.Values.First(), PageScroll.Offset);
            return;
        }
        _touches.Clear();
        _panStart = null;
        PageScroll.Cursor = null;
    }

    (Point A, Point B) TwoTouches()
    {
        var points = _touches.Values.Take(2).ToArray();
        return (points[0], points[1]);
    }

    void StartPinch()
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var (a, b) = TwoTouches();
        var mid = (a + b) / 2;
        if (PageScroll.TranslatePoint(mid, PageView) is not { } inCanvas)
            return;
        var onPage = inCanvas - PageView.PageOrigin;
        _panStart = null;
        _pinch = (Math.Max(1, Distance(a, b)), vm.Zoom, onPage / vm.Zoom);
    }

    void UpdatePinch()
    {
        if (_pinch is not { } pinch || DataContext is not MainWindowViewModel vm)
            return;
        var (a, b) = TwoTouches();
        var mid = (a + b) / 2;
        vm.Zoom = Math.Clamp(pinch.Zoom * Distance(a, b) / pinch.Distance, MainWindowViewModel.MinZoom, MainWindowViewModel.MaxZoom);
        // Der Seitenpunkt unter der Fingermitte bleibt unter der Fingermitte
        PageScroll.UpdateLayout();
        if (PageScroll.Content is Visual content && PageView.TranslatePoint(PageOriginPoint, content) is { } origin)
            PageScroll.Offset = new Vector(origin.X + pinch.PageAt1.X * vm.Zoom - mid.X, origin.Y + pinch.PageAt1.Y * vm.Zoom - mid.Y);
    }

    /// <summary>Obere linke Ecke der Seite in der Zeichenfläche (ragen Objekte hinaus, liegt sie nicht bei 0).</summary>
    Point PageOriginPoint => new(PageView.PageOrigin.X, PageView.PageOrigin.Y);

    static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Strg+Mausrad zoomt; der Punkt unter dem Mauszeiger bleibt dabei stehen.</summary>
    void OnPageWheel(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || DataContext is not MainWindowViewModel vm || e.Delta.Y == 0)
            return;
        e.Handled = true;

        double oldZoom = vm.Zoom;
        double zoom = Math.Clamp(oldZoom * Math.Pow(1.25, e.Delta.Y), MainWindowViewModel.MinZoom, MainWindowViewModel.MaxZoom);
        if (zoom == oldZoom)
            return;
        var onPage = e.GetPosition(PageView) - PageView.PageOrigin;
        var inView = e.GetPosition(PageScroll);
        vm.Zoom = zoom;

        PageScroll.UpdateLayout();
        if (PageScroll.Content is Visual content && PageView.TranslatePoint(PageOriginPoint, content) is { } origin)
            PageScroll.Offset = new Vector(
                origin.X + onPage.X * zoom / oldZoom - inView.X,
                origin.Y + onPage.Y * zoom / oldZoom - inView.Y);
    }
}
