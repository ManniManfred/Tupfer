using Avalonia.Threading;
using Tupfer.Designer.Services;

namespace Tupfer.Designer.ViewModels;

// Automatisches Sichern des Bearbeitungsstands, damit nach einem Neuladen der Seite oder einem Absturz nichts verloren geht
public partial class MainWindowViewModel
{
    /// <summary>Ablage für das automatische Sichern; null = aus (z. B. in Tests).</summary>
    public static IAutoSaveStore? AutoSaveStore { get; set; }

    DispatcherTimer? _autoSaveTimer;
    bool _autoSaving;
    bool _autoSaveFailed;

    /// <summary>
    /// Startet die App: öffnet das Beispiel bzw. die Datei <paramref name="path"/> oder stellt den zuletzt gesicherten
    /// Stand wieder her (wenn <paramref name="restore"/>) und sichert danach jede Sekunde, falls sich etwas geändert hat.
    /// Ein gesicherter Stand mit ungespeicherten Änderungen wird auch vor einem Beispiel oder einer Datei
    /// wiederhergestellt; dann wird gefragt, ob er verworfen werden darf, statt ihn still zu überschreiben.
    /// </summary>
    public async Task StartAsync(ExampleProject? example, bool restore, string? path = null)
    {
        bool restored = false;
        if (AutoSaveStore != null && (restore || example != null || path != null))
        {
            // Mit Projektdatei (Desktop) nur ungespeicherte Änderungen wiederherstellen, z. B. nach einem Absturz,
            // sonst erscheint der Startbildschirm
            bool open = example != null || path != null || RequireProjectFile;
            if (await LoadAutoSave(AutoSaveStore) is { } snapshot && (!open || snapshot.Modified))
            {
                RestoreAutoSave(snapshot);
                restored = true;
            }
        }
        if (example != null)
            await OpenExampleCommand.ExecuteAsync(example);
        else if (path != null && await ConfirmDiscardAsync())
            Load(path);
        if (RequireProjectFile && FilePath == null && !restored)
            ShowStartScreen = true;

        // Erst jetzt, sonst würde der gesicherte Stand gleich mit dem leeren Projekt überschrieben
        if (AutoSaveStore != null)
        {
            _autoSaveTimer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, async (_, _) => await AutoSave());
            _autoSaveTimer.Start();
        }

        if (CanUpdate)
            _ = CheckForUpdateOnStartAsync();
    }

    /// <summary>Öffnet eine Projektdatei, die das Betriebssystem bei laufender App übergibt (z. B. macOS-Finder).</summary>
    public async Task OpenFromSystemAsync(string path)
    {
        if (await ConfirmDiscardAsync())
            Load(path);
    }

    async Task<AutoSaveSnapshot?> LoadAutoSave(IAutoSaveStore store)
    {
        try
        {
            return await store.LoadAsync();
        }
        catch (Exception ex)
        {
            Notice(Loc.F($"Der automatisch gesicherte Stand ließ sich nicht wiederherstellen: {ex.Message}"));
            return null;
        }
    }

    void RestoreAutoSave(AutoSaveSnapshot s)
    {
        try
        {
            if (Directory.Exists(s.CurrentDirectory))
                Environment.CurrentDirectory = s.CurrentDirectory;
            Project = ProjectViewModel.FromFile(ProjectStore.FromJson(s.ProjectJson), s.BaseDir, Log);
            // Ein *.tupfer wurde in ein Arbeitsverzeichnis entpackt: dort weiterarbeiten
            _archiveDir = s.FilePath != null && !ProjectStore.IsLegacy(s.FilePath) ? s.BaseDir : null;
            FilePath = s.FilePath;
            // Desktop: Das Arbeitsverzeichnis gehört wieder dieser Instanz (nicht leeren, darin liegen die Dateien)
            if (IsDesktop && _archiveDir != null && Directory.Exists(_archiveDir))
                ProjectStore.ClaimWorkDir(_archiveDir, clear: false);
            Log(s.FilePath != null
                ? Loc.F($"Letzten Bearbeitungsstand wiederhergestellt ({Path.GetFileName(s.FilePath)}).")
                : Loc.T("Letzten Bearbeitungsstand wiederhergestellt (noch nicht gespeichertes Projekt)."));
            if (s.Modified)
                _saved = null;
            else
                MarkSaved();
        }
        catch (Exception ex)
        {
            Notice(Loc.F($"Der automatisch gesicherte Stand ließ sich nicht wiederherstellen: {ex.Message}"));
        }
    }

    async Task AutoSave()
    {
        if (_autoSaving || AutoSaveStore == null)
            return;
        _autoSaving = true;
        try
        {
            var json = ProjectStore.ToJson(Project.ToFile(BaseDir));
            bool modified = _saved is not { } saved
                            || (saved.Base == BaseDir ? json : ProjectStore.ToJson(Project.ToFile(saved.Base))) != saved.Json;
            await AutoSaveStore.SaveAsync(new AutoSaveSnapshot(FilePath, BaseDir, Environment.CurrentDirectory, json, modified));
            _autoSaveFailed = false;
        }
        catch (Exception ex)
        {
            // Nur einmal melden, nicht jede Sekunde
            if (!_autoSaveFailed)
                Notice(Loc.F($"Automatisches Sichern fehlgeschlagen: {ex.Message}"));
            _autoSaveFailed = true;
        }
        finally
        {
            _autoSaving = false;
        }
    }
}
