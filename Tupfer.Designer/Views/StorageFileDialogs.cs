using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Tupfer.Designer.Oid;
using Tupfer.Designer.Services;
using Tupfer.Designer.ViewModels;

namespace Tupfer.Designer.Views;

/// <summary>Dateidialoge des Betriebssystems (Desktop), arbeiten direkt mit lokalen Pfaden.</summary>
public class StorageFileDialogs(TopLevel topLevel) : IFileDialogs
{
    public async Task<string?> OpenAsync(string title, string filterName, params string[] patterns)
    {
        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType(filterName) { Patterns = patterns } },
        });
        return files.FirstOrDefault()?.TryGetLocalPath();
    }

    public async Task<string?> SaveAsync(string title, string suggestedName, string filterName, string extension)
    {
        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = extension.TrimStart('.'),
            ShowOverwritePrompt = true,
            FileTypeChoices = new[] { new FilePickerFileType(filterName) { Patterns = new[] { "*" + extension } } },
        });
        return file?.TryGetLocalPath();
    }

    /// <summary>Stift-Manager als eigenes, nicht modales Fenster über dem Hauptfenster.</summary>
    public IToolWindow? ShowPenManager(PenManagerViewModel manager, Action closed)
    {
        if (topLevel is not Window owner)
            return null;
        var window = new Window
        {
            Title = Loc.T("Stift-Manager – Tupfer Designer"),
            // Vier Kacheln des Katalogs nebeneinander
            Width = 1080,
            Height = 760,
            MinWidth = 560,
            MinHeight = 400,
            Icon = owner.Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new PenManagerView { DataContext = manager, Margin = new Thickness(16) },
        };
        // Hintergrund wie die Karten im Hauptfenster, folgt Hell/Dunkel
        window.Bind(TemplatedControl.BackgroundProperty, window.GetResourceObservable("CardBackground"));
        // Rückfragen und Ordnerdialog gehören zu diesem Fenster, nicht zum Hauptfenster dahinter
        manager.Dialogs = new StorageFileDialogs(window);
        window.Closed += (_, _) => closed();
        // Esc schließt wie bei den übrigen Dialogen
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Escape)
                window.Close();
        };
        window.Show(owner);
        return new ToolWindow(window);
    }

    sealed class ToolWindow(Window window) : IToolWindow
    {
        public void Activate() => window.Activate();
        public void Close() => window.Close();
    }

    public void OpenUrl(string url) => _ = topLevel.Launcher.LaunchUriAsync(new Uri(url));

    public async Task<string?> PickFolderAsync(string title)
    {
        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.FirstOrDefault()?.TryGetLocalPath();
    }

    /// <summary>Wartet, bis das Hauptfenster zu sehen ist (beim Start, z. B. Projekt per Doppelklick).</summary>
    static async Task WhenVisible(Window owner)
    {
        if (owner.IsVisible)
            return;
        var opened = new TaskCompletionSource();
        owner.Opened += (_, _) => opened.TrySetResult();
        if (!owner.IsVisible)
            await opened.Task;
    }

    public async Task ShowTextAsync(string title, string text)
    {
        if (topLevel is not Window owner)
            return;
        await WhenVisible(owner);
        var dialog = new Window
        {
            Title = title,
            Width = 760,
            Height = 480,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
        };
        var close = new Button { Content = Loc.T("Schließen"), IsDefault = true, IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        close.Click += (_, _) => dialog.Close();
        var panel = new DockPanel { Margin = new Thickness(16) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0), Children = { close } };
        DockPanel.SetDock(buttons, Dock.Bottom);
        panel.Children.Add(buttons);
        // Auswählbar, damit sich die Liste kopieren lässt; Festbreitenschrift für die Spalten
        panel.Children.Add(new TextBox
        {
            Text = text,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace"),
            FontSize = 12,
        });
        dialog.Content = panel;
        await dialog.ShowDialog(owner);
    }

    public async Task<string?> PrintDirectAsync(IReadOnlyList<PdfPageSpec> pages, int dpi, int pixelSize, bool booklet = false)
    {
        if (DirectPrinting.Printer is not { } printer || topLevel is not Window owner)
            return null;
        var printers = printer.Printers();
        if (printers.Count == 0)
            return null;
        var info = Loc.F($"Gedruckt wird in Originalgröße mit {dpi} dpi (sofern der Drucker das kann), ohne PDF-Programm.")
                   + (booklet ? Loc.T(" Als Broschüre: je zwei Seiten nebeneinander, für beidseitigen Druck an der kurzen Kante gewendet.") : "");
        // Seitenauswahl nur für einzelne Seiten; Broschürenbögen gehören zusammen
        if (await ChoosePrinterAsync(owner, printers, printer.DefaultPrinter(), info, booklet ? 0 : pages.Count, booklet) is not { } chosen)
            return "";
        if (chosen.Pages is { } selected)
            pages = selected.Select(i => pages[i]).ToList();
        return await Task.Run(() => printer.Print(pages, dpi, pixelSize, chosen.Printer, chosen.Duplex, booklet, chosen.Copies, chosen.Monochrome));
    }

    /// <summary>Zuletzt gewählter ein- oder beidseitiger Druck (Broschüren ausgenommen), solange das Programm läuft.</summary>
    static DuplexMode _lastDuplex = DuplexMode.Simplex;

    /// <summary>Zuletzt gewählt: schwarzweiß statt farbig, solange das Programm läuft.</summary>
    static bool _lastMonochrome;

    /// <summary>
    /// Fragt nach dem Drucker (<paramref name="preferred"/> vorausgewählt), ob ein- oder beidseitig gedruckt wird
    /// (Broschüre: kurze Kante vorausgewählt) und bei mehr als einer Seite (<paramref name="pageCount"/>) nach den
    /// zu druckenden Seiten, außerdem nach Farbe oder Schwarzweiß und der Anzahl der Exemplare. Pages = null heißt alle Seiten; null bei Abbruch.
    /// </summary>
    static async Task<(string Printer, List<int>? Pages, DuplexMode Duplex, int Copies, bool Monochrome)?> ChoosePrinterAsync(Window owner,
        IReadOnlyList<string> printers, string? preferred, string info, int pageCount = 0, bool booklet = false)
    {
        await WhenVisible(owner);

        // Drucker wählen; der Standarddrucker ist vorausgewählt
        (string, List<int>?, DuplexMode, int, bool)? chosen = null;
        var dialog = new Window
        {
            Title = Loc.T("Drucken"),
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
        };
        var list = new ComboBox { ItemsSource = printers, MinWidth = 320, HorizontalAlignment = HorizontalAlignment.Stretch };
        list.SelectedItem = preferred != null && printers.Contains(preferred) ? preferred : printers[0];
        var print = new Button { Content = Loc.T("Drucken"), IsDefault = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        var cancel = new Button { Content = Loc.T("Abbrechen"), IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        var range = new TextBox
        {
            PlaceholderText = Loc.F($"Alle Seiten (1 bis {pageCount}), z. B. 1-3, 5"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var sides = new ComboBox
        {
            ItemsSource = DuplexModes.All.Select(DuplexModes.Label).ToList(),
            SelectedIndex = DuplexModes.All.ToList().IndexOf(booklet ? DuplexMode.ShortEdge : _lastDuplex),
            MinWidth = 320,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var color = new ComboBox
        {
            ItemsSource = new[] { Loc.T("Farbig"), Loc.T("Schwarzweiß (nur schwarze Tinte bzw. Toner)") },
            SelectedIndex = _lastMonochrome ? 1 : 0,
            MinWidth = 320,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var colorHint = new TextBlock
        {
            Text = Loc.T("Bilder werden in Graustufen gedruckt, ebenfalls mit Schwarz – dunkle Stellen unter den Codes können " +
                   "die Erkennung stören, Bilder dort möglichst hell halten."),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.7,
            IsVisible = _lastMonochrome,
        };
        color.SelectionChanged += (_, _) => colorHint.IsVisible = color.SelectedIndex == 1;
        var copies = new NumericUpDown
        {
            Value = 1,
            Minimum = 1,
            Maximum = DirectPrinting.MaxCopies,
            Increment = 1,
            FormatString = "0",
            MinWidth = 140,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        var rangeError = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.IndianRed, IsVisible = false };
        print.Click += (_, _) =>
        {
            if (list.SelectedItem is not string printer)
                return;
            List<int>? pages = null;
            if (pageCount > 1 && !string.IsNullOrWhiteSpace(range.Text))
            {
                pages = PageRange.Parse(range.Text, pageCount, out var error);
                if (pages == null)
                {
                    rangeError.Text = error;
                    rangeError.IsVisible = true;
                    range.Focus();
                    return;
                }
            }
            var duplex = DuplexModes.All[Math.Max(0, sides.SelectedIndex)];
            if (!booklet)
                _lastDuplex = duplex;
            var monochrome = color.SelectedIndex == 1;
            _lastMonochrome = monochrome;
            chosen = (printer, pages, duplex, (int)Math.Clamp(copies.Value ?? 1, 1, DirectPrinting.MaxCopies), monochrome);
            dialog.Close();
        };
        range.TextChanged += (_, _) => rangeError.IsVisible = false;
        cancel.Click += (_, _) => dialog.Close();
        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            MaxWidth = 480,
            Children =
            {
                new TextBlock { Text = Loc.T("Drucker") },
                list,
                new TextBlock { Text = Loc.T("Seiten des Blatts") },
                sides,
                new TextBlock { Text = Loc.T("Farbe") },
                color,
                colorHint,
                new TextBlock { Text = Loc.T("Exemplare") },
                copies,
            },
        };
        if (pageCount > 1)
        {
            panel.Children.Add(new TextBlock { Text = Loc.T("Seiten") });
            panel.Children.Add(range);
            panel.Children.Add(rangeError);
        }
        panel.Children.Add(new TextBlock
        {
            Text = info,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.7,
        });
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { print, cancel } });
        dialog.Content = panel;
        await dialog.ShowDialog(owner);
        return chosen;
    }

    public async Task<bool> ConfirmAsync(string message)
    {
        if (topLevel is not Window owner)
            return true;
        await WhenVisible(owner);
        bool result = false;
        var dialog = new Window
        {
            Title = "Tupfer Designer",
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
        };
        var yes = new Button { Content = "Ja", IsDefault = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        var no = new Button { Content = Loc.T("Nein"), IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        yes.Click += (_, _) => { result = true; dialog.Close(); };
        no.Click += (_, _) => dialog.Close();
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            MaxWidth = 480,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { yes, no },
                },
            },
        };
        await dialog.ShowDialog(owner);
        return result;
    }

    public void OpenInViewer(string path)
    {
        var open = OperatingSystem.IsWindows()
            ? new ProcessStartInfo(path) { UseShellExecute = true }
            : new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open", [path]);
        try
        {
            Process.Start(open)?.Dispose();
        }
        catch (Win32Exception)
        {
            // Kein Programm für den Dateityp; die Datei ist trotzdem geschrieben
        }
    }

    public async Task<string> PrintAsync(string pdfPath, int pageCount = 0, bool booklet = false)
    {
        // Ältere Druckdateien aufräumen (die aktuelle braucht das PDF-Programm evtl. noch eine Weile)
        foreach (var old in Directory.EnumerateFiles(Path.GetDirectoryName(pdfPath)!, "*.pdf"))
            if (File.GetLastWriteTime(old) < DateTime.Now.AddDays(-1))
                try { File.Delete(old); } catch (IOException) { }

        if (OperatingSystem.IsWindows())
        {
            // „print“ gibt es nur, wenn das PDF-Programm es anbietet (z. B. Adobe Reader, nicht Edge)
            var psi = new ProcessStartInfo(pdfPath) { UseShellExecute = true };
            if (psi.Verbs.Contains("print", StringComparer.OrdinalIgnoreCase))
            {
                psi.Verb = "print";
                Process.Start(psi)?.Dispose();
                return Loc.T("An den Standarddrucker gesendet.");
            }
        }
        else
        {
            // CUPS (Linux, macOS): Drucker wählen (es gibt nicht immer einen Standarddrucker), ohne an die Seite anzupassen
            var printers = Lpstat("-e")?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
            if (printers.Length > 0 && topLevel is Window owner)
            {
                var info = Loc.T("Gedruckt wird über CUPS ohne PDF-Programm, in Originalgröße („print-scaling=none“).");
                if (await ChoosePrinterAsync(owner, printers, CupsDefaultPrinter(), info, booklet ? 0 : pageCount, booklet) is not { } choice)
                    return "";
                var chosen = choice.Printer;
                // Jedes Exemplar als eigener Auftrag: Mit „lp -n“ landeten bei einer Seite und beidseitigem Druck
                // die Kopien nicht auf eigenen Blättern (CUPS/cups-browsed/Drucker), getrennte Aufträge beginnen immer neu
                var args = LpArguments(chosen, choice.Duplex, choice.Pages, pdfPath, choice.Monochrome);
                var (exitCode, output, error) = await RunAsync("lp", [.. args]);
                for (var copy = 2; copy <= choice.Copies && exitCode == 0; copy++)
                    (exitCode, _, error) = await RunAsync("lp", [.. args]);
                if (exitCode == 0)
                {
                    // Angehaltene Warteschlange: Auftrag wartet nur
                    await Task.Delay(1500);
                    if (Lpstat($"-p{chosen}") is { } state && state.Contains(" disabled", StringComparison.Ordinal))
                    {
                        var reason = string.Join(" ", state.Split('\n').Skip(1).Select(l => l.Trim()).Where(l => l.Length > 0));
                        return Loc.F($"Der Auftrag wartet: Der Drucker „{chosen}“ ist angehalten{(reason.Length > 0 ? $" ({reason})" : "")}. "
                               + $"Das ist eine Einstellung des Systems (CUPS) – in der Druckerwarteschlange nachsehen oder den Drucker neu einrichten.");
                    }
                    // Hängt der Auftrag (z. B. cups-browsed findet keinen bereiten Drucker, weil ein Toner leer ist)?
                    if (CupsJobStatus.JobId(output) is { } jobId && await StuckJobAsync(chosen, jobId) is { } stuck)
                        return stuck;
                    return Loc.F($"An „{chosen}“ gesendet.") + DirectPrinting.CopiesNote(choice.Copies) + (choice.Monochrome ? Loc.T(" Schwarzweiß.") : "");
                }
                OpenInViewer(pdfPath);
                return Loc.F($"Drucken über CUPS ging nicht ({error.Trim()}), das PDF wurde im PDF-Programm geöffnet – bitte dort drucken.");
            }
        }

        // Sonst im PDF-Programm öffnen und dort drucken
        OpenInViewer(pdfPath);
        return Loc.T("Direktes Drucken ist hier nicht möglich, das PDF wurde im PDF-Programm geöffnet – bitte dort drucken.");
    }

    /// <summary>
    /// Argumente für <c>lp</c> (ein Exemplar): Drucker, Originalgröße, ein-/beidseitig, Seitenauswahl (null = alle) und
    /// schwarzweiß (<c>print-color-mode=monochrome</c>). Mehrere Exemplare sind getrennte Aufträge.
    /// </summary>
    public static List<string> LpArguments(string printer, DuplexMode duplex, IReadOnlyList<int>? pages, string pdfPath,
        bool monochrome = false)
    {
        var args = new List<string> { "-d", printer, "-o", "print-scaling=none", "-o", "sides=" + DuplexModes.CupsSides(duplex) };
        if (monochrome)
            args.AddRange(["-o", "print-color-mode=monochrome"]);
        if (pages != null)
            args.AddRange(["-P", PageRange.Format(pages)]);
        args.Add(pdfPath);
        return args;
    }

    /// <summary>Ausgabe von <c>lpstat</c> (englisch, damit sie sich auswerten lässt); null, wenn es CUPS nicht gibt.</summary>
    static string? Lpstat(params string[] options)
    {
        try
        {
            var psi = new ProcessStartInfo("lpstat", options) { RedirectStandardOutput = true, RedirectStandardError = true };
            psi.Environment["LC_ALL"] = "C";
            using var process = Process.Start(psi);
            if (process == null)
                return null;
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0 ? output : null;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    /// <summary>Standarddrucker von CUPS („system default destination: Name“), sonst null.</summary>
    static string? CupsDefaultPrinter() =>
        Lpstat("-d") is { } output && output.IndexOf(':') is var colon and >= 0
            && output.StartsWith("system default destination", StringComparison.Ordinal)
            ? output[(colon + 1)..].Trim()
            : null;

    /// <summary>
    /// Beobachtet den Auftrag einige Sekunden lang. Kommt er nicht weiter, eine Meldung mit dem, was der Drucker selbst
    /// meldet (z. B. „Toner leer“), und dem Befehl zum Löschen; sonst null.
    /// </summary>
    static async Task<string?> StuckJobAsync(string printer, string jobId)
    {
        string? status = null;
        for (var i = 0; i < 8; i++)
        {
            status = Lpstat("-l", "-o") is { } jobs ? CupsJobStatus.Status(jobs, jobId) : null;
            if (status == null)
                return null; // fertig an den Drucker übergeben
            if (CupsJobStatus.IsStuck(status))
                break;
            await Task.Delay(1000);
        }
        if (status == null || !CupsJobStatus.IsStuck(status))
            return null;

        // Was meldet der Drucker selbst? Bei Warteschlangen von cups-browsed steht seine Adresse in lpoptions
        var problem = "";
        if (await RunAsync("lpoptions", "-p", printer) is { ExitCode: 0 } options
            && CupsJobStatus.DeviceUri(options.Output) is { } uri
            && await RunAsync("ipptool", "-T", "5", "-tv", uri, "get-printer-attributes.test") is { Output: var attributes })
            problem = CupsJobStatus.PrinterProblem(attributes);
        return Loc.F($"Der Auftrag wartet: Der Drucker „{printer}“ ist nicht bereit")
               + (problem != "" ? $" ({problem})" : $" (CUPS: {status})")
               + Loc.T(". Am Drucker nachsehen – der Auftrag startet von selbst, sobald er bereit ist. ")
               + Loc.F($"Abbrechen mit „cancel {jobId}“ oder in der Druckerwarteschlange.");
    }

    static async Task<(int ExitCode, string Output, string Error)> RunAsync(string program, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(program, args) { RedirectStandardOutput = true, RedirectStandardError = true };
            // Englische Ausgaben, damit sie sich auswerten lassen
            psi.Environment["LC_ALL"] = "C";
            using var process = Process.Start(psi);
            if (process == null)
                return (-1, "", Loc.F($"{program} ließ sich nicht starten"));
            var error = process.StandardError.ReadToEndAsync();
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (process.ExitCode, output, await error);
        }
        catch (Win32Exception)
        {
            return (-1, "", Loc.F($"{program} ist nicht installiert"));
        }
    }

    public async Task<string?> SaveToPenAsync(string fileName, Func<Task<string?>> create)
    {
        var pens = PenContents.FindPens();
        var target = pens.Count == 1
            ? Path.Combine(pens[0], fileName)
            : await SaveAsync(Loc.T("Auf den Stift speichern (Laufwerk „tiptoi“ wählen)"), fileName, Loc.T("GME-Datei"), ".gme");
        if (target == null)
            return null;

        var source = await create();
        if (source == null)
            return null;
        File.Copy(source, target, overwrite: true);
        return target;
    }
}
