using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Tupfer.Designer.Services;

namespace Tupfer.Designer.Gme;

/// <summary>
/// Erzeugt Sprachausgaben für die GME-Datei. Zuerst mit der natürlichen Stimme (Piper, im Browser
/// und am Desktop, siehe <see cref="NaturalSynthesizer"/>); geht das nicht, wie tttool mit pico2wave,
/// espeak oder (macOS) say, unter Windows mit der eingebauten Sprachausgabe. Danach wird mit oggenc nach
/// Ogg/Vorbis umgewandelt, ohne oggenc (und bei der natürlichen Stimme immer) mit dem eingebauten Encoder
/// (<see cref="Audio.WavToOgg"/>).
/// Ergebnisse werden in einem Cache-Verzeichnis abgelegt.
/// </summary>
public class TextToSpeech
{
    /// <summary>
    /// Eingebaute Sprachausgabe (Sprache, Text → WAV-Daten), ersetzt die externen Programme (für Tests).
    /// </summary>
    public static Func<string, string, byte[]>? Synthesizer { get; set; }

    /// <summary>
    /// Ob es ohne natürliche Stimme eine einfache Sprachausgabe gibt (externe Programme oder
    /// <see cref="Synthesizer"/>). Im Browser nicht: Dort spricht nur die natürliche Stimme.
    /// </summary>
    public static bool SimpleVoiceAvailable { get; set; } = true;

    /// <summary>
    /// Natürlich klingende Sprachausgabe (Stimme aus <see cref="Voices"/>, Text → WAV-Daten), asynchron.
    /// Im Browser über tupfer.js, am Desktop PiperSpeech (gleiche Stimmen).
    /// Wird in <see cref="PrepareAsync"/> vorab für alle Texte benutzt; wirft sie (z. B. kein Netz),
    /// spricht <see cref="Synthesizer"/>.
    /// </summary>
    public static Func<string, string, Task<byte[]>>? NaturalSynthesizer { get; set; }

    /// <summary>Stimmen, die in dieser Sitzung nicht gingen, und schon geladene Stimmen.</summary>
    static readonly HashSet<string> NaturalFailed = new();
    static readonly HashSet<string> NaturalLoaded = new();

    readonly string _cacheDir;
    readonly Action<string> _log;
    readonly Action<string> _notice;

    /// <param name="notice">Für Meldungen, die sichtbar sein sollen (z. B. langes Laden); Standard: <paramref name="log"/>.</param>
    public TextToSpeech(string cacheDir, Action<string> log, Action<string>? notice = null)
    {
        _cacheDir = cacheDir;
        _log = log;
        _notice = notice ?? log;
    }

