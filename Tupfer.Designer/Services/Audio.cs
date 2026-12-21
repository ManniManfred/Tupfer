using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Encoding = System.Text.Encoding;
using NVorbis;
using OggVorbisEncoder;

namespace Tupfer.Designer.Services;

/// <summary>Abspielen und Aufnehmen von Audio.</summary>
public interface IAudioDevice
{
    /// <summary>
    /// Spielt Audiodaten ab (Dateiendung wie ".wav"); eine laufende Wiedergabe wird beendet.
    /// Ist fertig, wenn die Wiedergabe zu Ende ist oder abgebrochen wurde.
    /// </summary>
    Task PlayAsync(byte[] data, string extension);

    /// <summary>Beendet eine laufende Wiedergabe.</summary>
    void StopPlayback();

    /// <summary>Hält die laufende Wiedergabe an bzw. setzt sie fort.</summary>
    void SetPlaybackPaused(bool paused);

    /// <summary>Startet eine Aufnahme vom Mikrofon.</summary>
    Task StartRecordingAsync();

    /// <summary>Beendet die Aufnahme und liefert sie als WAV (mono, 16 Bit).</summary>
    Task<byte[]> StopRecordingAsync();
}

public static class Audio
{
    /// <summary>Wird im Browser ersetzt.</summary>
    public static IAudioDevice Device { get; set; } = new DesktopAudio();

    public const int SampleRate = 22050;

    /// <summary>Dateiendung anhand des Dateianfangs (OGG, FLAC, MP3 oder sonst WAV).</summary>
    public static string ExtensionOf(byte[] data)
    {
        if (data.Length < 4)
            return ".wav";
        var magic = Encoding.ASCII.GetString(data, 0, 4);
        if (magic == "OggS")
            return ".ogg";
        if (magic == "fLaC")
            return ".flac";
        if (magic.StartsWith("ID3") || (data[0] == 0xFF && (data[1] & 0xE0) == 0xE0))
            return ".mp3";
        return ".wav";
    }

    /// <summary>Erzeugt eine WAV-Datei aus 16-Bit-Samples (mono).</summary>
    public static byte[] Wav(ReadOnlySpan<short> samples, int sampleRate = SampleRate)
    {
        var data = new byte[44 + samples.Length * 2];
        WriteHeader(data, sampleRate, samples.Length * 2);
        MemoryMarshal.AsBytes(samples).CopyTo(data.AsSpan(44));
        return data;
    }

    static void WriteHeader(byte[] d, int sampleRate, int dataLength)
    {
        Encoding.ASCII.GetBytes("RIFF").CopyTo(d, 0);
        BitConverter.TryWriteBytes(d.AsSpan(4), 36 + dataLength);
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(d, 8);
        BitConverter.TryWriteBytes(d.AsSpan(16), 16);
        BitConverter.TryWriteBytes(d.AsSpan(20), (short)1);          // PCM
        BitConverter.TryWriteBytes(d.AsSpan(22), (short)1);          // mono
        BitConverter.TryWriteBytes(d.AsSpan(24), sampleRate);
        BitConverter.TryWriteBytes(d.AsSpan(28), sampleRate * 2);
        BitConverter.TryWriteBytes(d.AsSpan(32), (short)2);
        BitConverter.TryWriteBytes(d.AsSpan(34), (short)16);
        Encoding.ASCII.GetBytes("data").CopyTo(d, 36);
        BitConverter.TryWriteBytes(d.AsSpan(40), dataLength);
    }

