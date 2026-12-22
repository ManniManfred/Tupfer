using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tupfer.Designer.Gme;
using Tupfer.Designer.Model;
using Tupfer.Designer.Oid;
using Tupfer.Designer.Services;

namespace Tupfer.Designer.ViewModels;

/// <summary>Dateidialoge, werden vom Fenster bereitgestellt.</summary>
public interface IFileDialogs
{
    Task<string?> OpenAsync(string title, string filterName, params string[] patterns);
    Task<string?> SaveAsync(string title, string suggestedName, string filterName, string extension);

    /// <summary>Die Dateien wurden geschrieben (im Browser werden sie jetzt heruntergeladen).</summary>
    Task SavedAsync(params string[] paths) => Task.CompletedTask;

    /// <summary>Öffnet eine geschriebene Datei im zugehörigen Programm (Desktop; im Browser genügt der Download).</summary>
    void OpenInViewer(string path) { }

    /// <summary>Pfad für das Protokoll (in Nextcloud: der Pfad dort statt der Kopie im Arbeitsverzeichnis).</summary>
    string DisplayPath(string path) => path;

    /// <summary>Ein neues, leeres Projekt wurde angelegt.</summary>
    void ProjectCreated() { }

    /// <summary>Zeigt einen längeren Text in einem eigenen Fenster (Desktop).</summary>
    Task ShowTextAsync(string title, string text) => Task.CompletedTask;

    /// <summary>Lässt einen Ordner wählen (Desktop), z. B. das Laufwerk des Stifts; null bei Abbruch oder im Browser.</summary>
    Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);

    /// <summary>Öffnet die Adresse im Webbrowser (im Browser in einem neuen Tab).</summary>
    void OpenUrl(string url) { }

    /// <summary>
    /// Zeigt den Stift-Manager in einem eigenen Fenster (Desktop); <paramref name="closed"/> wird gerufen, wenn es
    /// geschlossen ist. null = geht hier nicht (Browser), dann erscheint er als Ebene über der Ansicht.
    /// </summary>
    IToolWindow? ShowPenManager(PenManagerViewModel manager, Action closed) => null;

    /// <summary>Rückfrage mit Ja/Nein (z. B. ungespeicherte Änderungen verwerfen); true = Ja.</summary>
    Task<bool> ConfirmAsync(string message) => Task.FromResult(true);

    /// <summary>
    /// Druckt die PDF-Datei direkt (Desktop: Standarddrucker bzw. unter Linux/macOS nach Auswahl des Druckers,
    /// Browser: Druckdialog) und löscht sie danach, sobald sie nicht mehr gebraucht wird. Liefert einen Hinweis,
    /// wie es weitergeht, oder „“, wenn die Druckerauswahl abgebrochen wurde. Bei mehr als einer Seite
    /// (<paramref name="pageCount"/>) lässt die Druckerauswahl die zu druckenden Seiten angeben; dort wird auch
    /// ein- oder beidseitiger Druck und die Anzahl der Exemplare gewählt (bei <paramref name="booklet"/> ist die kurze Kante vorausgewählt).
    /// </summary>
    Task<string> PrintAsync(string pdfPath, int pageCount = 0, bool booklet = false);

    /// <summary>
    /// Druckt die Seiten direkt (Windows, siehe <see cref="DirectPrinting"/>) nach Auswahl des Druckers. Liefert eine
    /// Meldung, „“ bei Abbruch oder null, wenn das hier nicht geht (dann über das PDF drucken). Mit
    /// <paramref name="booklet"/> beidseitig an der kurzen Kante gewendet (Broschüre), sonst lassen sich die zu druckenden Seiten angeben.
    /// </summary>
    Task<string?> PrintDirectAsync(IReadOnlyList<PdfPageSpec> pages, int dpi, int pixelSize, bool booklet = false) => Task.FromResult<string?>(null);

    /// <summary>
    /// Speichert eine Datei auf den Stift: erst wird das Ziel gewählt (Laufwerk „tiptoi“ oder Dialog),
    /// dann erzeugt <paramref name="create"/> die Datei (null = Fehler) und sie wird dorthin kopiert.
    /// Liefert den Zielnamen, oder null bei Abbruch oder Fehler.
    /// </summary>
    Task<string?> SaveToPenAsync(string fileName, Func<Task<string?>> create);
}

/// <summary>Ein eigenes, nicht modales Fenster (z. B. der Stift-Manager).</summary>
public interface IToolWindow
{
    void Activate();
    void Close();
}

public partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel()
    {
        _project = CreateDefaultProject(Log);
        MarkSaved();
    }

    // ---------- Ungespeicherte Änderungen ----------

    /// <summary>Zuletzt geladener bzw. gespeicherter Stand (JSON, Pfade relativ zu Base); null = unbekannt, gilt als geändert.</summary>
    (string Base, string Json)? _saved;

    (string Base, string Json) Snapshot() => (BaseDir, ProjectStore.ToJson(Project.ToFile(BaseDir)));

    void MarkSaved() => _saved = Snapshot();

    /// <summary>true, wenn das Projekt seit dem Laden bzw. Speichern geändert wurde.</summary>
    public bool IsModified => _saved is not { } saved || ProjectStore.ToJson(Project.ToFile(saved.Base)) != saved.Json;

    /// <summary>Fragt bei ungespeicherten Änderungen, ob sie verworfen werden dürfen; true = weitermachen.</summary>
    async Task<bool> ConfirmDiscardAsync()
    {
        if (!IsModified || Dialogs == null)
            return true;
        return await Dialogs.ConfirmAsync(Loc.T("Das Projekt hat ungespeicherte Änderungen. Sollen sie verworfen werden?"));
    }

    public IFileDialogs? Dialogs { get; set; }

    /// <summary>false im Browser: dort gibt es keine externen Programme wie tttool.</summary>
    public static bool IsDesktop => !OperatingSystem.IsBrowser();

    /// <summary>Beispielprojekte unter „Datei → Beispiele“; leer, wenn keine mitgeliefert werden.</summary>
    public static IReadOnlyList<ExampleProject> Examples { get; set; } = [];

    public static bool HasExamples => Examples.Count > 0;

    /// <summary>Öffnet die Download-Seite mit den Setups (nur im Browser, sonst null).</summary>
    public static Action? OpenDownloads { get; set; }

    public static bool HasDownloads => OpenDownloads != null;

    /// <summary>Menü „Hilfe“ nur zeigen, wenn etwas darin steht (in Nextcloud ist es leer).</summary>
    public static bool HasHelp => HasDownloads || CanUpdate;

    /// <summary>
    /// Schließt den Designer in der einbettenden Anwendung (Büro); null, wenn er nicht eingebettet ist.
    /// Die Rückfrage bei ungespeicherten Änderungen stellt die einbettende Anwendung.
    /// </summary>
    public static Action? CloseHost { get; set; }

    public static bool HasCloseHost => CloseHost != null;

    /// <summary>false in Browsern ohne Speichern-Dialog (z. B. auf dem Handy): Dort gibt es „Auf den Stift speichern“ nicht.</summary>
    public static bool CanSaveToPen { get; set; } = true;

    /// <summary>Stimmen lassen sich wählen (mit der natürlichen Sprachausgabe, im Browser und am Desktop).</summary>
    public static bool HasVoices => TextToSpeech.NaturalSynthesizer != null;

    [ObservableProperty] ProjectViewModel _project;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(FileName))]
    string? _filePath;

    [ObservableProperty] string _logText = "";
    /// <summary>Kleinster und größter Zoom (20 % … 1000 %).</summary>
    public const double MinZoom = 0.2, MaxZoom = 10;

    double _zoom = 1.0;
    /// <summary>Zoom der Seitenansicht, begrenzt auf <see cref="MinZoom"/> … <see cref="MaxZoom"/>.</summary>
    public double Zoom
    {
        get => _zoom;
        set
        {
            if (SetProperty(ref _zoom, Math.Clamp(value, MinZoom, MaxZoom)))
                OnPropertyChanged(nameof(ZoomText));
        }
    }

    /// <summary>Zoom als bearbeitbarer Text in Prozent, z. B. „150 %“. Ungültige Eingaben werden verworfen.</summary>
    public string ZoomText
    {
        get => $"{Math.Round(Zoom * 100)} %";
        set
        {
            var text = (value ?? "").Replace("%", "").Trim().Replace(',', '.');
            if (double.TryParse(text, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var percent) && percent > 0)
                Zoom = percent / 100;
            // Text immer neu anzeigen (auch nach ungültiger oder begrenzter Eingabe)
            OnPropertyChanged();
        }
    }
    [ObservableProperty] bool _printElements = true;

    /// <summary>Auf der Seite nur OID-Flächen bearbeiten, Bilder und Texte sind gesperrt.</summary>
    [ObservableProperty] bool _areasOnly;

    /// <summary>Klicken auf der Seite nimmt Objekte in die Auswahl auf bzw. entfernt sie (für Touch).</summary>
    [ObservableProperty] bool _multiSelect;

    /// <summary>Form neuer OID-Flächen; <c>null</c>: kein Werkzeug, Ziehen auf freier Stelle legt keine Fläche an.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RectangleTool), nameof(EllipseTool), nameof(PolygonTool))]
    AreaShape? _areaTool = AreaShape.Rectangle;

    // Für die Werkzeugknöpfe: Einschalten wählt die Form, Ausschalten schaltet das Werkzeug ab
    public bool RectangleTool { get => AreaTool == AreaShape.Rectangle; set => SetTool(AreaShape.Rectangle, value); }
    public bool EllipseTool { get => AreaTool == AreaShape.Ellipse; set => SetTool(AreaShape.Ellipse, value); }
    public bool PolygonTool { get => AreaTool == AreaShape.Polygon; set => SetTool(AreaShape.Polygon, value); }

    /// <summary>Die Zeichenwerkzeuge legen Farbflächen statt OID-Flächen an.</summary>
    [ObservableProperty] bool _drawColorShapes;

    partial void OnDrawColorShapesChanged(bool value)
    {
        if (!value)
            return;
        // Farbflächen sind Elemente: dürfen nicht gesperrt sein, und ein Werkzeug muss gewählt sein
        AreasOnly = false;
        AreaTool ??= AreaShape.Rectangle;
    }

    partial void OnAreasOnlyChanged(bool value)
    {
        if (value)
            DrawColorShapes = false;
    }

    void SetTool(AreaShape shape, bool on)
    {
        if (on)
            AreaTool = shape;
        else if (AreaTool == shape)
            AreaTool = null;
    }

    /// <summary>Die Anfasser eines Bilds schneiden zu statt zu skalieren.</summary>
    [ObservableProperty] bool _cropMode;
    [ObservableProperty] int _selectedTab;

    /// <summary>Programmversion (aus Directory.Build.props), z. B. „1.2.0“.</summary>
    public static string Version { get; } = typeof(MainWindowViewModel).Assembly.GetName().Version?.ToString(3) ?? "";

    /// <summary>Programmname mit Version.</summary>
    public static string AppName { get; } = $"Tupfer Designer {Version}";

    public string Title => $"{AppName} – {FileName}";

    /// <summary>Name der Projektdatei für die Titelleiste.</summary>
    public string FileName => FilePath == null ? Loc.T("Neues Projekt") : Path.GetFileName(FilePath);

    /// <summary>
    /// Name des Projekts ohne Endung für Exporte (GME, PDF …), null bei ungespeicherten Projekten. In Nextcloud der
    /// Name der Datei dort, der vom Namen der lokalen Kopie abweichen kann.
    /// </summary>
    string? ProjectBaseName => FilePath == null ? null : ProjectStore.BaseName(Dialogs?.DisplayPath(FilePath) ?? FilePath);

    /// <summary>Verzeichnis, in das das geöffnete *.tupfer entpackt wurde (null bei alten bzw. neuen Projekten).</summary>
    string? _archiveDir;

    /// <summary>Verzeichnis, relativ zu dem Pfade im Projekt gelten und in dem Aufnahmen abgelegt werden.</summary>
    string BaseDir => _archiveDir ?? (FilePath != null ? Path.GetDirectoryName(FilePath)! : Environment.CurrentDirectory);

    /// <summary>Zwischenspeicher der Sprachausgabe beim Anhören; ungespeicherte Projekte haben noch kein Verzeichnis.</summary>
    string TtsCacheDir => FilePath == null && IsDesktop
        ? Path.Combine(Path.GetTempPath(), "tupfer-tts-cache")
        : Path.Combine(BaseDir, "tts-cache");

    public void Log(string message) => LogText += message + Environment.NewLine;

    /// <summary>Protokoll unten anzeigen (Menü Ansicht); Fehler und Hinweise blenden es ein.</summary>
    [ObservableProperty] bool _showLog;

    /// <summary>Darstellung (Wie System / Hell / Dunkel); wird in den Einstellungen gespeichert und wirkt sofort.</summary>
    public AppTheme Theme
    {
        get => _theme;
        set
        {
            if (_theme == value)
                return;
            _theme = value;
            App.ApplyTheme(value);
            var settings = Settings.Load();
            settings.Theme = value;
            settings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ThemeSystem));
            OnPropertyChanged(nameof(ThemeLight));
            OnPropertyChanged(nameof(ThemeDark));
        }
    }
    AppTheme _theme = Settings.Load().Theme;

    // Für die Auswahl im Menü (Optionsfelder)
    public bool ThemeSystem { get => Theme == AppTheme.System; set { if (value) Theme = AppTheme.System; } }
    public bool ThemeLight { get => Theme == AppTheme.Light; set { if (value) Theme = AppTheme.Light; } }
    public bool ThemeDark { get => Theme == AppTheme.Dark; set { if (value) Theme = AppTheme.Dark; } }

    /// <summary>Sprache der Oberfläche („“ = wie System, sonst Code aus <see cref="Loc.Languages"/>); wird gespeichert und wirkt sofort.</summary>
    public string Language
    {
        get => _language;
        set
        {
            value = Loc.IsSupported(value) ? value : "";
            if (_language == value)
                return;
            _language = value;
            Loc.Apply(value);
            var settings = Settings.Load();
            settings.Language = value;
            settings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(LanguageSystem));
            OnPropertyChanged(nameof(LanguageDe));
            OnPropertyChanged(nameof(LanguageEn));
            OnPropertyChanged(nameof(LanguageFr));
            OnPropertyChanged(nameof(LanguageNl));
            OnPropertyChanged(nameof(LanguageEs));
            OnPropertyChanged(nameof(LanguagePt));
            OnPropertyChanged(nameof(FileName));
            OnPropertyChanged(nameof(Title));
            Project.RefreshTexts();
        }
    }
    string _language = Settings.Load().Language is var saved && Loc.IsSupported(saved) ? saved : "";

    // Für die Auswahl im Menü (Optionsfelder)
    public bool LanguageSystem { get => Language == ""; set { if (value) Language = ""; } }
    public bool LanguageDe { get => Language == "de"; set { if (value) Language = "de"; } }
    public bool LanguageEn { get => Language == "en"; set { if (value) Language = "en"; } }
    public bool LanguageFr { get => Language == "fr"; set { if (value) Language = "fr"; } }
    public bool LanguageNl { get => Language == "nl"; set { if (value) Language = "nl"; } }
    public bool LanguageEs { get => Language == "es"; set { if (value) Language = "es"; } }
    public bool LanguagePt { get => Language == "pt"; set { if (value) Language = "pt"; } }

    [RelayCommand] void HideLog() => ShowLog = false;

    /// <summary>Meldung, die gelesen werden soll (Fehler, Hinweis, Ergebnis): blendet das Protokoll ein.</summary>
    void Notice(string message)
    {
        Log(message);
        ShowLog = true;
    }

    /// <summary>Inhalt eines neuen Projekts (wie „Datei → Neu“), z. B. zum Anlegen einer Projektdatei.</summary>
    public static ProjectFile DefaultProjectFile() => CreateDefaultProject(_ => { }).ToFile(Environment.CurrentDirectory);

    static ProjectViewModel CreateDefaultProject(Action<string> log)
    {
        var p = new ProjectViewModel(log) { Comment = Loc.T("Mein tiptoi-Buch"), Language = Loc.SpeechLanguage, Welcome = "willkommen" };
        p.Speak.Add(new SpeakViewModel { Name = "willkommen", Text = Loc.In(Loc.SpeechLanguage, "Hallo! Tippe auf ein Bild.") });
        p.Speak.Add(new SpeakViewModel { Name = "hallo", Text = Loc.In(Loc.SpeechLanguage, "Das ist ein Beispiel.") });
        p.AddScript("beispiel", "P(hallo)");
        p.Pages.Add(new PageViewModel(p) { Name = Loc.PageName(1) });
        p.AssignCodes();
        p.SelectedPage = p.Pages[0];
        p.SelectedScript = p.Scripts[0];
        return p;
    }

    /// <param name="action">Deutscher Text für die Fehlermeldung, wird erst dort übersetzt.</param>
    async Task Guard(string action, Func<Task> body)
    {
        try
        {
            await body();
        }
        catch (Exception ex)
        {
            Notice(Loc.F($"Fehler bei {Loc.T(action)}: {ex.Message}"));
        }
    }

    // ---------- Datei ----------

    [RelayCommand]
    Task NewProject() => Guard("Neu", async () =>
    {
        if (!await ConfirmDiscardAsync())
            return;
        // Desktop: gleich als Datei anlegen
        string? path = null;
        if (RequireProjectFile && (path = await AskProjectPathAsync(Loc.T("Neues Projekt anlegen"), "projekt")) == null)
            return;
        Project = CreateDefaultProject(Log);
        _archiveDir = null;
        FilePath = null;
        Dialogs?.ProjectCreated();
        MarkSaved();
        if (path != null)
        {
            _saved = WriteProject(path);
            Log(Loc.F($"Neues Projekt angelegt: {path}"));
        }
        else
            Log(Loc.T("Neues Projekt angelegt."));
    });

    /// <summary>
    /// Schließt das Projekt (bei ungespeicherten Änderungen mit Rückfrage) und zeigt den Startbildschirm.
    /// Dahinter liegt ein leeres Projekt ohne Datei, damit nichts mehr in die alte Datei geschrieben wird.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCloseProject))]
    Task CloseProject() => Guard("Schließen", async () =>
    {
        if (!await ConfirmDiscardAsync())
            return;
        var name = FileName;
        TestMode = false;
        Project = CreateDefaultProject(Log);
        _archiveDir = null;
        FilePath = null;
        Dialogs?.ProjectCreated();
        MarkSaved();
        ShowStartScreen = true;
        Log(Loc.F($"Projekt „{name}“ geschlossen."));
    });

    bool CanCloseProject() => !ShowStartScreen;

    /// <summary>Bereitet das Projekt auf Bauen, Export und Test vor.</summary>
    void PrepareProject()
    {
        // Ein Satz in der Begrüßung ist keine Namensliste: als Text anlegen, damit er vorgelesen wird
        if (Project.HasWelcomeProblem)
        {
            var sentence = Project.Welcome.Trim();
            Project.WelcomeAsTextCommand.Execute(null);
            Log(Loc.F($"Begrüßung „{sentence}“ als Text „{Project.Welcome}“ angelegt (Tab „Sprachausgabe“)."));
        }
    }

    // Im Browser kehrt die Dateiauswahl nach Abbrechen teils nie zurück: Befehl trotzdem freigeben
    [RelayCommand(AllowConcurrentExecutions = true)]
    Task OpenProject() => Guard("Öffnen", async () =>
    {
        // Erst nach der Auswahl fragen: Im Browser darf der Dateidialog nur direkt nach dem Klick kommen
        var directory = Environment.CurrentDirectory;
        var path = await Dialogs!.OpenAsync(Loc.T("Projekt öffnen"), Loc.T("Tupfer-Projekt"), "*" + ProjectStore.Extension, "*" + ProjectStore.LegacyExtension);
        if (path == null)
            return;
        if (!await ConfirmDiscardAsync())
        {
            // Im Browser hat die Auswahl schon ein neues Arbeitsverzeichnis angelegt: beim bisherigen Projekt bleiben
            if (Directory.Exists(directory))
                Environment.CurrentDirectory = directory;
            return;
        }
        LoadProject(path);
    });

    [RelayCommand]
    void ShowDownloads() => OpenDownloads?.Invoke();

    [RelayCommand]
    void CloseInHost() => CloseHost?.Invoke();

    [RelayCommand]
    Task OpenExample(ExampleProject example) => Guard("Öffnen", async () =>
    {
        if (!await ConfirmDiscardAsync())
            return;
        Log(Loc.F($"Lade „{example.Title}“ …"));
        Load(await example.FetchAsync());
    });

    /// <summary>Öffnet ein Projekt oder importiert eine tttool-YAML-Datei (z. B. von der Kommandozeile).</summary>
    public void Load(string path)
    {
        try
        {
            path = Path.GetFullPath(path);
            if (path.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".yml", StringComparison.OrdinalIgnoreCase))
                LoadYaml(path);
            else
                LoadProject(path);
        }
        catch (Exception ex)
        {
            Notice(Loc.F($"Fehler beim Öffnen von {path}: {ex.Message}"));
        }
    }

    void LoadProject(string path)
    {
        if (ProjectStore.IsArchive(path))
        {
            // *.tupfer: Bilder und Aufnahmen werden zum Bearbeiten in ein Arbeitsverzeichnis entpackt
            var (file, baseDir) = ProjectStore.LoadArchive(path, ProjectStore.ArchiveWorkDir(path));
            Project = ProjectViewModel.FromFile(file, baseDir, Log);
            _archiveDir = baseDir;
        }
        else
        {
            // Altes Format (*.tupfer.json): Bilder und Aufnahmen liegen neben der Datei
            Project = ProjectViewModel.FromFile(ProjectStore.Load(path), Path.GetDirectoryName(path)!, Log);
            _archiveDir = null;
        }
        FilePath = path;
        AddRecent(path);
        Log(Loc.F($"Projekt geladen: {Dialogs?.DisplayPath(path) ?? path}"));
        MarkSaved();
        ConvertOpusRecordings();
    }

    /// <summary>
    /// Wandelt Aufnahmen im Format Ogg Opus (z. B. WhatsApp-Sprachnachrichten, die vor der Umwandlung beim Laden
    /// übernommen wurden) in Ogg Vorbis um: Opus kann der Stift nicht abspielen. Nur Dateien im Projektverzeichnis.
    /// </summary>
    void ConvertOpusRecordings()
    {
        var baseDir = Path.GetFullPath(BaseDir) + Path.DirectorySeparatorChar;
        foreach (var speak in Project.Speak.Where(s => s.HasRecording))
        {
            try
            {
                var file = Path.GetFullPath(speak.Recording!, BaseDir);
                if (!file.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                    continue;
                var data = File.ReadAllBytes(file);
                if (!OpusReader.IsOpus(data))
                    continue;
                File.WriteAllBytes(file, Audio.OpusToVorbis(data));
                Log(Loc.F($"Aufnahme für „{speak.Name}“ von Opus in Ogg Vorbis umgewandelt: {file}"));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                Log(Loc.F($"Aufnahme für „{speak.Name}“ ließ sich nicht in Ogg Vorbis umwandeln: {ex.Message}"));
            }
        }
    }

    void LoadYaml(string path)
    {
        var file = TttoolYaml.Import(path);
        Project = ProjectViewModel.FromFile(file, Path.GetDirectoryName(path)!, Log);
        _archiveDir = null;
        FilePath = null;
        MarkSaved();
        Log(Loc.F($"Importiert: {path} ({file.Scripts.Count} Skripte, {file.Speak.Count} Texte)."));
        if (!string.IsNullOrWhiteSpace(file.ExtraYaml))
            Log(Loc.T("Hinweis: Nicht unterstützte Einträge wurden unter Projekt → Weitere YAML-Einträge übernommen."));
    }

    [RelayCommand]
    Task SaveProject() => Guard("Speichern", async () =>
    {
        if (FilePath == null)
        {
            await SaveProjectAs();
            return;
        }
        var path = FilePath;
        if (ProjectStore.IsLegacy(path))
        {
            // Altes Format: als *.tupfer daneben speichern, die alte Datei bleibt unverändert
            path = Path.Combine(Path.GetDirectoryName(path)!, ProjectStore.BaseName(path) + ProjectStore.Extension);
            if (File.Exists(path))
            {
                await SaveProjectAs();
                return;
            }
        }
        var saved = WriteProject(path);
        await Dialogs!.SavedAsync(path);
        _saved = saved;
        Log(Loc.F($"Gespeichert: {Dialogs!.DisplayPath(path)}"));
    });

    [RelayCommand]
    Task SaveProjectAs() => Guard("Speichern", async () =>
    {
        var path = await AskProjectPathAsync(Loc.T("Projekt speichern"), ProjectBaseName ?? "projekt");
        if (path == null) return;
        var saved = WriteProject(path);
        await Dialogs!.SavedAsync(path);
        _saved = saved;
        Log(Loc.F($"Gespeichert: {Dialogs!.DisplayPath(path)}"));
    });

    /// <summary>
    /// Speichert das Projekt als *.tupfer mit allen Bildern und Aufnahmen. War es noch keins (neu oder altes
    /// Format), wird danach wie nach dem Öffnen im Arbeitsverzeichnis weitergearbeitet: Die Dateien werden
    /// dorthin kopiert und neue Aufnahmen landen dort.
    /// </summary>
    /// <returns>Der geschriebene Stand (gilt als gespeichert, sobald die Datei auch angekommen ist, z. B. in Nextcloud).</returns>
    (string Base, string Json) WriteProject(string path)
    {
        Project.AssignCodes();
        var (entries, mediaPath, missing) = ProjectStore.SaveArchive(Project.ToFile(BaseDir), BaseDir, path);
        if (missing.Count > 0)
            Notice(Loc.F($"Achtung: {missing.Count} Datei(en) fehlen und sind nicht in der Projektdatei:\n  ") + string.Join("\n  ", missing));
        if (_archiveDir == null)
        {
            var dir = ProjectStore.ArchiveWorkDir(path);
            if (!string.Equals(Path.GetFullPath(dir), Path.GetFullPath(BaseDir), StringComparison.Ordinal))
                MoveToWorkDir(entries, mediaPath, dir);
            _archiveDir = dir;
        }
        FilePath = path;
        AddRecent(path);
        return Snapshot();
    }

    void MoveToWorkDir(Dictionary<string, string> entries, string mediaPath, string dir)
    {
        foreach (var (source, entry) in entries)
        {
            var target = Path.GetFullPath(entry, dir);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, overwrite: true);
        }
        string Moved(string path) =>
            entries.TryGetValue(Path.GetFullPath(path, BaseDir), out var entry) ? Path.GetFullPath(entry, dir) : path;
        foreach (var e in Project.AllPages.SelectMany(p => p.Elements).Where(e => e.IsImage && !string.IsNullOrEmpty(e.ImagePath)))
            e.ImagePath = Moved(e.ImagePath);
        foreach (var s in Project.Speak.Where(s => s.HasRecording))
            s.Recording = Moved(s.Recording!);
        Project.MediaPath = mediaPath;
    }

    // Im Browser kehrt die Dateiauswahl nach Abbrechen teils nie zurück: Befehl trotzdem freigeben
    [RelayCommand(AllowConcurrentExecutions = true)]
    Task ImportYaml() => Guard("YAML-Import", async () =>
    {
        var path = await Dialogs!.OpenAsync(Loc.T("tttool-YAML importieren"), "tttool YAML", "*.yaml", "*.yml");
        if (path == null || !await ConfirmDiscardAsync())
            return;
        // Desktop: das importierte Projekt gleich als Datei anlegen
        string? target = null;
        if (RequireProjectFile && (target = await AskProjectPathAsync(Loc.T("Importiertes Projekt speichern"), Path.GetFileNameWithoutExtension(path))) == null)
            return;
        LoadYaml(path);
        if (target != null)
        {
            _saved = WriteProject(target);
            Log(Loc.F($"Gespeichert: {target}"));
        }
    });

    [RelayCommand]
    Task ExportYaml() => Guard("YAML-Export", async () =>
    {
        PrepareProject();
        var name = ProjectBaseName ?? "projekt";
        var path = await Dialogs!.SaveAsync(Loc.T("tttool-YAML exportieren"), name + ".yaml", "tttool YAML", ".yaml");
        if (path == null) return;
        WriteYaml(path);
        await Dialogs!.SavedAsync(path, TttoolYaml.CodesPathFor(path));
    });

    void WriteYaml(string path)
    {
        var file = Project.ToFile(BaseDir);
        TttoolYaml.Export(file, path);
        CopyRecordingsForTttool(file, Path.GetDirectoryName(path)!);
        Project.Replay = file.Replay;
        Project.Stop = file.Stop;
        Log(Loc.F($"YAML geschrieben: {path} (+ {Path.GetFileName(TttoolYaml.CodesPathFor(path))})"));
    }

    [RelayCommand]
    Task BuildGme() => Guard("GME-Erstellung", async () =>
    {
        var gme = await CreateGme();
        if (gme == null) return;
        if (!IsDesktop)
            await Dialogs!.SavedAsync(gme);
        Notice(Loc.F($"GME erstellt: {(IsDesktop ? gme : Path.GetFileName(gme))} – auf den Stift kopieren und Produkt-Code {Project.ProductId} antippen."));
    });

    [RelayCommand]
    Task SaveToPen() => Guard("Auf den Stift speichern", async () =>
    {
        PrepareProject();
        var name = (ProjectBaseName ?? "projekt") + ".gme";
        string? built = null;
        // Linux: angesteckten, aber noch nicht eingehängten Stift einhängen, damit er gefunden wird
        foreach (var message in (await PenMounter.MountAsync()).Messages)
            Notice(message);
        var target = await Dialogs!.SaveToPenAsync(name, async () => built = await CreateGme());
        // Im Browser liegt die Datei nur im Speicher-Dateisystem und wird nicht mehr gebraucht
        if (!IsDesktop && built != null)
            File.Delete(built);
        if (target != null)
            Notice(Loc.F($"Auf den Stift gespeichert: {target}. Stift abmelden („Auswerfen“), dann Produkt-Code {Project.ProductId} antippen."));
    });

    /// <summary>
    /// Baut die GME-Datei und liefert ihren Pfad (null bei Fehler). Auf dem Desktop wird das Projekt
    /// gespeichert und die GME daneben erzeugt, im Browser im Arbeitsverzeichnis.
    /// </summary>
    async Task<string?> CreateGme()
    {
        PrepareProject();
        if (!IsDesktop)
        {
            var path = Path.Combine(BaseDir, (ProjectBaseName ?? "projekt") + ".gme");
            return await BuildGmeInternal(Project.ToFile(BaseDir), BaseDir, path) ? path : null;
        }
        if (FilePath == null)
        {
            Notice(Loc.T("Bitte das Projekt zuerst speichern – die GME-Datei wird neben der Projektdatei erzeugt."));
            await SaveProjectAs();
            if (FilePath == null) return null;
        }
        else
        {
            await SaveProject();
        }

        var dir = Path.GetDirectoryName(FilePath)!;
        var gme = Path.Combine(dir, ProjectBaseName + ".gme");
        bool ok;
        if (Project.UseTttool)
        {
            // Im Projektverzeichnis, damit tttool das Medienverzeichnis findet
            var yaml = Path.Combine(BaseDir, ProjectBaseName + ".yaml");
            WriteYaml(yaml);
            ok = await RunTttoolAssemble(yaml);
            var built = Path.ChangeExtension(yaml, ".gme");
            if (ok && !string.Equals(built, gme, StringComparison.Ordinal))
                File.Move(built, gme, overwrite: true);
        }
        else
        {
            ok = await BuildGmeInternal(Project.ToFile(BaseDir), BaseDir, gme);
        }
        return ok ? gme : null;
    }

    void LogFromAnyThread(string message) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Log(message));

    async Task<bool> RunTttoolAssemble(string yaml)
    {
        Log(Loc.F($"Starte: {Project.TttoolPath} assemble {Path.GetFileName(yaml)}"));
        int exit = await TttoolRunner.RunAsync(Project.TttoolPath, Path.GetDirectoryName(yaml)!, LogFromAnyThread,
            "assemble", Path.GetFileName(yaml));
        if (exit != 0)
            Notice(Loc.F($"tttool wurde mit Code {exit} beendet."));
        return exit == 0;
    }

    /// <summary>Baut die GME-Datei mit dem eingebauten Builder (Sprachausgaben werden zwischengespeichert).</summary>
    async Task<bool> BuildGmeInternal(ProjectFile file, string baseDir, string gmePath)
    {
        Log(Loc.F($"Baue {Path.GetFileName(gmePath)} …"));
        var tts = new TextToSpeech(Path.Combine(baseDir, "tts-cache"), LogFromAnyThread, Notice);
        await tts.PrepareAsync(file.Speak.Where(s => string.IsNullOrEmpty(s.Recording)).Select(s => (Voices.SpeechKey(file, s), s.Text)));
        var bytes = await Task.Run(() => GmeBuilder.Build(file, baseDir, tts.Speak, warn: m => LogFromAnyThread(Loc.T("Warnung: ") + m)));
        await File.WriteAllBytesAsync(gmePath, bytes);
        Log(Loc.F($"{bytes.Length / 1024.0:0.#} KB, {file.Scripts.Count} Skripte."));
        return true;
    }

    // ---------- Druck ----------

    List<string> Validate()
    {
        var problems = new List<string>();
        foreach (var page in Project.Pages)
        {
            var areas = page.PrintedAreas.ToList();
            foreach (var a in areas.Where(a => a.Oid == null))
                problems.Add(Loc.F($"{page.Name}: Fläche „{a.Caption}“ hat keinen gültigen Code."));
            var outlines = areas.Select(a => a.Outline()).ToList();
            for (int i = 0; i < areas.Count; i++)
                for (int j = i + 1; j < areas.Count; j++)
                    if (AreaGeometry.Overlaps(outlines[i], outlines[j]))
                        problems.Add(Loc.F($"{page.Name}: „{areas[i].Caption}“ und „{areas[j].Caption}“ überlappen sich."));
        }
        return problems;
    }

    // Im Browser kehrt die Dateiauswahl nach Abbrechen teils nie zurück: Befehl trotzdem freigeben
    [RelayCommand(AllowConcurrentExecutions = true)]
    Task ImportSvg() => Guard("SVG-Import", async () =>
    {
        if (Project.SelectedPage is not { } page) return;
        var path = await Dialogs!.OpenAsync(Loc.T("SVG importieren"), Loc.T("SVG-Grafik"), "*.svg");
        if (path == null) return;
        var result = SvgImporter.Import(await File.ReadAllTextAsync(path), Path.GetDirectoryName(path), BaseDir);
        // Eine leere Seite übernimmt die Größe der Zeichnung
        bool resize = page.Elements.Count == 0 && page.Areas.Count == 0
            && result.WidthMm is double w && w > 0 && result.HeightMm is double h && h > 0;
        Project.History.Change(() =>
        {
            if (resize)
            {
                page.WidthMm = Math.Round(result.WidthMm!.Value, 2);
                page.HeightMm = Math.Round(result.HeightMm!.Value, 2);
            }
            foreach (var entry in result.Elements)
            {
                var element = ElementViewModel.FromEntry(Project, entry, null);
                page.Elements.Add(element);
                if (element.IsText)
                    FitText(element);
            }
            foreach (var entry in result.Areas)
            {
                if (entry.Target == AreaTarget.Script && entry.Script.Length == 0)
                    entry.Script = Project.SelectedScript?.Name ?? Project.Scripts.FirstOrDefault()?.Name ?? "";
                page.Areas.Add(AreaViewModel.FromEntry(Project, entry));
            }
        });
        if (result.Elements.Count > 0)
            AreasOnly = false;
        Log(Loc.F($"SVG importiert: {result.Elements.Count} Bilder, Texte und Farbflächen, {result.Areas.Count} OID-Flächen")
            + (resize ? Loc.F($", Seitengröße {page.WidthMm} × {page.HeightMm} mm übernommen.") : "."));
        foreach (var warning in result.Warnings.Distinct())
            Notice(Loc.T("Hinweis: ") + warning);
    });

    /// <summary>
    /// Passt den Rahmen eines importierten Texts an die gemessene Größe an; die Grundlinie am Ankerpunkt
    /// (links, Mitte bzw. rechts je nach Ausrichtung) bleibt dabei stehen.
    /// </summary>
    static void FitText(ElementViewModel e)
    {
        const double scale = 10; // Pixel pro mm zum Messen
        var old = e.ToEntry(null);
        double f = e.Align switch { TextAlign.Center => 0.5, TextAlign.Right => 1, _ => 0 };
        double sizeMm = e.FontSize * 25.4 / 72;
        var anchor = ElementViewModel.ToPage(old, new Avalonia.Point(f * old.Width, SvgImporter.AscentFactor * sizeMm));
        try
        {
            e.Width = 10000;
            var text = e.CreateText(scale);
            double width = Math.Ceiling(text.Width / scale * 10) / 10 + 0.5, height = text.Height / scale, baseline = text.Baseline / scale;
            // Vom Anker zur Mitte des neuen Rahmens, gedreht wie das Element
            double vx = width / 2 - f * width, vy = height / 2 - baseline;
            double r = e.Rotation * Math.PI / 180, cos = Math.Cos(r), sin = Math.Sin(r);
            e.Width = Math.Round(width, 2);
            e.Height = Math.Round(height, 2);
            e.X = Math.Round(anchor.X + vx * cos - vy * sin - width / 2, 2);
            e.Y = Math.Round(anchor.Y + vx * sin + vy * cos - height / 2, 2);
        }
        catch (Exception ex) when (ex is InvalidOperationException or NullReferenceException or ArgumentException)
        {
            // Ohne Schriftsystem bleibt die Schätzung des Imports
            e.Width = old.Width;
        }
    }

    [RelayCommand]
    Task ExportSvg() => Guard("SVG-Export", async () =>
    {
        if (Project.SelectedPage is not { } page) return;
        var name = (ProjectBaseName is { } projectName ? projectName + "-" : "") + page.Name;
        name = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var path = await Dialogs!.SaveAsync(Loc.T("Seite als SVG exportieren"), name + ".svg", Loc.T("SVG-Grafik"), ".svg");
        if (path == null) return;
        var warnings = new List<string>();
        await File.WriteAllTextAsync(path, SvgExporter.Export(page, warnings));
        await Dialogs.SavedAsync(path);
        Log(Loc.F($"SVG geschrieben: {path} (OID-Flächen auf einer ausgeblendeten Ebene)."));
        foreach (var warning in warnings)
            Notice(Loc.T("Hinweis: ") + warning);
    });

    /// <summary>
    /// Speichert die Datei des gewählten Bildes (unverändert, ohne Zuschnitt und Drehung) auf die Festplatte,
    /// z. B. ein Foto aus Immich oder ein Bild aus einem geöffneten *.tupfer. Im Browser wird sie heruntergeladen.
    /// </summary>
    [RelayCommand]
    Task SaveImage() => Guard("Bild speichern", async () =>
    {
        if (Project.SelectedPage?.SelectedElement is not { IsImage: true } image)
            return;
        var source = image.ImagePath;
        if (string.IsNullOrEmpty(source) || !File.Exists(source))
            throw new FileNotFoundException(Loc.F($"Die Datei zum Bild „{image.FileName}“ fehlt."));
        var extension = Path.GetExtension(source);
        var filter = extension.Equals(".svg", StringComparison.OrdinalIgnoreCase) ? Loc.T("SVG-Grafik") : Loc.T("Bild");
        var path = await Dialogs!.SaveAsync(Loc.T("Bild speichern unter"), Path.GetFileName(source), filter, extension);
        if (path == null) return;
        bool same = string.Equals(Path.GetFullPath(path), Path.GetFullPath(source),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        // Ist das Ziel die Bilddatei selbst (im Browser liegt sie oft dort), bleibt sie erhalten,
        // auch wenn die Datei nach dem Herunterladen bzw. Hochladen weggeräumt wird
        string? keep = null;
        if (same)
        {
            keep = WorkFiles.UniquePath(Path.GetDirectoryName(source)!, Path.GetFileName(source) + ".bak");
            File.Copy(source, keep);
        }
        else
            File.Copy(source, path, overwrite: true);
        try
        {
            await Dialogs.SavedAsync(path);
        }
        finally
        {
            if (keep != null)
                File.Move(keep, source, overwrite: true);
        }
        Log(Loc.F($"Bild gespeichert: {Dialogs.DisplayPath(path)}"));
    });

    [RelayCommand]
    Task ExportPdf() => Guard("PDF-Export", async () =>
    {
        PrepareProject();
        Project.AssignCodes();
        var name = ProjectBaseName ?? "seiten";
        var path = await Dialogs!.SaveAsync(Loc.T("Seiten als PDF exportieren"), name + ".pdf", "PDF", ".pdf");
        if (path == null) return;

        PdfWriter.Write(path, CreatePageSpecs(), Project.Dpi, Project.PixelSize, Project.CmykWithoutBlack);
        Dialogs.OpenInViewer(path);
        await Dialogs.SavedAsync(path);
        Log(Loc.F($"PDF geschrieben: {path}. Mit {Project.Dpi} dpi und ohne Skalierung („Tatsächliche Größe“) drucken."));
    });

    [RelayCommand]
    Task PrintPages() => Guard("Drucken", async () =>
    {
        PrepareProject();
        Project.AssignCodes();
        var pages = CreatePageSpecs();
        // Windows: selbst drucken; mit CMYK-Bildern nur über das PDF (GDI druckt RGB)
        if (!Project.CmykWithoutBlack && await Dialogs!.PrintDirectAsync(pages, Project.Dpi, Project.PixelSize) is { } direct)
        {
            if (direct != "")
                Notice(direct);
            return;
        }

        var name = ProjectBaseName ?? "seiten";
        var dir = Path.Combine(Path.GetTempPath(), "tupfer-druck");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{name}-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");

        PdfWriter.Write(path, pages, Project.Dpi, Project.PixelSize, Project.CmykWithoutBlack);
        var hint = await Dialogs!.PrintAsync(path, pages.Count);
        if (hint == "") return;
        Notice(Loc.F($"{hint} Ohne Skalierung drucken („Tatsächliche Größe“ / 100 %), sonst erkennt der Stift die Codes nicht."));
    });

    static string BookletHint => Loc.T("Beidseitig drucken, an der kurzen Kante wenden, ohne Skalierung („Tatsächliche Größe“ / 100 %); " +
                               "danach die Bögen in der Mitte falzen und ineinanderlegen.");

    /// <summary>Seiten als Broschüre: je zwei nebeneinander auf einem Bogen in Heftreihenfolge (siehe <see cref="Booklet"/>).</summary>
    List<PdfPageSpec> CreateBookletSpecs()
    {
        var pages = CreatePageSpecs();
        if (pages.Count % 4 != 0)
            Log(Loc.F($"Broschüre: {4 - pages.Count % 4} leere Seite(n) ergänzt, damit die Seitenzahl durch vier teilbar ist."));
        var sheets = Booklet.Impose(pages);
        if (sheets.Count > 0)
            Log(Loc.F($"Broschüre: {sheets.Count / 2} Bogen, Bogengröße {sheets[0].WidthMm:0.#} × {sheets[0].HeightMm:0.#} mm."));
        return sheets;
    }

    [RelayCommand]
    Task PrintBooklet() => Guard("Broschüre drucken", async () =>
    {
        PrepareProject();
        Project.AssignCodes();
        var sheets = CreateBookletSpecs();
        if (sheets.Count == 0) return;
        if (!Project.CmykWithoutBlack && await Dialogs!.PrintDirectAsync(sheets, Project.Dpi, Project.PixelSize, booklet: true) is { } direct)
        {
            if (direct != "")
                Notice(direct);
            return;
        }

        var name = ProjectBaseName ?? "seiten";
        var dir = Path.Combine(Path.GetTempPath(), "tupfer-druck");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{name}-broschuere-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
        PdfWriter.Write(path, sheets, Project.Dpi, Project.PixelSize, Project.CmykWithoutBlack);
        var hint = await Dialogs!.PrintAsync(path, booklet: true);
        if (hint == "") return;
        Notice($"{hint} {BookletHint}");
    });

    [RelayCommand]
    Task ExportBookletPdf() => Guard("Broschüre als PDF", async () =>
    {
        PrepareProject();
        Project.AssignCodes();
        var name = ProjectBaseName ?? "seiten";
        var path = await Dialogs!.SaveAsync(Loc.T("Broschüre als PDF exportieren"), name + "-broschuere.pdf", "PDF", ".pdf");
        if (path == null) return;
        var sheets = CreateBookletSpecs();
        if (sheets.Count == 0) return;
        PdfWriter.Write(path, sheets, Project.Dpi, Project.PixelSize, Project.CmykWithoutBlack);
        Dialogs.OpenInViewer(path);
        await Dialogs.SavedAsync(path);
        Log(Loc.F($"Broschüre geschrieben: {path}. Mit {Project.Dpi} dpi drucken. {BookletHint}"));
    });

    /// <summary>PDF-Seiten mit OID-Mustern (und je nach Einstellung Bildern und Texten); meldet Probleme als Warnung.</summary>
    List<PdfPageSpec> CreatePageSpecs()
    {
        foreach (var p in Validate())
            Notice(Loc.T("Warnung: ") + p);
        if (Project.CmykWithoutBlack)
            Log(Loc.T("Warnung: „Bilder ohne Schwarzanteil“ ist eingeschaltet. Das funktioniert nicht mit jedem Drucker – " +
                "werden Codes schlecht erkannt, die Option unter „Projekt → GME-Erstellung und Druck“ ausschalten."));

        var specs = new List<PdfPageSpec>();
        foreach (var page in Project.Pages)
        {
            var spec = new PdfPageSpec
            {
                WidthMm = page.WidthMm,
                HeightMm = page.HeightMm,
                Background = PrintElements ? ImageConverter.RenderPage(page) : null,
            };
            foreach (var a in page.PrintedAreas.Where(a => a.Oid != null && a.Width > 0 && a.Height > 0))
                spec.Areas.Add(new OidArea(a.X, a.Y, a.Width, a.Height, a.Oid!.Value, Outline: a.IsRectangle ? null : a.Outline()));
            specs.Add(spec);
        }
        return specs;
    }

    [RelayCommand]
    Task ExportOidTable() => Guard("OID-Tabelle", async () =>
    {
        PrepareProject();
        Project.AssignCodes();
        var name = ProjectBaseName ?? "projekt";
        var path = await Dialogs!.SaveAsync(Loc.T("OID-Tabelle exportieren"), name + "-oids.pdf", "PDF", ".pdf");
        if (path == null) return;

        var entries = new List<(string, int)> { (Loc.T("Produkt"), (int)Project.ProductId) };
        if (Project.Replay is { } r) entries.Add((Loc.T("Wiederholen"), r));
        if (Project.Stop is { } s) entries.Add((Loc.T("Stopp"), s));
        entries.AddRange(Project.Scripts.Where(x => x.Code.HasValue).Select(x => (x.Name, x.Code!.Value)));

        PdfWriter.WriteOidTable(path, Project.Comment, entries, Project.Dpi, Project.PixelSize, Project.CmykWithoutBlack);
        Dialogs.OpenInViewer(path);
        await Dialogs.SavedAsync(path);
        Log(Loc.F($"OID-Tabelle geschrieben: {path}"));
    });

    /// <summary>Offener Stift-Manager als Ebene (Browser); null = keiner.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsManagingPen))]
    PenManagerViewModel? _penManager;

    public bool IsManagingPen => PenManager != null;

    /// <summary>
    /// Stift-Manager: GME-Dateien auf dem Stift (doppelte Produkt-IDs, freier Speicher, Löschen) und
    /// die offiziellen Ravensburger-Produkte zum Installieren und Aktualisieren.
    /// </summary>
    [RelayCommand]
    Task ShowPenManager() => Guard("Stift-Manager", async () =>
    {
        // Schon offen: nur nach vorne holen
        if (_penWindow != null)
        {
            _penWindow.Activate();
            return;
        }
        PenManagerViewModel? manager = null;
        manager = new PenManagerViewModel(Dialogs, () =>
        {
            if (_penWindow != null)
                _penWindow.Close();
            else
                PenManager = null;
        }, Log, Project.ProductId);
        // Desktop: eigenes Fenster; Schließen über das Fenster bricht laufende Downloads ab
        _penWindow = Dialogs?.ShowPenManager(manager, () =>
        {
            manager.CancelCommand.Execute(null);
            _penWindow = null;
        });
        if (_penWindow == null)
            PenManager = manager;
        await manager.StartAsync();
    });

    /// <summary>Fenster des Stift-Managers (Desktop), solange es offen ist.</summary>
    IToolWindow? _penWindow;

    /// <summary>Windows: Der Designer druckt selbst (siehe <see cref="DirectPrinting"/>).</summary>
    public static bool CanPrintDirectly => DirectPrinting.Printer != null;

    /// <summary>Druckt die Drucker-Testseite direkt, ohne PDF-Programm (Windows).</summary>
    [RelayCommand]
    Task PrintPrinterTest() => Guard("Drucker-Testseite drucken", async () =>
    {
        if (await Dialogs!.PrintDirectAsync([PrinterTest.CreatePage(PrinterTest.CreateProject())], 1200, 2) is { Length: > 0 } printed)
            Notice(printed + Loc.F($" Auf dem Stift muss {PrinterTest.BaseName}.gme liegen (Stift → Drucker-Testseite → PDF und GME speichern …)."));
    });

    [RelayCommand]
    Task ExportPrinterTest() => Guard("Drucker-Testseite", async () =>
    {
        var path = await Dialogs!.SaveAsync(Loc.T("Drucker-Testseite speichern"), PrinterTest.BaseName + ".pdf", "PDF", ".pdf");
        if (path == null) return;
        var yaml = PrinterTest.Write(path);
        Log(Loc.F($"Testseite geschrieben: {path}"));
        var gme = Path.ChangeExtension(yaml, ".gme");
        bool ok = Project.UseTttool && IsDesktop
            ? await RunTttoolAssemble(yaml)
            : await BuildGmeInternal(PrinterTest.CreateProject(), Path.GetDirectoryName(yaml)!, gme);
        await Dialogs.SavedAsync(ok ? [path, gme] : [path]);
        if (ok)
            Notice(Loc.F($"GME erstellt: {gme} – auf den Stift kopieren, Seite drucken und die Varianten durchtippen."));

        // Windows: gleich selbst drucken, das PDF-Programm kann die feinen Punkte verfälschen
        if (DirectPrinting.Printer != null
            && await Dialogs.ConfirmAsync(Loc.T("Testseite jetzt direkt drucken? Der Designer druckt dann selbst in Originalgröße, " +
                                          "ohne PDF-Programm (der Acrobat Reader verändert die Punkte teils so, dass der Stift sie nicht erkennt)."))
            && await Dialogs.PrintDirectAsync([PrinterTest.CreatePage(PrinterTest.CreateProject())], 1200, 2) is { Length: > 0 } printed)
            Notice(printed);
    });

    [RelayCommand]
    Task ExportAreaPng() => Guard("PNG-Export", async () =>
    {
        var area = Project.SelectedPage?.SelectedArea;
        if (area?.Oid is not { } oid)
        {
            Notice(Loc.T("Bitte zuerst eine Fläche mit gültigem Code auswählen."));
            return;
        }
        var path = await Dialogs!.SaveAsync(Loc.T("OID als PNG exportieren"), $"oid-{oid}.png", "PNG", ".png");
        if (path == null) return;
        var outline = area.IsRectangle ? null : area.Outline().Select(p => (p.X - area.X, p.Y - area.Y)).ToList();
        PngWriter.WriteOidPng(path, oid, area.Width, area.Height, Project.Dpi, Project.PixelSize, outline);
        await Dialogs.SavedAsync(path);
        Log(Loc.F($"PNG geschrieben: {path} ({area.Width:0.#} × {area.Height:0.#} mm bei {Project.Dpi} dpi)"));
    });

    // ---------- Seiten ----------

    [RelayCommand]
    void AddPage()
    {
        // Neue Seiten übernehmen Größe und Masterfolie der gewählten Seite (sonst die erste Masterfolie)
        var current = Project.SelectedPage is { IsMaster: false } p ? p : Project.Pages.LastOrDefault();
        var page = new PageViewModel(Project)
        {
            Name = Loc.PageName(Project.Pages.Count + 1),
            Master = current != null ? current.Master : Project.Masters.FirstOrDefault(),
        };
        if (current != null)
        {
            page.WidthMm = current.WidthMm;
            page.HeightMm = current.HeightMm;
        }
        Project.Pages.Add(page);
        Project.SelectedPage = page;
    }

    /// <summary>Löscht die gewählte Seite bzw. bei Mehrfachauswahl alle gewählten (nach Rückfrage).</summary>
    [RelayCommand]
    async Task RemovePage()
    {
        if (Project.SelectedPage is not { IsMaster: false } page) return;
        var pages = Project.IsMultiPageSelection ? Project.SelectedPages.ToList() : [page];
        if (pages.Count > 1 && Dialogs != null && !await Dialogs.ConfirmAsync(Loc.F($"{pages.Count} Seiten löschen?")))
            return;
        int idx = Project.Pages.IndexOf(pages[0]);
        foreach (var p in pages)
            Project.Pages.Remove(p);
        Project.SelectedPage = Project.Pages.Count > 0 ? Project.Pages[Math.Min(idx, Project.Pages.Count - 1)] : null;
    }

    /// <summary>
    /// Neue Masterfolie in der Größe der gewählten Seite. Die erste Masterfolie bekommen alle Seiten, die noch keine haben.
    /// </summary>
    [RelayCommand]
    void AddMaster()
    {
        var size = Project.SelectedPage ?? Project.Pages.FirstOrDefault();
        var name = "Master";
        for (int i = 2; Project.Masters.Any(m => m.Name == name); i++)
            name = $"Master {i}";
        var master = new PageViewModel(Project) { Name = name, IsMaster = true };
        if (size != null)
        {
            master.WidthMm = size.WidthMm;
            master.HeightMm = size.HeightMm;
        }
        bool first = Project.Masters.Count == 0;
        Project.Masters.Add(master);
        if (first)
        {
            foreach (var page in Project.Pages.Where(p => p.Master == null))
                page.Master = master;
            Log(Loc.F($"Masterfolie „{name}“ angelegt und allen Seiten zugewiesen."));
        }
        Project.SelectedPage = master;
    }

    [RelayCommand]
    async Task RemoveMaster()
    {
        if (Project.SelectedPage is not { IsMaster: true } master) return;
        int users = Project.Pages.Count(p => p.Master == master);
        if (users > 0 && Dialogs != null
            && !await Dialogs.ConfirmAsync(Loc.F($"Die Masterfolie „{master.Name}“ wird von {users} Seite(n) verwendet. Trotzdem löschen?")))
            return;
        int idx = Project.Masters.IndexOf(master);
        Project.Masters.Remove(master);
        Project.SelectedPage = Project.Masters.Count > 0
            ? Project.Masters[Math.Min(idx, Project.Masters.Count - 1)]
            : Project.Pages.FirstOrDefault();
    }

    [RelayCommand] void Undo() => Project.History.Undo();
    [RelayCommand] void Redo() => Project.History.Redo();

    // Im Browser kehrt die Dateiauswahl nach Abbrechen teils nie zurück: Befehl trotzdem freigeben
    [RelayCommand(AllowConcurrentExecutions = true)]
    Task InsertImage() => Guard("Bild einfügen", async () =>
    {
        if (Project.SelectedPage is not { } page) return;
        var path = await Dialogs!.OpenAsync(Loc.T("Bild einfügen"), Loc.T("Bilder"), "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.webp", "*.svg");
        if (path == null) return;
        if (page.AddImage(path) != null)
            AreasOnly = false;
    });

    [RelayCommand]
    void InsertText()
    {
        if (Project.SelectedPage is not { } page) return;
        page.AddText();
        AreasOnly = false;
    }

    [RelayCommand]
    void InsertShape()
    {
        if (Project.SelectedPage is not { } page) return;
        page.AddShape();
        AreasOnly = false;
    }

    [RelayCommand]
    void DeleteElement()
    {
        if (Project.SelectedPage is { SelectedElement: { } element } page)
        {
            page.Elements.Remove(element);
            page.SelectedElement = null;
        }
    }

    [RelayCommand]
    void DuplicateElement()
    {
        if (Project.SelectedPage is not { SelectedElement: { } element } page) return;
        var copy = ElementViewModel.FromEntry(Project, element.ToEntry(null), null);
        copy.X += 5;
        copy.Y += 5;
        page.Elements.Add(copy);
        page.SelectedElement = copy;
    }

    [RelayCommand] void BringToFront() => MoveElement(ElementOrder.Front);
    [RelayCommand] void BringForward() => MoveElement(ElementOrder.Forward);
    [RelayCommand] void SendBackward() => MoveElement(ElementOrder.Backward);
    [RelayCommand] void SendToBack() => MoveElement(ElementOrder.Back);

    void MoveElement(ElementOrder order)
    {
        if (Project.SelectedPage is { SelectedElement: { } element } page)
            page.MoveElement(element, order);
    }

    /// <summary>Wählt ein Bild oder einen Text aus der Ebenen-Liste (auch wenn es verdeckt ist).</summary>
    [RelayCommand]
    void SelectElement(ElementViewModel element)
    {
        if (Project.SelectedPage is not { } page) return;
        page.SelectedElement = element;
        AreasOnly = false;
    }

    /// <summary>Passt das Element ungedreht und mit gleichem Seitenverhältnis in die Seite ein.</summary>
    [RelayCommand]
    void FitElementToPage()
    {
        if (Project.SelectedPage is not { SelectedElement: { } e } page || e.Width <= 0 || e.Height <= 0) return;
        double f = Math.Min(page.WidthMm / e.Width, page.HeightMm / e.Height);
        Project.History.Change(() =>
        {
            e.Rotation = 0;
            e.Width = Math.Round(e.Width * f, 1);
            e.Height = Math.Round(e.Height * f, 1);
            e.X = Math.Round((page.WidthMm - e.Width) / 2, 1);
            e.Y = Math.Round((page.HeightMm - e.Height) / 2, 1);
        });
    }

    /// <summary>Löscht alle gewählten Flächen, Bilder und Texte.</summary>
    [RelayCommand]
    void DeleteSelection()
    {
        if (Project.SelectedPage is { } page)
            Project.History.Change(page.DeleteSelection);
    }

    // ---------- Zwischenablage (im Programm, über Seiten, Masterfolien und Projekte hinweg) ----------

    /// <summary>Kopierte Flächen und Elemente (Bildpfade absolut); null = leer.</summary>
    (List<AreaEntry> Areas, List<ElementEntry> Elements)? _clipboard;

    /// <summary>Seite, von der kopiert wurde, und wie oft dort schon eingefügt wurde (für den Versatz).</summary>
    PageViewModel? _clipboardPage;
    int _pasteCount;

    bool CanPaste => _clipboard != null;

    /// <summary>Kopiert die gewählten Flächen, Bilder, Texte und Farbflächen (Strg+C).</summary>
    [RelayCommand]
    void Copy()
    {
        var items = ArrangeItems();
        if (Project.SelectedPage is not { } page || items.Count == 0)
            return;
        // In Zeichenreihenfolge, damit das Einfügen die Stapelung erhält
        _clipboard = (
            page.Areas.Where(items.Contains).Select(a => a.ToEntry()).ToList(),
            page.Elements.Where(items.Contains).Select(e => e.ToEntry(null)).ToList());
        _clipboardPage = page;
        _pasteCount = 0;
        PasteCommand.NotifyCanExecuteChanged();
        Log(Loc.F($"{items.Count} Objekt(e) kopiert."));
    }

    /// <summary>Kopiert und löscht die Auswahl (Strg+X).</summary>
    [RelayCommand]
    void Cut()
    {
        var items = ArrangeItems();
        if (items.Count == 0 || Project.SelectedPage is not { } page)
            return;
        Copy();
        Project.History.Change(() =>
        {
            page.Select([]);
            foreach (var item in items)
                if (item is AreaViewModel a)
                    page.Areas.Remove(a);
                else if (item is ElementViewModel e)
                    page.Elements.Remove(e);
        });
        // Ausgeschnittenes erscheint beim Einfügen an der alten Stelle
        _pasteCount = -1;
    }

    /// <summary>
    /// Fügt die kopierten Objekte in die gewählte Seite ein und wählt sie aus: auf derselben Seite um 5 mm versetzt,
    /// auf einer anderen Seite an derselben Stelle (Strg+V).
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanPaste))]
    void Paste()
    {
        if (_clipboard is not { } clip || Project.SelectedPage is not { } page)
            return;
        if (page != _clipboardPage)
        {
            _clipboardPage = page;
            _pasteCount = -1;
        }
        double offset = 5 * ++_pasteCount;
        var pasted = new List<object>();
        Project.History.Change(() =>
        {
            foreach (var entry in clip.Areas)
            {
                var area = AreaViewModel.FromEntry(Project, entry);
                area.X += offset;
                area.Y += offset;
                page.Areas.Add(area);
                pasted.Add(area);
            }
            foreach (var entry in clip.Elements)
            {
                var element = ElementViewModel.FromEntry(Project, entry, null);
                element.X += offset;
                element.Y += offset;
                page.Elements.Add(element);
                pasted.Add(element);
            }
            page.Select(pasted);
        });
        if (clip.Elements.Count > 0)
            AreasOnly = false;
    }

    /// <summary>Wählt alle Flächen und – außer im Modus „Nur OID-Flächen“ – alle Bilder und Texte.</summary>
    [RelayCommand]
    void SelectAll() => Project.SelectedPage?.SelectAll(!AreasOnly);

    /// <summary>Gewählte Objekte, die sich bearbeiten lassen (im Modus „Nur OID-Flächen“ nur Flächen).</summary>
    List<object> ArrangeItems() =>
        Project.SelectedPage?.Selection.Where(i => !AreasOnly || i is AreaViewModel).ToList() ?? [];

    /// <summary>Richtet die gewählten Objekte aneinander aus, ein einzelnes an der Seite.</summary>
    [RelayCommand]
    void Align(string mode)
    {
        if (Project.SelectedPage is { } page && Enum.TryParse<AlignMode>(mode, out var m))
            Project.History.Change(() => page.Align(ArrangeItems(), m));
    }

    /// <summary>Verteilt die gewählten Objekte mit gleichen Abständen („Horizontal“ oder „Vertical“).</summary>
    [RelayCommand]
    void Distribute(string direction)
    {
        if (Project.SelectedPage is { } page)
            Project.History.Change(() => page.Distribute(ArrangeItems(), direction == "Horizontal"));
    }

    [RelayCommand]
    void DeleteArea()
    {
        if (Project.SelectedPage is { SelectedArea: { } area } page)
        {
            page.Areas.Remove(area);
            page.SelectedArea = null;
        }
    }

    [RelayCommand]
    void DuplicateArea()
    {
        if (Project.SelectedPage is not { SelectedArea: { } area } page) return;
        var copy = AreaViewModel.FromEntry(Project, area.ToEntry());
        copy.X += 5;
        copy.Y += 5;
        page.Areas.Add(copy);
        page.SelectedArea = copy;
    }

    /// <summary>Legt für die gewählte Fläche ein neues Skript an und öffnet es.</summary>
    [RelayCommand]
    void CreateScriptForArea()
    {
        if (Project.SelectedPage?.SelectedArea is not { } area) return;
        var baseName = string.IsNullOrWhiteSpace(area.Label) ? "feld" : new string(area.Label.Where(char.IsLetterOrDigit).ToArray());
        var name = Project.Scripts.Any(s => s.Name == baseName) || baseName.Length == 0 ? Project.UniqueScriptName(baseName.Length == 0 ? "feld" : baseName) : baseName;
        var script = Project.AddScript(name);
        Project.AssignCodes();
        area.Target = AreaTarget.Script;
        area.Script = name;
        Project.SelectedScript = script;
        SelectedTab = 1;
    }

    /// <summary>Personenerkennung verfügbar (am Desktop und im Browser).</summary>
    public static bool CanDetectPersons => PersonDetector.Segmenter != null;

    /// <summary>
    /// Erkennt die Personen auf dem gewählten Bild, fragt nach ihren Namen und legt für jede eine
    /// OID-Fläche (Polygon) an, die einen eigenen Text abspielt (Skript und Text heißen wie die Person,
    /// z. B. „anni“; ohne Namen „person1“ … mit dem Text „Person 1“). Ist die Person durch etwas davor
    /// geteilt, bekommt jeder Teil eine Fläche mit demselben Text. Bei Fotos aus Immich kommen die Namen
    /// von dort (über die Gesichter in den Umrissen); sie lassen sich in der Abfrage noch ändern.
    /// </summary>
    [RelayCommand]
    Task DetectPersons() => Guard("der Personenerkennung", async () =>
    {
        if (Project.SelectedPage is not { SelectedElement: { IsImage: true } image } page)
            return;
        // Fotos aus Immich: Namen (und Gesichter) von dort, die Umrisse wie sonst aus der eigenen Erkennung
        List<PersonDetector.Person> persons;
        List<string>? known = null;
        string source = "";
        var faces = image.ImmichAsset is { } assetId ? await ImmichFacesAsync(image, assetId) : null;
        if (faces != null && !CanDetectPersons)
        {
            // Ohne eigene Erkennung: die Gesichter selbst als Flächen
            persons = faces.Select(f => new PersonDetector.Person([f.Area.Outline], f.Face)).ToList();
            known = faces.Select(f => f.Area.Name).ToList();
            source = Loc.T(" (Gesichter aus Immich)");
        }
        else
        {
            if (!CanDetectPersons)
                return;
            Log(Loc.F($"Suche Personen auf „{image.FileName}“ …"));
            persons = await PersonDetector.DetectAsync(image);
            if (faces != null)
            {
                persons = CombinePersons(persons, faces, out var immichNames);
                known = immichNames;
                source = Loc.T(" (Namen aus Immich)");
            }
        }
        if (persons.Count == 0)
        {
            Notice(Loc.T("Auf dem Bild wurden keine Personen gefunden."));
            return;
        }
        // Schon einmal erkannt? Dann im Namensdialog anbieten, die alten Flächen zu ersetzen
        var existing = PersonAreasOn(page, image);
        ExistingPersonAreasText = existing.Count == 0 ? "" : ExistingAreasText(existing);
        ReplacePersonAreas = existing.Count > 0;
        if (await AskPersonNamesAsync(persons, known) is not { } names)
        {
            Log(Loc.T("Personenerkennung abgebrochen."));
            return;
        }
        var replace = ReplacePersonAreas ? existing : [];
        var assigned = AddPersonAreas(page, persons.Select(p => p.Outlines).ToList(), names, replace);
        if (replace.Count > 0)
            Log(Loc.F($"{replace.Count} vorhandene Fläche(n) auf dem Bild ersetzt."));
        Notice(assigned.Count == 1
            ? Loc.F($"1 Person erkannt{source}: OID-Fläche „{assigned[0].Label}“ angelegt. Text im Tab „Sprachausgabe“ ändern oder aufnehmen.")
            : Loc.F($"{assigned.Count} Personen erkannt{source}: OID-Flächen {string.Join(", ", assigned.Select(a => Loc.F($"„{a.Label}“")))} angelegt. Texte im Tab „Sprachausgabe“ ändern oder aufnehmen."));
    });

    /// <summary>
    /// Legt für jede Person (von links nach rechts) einen Text und ihre Flächen an; Skript, Text und
    /// Flächen bekommen den Namen aus <paramref name="names"/> (leer: Platzhalter, siehe <see cref="PersonNames.Assign"/>).
    /// Die neuen Flächen sind danach gewählt. Liefert die vergebenen Namen.
    /// </summary>
    public List<PersonName> AddPersonAreas(PageViewModel page, IReadOnlyList<List<List<AreaPoint>>> persons, IReadOnlyList<string?> names,
        IReadOnlyList<AreaViewModel>? replace = null)
    {
        // Beim Ersetzen behalten Personen mit demselben Namen ihren Text (samt Aufnahme), ihr Skript und ihren Code
        replace ??= [];
        var oldSpeak = replace.Select(a => a.SpeakEntry).OfType<SpeakViewModel>().Distinct().ToList();
        var oldScripts = replace.Select(a => Project.Scripts.FirstOrDefault(s => s.Name == a.Script)).OfType<ScriptViewModel>().Distinct().ToList();
        var reusable = oldSpeak.Select(s => s.Name).ToHashSet();
        var assigned = PersonNames.Assign(
            persons.Select((_, i) => i < names.Count ? names[i] : null).ToList(),
            name => !reusable.Contains(name) && (Project.Scripts.Any(s => s.Name == name) || Project.Speak.Any(s => s.Name == name)));
        var areas = new List<AreaViewModel>();
        Project.History.Change(() =>
        {
            foreach (var area in replace)
                page.Areas.Remove(area);
            for (int i = 0; i < persons.Count; i++)
            {
                var speak = oldSpeak.FirstOrDefault(s => s.Name == assigned[i].Name);
                if (speak == null)
                {
                    speak = Project.AddSpeak(assigned[i].Name);
                    speak.Text = assigned[i].Label;
                }
                foreach (var outline in persons[i])
                {
                    var area = new AreaViewModel(Project) { Label = assigned[i].Label };
                    area.SetPolygon(outline);
                    page.Areas.Add(area);
                    area.SpeakEntry = speak;
                    areas.Add(area);
                }
            }
        });
        if (replace.Count > 0)
        {
            // Was die alten Flächen gebraucht haben und jetzt niemand mehr: weg damit (Aufnahmen bleiben)
            var (scripts, speak) = Project.FindUnused(oldScripts, oldSpeak.Where(s => !s.HasRecording));
            Project.Remove(scripts, speak);
        }
        page.Select(areas);
        return assigned;
    }

    /// <summary>
    /// OID-Flächen, die auf dem Bild einen Text abspielen (wie die von „Personen erkennen“): ihre Mitte liegt
    /// im Bild, und ihr Skript besteht nur aus „P(name)“.
    /// </summary>
    public static List<AreaViewModel> PersonAreasOn(PageViewModel page, ElementViewModel image)
    {
        var entry = image.ToEntry(null);
        Avalonia.Point[] corners = [new(0, 0), new(image.Width, 0), new(image.Width, image.Height), new(0, image.Height)];
        var frame = corners.Select(c => ElementViewModel.ToPage(entry, c)).Select(p => (p.X, p.Y)).ToList();
        return page.Areas.Where(a => a.SpeakEntry != null).Where(a =>
        {
            var outline = a.Outline();
            if (outline.Count == 0)
                return false;
            double cx = (outline.Min(p => p.X) + outline.Max(p => p.X)) / 2, cy = (outline.Min(p => p.Y) + outline.Max(p => p.Y)) / 2;
            return AreaGeometry.Contains(frame, cx, cy);
        }).ToList();
    }

    static string ExistingAreasText(List<AreaViewModel> areas)
    {
        var labels = areas.Select(a => string.IsNullOrWhiteSpace(a.Label) ? a.Script ?? "" : a.Label.Trim()).Distinct().ToList();
        var list = string.Join(", ", labels.Take(8)) + (labels.Count > 8 ? " …" : "");
        return areas.Count == 1
            ? Loc.F($"Vorhandene Fläche auf dem Bild ersetzen ({list})")
            : Loc.F($"Vorhandene {areas.Count} Flächen auf dem Bild ersetzen ({list})");
    }

    /// <summary>Im Namensdialog: die vorhandenen Flächen auf dem Bild ersetzen (sonst kommen die neuen dazu).</summary>
    [ObservableProperty] bool _replacePersonAreas;

    /// <summary>Beschriftung des Häkchens; leer, wenn es auf dem Bild noch keine Flächen gibt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExistingPersonAreas))]
    string _existingPersonAreasText = "";

    public bool HasExistingPersonAreas => ExistingPersonAreasText.Length > 0;

    /// <summary>
    /// Entfernt nach Rückfrage die Skripte und Texte, die keine OID-Fläche und kein anderes Skript mehr
    /// braucht (z. B. nach mehrmaligem „Personen erkennen“ oder gelöschten Flächen).
    /// </summary>
    [RelayCommand]
    Task RemoveUnused() => Guard("Aufräumen", async () =>
    {
        var (scripts, speak) = Project.FindUnused();
        if (scripts.Count == 0 && speak.Count == 0)
        {
            Notice(Loc.T("Alle Skripte und Texte werden benutzt – es gibt nichts aufzuräumen."));
            return;
        }
        static string List(IEnumerable<string> names)
        {
            var all = names.ToList();
            return string.Join(", ", all.Take(25)) + (all.Count > 25 ? Loc.F($" … (insgesamt {all.Count})") : "");
        }
        var parts = new List<string>();
        if (scripts.Count > 0)
            parts.Add(Loc.F($"{scripts.Count} Skript(e): {List(scripts.Select(s => s.Name))}"));
        if (speak.Count > 0)
            parts.Add(Loc.F($"{speak.Count} Text(e): {List(speak.Select(s => s.Name))}"));
        int recordings = speak.Count(s => s.HasRecording);
        var message = Loc.T("Nicht mehr benutzt werden ") + string.Join(Loc.T(" und "), parts) + "."
            + (recordings > 0 ? Loc.F($" {recordings} davon haben eine eigene Aufnahme, die dann nicht mehr ins Projekt kommt.") : "")
            + Loc.T(" Entfernen? (Lässt sich nicht rückgängig machen.)");
        if (Dialogs != null && !await Dialogs.ConfirmAsync(message))
            return;
        Project.Remove(scripts, speak);
        Notice(Loc.F($"Aufgeräumt: {scripts.Count} Skript(e) und {speak.Count} Text(e) entfernt."));
    });

    /// <summary>Eingabe der Namen nach „Personen erkennen“ (als Ebene über der Ansicht, auch im Browser).</summary>
    public ObservableCollection<PersonNameEntry> PersonNameEntries { get; } = [];

    [ObservableProperty] bool _isNamingPersons;

    TaskCompletionSource<bool>? _personNaming;

    /// <summary>
    /// Fragt nach den Namen der Personen, vorbelegt mit <paramref name="known"/> (z. B. aus Immich); null bei
    /// Abbruch, sonst je Person der Name (leer: Platzhalter).
    /// </summary>
    async Task<List<string>?> AskPersonNamesAsync(IReadOnlyList<PersonDetector.Person> persons, IReadOnlyList<string>? known = null)
    {
        PersonNameEntries.Clear();
        for (int i = 0; i < persons.Count; i++)
            PersonNameEntries.Add(new PersonNameEntry(persons[i].Face, $"Person {i + 1}") { Name = known != null && i < known.Count ? known[i] : "" });
        _personNaming = new TaskCompletionSource<bool>();
        IsNamingPersons = true;
        try
        {
            return await _personNaming.Task ? PersonNameEntries.Select(e => e.Name).ToList() : null;
        }
        finally
        {
            IsNamingPersons = false;
            PersonNameEntries.Clear();
            _personNaming = null;
        }
    }

    [RelayCommand] void ApplyPersonNames() => _personNaming?.TrySetResult(true);
    [RelayCommand] void CancelPersonNames() => _personNaming?.TrySetResult(false);

    [RelayCommand]
    void EditAreaScript()
    {
        if (Project.SelectedPage?.SelectedArea is not { IsScript: true } area) return;
        var script = Project.Scripts.FirstOrDefault(s => s.Name == area.Script);
        if (script == null) return;
        Project.SelectedScript = script;
        SelectedTab = 1;
    }

    [RelayCommand] void ZoomIn() => Zoom *= 1.25;
    [RelayCommand] void ZoomOut() => Zoom /= 1.25;

    // ---------- Skripte & Texte ----------

    [RelayCommand]
    void AddScript()
    {
        var script = Project.AddScript(Project.UniqueScriptName("skript"));
        Project.AssignCodes();
        Project.SelectedScript = script;
    }

    [RelayCommand]
    void RemoveScript()
    {
        if (Project.SelectedScript is { } s)
            Project.RemoveScript(s);
        Project.SelectedScript = Project.Scripts.FirstOrDefault();
    }

    [RelayCommand]
    void AddSpeak()
    {
        Project.SelectedSpeak = Project.AddSpeak();
    }

    /// <summary>Neuer Text für die gewählte OID-Fläche: wird gleich mit einem Skript „P(name)“ verknüpft.</summary>
    [RelayCommand]
    void NewSpeakForArea()
    {
        if (Project.SelectedPage?.SelectedArea is not { } area) return;
        var label = new string(area.Label.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        var speak = Project.AddSpeak(label);
        speak.Text = area.Label.Trim();
        area.SpeakEntry = speak;
        Project.SelectedSpeak = speak;
    }

    /// <summary>
    /// tttool kennt keine Aufnahmen zu Texten, sondern sucht Audiodateien im Medienverzeichnis:
    /// Aufnahmen dorthin kopieren (z. B. für „GME mit externem tttool bauen“).
    /// </summary>
    void CopyRecordingsForTttool(ProjectFile file, string yamlDir)
    {
        if (!IsDesktop)
            return;
        var pattern = string.IsNullOrWhiteSpace(file.MediaPath) ? "%s" : file.MediaPath;
        foreach (var s in file.Speak.Where(s => !string.IsNullOrEmpty(s.Recording)))
        {
            var source = Path.GetFullPath(s.Recording!, BaseDir);
            var target = Path.GetFullPath(pattern.Replace("%s", s.Name) + Path.GetExtension(source), yamlDir);
            if (!File.Exists(source) || string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            // Ogg Opus kann der Stift nicht abspielen: als Ogg Vorbis ablegen
            File.WriteAllBytes(target, Audio.OpusToVorbis(File.ReadAllBytes(source)));
        }
    }

    // ---------- Anhören und Aufnehmen ----------

    /// <summary>Spielt die Aufnahme bzw. die Sprachausgabe eines Textes ab.</summary>
    // Auch während ein anderer Text noch geladen wird; die neue Wiedergabe beendet die alte
    [RelayCommand(AllowConcurrentExecutions = true)]
    Task PlaySpeak(SpeakViewModel speak) => Guard("Wiedergabe", async () =>
    {
        // Wurde inzwischen ein anderer Text angeklickt, diesen nach dem Laden nicht mehr abspielen
        int request = ++_speakRequest;
        byte[] data;
        string extension;
        if (speak.HasRecording)
        {
            data = await File.ReadAllBytesAsync(speak.Recording!);
            extension = Path.GetExtension(speak.Recording!);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(speak.Text))
            {
                Notice(Loc.F($"„{speak.Name}“ hat noch keinen Text."));
                return;
            }
            var key = Voices.SpeechKey(Project.Language, Project.Voice, speak.Voice);
            var tts = new TextToSpeech(TtsCacheDir, LogFromAnyThread, Notice);
            await tts.PrepareAsync([(key, speak.Text)]);
            data = await Task.Run(() => tts.Speak(key, speak.Text));
            extension = Audio.ExtensionOf(data);
        }
        if (request != _speakRequest)
            return;
        EndSpeakPlayback();
        var playing = Audio.Device.PlayAsync(data, extension);
        if (playing.IsCompleted)
        {
            await playing;
            return;
        }
        // Während der Wiedergabe zeigt der Text Stopp und Pause statt Abspielen
        int id = ++_speakPlayId;
        _playingSpeak = speak;
        speak.IsPlaying = true;
        // Nicht auf das Ende warten (der Knopf bliebe so lange gesperrt)
        try
        {
            await playing;
        }
        finally
        {
            if (id == _speakPlayId)
                EndSpeakPlayback();
        }
    });

    SpeakViewModel? _playingSpeak;
    int _speakPlayId;
    int _speakRequest;

    /// <summary>Setzt die Anzeige der laufenden Wiedergabe zurück.</summary>
    void EndSpeakPlayback()
    {
        _speakPlayId++;
        if (_playingSpeak is { } speak)
        {
            speak.IsPlaying = false;
            speak.IsPaused = false;
        }
        _playingSpeak = null;
    }

    /// <summary>Beendet die Wiedergabe eines Textes.</summary>
    [RelayCommand]
    void StopSpeak(SpeakViewModel? speak)
    {
        // Eine noch ladende Wiedergabe soll danach nicht mehr starten
        _speakRequest++;
        if (_playingSpeak is null || (speak is not null && speak != _playingSpeak))
            return;
        EndSpeakPlayback();
        Audio.Device.StopPlayback();
    }

    /// <summary>Hält die Wiedergabe eines Textes an bzw. setzt sie fort.</summary>
    [RelayCommand]
    void PauseSpeak(SpeakViewModel? speak)
    {
        if (_playingSpeak is not { } playing || (speak is not null && speak != playing))
            return;
        playing.IsPaused = !playing.IsPaused;
        Audio.Device.SetPlaybackPaused(playing.IsPaused);
    }

    SpeakViewModel? _recordingSpeak;

    /// <summary>Startet eine Aufnahme für den Text bzw. beendet die laufende und speichert sie.</summary>
    [RelayCommand]
    Task RecordSpeak(SpeakViewModel speak) => Guard("Aufnahme", async () =>
    {
        if (_recordingSpeak is { } current)
        {
            _recordingSpeak = null;
            current.IsRecording = false;
            var wav = await Audio.Device.StopRecordingAsync();
            // Als Ogg Vorbis speichern: etwa ein Zehntel der WAV-Größe, wie es auch tttool einbettet.
            // Übernommene Dateien bleiben unbearbeitet (evtl. schon bearbeitet), nur Mikrofonaufnahmen werden entrauscht.
            bool denoise = Project.DenoiseRecordings;
            var ogg = await Task.Run(() => Audio.WavToOgg(wav, denoise: denoise));
            var path = RecordingPath(current, ".ogg");
            await File.WriteAllBytesAsync(path, ogg);
            current.Recording = path;
            Log(Loc.F($"Aufnahme für „{current.Name}“ gespeichert ({Audio.WavSeconds(wav):0.0} s, {ogg.Length / 1024.0:0} KB): {path}"));
            // Übersteuerung lässt sich nachträglich nicht beheben: Hinweis zum Pegel
            if (Audio.ClippedFraction(wav) is > 0.002 and var clipped)
                Notice(Loc.F($"Die Aufnahme ist übersteuert ({clipped:0.0 %} der Werte am Anschlag) und klingt verzerrt. "
                    + $"Bitte das Mikrofon leiser stellen oder etwas weiter weg sprechen und neu aufnehmen."));
            return;
        }
        if (!await EnsureProjectDir())
            return;
        await Audio.Device.StartRecordingAsync();
        _recordingSpeak = speak;
        speak.IsRecording = true;
        Log(Loc.F($"Aufnahme für „{speak.Name}“ läuft – zum Beenden noch einmal auf den Stopp-Knopf klicken."));
    });

    /// <summary>Übernimmt eine vorhandene Audiodatei als Aufnahme des Textes.</summary>
    // Im Browser kehrt die Dateiauswahl nach Abbrechen teils nie zurück: Befehl trotzdem freigeben
    [RelayCommand(AllowConcurrentExecutions = true)]
    Task ImportRecording(SpeakViewModel speak) => Guard("Aufnahme laden", async () =>
    {
        if (!await EnsureProjectDir())
            return;
        var source = await Dialogs!.OpenAsync(Loc.T("Audiodatei wählen"), Loc.T("Audio"), GmeBuilder.MediaExtensions.Select(e => "*" + e).ToArray());
        if (source == null)
            return;
        var extension = Path.GetExtension(source).ToLowerInvariant();
        if (extension == ".ogg")
        {
            // Ogg Opus (z. B. Sprachnachrichten von WhatsApp) kann der Stift nicht abspielen: als Ogg Vorbis übernehmen
            var data = await File.ReadAllBytesAsync(source);
            if (OpusReader.IsOpus(data))
            {
                try
                {
                    var ogg = await Task.Run(() => Audio.OpusToVorbis(data));
                    var oggPath = RecordingPath(speak, ".ogg");
                    await File.WriteAllBytesAsync(oggPath, ogg);
                    if (!IsDesktop && !string.Equals(Path.GetFullPath(source), oggPath, StringComparison.OrdinalIgnoreCase))
                        File.Delete(source);
                    speak.Recording = oggPath;
                    Log(Loc.F($"Aufnahme für „{speak.Name}“ von Opus in Ogg Vorbis umgewandelt: {oggPath}"));
                }
                catch (InvalidDataException ex)
                {
                    Notice(Loc.F($"„{Path.GetFileName(source)}“ lässt sich nicht übernehmen: {ex.Message}"));
                }
                return;
            }
        }
        if (extension == ".wav")
        {
            // WAV-Dateien als Ogg Vorbis übernehmen (kleiner, Format für den Stift); unbekannte WAV-Formate unverändert
            try
            {
                var wav = await File.ReadAllBytesAsync(source);
                var ogg = await Task.Run(() => Audio.WavToOgg(wav));
                var oggPath = RecordingPath(speak, ".ogg");
                await File.WriteAllBytesAsync(oggPath, ogg);
                if (!IsDesktop)
                    File.Delete(source);
                speak.Recording = oggPath;
                Log(Loc.F($"Aufnahme für „{speak.Name}“ als Ogg Vorbis übernommen: {oggPath}"));
                return;
            }
            catch (InvalidDataException ex)
            {
                Log(Loc.F($"WAV-Datei wird unverändert übernommen ({ex.Message})"));
            }
        }
        var path = RecordingPath(speak, extension);
        if (!string.Equals(Path.GetFullPath(source), path, StringComparison.OrdinalIgnoreCase))
        {
            // Im Browser liegt die gewählte Datei schon als Kopie im Projektverzeichnis
            if (IsDesktop)
                File.Copy(source, path, true);
            else
                File.Move(source, path, true);
        }
        speak.Recording = path;
        Log(Loc.F($"Aufnahme für „{speak.Name}“: {path}"));
    });

    [RelayCommand]
    void RemoveRecording(SpeakViewModel speak)
    {
        if (!speak.HasRecording)
            return;
        speak.Recording = null;
        Log(Loc.F($"„{speak.Name}“ verwendet wieder die Sprachausgabe."));
    }

    // ---------- Aufnahme schneiden und Lautstärke ändern ----------

    /// <summary>Aufnahme, die gerade geschnitten wird (Editor im Tab „Sprachausgabe“ unter dem Text); null = keine.</summary>
    [ObservableProperty]
    RecordingEditorViewModel? _recordingEditor;

    /// <summary>Der Editor erscheint unter seinem Text in der Liste.</summary>
    partial void OnRecordingEditorChanged(RecordingEditorViewModel? oldValue, RecordingEditorViewModel? newValue)
    {
        if (oldValue != null)
            oldValue.Speak.Editor = null;
        if (newValue != null)
            newValue.Speak.Editor = newValue;
    }

    /// <summary>Öffnet den Editor für die Aufnahme des Textes.</summary>
    [RelayCommand]
    Task EditRecording(SpeakViewModel speak) => Guard("Aufnahme bearbeiten", async () =>
    {
        if (!speak.HasRecording)
            return;
        var data = await File.ReadAllBytesAsync(speak.Recording!);
        float[] samples;
        try
        {
            samples = await Task.Run(() => Audio.DecodeMono(data));
        }
        catch (InvalidDataException ex)
        {
            Notice(Loc.F($"„{speak.RecordingName}“ lässt sich nicht bearbeiten: {ex.Message}"));
            return;
        }
        if (samples.Length == 0)
        {
            Notice(Loc.F($"„{speak.RecordingName}“ ist leer."));
            return;
        }
        StopRecordingEditPreview();
        Project.SelectedSpeak = speak;
        RecordingEditor = new RecordingEditorViewModel(speak, samples);
    });

    /// <summary>Spielt den Ausschnitt (ohne herausgeschnittene Stellen) in der eingestellten Lautstärke ab.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    Task PreviewRecordingEdit() => Guard("Wiedergabe", async () =>
    {
        if (RecordingEditor is not { } editor)
            return;
        EndSpeakPlayback();
        var wav = await Task.Run(() => Audio.Wav(editor.Result()));
        int id = ++_previewId;
        var playing = Audio.Device.PlayAsync(wav, ".wav");
        // Die Geräte melden keine Position: aus der vergangenen Zeit schätzen
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            while (!playing.IsCompleted && id == _previewId)
            {
                editor.PlayPosition = editor.SourcePosition(clock.Elapsed.TotalSeconds);
                await Task.WhenAny(playing, Task.Delay(30));
            }
            await playing;
        }
        finally
        {
            if (id == _previewId)
                editor.PlayPosition = -1;
        }
    });

    /// <summary>Zählt die Wiedergaben im Editor, damit nur die letzte die Position anzeigt.</summary>
    int _previewId;

    [RelayCommand]
    void StopRecordingEditPreview()
    {
        if (RecordingEditor != null)
            Audio.Device.StopPlayback();
    }

    /// <summary>
    /// Speichert die bearbeitete Aufnahme unter einem neuen Namen (die alte Datei bleibt, bis das Projekt gespeichert
    /// ist; so gilt das Projekt als geändert) und schließt den Editor.
    /// </summary>
    [RelayCommand]
    Task ApplyRecordingEdit() => Guard("Aufnahme bearbeiten", async () =>
    {
        if (RecordingEditor is not { } editor)
            return;
        StopRecordingEditPreview();
        RecordingEditor = null;
        if (editor.IsUnchanged)
            return;
        var speak = editor.Speak;
        var samples = editor.Result();
        var ogg = await Task.Run(() => Audio.SamplesToOgg(samples));
        var path = RecordingPath(speak, ".ogg", keepOwn: false);
        await File.WriteAllBytesAsync(path, ogg);
        speak.Recording = path;
        Log(Loc.F($"Aufnahme für „{speak.Name}“ bearbeitet ({samples.Length / (double)Audio.SampleRate:0.0} s, Lautstärke {editor.VolumeText}): {path}"));
    });

    [RelayCommand]
    void CancelRecordingEdit()
    {
        StopRecordingEditPreview();
        RecordingEditor = null;
    }

    /// <summary>
    /// Bringt alle Aufnahmen (WAV und Ogg) auf den gleichen Sprachpegel wie die Sprachausgabe
    /// (<see cref="Audio.TargetSpeechLevel"/>). Geänderte Aufnahmen werden wie beim Schneiden als neue Datei gespeichert;
    /// solche, die schon passen (±0,5 dB), bleiben unverändert.
    /// </summary>
    [RelayCommand]
    Task LevelRecordings() => Guard("Lautstärke angleichen", async () =>
    {
        // Eine Datei kann zu mehreren Texten gehören: jede nur einmal bearbeiten
        var files = Project.Speak.Where(s => s.HasRecording)
            .GroupBy(s => Path.GetFullPath(s.Recording!, BaseDir), StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (files.Count == 0)
        {
            Notice(Loc.T("Es gibt noch keine Aufnahmen. Aufnahmen macht der Mikrofonknopf neben einem Text."));
            return;
        }
        if (Dialogs != null && !await Dialogs.ConfirmAsync(
                Loc.F($"Alle {files.Count} Aufnahmen auf die gleiche Lautstärke bringen (so laut wie die Sprachausgabe)? "
                + $"Die bearbeiteten Aufnahmen werden als neue Dateien gespeichert.")))
            return;
        CancelRecordingEdit();
        int changed = 0;
        var skipped = new List<string>();
        foreach (var file in files)
        {
            var speak = file.First();
            float[] samples;
            try
            {
                var data = await File.ReadAllBytesAsync(file.Key);
                samples = await Task.Run(() => Audio.DecodeMono(data));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                skipped.Add(Loc.F($"„{speak.Name}“ ({ex.Message})"));
                continue;
            }
            double gain = Audio.LevelGain(samples);
            if (Math.Abs(20 * Math.Log10(gain)) < 0.5)
                continue;
            var ogg = await Task.Run(() => Audio.SamplesToOgg(Audio.Limit(samples.Select(v => (float)(v * gain)).ToArray())));
            var path = RecordingPath(speak, ".ogg", keepOwn: false);
            await File.WriteAllBytesAsync(path, ogg);
            foreach (var s in file)
                s.Recording = path;
            Log(Loc.F($"„{speak.Name}“: Lautstärke {gain * 100:0} % ({20 * Math.Log10(gain):+0.0;-0.0} dB) → {path}"));
            changed++;
        }
        Log(changed == 0
            ? Loc.T("Alle Aufnahmen haben schon die gleiche Lautstärke.")
            : Loc.F($"{changed} von {files.Count} Aufnahmen angeglichen."));
        if (skipped.Count > 0)
            Notice(Loc.T("Nicht angeglichen (nur WAV und Ogg lassen sich bearbeiten): ") + string.Join(", ", skipped));
    });

    /// <summary>
    /// Aufnahmen liegen im Projektverzeichnis unter aufnahmen/, benannt nach dem Text. Eine Datei, die schon
    /// existiert (z. B. die Aufnahme eines umbenannten Textes), wird nicht überschrieben, nur die eigene
    /// (mit <paramref name="keepOwn"/> = false auch die nicht).
    /// </summary>
    string RecordingPath(SpeakViewModel speak, string extension, bool keepOwn = true)
    {
        var dir = Path.Combine(BaseDir, "aufnahmen");
        Directory.CreateDirectory(dir);
        var name = string.Concat(speak.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is '/' or '\\' ? '_' : c));
        if (name.Length == 0)
            name = "aufnahme";
        var own = speak.HasRecording && keepOwn ? Path.GetFullPath(speak.Recording!, BaseDir) : null;
        var usedByOthers = Project.Speak.Where(s => s != speak && s.HasRecording)
            .Select(s => Path.GetFullPath(s.Recording!, BaseDir))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var path = Path.Combine(dir, name + extension);
        for (int i = 2; usedByOthers.Contains(path)
                        || (File.Exists(path) && !string.Equals(path, own, StringComparison.OrdinalIgnoreCase)); i++)
            path = Path.Combine(dir, $"{name}-{i}{extension}");
        return path;
    }

    /// <summary>Auf dem Desktop brauchen Aufnahmen ein gespeichertes Projekt (sie liegen daneben).</summary>
    async Task<bool> EnsureProjectDir()
    {
        if (FilePath != null || !IsDesktop)
            return true;
        Notice(Loc.T("Bitte das Projekt zuerst speichern – Aufnahmen werden mit dem Projekt gespeichert."));
        await SaveProjectAs();
        return FilePath != null;
    }

    [RelayCommand]
    void RemoveSpeak()
    {
        if (Project.SelectedSpeak is { } s)
            Project.Speak.Remove(s);
    }
}