    /// <summary>Datei im Cache; <paramref name="speechKey"/> wie <see cref="Voices.SpeechKey(string?, string?, string?)"/>.</summary>
    string CachePath(string speechKey, string text, string suffix)
    {
        var key = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(speechKey + "\n" + text)))[..16].ToLowerInvariant();
        return Path.Combine(_cacheDir, $"tts-{key}-{Voices.Parse(speechKey).Language}{suffix}");
    }

    /// <summary>
    /// Vor <see cref="Speak"/> aufrufen: spricht die Texte, wenn möglich, mit der natürlichen Stimme vor (Ergebnisse landen im Cache). Einträge: Schlüssel wie
    /// <see cref="Voices.SpeechKey(string?, string?, string?)"/> und Text.
    /// </summary>
    public async Task PrepareAsync(IEnumerable<(string SpeechKey, string Text)> items)
    {
        var todo = items.Where(t => !string.IsNullOrWhiteSpace(t.Text)).Distinct().ToList();
        if (NaturalSynthesizer is not { } natural)
            return;
        Directory.CreateDirectory(_cacheDir);
        foreach (var (speechKey, text) in todo)
        {
            var (language, chosen) = Voices.Parse(speechKey);
            if ((chosen ?? Voices.Default(language)?.Id) is not { } voice || NaturalFailed.Contains(voice))
                continue;
            var path = CachePath(speechKey, text, "-natural.wav");
            if (File.Exists(path))
                continue;
            if (NaturalLoaded.Add(voice))
                _notice(Loc.F($"Lade die Stimme „{Voices.All.FirstOrDefault(v => v.Id == voice)?.Name ?? voice}“ – beim ersten Mal 20–110 MB, das kann etwas dauern …"));
            try
            {
                _log(Loc.F($"Spreche „{text}“"));
                WriteCache(path, await natural(voice, text));
            }
            catch (Exception ex)
            {
                NaturalLoaded.Remove(voice);
                NaturalFailed.Add(voice);
                _notice(SimpleVoiceAvailable
                    ? Loc.F($"Natürliche Stimme nicht verfügbar ({ex.Message}) – es spricht die einfache Stimme.")
                    : Loc.F($"Natürliche Stimme nicht verfügbar ({ex.Message})."));
            }
        }
    }

    /// <param name="speechKey">Sprache, ggf. mit Stimme (<see cref="Voices.SpeechKey(string?, string?, string?)"/>).</param>
    public byte[] Speak(string speechKey, string text)
    {
        var natural = CachePath(speechKey, text, "-natural.wav");
        if (File.Exists(natural))
        {
            // Wie die übrigen Sprachausgaben als Ogg Vorbis in die GME (Piper liefert WAV)
            var naturalOgg = Path.ChangeExtension(natural, ".ogg");
            if (File.Exists(naturalOgg))
                return File.ReadAllBytes(naturalOgg);
            var wavData = File.ReadAllBytes(natural);
            return ToOgg(wavData, naturalOgg) ?? wavData;
        }
        // Ohne natürliche Stimme zählt nur die Sprache
        var language = Voices.Parse(speechKey).Language;
        if (!SimpleVoiceAvailable)
            throw new InvalidOperationException(
                Loc.F($"Keine Sprachausgabe für „{text}“: Die natürliche Stimme ließ sich nicht laden (Internetverbindung nötig). " +
                $"Alternativ den Text selbst aufnehmen oder eine Audiodatei verwenden."));
        Directory.CreateDirectory(_cacheDir);
        var key = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(language + "\n" + text)))[..16].ToLowerInvariant();
        var ogg = Path.Combine(_cacheDir, $"tts-{key}-{language}.ogg");
        var wav = Path.Combine(_cacheDir, $"tts-{key}-{language}.wav");
        if (Synthesizer is { } synthesize)
        {
            if (File.Exists(wav))
                return File.ReadAllBytes(wav);
            _log(Loc.F($"Spreche „{text}“"));
            var data = synthesize(language, text);
            WriteCache(wav, data);
            return data;
        }
        if (File.Exists(ogg))
            return File.ReadAllBytes(ogg);
        // WAV aus früheren Versionen (ohne oggenc) weiterverwenden
        if (File.Exists(wav) && !CanRun("oggenc") && ToOgg(File.ReadAllBytes(wav), ogg) is { } cached)
            return cached;

        _log(Loc.F($"Spreche „{text}“"));
        // Eigene Namen je Aufruf: Derselbe Text kann gleichzeitig gesprochen werden (zweimal schnell Anhören)
        var tmp = Path.Combine(_cacheDir, $"tmp-{key}-{Guid.NewGuid():N}.wav");
        var tmpOgg = Path.ChangeExtension(tmp, ".ogg");
        try
        {
            if (!Synthesize(language, text, tmp) || !File.Exists(tmp) || new FileInfo(tmp).Length <= 44)
                throw new InvalidOperationException(
                    Loc.T("Keine Sprachausgabe gefunden. Bitte pico2wave (libttspico-utils) oder espeak installieren " +
                    "oder Audiodateien im Medienverzeichnis ablegen."));

            if (Run("oggenc", "-Q", "-o", tmpOgg, tmp))
            {
                var encoded = File.ReadAllBytes(tmpOgg);
                WriteCache(ogg, encoded);
                return encoded;
            }

            var data = File.ReadAllBytes(tmp);
            if (ToOgg(data, ogg) is { } converted)
                return converted;
            WriteCache(wav, data);
            return data;
        }
        finally
        {
            if (File.Exists(tmp))
                File.Delete(tmp);
            if (File.Exists(tmpOgg))
                File.Delete(tmpOgg);
        }
    }

    /// <summary>
    /// Schreibt eine Datei in den Cache: erst unter eigenem Namen, dann umbenannt. Zwei gleichzeitige Aufrufe für
    /// denselben Text (z. B. zweimal schnell Anhören) stören sich so nicht, und es bleibt keine halbe Datei liegen.
    /// </summary>
    static void WriteCache(string path, byte[] data)
    {
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            File.Move(temp, path, overwrite: true);
        }
        catch (IOException) when (File.Exists(path))
        {
            // Ein gleichzeitiger Aufruf hat die Datei schon abgelegt
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    /// <summary>Wandelt ohne oggenc selbst um und legt das Ergebnis im Cache ab; null bei unbekanntem WAV-Format.</summary>
    static byte[]? ToOgg(byte[] wav, string oggPath)
    {
        try
        {
            var ogg = Audio.WavToOgg(wav);
            WriteCache(oggPath, ogg);
            return ogg;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    bool Synthesize(string lang, string text, string wavPath)
    {
        // Ein Text wie „-5 Punkte“ würde sonst als Option des Programms gelesen
        if (text.StartsWith('-'))
            text = " " + text;
        if (OperatingSystem.IsWindows() && WindowsSpeech.TrySpeak(lang, text, wavPath))
            return true;

        var picoLang = lang switch { "en" => "en-GB", "de" => "de-DE", "fr" => "fr-FR", "es" => "es-ES", "it" => "it-IT", _ => lang };
        if (Run("pico2wave", "--wave", wavPath, "--lang", picoLang, text))
            return true;
        if (Run("espeak", "-v", lang, "-w", wavPath, "-s", "120", text))
            return true;
        if (Run("espeak-ng", "-v", lang, "-w", wavPath, "-s", "120", text))
            return true;
        if (OperatingSystem.IsMacOS())
        {
            var voice = lang switch { "en" => "Alex", "de" => "Anna", "fr" => "Thomas", _ => null };
            var args = new List<string> { "-o", wavPath, "--data-format=LEI16@22050" };
            if (voice != null)
                args.AddRange(new[] { "-v", voice });
            args.Add(text);
            if (Run("say", args.ToArray()))
                return true;
        }
        return false;
    }

    static bool CanRun(string program)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(program, "--version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            p?.WaitForExit();
            return p != null;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>Startet ein Programm; false, wenn es nicht existiert oder fehlschlägt.</summary>
    static bool Run(string program, params string[] args)
    {
        var psi = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args)
            psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi);
            if (p == null)
                return false;
            p.StandardOutput.ReadToEndAsync();
            p.StandardError.ReadToEndAsync();
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}