    /// <summary>
    /// Korrigiert die Längenangaben einer WAV-Datei, deren Aufnahmeprogramm abgebrochen wurde
    /// (der Kopf enthält dann oft 0 oder die Maximallänge).
    /// </summary>
    public static byte[] FixWavLengths(byte[] wav)
    {
        if (wav.Length < 12 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE")
            return wav;
        BitConverter.TryWriteBytes(wav.AsSpan(4), wav.Length - 8);
        for (int pos = 12; pos + 8 <= wav.Length;)
        {
            var id = Encoding.ASCII.GetString(wav, pos, 4);
            int size = BitConverter.ToInt32(wav, pos + 4);
            if (id == "data")
            {
                BitConverter.TryWriteBytes(wav.AsSpan(pos + 4), wav.Length - pos - 8);
                break;
            }
            if (size < 0 || pos + 8L + size > wav.Length)
                break;
            pos += 8 + size + (size & 1);
        }
        return wav;
    }

    /// <summary>Dauer einer WAV-Datei in Sekunden (ungefähr, aus der Dateigröße).</summary>
    public static double WavSeconds(byte[] wav) =>
        wav.Length > 44 ? (wav.Length - 44) / (double)Math.Max(1, BitConverter.ToInt32(wav, 28)) : 0;

    /// <summary>Vorbis-Qualität (-0.1 … 1): 0.4 entspricht „oggenc -q 4“ und klingt für Sprache gut.</summary>
    public const float OggQuality = 0.4f;

    /// <summary>
    /// Wandelt eine WAV-Datei (PCM 8/16/24/32 Bit oder Float, beliebige Abtastrate und Kanäle) in
    /// Ogg Vorbis mono mit <see cref="SampleRate"/> um, wie es der Stift erwartet.
    /// Das Ergebnis ist bei gleicher Eingabe immer gleich (feste Seriennummer).
    /// Mit <paramref name="denoise"/> wird vorher das Hintergrundrauschen unterdrückt (<see cref="NoiseReduction"/>).
    /// </summary>
    public static byte[] WavToOgg(byte[] wav, float quality = OggQuality, bool denoise = false)
    {
        var samples = Resample(ReadWav(wav, out int rate), rate, SampleRate);
        if (denoise)
            samples = NoiseReduction.Apply(TrimSilence(samples, SampleRate), SampleRate);
        return SamplesToOgg(samples, quality);
    }

    /// <summary>Kodiert Samples (mono, -1 … 1, <see cref="SampleRate"/>) als Ogg Vorbis (feste Seriennummer).</summary>
    public static byte[] SamplesToOgg(float[] samples, float quality = OggQuality)
    {
        var info = VorbisInfo.InitVariableBitRate(1, SampleRate, quality);
        var ogg = new OggStream(0x54757066); // „Tupf“
        using var output = new MemoryStream();

        void Flush(bool force)
        {
            while (ogg.PageOut(out var page, force))
            {
                output.Write(page.Header, 0, page.Header.Length);
                output.Write(page.Body, 0, page.Body.Length);
            }
        }

        var comments = new Comments();
        comments.AddTag("ENCODER", "Tupfer");
        ogg.PacketIn(HeaderPacketBuilder.BuildInfoPacket(info));
        ogg.PacketIn(HeaderPacketBuilder.BuildCommentsPacket(comments));
        ogg.PacketIn(HeaderPacketBuilder.BuildBooksPacket(info));
        // Die Kopfpakete stehen auf eigenen Seiten vor den Audiodaten
        Flush(true);

        var state = ProcessingState.Create(info);
        // Der Encoder verbraucht den ersten halben langen Block als Überlappung ohne Vorgänger (Decoder geben
        // ihn nicht aus): so viel Stille voranstellen, sonst fehlen die ersten 23 ms der Aufnahme
        int delay = info.CodecSetup.BlockSizes[1] / 2;
        samples = [.. new float[delay], .. samples];
        const int block = 1024;
        var buffer = new[] { new float[block] };
        for (int pos = 0; pos < samples.Length; pos += block)
        {
            int n = Math.Min(block, samples.Length - pos);
            Array.Copy(samples, pos, buffer[0], 0, n);
            state.WriteData(buffer, n);
            while (!ogg.Finished && state.PacketOut(out var packet))
            {
                ogg.PacketIn(packet);
                Flush(false);
            }
        }
        state.WriteEndOfStream();
        while (!ogg.Finished && state.PacketOut(out var packet))
            ogg.PacketIn(packet);
        Flush(true);
        return output.ToArray();
    }

    /// <summary>
    /// Kürzt digitale Stille (unter -60 dBFS) am Anfang und Ende, wie sie beim Starten des Mikrofons entsteht;
    /// 50 ms bleiben stehen. Leise Sprache oder Rauschen werden nicht abgeschnitten.
    /// </summary>
    public static float[] TrimSilence(float[] samples, int sampleRate)
    {
        const float threshold = 0.001f;
        int first = Array.FindIndex(samples, v => Math.Abs(v) > threshold);
        if (first < 0)
            return samples;
        int last = Array.FindLastIndex(samples, v => Math.Abs(v) > threshold);
        int margin = sampleRate / 20;
        int start = Math.Max(0, first - margin), end = Math.Min(samples.Length, last + 1 + margin);
        return start == 0 && end == samples.Length ? samples : samples[start..end];
    }

    /// <summary>
    /// Liest eine Aufnahme (WAV, Ogg Vorbis oder Ogg Opus) als Samples (mono, -1 … 1) mit <see cref="SampleRate"/>,
    /// z. B. zum Schneiden. Andere Formate lassen sich nicht lesen (InvalidDataException).
    /// </summary>
    public static float[] DecodeMono(byte[] data)
    {
        switch (ExtensionOf(data))
        {
            case ".wav":
                return Resample(ReadWav(data, out int rate), rate, SampleRate);
            case ".ogg" when OpusReader.IsOpus(data):
                try
                {
                    var opus = OpusReader.Decode(data, out int opusChannels);
                    return Resample(ToMono(opus, opusChannels), OpusReader.SampleRate, SampleRate);
                }
                catch (Exception ex) when (ex is not InvalidDataException)
                {
                    throw new InvalidDataException(Loc.F($"Die Opus-Datei ist nicht lesbar ({ex.Message})."));
                }
            case ".ogg":
                try
                {
                    using (var reader = new VorbisReader(new MemoryStream(data), true))
                    {
                        int channels = reader.Channels;
                        var mono = new List<float>();
                        var buffer = new float[4096 * channels];
                        int n;
                        while ((n = reader.ReadSamples(buffer, 0, buffer.Length)) > 0)
                            for (int i = 0; i + channels <= n; i += channels)
                            {
                                float sum = 0;
                                for (int c = 0; c < channels; c++)
                                    sum += buffer[i + c];
                                mono.Add(Math.Clamp(sum / channels, -1f, 1f));
                            }
                        return Resample(mono.ToArray(), reader.SampleRate, SampleRate);
                    }
                }
                catch (Exception ex) when (ex is not InvalidDataException)
                {
                    throw new InvalidDataException(Loc.F($"Die Ogg-Datei ist nicht lesbar ({ex.Message})."));
                }
            default:
                throw new InvalidDataException(Loc.T("Bearbeiten geht nur mit WAV- und Ogg-Dateien."));
        }
    }

    /// <summary>Mischt verschränkte Kanäle zu mono.</summary>
    static float[] ToMono(float[] samples, int channels)
    {
        if (channels == 1)
            return samples;
        var mono = new float[samples.Length / channels];
        for (int i = 0; i < mono.Length; i++)
        {
            float sum = 0;
            for (int c = 0; c < channels; c++)
                sum += samples[i * channels + c];
            mono[i] = Math.Clamp(sum / channels, -1f, 1f);
        }
        return mono;
    }

    /// <summary>
    /// Wandelt Ogg Opus (z. B. Sprachnachrichten von WhatsApp) in Ogg Vorbis mono um, wie es der Stift erwartet;
    /// andere Daten bleiben unverändert.
    /// </summary>
    public static byte[] OpusToVorbis(byte[] data) =>
        OpusReader.IsOpus(data) ? SamplesToOgg(DecodeMono(data)) : data;

    /// <summary>Größter Betrag der Samples im Bereich (0 … 1).</summary>
    public static float Peak(ReadOnlySpan<float> samples)
    {
        float peak = 0;
        foreach (var v in samples)
            peak = Math.Max(peak, Math.Abs(v));
        return peak;
    }

    /// <summary>
    /// Schneidet die Samples auf [<paramref name="start"/>, <paramref name="end"/>) zu und ändert die Lautstärke um
    /// <paramref name="gain"/> (1 = unverändert); zu laute Werte werden weich begrenzt (<see cref="Limit"/>). An geschnittenen Kanten wird
    /// 5 ms ein- bzw. ausgeblendet, damit es nicht knackt.
    /// </summary>
    public static float[] Cut(float[] samples, int start, int end, float gain)
    {
        start = Math.Clamp(start, 0, samples.Length);
        end = Math.Clamp(end, start, samples.Length);
        var result = new float[end - start];
        for (int i = 0; i < result.Length; i++)
            result[i] = samples[start + i] * gain;
        result = Limit(result);
        int fade = Math.Min(SampleRate / 200, result.Length / 2);
        for (int i = 0; i < fade; i++)
        {
            float f = i / (float)fade;
            if (start > 0)
                result[i] *= f;
            if (end < samples.Length)
                result[^(i + 1)] *= f;
        }
        return result;
    }

    /// <summary>
    /// Setzt die Abschnitte <paramref name="parts"/> (in Samples, je [Start, Ende)) der Reihe nach zusammen, z. B. wenn
    /// aus der Mitte einer Aufnahme etwas herausgeschnitten wurde; jeder Abschnitt wie bei <see cref="Cut"/>
    /// (Lautstärke, weiches Begrenzen, Ein- und Ausblenden an den Schnittkanten).
    /// </summary>
    public static float[] Splice(float[] samples, IEnumerable<(int Start, int End)> parts, float gain)
    {
        var result = new List<float>();
        foreach (var (start, end) in parts)
            result.AddRange(Cut(samples, start, end, gain));
        return result.ToArray();
    }

    /// <summary>
    /// Sprachpegel: Effektivwert (RMS) der Abschnitte (je 20 ms), in denen gesprochen wird. Pausen zählen nicht mit,
    /// sonst wäre eine Aufnahme mit langen Pausen „leiser“: Abschnitte über 30 dB unter dem lautesten (bzw. unter
    /// -60 dBFS) bleiben außen vor. Die Schwelle ist relativ, damit lauter oder leiser gemachte Aufnahmen denselben
    /// Pegel ergeben. 0, wenn nichts zu hören ist.
    /// </summary>
    public static double SpeechLevel(ReadOnlySpan<float> samples, int sampleRate = SampleRate)
    {
        int frame = Math.Max(1, sampleRate / 50);
        var frames = new List<(double Sum, int Count)>();
        for (int pos = 0; pos < samples.Length; pos += frame)
        {
            var part = samples.Slice(pos, Math.Min(frame, samples.Length - pos));
            double frameSum = 0;
            foreach (var v in part)
                frameSum += (double)v * v;
            frames.Add((frameSum, part.Length));
        }
        double loudest = frames.Select(f => Math.Sqrt(f.Sum / f.Count)).DefaultIfEmpty(0).Max();
        double gate = Math.Max(0.001, loudest / 31.6);
        double sum = 0;
        long count = 0;
        foreach (var (frameSum, n) in frames.Where(f => Math.Sqrt(f.Sum / f.Count) >= gate))
        {
            sum += frameSum;
            count += n;
        }
        return count == 0 ? 0 : Math.Sqrt(sum / count);
    }

    /// <summary>
    /// Sprachpegel (-22 dBFS), auf den „Lautstärke angleichen“ die Aufnahmen bringt: so laut wie die Sprachausgabe
    /// (die deutschen Piper-Stimmen liegen bei 0,06–0,11).
    /// </summary>
    public const double TargetSpeechLevel = 0.08;

    /// <summary>
    /// Verstärkung, die den Sprachpegel auf <paramref name="target"/> bringt. Damit es nicht verzerrt, höchstens so viel,
    /// dass nur 0,1 % der Werte über 0,97 kämen (die kappt <see cref="Limit"/> weich); 1, wenn nichts zu hören ist.
    /// </summary>
    public static double LevelGain(float[] samples, double target = TargetSpeechLevel)
    {
        double level = SpeechLevel(samples);
        if (level <= 0)
            return 1;
        var magnitudes = samples.Select(Math.Abs).ToArray();
        Array.Sort(magnitudes);
        double loud = magnitudes[Math.Min(magnitudes.Length - 1, (int)(magnitudes.Length * 0.999))];
        double gain = target / level;
        return loud > 0 ? Math.Min(gain, 0.97 / loud) : gain;
    }

    /// <summary>Kappt Werte über 0,9 weich (ohne harte Kante), so dass nichts über 1 kommt.</summary>
    public static float[] Limit(float[] samples)
    {
        const float knee = 0.9f;
        var result = new float[samples.Length];
        for (int i = 0; i < samples.Length; i++)
        {
            float v = samples[i], a = Math.Abs(v);
            result[i] = a <= knee ? v : Math.Sign(v) * (knee + (1 - knee) * (float)Math.Tanh((a - knee) / (1 - knee)));
        }
        return result;
    }

    /// <summary>Erzeugt eine WAV-Datei aus Samples (mono, -1 … 1, <see cref="SampleRate"/>), z. B. zum Anhören.</summary>
    public static byte[] Wav(float[] samples) =>
        Wav(samples.Select(v => (short)Math.Round(Math.Clamp(v, -1f, 1f) * 32767)).ToArray());

    /// <summary>Anteil der Samples am Anschlag (übersteuerte Aufnahme); 0 bei unlesbaren Dateien.</summary>
    public static double ClippedFraction(byte[] wav)
    {
        try
        {
            var samples = ReadWav(wav, out _);
            return samples.Length == 0 ? 0 : samples.Count(v => Math.Abs(v) >= 0.99f) / (double)samples.Length;
        }
        catch (InvalidDataException)
        {
            return 0;
        }
    }

    /// <summary>Liest eine WAV-Datei als Samples (mono, -1 … 1); mehrere Kanäle werden gemittelt.</summary>
    static float[] ReadWav(byte[] wav, out int sampleRate)
    {
        if (wav.Length < 12 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE")
            throw new InvalidDataException(Loc.T("Keine WAV-Datei."));
        int format = 0, channels = 0, bits = 0;
        sampleRate = 0;
        for (int pos = 12; pos + 8 <= wav.Length;)
        {
            var id = Encoding.ASCII.GetString(wav, pos, 4);
            int size = BitConverter.ToInt32(wav, pos + 4);
            int start = pos + 8;
            if (id == "fmt " && size >= 16 && start + 16 <= wav.Length)
            {
                format = BitConverter.ToUInt16(wav, start);
                channels = BitConverter.ToUInt16(wav, start + 2);
                sampleRate = BitConverter.ToInt32(wav, start + 4);
                bits = BitConverter.ToUInt16(wav, start + 14);
                // WAVE_FORMAT_EXTENSIBLE: eigentliches Format im Untertyp
                if (format == 0xFFFE && size >= 26 && start + 26 <= wav.Length)
                    format = BitConverter.ToUInt16(wav, start + 24);
            }
            else if (id == "data")
            {
                if (channels < 1 || sampleRate < 1 || !(format == 1 && bits is 8 or 16 or 24 or 32 || format == 3 && bits == 32))
                    throw new InvalidDataException(Loc.T("Nicht unterstütztes WAV-Format (erwartet PCM oder Float)."));
                // Längenangabe kann nach einem abgebrochenen Aufnahmeprogramm falsch sein
                int length = size < 0 || (long)start + size > wav.Length ? wav.Length - start : size;
                int bytes = bits / 8, frame = bytes * channels;
                var samples = new float[length / frame];
                for (int i = 0; i < samples.Length; i++)
                {
                    float sum = 0;
                    for (int c = 0; c < channels; c++)
                        sum += Sample(wav, start + i * frame + c * bytes, bits, format == 3);
                    samples[i] = sum / channels;
                }
                return samples;
            }
            if (size < 0 || (long)start + size > wav.Length)
                break;
            pos = start + size + (size & 1);
        }
        throw new InvalidDataException(Loc.T("WAV-Datei ohne Audiodaten."));
    }

    static float Sample(byte[] d, int i, int bits, bool isFloat) => bits switch
    {
        8 => (d[i] - 128) / 128f,
        16 => BitConverter.ToInt16(d, i) / 32768f,
        24 => (d[i] | d[i + 1] << 8 | (sbyte)d[i + 2] << 16) / 8388608f,
        _ => isFloat ? Math.Clamp(BitConverter.ToSingle(d, i), -1f, 1f) : BitConverter.ToInt32(d, i) / 2147483648f,
    };

    /// <summary>Ändert die Abtastrate (lineare Interpolation, für Sprache ausreichend).</summary>
    static float[] Resample(float[] samples, int from, int to)
    {
        if (from == to || samples.Length == 0)
            return samples;
        var result = new float[(int)((long)samples.Length * to / from)];
        double step = (double)from / to;
        for (int i = 0; i < result.Length; i++)
        {
            double x = i * step;
            int j = (int)x;
            float a = samples[Math.Min(j, samples.Length - 1)], b = samples[Math.Min(j + 1, samples.Length - 1)];
            result[i] = a + (b - a) * (float)(x - j);
        }
        return result;
    }

    /// <summary>Wandelt Ogg Vorbis oder Opus in WAV (mono oder Stereo, 16 Bit), z. B. zum Abspielen unter Windows.</summary>
    public static byte[] OggToWav(byte[] ogg)
    {
        if (OpusReader.IsOpus(ogg))
        {
            var opus = OpusReader.Decode(ogg, out int channels);
            var pcm = new short[opus.Length];
            for (int i = 0; i < pcm.Length; i++)
                pcm[i] = (short)Math.Round(Math.Clamp(opus[i], -1f, 1f) * 32767);
            return WithChannels(Wav(pcm, OpusReader.SampleRate), OpusReader.SampleRate, channels);
        }
        using var reader = new VorbisReader(new MemoryStream(ogg), true);
        var samples = new List<short>();
        var buffer = new float[4096 * reader.Channels];
        int n;
        while ((n = reader.ReadSamples(buffer, 0, buffer.Length)) > 0)
            for (int i = 0; i < n; i++)
                samples.Add((short)Math.Round(Math.Clamp(buffer[i], -1f, 1f) * 32767));
        return WithChannels(Wav(samples.ToArray(), reader.SampleRate), reader.SampleRate, reader.Channels);
    }

    /// <summary>Trägt die Kanalzahl in den Kopf einer mit <see cref="Wav(ReadOnlySpan{short}, int)"/> erzeugten Datei ein.</summary>
    static byte[] WithChannels(byte[] wav, int sampleRate, int channels)
    {
        if (channels > 1)
        {
            BitConverter.TryWriteBytes(wav.AsSpan(22), (short)channels);
            BitConverter.TryWriteBytes(wav.AsSpan(28), sampleRate * 2 * channels);
            BitConverter.TryWriteBytes(wav.AsSpan(32), (short)(2 * channels));
        }
        return wav;
    }

    /// <summary>Dauer einer Ogg-Datei (Vorbis oder Opus) in Sekunden.</summary>
    public static double OggSeconds(byte[] ogg)
    {
        if (OpusReader.IsOpus(ogg))
            return OpusReader.Decode(ogg, out int channels).Length / (double)channels / OpusReader.SampleRate;
        using var reader = new VorbisReader(new MemoryStream(ogg), true);
        return reader.TotalTime.TotalSeconds;
    }
}

/// <summary>
/// Desktop: Wiedergabe und Aufnahme unter Windows über MCI (winmm), sonst über externe Programme
/// (paplay/aplay/ffplay/afplay bzw. arecord/sox/ffmpeg).
/// </summary>
public class DesktopAudio : IAudioDevice
{
    Process? _player;
    Process? _recorder;
    string? _recordFile;

    static string TempFile(string name) => Path.Combine(Path.GetTempPath(), $"tupfer-{Environment.ProcessId}-{name}");

    /// <summary>Zählt die Wiedergaben, damit eine beendete nicht mehr auf ihr Ende wartet.</summary>
    int _playId;

    public async Task PlayAsync(byte[] data, string extension)
    {
        StopPlayback();
        int id = _playId;
        // MCI kennt kein Ogg Vorbis: vorher in WAV umwandeln
        if (OperatingSystem.IsWindows() && extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase))
        {
            data = await Task.Run(() => Audio.OggToWav(data));
            extension = ".wav";
        }
        var file = TempFile("play" + extension.ToLowerInvariant());
        File.WriteAllBytes(file, data);
        if (OperatingSystem.IsWindows())
        {
            Mci($"open \"{file}\" alias tupferplay");
            Mci("play tupferplay");
            while (id == _playId && MciStatus("status tupferplay mode") is "playing" or "paused")
                await Task.Delay(100);
            return;
        }
        bool wav = extension.Equals(".wav", StringComparison.OrdinalIgnoreCase);
        var players = new List<string[]>();
        if (OperatingSystem.IsMacOS())
            players.Add(["afplay", file]);
        if (wav)
            players.AddRange([["paplay", file], ["aplay", "-q", file]]);
        players.Add(["ffplay", "-nodisp", "-autoexit", "-loglevel", "quiet", file]);
        if (!wav)
            players.Add(["paplay", file]);
        var player = _player = StartFirst(players)
            ?? throw new InvalidOperationException(Loc.T("Kein Programm zum Abspielen gefunden (paplay, aplay, ffplay oder afplay)."));
        await player.WaitForExitAsync();
    }

    public void StopPlayback()
    {
        _playId++;
        if (OperatingSystem.IsWindows())
        {
            Mci("close tupferplay", throwOnError: false);
            return;
        }
        try
        {
            if (_player is { HasExited: false })
                _player.Kill();
        }
        catch (InvalidOperationException)
        {
        }
        _player = null;
    }

    public void SetPlaybackPaused(bool paused)
    {
        if (OperatingSystem.IsWindows())
        {
            Mci(paused ? "pause tupferplay" : "resume tupferplay", throwOnError: false);
            return;
        }
        // Das Abspielprogramm anhalten bzw. weiterlaufen lassen
        try
        {
            if (_player is { HasExited: false } player)
                using (Process.Start("kill", [paused ? "-STOP" : "-CONT", player.Id.ToString()])) { }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
        }
    }

    public Task StartRecordingAsync()
    {
        _recordFile = TempFile("aufnahme.wav");
        if (File.Exists(_recordFile))
            File.Delete(_recordFile);
        if (OperatingSystem.IsWindows())
        {
            // Ein von einer abgebrochenen Aufnahme offenes Gerät würde jede weitere Aufnahme verhindern
            Mci("close tupferrec", throwOnError: false);
            try
            {
                Mci("open new type waveaudio alias tupferrec");
                Mci($"set tupferrec bitspersample 16 channels 1 samplespersec {Audio.SampleRate} alignment 2 bytespersec {Audio.SampleRate * 2}");
                Mci("record tupferrec");
            }
            catch
            {
                Mci("close tupferrec", throwOnError: false);
                _recordFile = null;
                throw;
            }
            return Task.CompletedTask;
        }
        string rate = Audio.SampleRate.ToString();
        var recorders = new List<string[]>
        {
            new[] { "arecord", "-q", "-f", "S16_LE", "-r", rate, "-c", "1", _recordFile },
            new[] { "rec", "-q", "-c", "1", "-r", rate, "-b", "16", _recordFile },
        };
        if (OperatingSystem.IsMacOS())
            recorders.Add(["ffmpeg", "-loglevel", "quiet", "-f", "avfoundation", "-i", ":0", "-ac", "1", "-ar", rate, _recordFile]);
        else
            recorders.Add(["ffmpeg", "-loglevel", "quiet", "-f", "pulse", "-i", "default", "-ac", "1", "-ar", rate, _recordFile]);
        _recorder = StartFirst(recorders)
            ?? throw new InvalidOperationException(Loc.T("Kein Aufnahmeprogramm gefunden (arecord, sox oder ffmpeg)."));
        return Task.CompletedTask;
    }

    public async Task<byte[]> StopRecordingAsync()
    {
        var file = _recordFile ?? throw new InvalidOperationException(Loc.T("Es läuft keine Aufnahme."));
        _recordFile = null;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                Mci("stop tupferrec");
                Mci($"save tupferrec \"{file}\"");
            }
            finally
            {
                Mci("close tupferrec", throwOnError: false);
            }
        }
        else if (_recorder is { } recorder)
        {
            _recorder = null;
            // Mit SIGINT beenden die Programme die Datei sauber; notfalls hart abbrechen
            try
            {
                using (var kill = Process.Start("kill", ["-INT", recorder.Id.ToString()]))
                    await kill.WaitForExitAsync();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await recorder.WaitForExitAsync(timeout.Token);
            }
            catch (Exception ex) when (ex is Win32Exception or OperationCanceledException or InvalidOperationException)
            {
                if (!recorder.HasExited)
                    recorder.Kill();
            }
        }
        if (!File.Exists(file))
            throw new InvalidOperationException(Loc.T("Die Aufnahme ist leer – ist ein Mikrofon angeschlossen?"));
        var wav = Audio.FixWavLengths(await File.ReadAllBytesAsync(file));
        File.Delete(file);
        return wav;
    }

    /// <summary>Startet das erste vorhandene Programm (Name und Argumente).</summary>
    static Process? StartFirst(IEnumerable<string[]> commands)
    {
        foreach (var command in commands)
        {
            var psi = new ProcessStartInfo(command[0])
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var arg in command.Skip(1))
                psi.ArgumentList.Add(arg);
            try
            {
                var p = Process.Start(psi);
                if (p == null)
                    continue;
                p.StandardOutput.ReadToEndAsync();
                p.StandardError.ReadToEndAsync();
                return p;
            }
            catch (Win32Exception)
            {
                // Programm nicht installiert: nächstes versuchen
            }
        }
        return null;
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    static extern int mciSendString(string command, StringBuilder? returnValue, int returnLength, IntPtr callback);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    static extern bool mciGetErrorString(int error, StringBuilder text, int length);

    /// <summary>Abfrage über MCI, z. B. „status … mode“; bei Fehlern leer.</summary>
    static string MciStatus(string command)
    {
        var result = new StringBuilder(64);
        return mciSendString(command, result, result.Capacity, IntPtr.Zero) == 0 ? result.ToString() : "";
    }

    static void Mci(string command, bool throwOnError = true)
    {
        int error = mciSendString(command, null, 0, IntPtr.Zero);
        if (error == 0 || !throwOnError)
            return;
        var text = new StringBuilder(256);
        mciGetErrorString(error, text, text.Capacity);
        throw new InvalidOperationException(Loc.F($"Audio (MCI): {text}"));
    }
}
