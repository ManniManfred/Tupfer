using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tupfer.Designer.Services;

namespace Tupfer.Designer.ViewModels;

/// <summary>
/// Schneiden einer Aufnahme und Ändern ihrer Lautstärke. Anfang und Ende sind Anteile (0–1) der Länge,
/// die Lautstärke in Prozent; übernommen wird erst mit <see cref="Result"/>. Dazwischen lassen sich Stellen
/// markieren und herausschneiden (<see cref="Cuts"/>).
/// </summary>
public partial class RecordingEditorViewModel : ObservableObject
{
    public const double MinVolume = 10, MaxVolume = 500;

    /// <summary>Kürzeste Länge des Ausschnitts (Anteil), damit Anfang und Ende nicht aufeinander liegen.</summary>
    const double MinLength = 0.01;

    public RecordingEditorViewModel(SpeakViewModel speak, float[] samples)
    {
        Speak = speak;
        Samples = samples;
    }

    public SpeakViewModel Speak { get; }

    /// <summary>Die ungeschnittene Aufnahme (mono, <see cref="Audio.SampleRate"/>).</summary>
    public float[] Samples { get; }

    public double Seconds => Samples.Length / (double)Audio.SampleRate;

    public string Title => Loc.F($"Aufnahme „{Speak.Name}“ bearbeiten");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeText))]
    double _start;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeText))]
    double _end = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VolumeText), nameof(Gain), nameof(Clips))]
    double _volume = 100;

    /// <summary>Herausgeschnittene Stellen in der Reihenfolge des Schneidens (dürfen sich überlappen).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeText), nameof(Clips), nameof(HasCuts))]
    [NotifyCanExecuteChangedFor(nameof(UndoCutCommand), nameof(CutMarkCommand))]
    IReadOnlyList<TimeRange> _cuts = [];

    /// <summary>Markierte Stelle (Anfang, Anteil); negativ = keine Markierung.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMark), nameof(MarkText))]
    [NotifyCanExecuteChangedFor(nameof(CutMarkCommand))]
    double _markStart = -1;

    /// <summary>Markierte Stelle (Ende, Anteil); negativ = keine Markierung.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMark), nameof(MarkText))]
    [NotifyCanExecuteChangedFor(nameof(CutMarkCommand))]
    double _markEnd = -1;

    public bool HasMark => MarkStart >= 0 && MarkEnd > MarkStart;

    public bool HasCuts => Cuts.Count > 0;

    public string MarkText => HasMark
        ? Loc.F($"Markiert: {MarkStart * Seconds:0.00} s bis {MarkEnd * Seconds:0.00} s ({(MarkEnd - MarkStart) * Seconds:0.00} s)")
        : "";

    /// <summary>Stelle, die beim Anhören gerade erklingt (Anteil der ganzen Aufnahme); negativ = keine Wiedergabe.</summary>
    [ObservableProperty]
    double _playPosition = -1;

    partial void OnStartChanged(double value)
    {
        var clamped = Math.Clamp(value, 0, End - MinLength);
        if (clamped != value)
            Start = clamped;
        else
            OnRangeChanged();
    }

    partial void OnEndChanged(double value)
    {
        var clamped = Math.Clamp(value, Start + MinLength, 1);
        if (clamped != value)
            End = clamped;
        else
            OnRangeChanged();
    }

    void OnRangeChanged()
    {
        OnPropertyChanged(nameof(Clips));
        CutMarkCommand.NotifyCanExecuteChanged();
    }

    partial void OnVolumeChanged(double value)
    {
        var clamped = Math.Clamp(Math.Round(value), MinVolume, MaxVolume);
        if (clamped != value)
            Volume = clamped;
    }

    public double Gain => Volume / 100;

    public string VolumeText => $"{Volume:0} %";

    public string RangeText
    {
        get
        {
            var text = Loc.F($"Von {Start * Seconds:0.00} s bis {End * Seconds:0.00} s – Länge {Kept.Sum(k => k.Length) * Seconds:0.00} s von {Seconds:0.00} s");
            int removed = Kept.Count - 1;
            return removed > 0 ? text + (removed == 1 ? Loc.F($", {removed} Stelle herausgeschnitten") : Loc.F($", {removed} Stellen herausgeschnitten")) : text;
        }
    }

    /// <summary>
    /// Was übrig bleibt: [Anfang, Ende] ohne die herausgeschnittenen Stellen, der Reihe nach (Anteile).
    /// </summary>
    public IReadOnlyList<TimeRange> Kept
    {
        get
        {
            var result = new List<TimeRange>();
            double pos = Start;
            foreach (var cut in Cuts.Where(c => c.End > Start && c.Start < End).OrderBy(c => c.Start))
            {
                if (cut.Start > pos)
                    result.Add(new TimeRange(pos, cut.Start));
                pos = Math.Max(pos, cut.End);
            }
            if (pos < End)
                result.Add(new TimeRange(pos, End));
            return result;
        }
    }

    /// <summary>Übrige Abschnitte in Samples (leere fallen weg).</summary>
    public IReadOnlyList<(int Start, int End)> KeptSamples =>
        Kept.Select(k => ((int)Math.Round(k.Start * Samples.Length), (int)Math.Round(k.End * Samples.Length)))
            .Where(k => k.Item2 > k.Item1).ToList();

    /// <summary>Herausschneiden der Markierung (es muss etwas übrig bleiben).</summary>
    bool CanCutMark() => HasMark && Kept.Sum(k => k.Length) - Overlap(new TimeRange(MarkStart, MarkEnd)) >= MinLength;

    /// <summary>Wie viel von <paramref name="range"/> noch übrig ist (nicht schon herausgeschnitten).</summary>
    double Overlap(TimeRange range) =>
        Kept.Sum(k => Math.Max(0, Math.Min(k.End, range.End) - Math.Max(k.Start, range.Start)));

    /// <summary>Schneidet die markierte Stelle heraus.</summary>
    [RelayCommand(CanExecute = nameof(CanCutMark))]
    void CutMark()
    {
        Cuts = [.. Cuts, new TimeRange(MarkStart, MarkEnd)];
        ClearMark();
    }

    /// <summary>Nimmt den zuletzt herausgeschnittenen Bereich zurück.</summary>
    [RelayCommand(CanExecute = nameof(HasCuts))]
    void UndoCut() => Cuts = Cuts.Take(Cuts.Count - 1).ToList();

    void ClearMark()
    {
        MarkStart = -1;
        MarkEnd = -1;
    }

    /// <summary>
    /// Stelle der ursprünglichen Aufnahme (Anteil), die nach <paramref name="seconds"/> Sekunden des Ergebnisses
    /// erklingt; herausgeschnittene Stellen werden übersprungen.
    /// </summary>
    public double SourcePosition(double seconds)
    {
        double rest = seconds / Seconds;
        var kept = Kept;
        foreach (var k in kept)
        {
            if (rest <= k.Length)
                return k.Start + rest;
            rest -= k.Length;
        }
        return kept.Count > 0 ? kept[^1].End : End;
    }

    /// <summary>
    /// Bei dieser Lautstärke käme mehr als 0,1 % des Ausschnitts über den Anschlag: Das wird zwar weich begrenzt,
    /// klingt aber verzerrt.
    /// </summary>
    public bool Clips
    {
        get
        {
            float limit = (float)(1 / Gain);
            int loud = 0, total = 0;
            foreach (var (start, end) in KeptSamples)
            {
                total += end - start;
                foreach (var v in Samples.AsSpan(start, end - start))
                    if (Math.Abs(v) > limit)
                        loud++;
            }
            return loud > total / 1000;
        }
    }

    /// <summary>Stellt die Lautstärke so ein, dass der Ausschnitt so laut ist wie die Sprachausgabe (siehe <see cref="Audio.LevelGain"/>).</summary>
    [RelayCommand]
    void Normalize()
    {
        var kept = KeptSamples.SelectMany(k => Samples[k.Start..k.End]).ToArray();
        Volume = Math.Clamp(Math.Round(Audio.LevelGain(kept) * 100), MinVolume, MaxVolume);
    }

    /// <summary>Ganze Aufnahme in ursprünglicher Lautstärke.</summary>
    [RelayCommand]
    void Reset()
    {
        Start = 0;
        End = 1;
        Volume = 100;
        Cuts = [];
        ClearMark();
    }

    /// <summary>Die bearbeitete Aufnahme.</summary>
    public float[] Result() => Audio.Splice(Samples, KeptSamples, (float)Gain);

    /// <summary>Unverändert gegenüber der Aufnahme (Übernehmen ist dann unnötig).</summary>
    public bool IsUnchanged => Start == 0 && End == 1 && Volume == 100 && Kept.Count == 1;
}
