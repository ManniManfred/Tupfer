using Tupfer.Designer.Gme;
using Tupfer.Designer.Model;
using Tupfer.Designer.Services;
using Tupfer.Designer.ViewModels;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Eigene Aufnahmen statt Sprachausgabe.</summary>
public class RecordingTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), $"aufnahmen-{Guid.NewGuid():N}");

    public RecordingTests() => Directory.CreateDirectory(Path.Combine(_dir, "aufnahmen"));

    public void Dispose() => Directory.Delete(_dir, true);

    static ProjectFile Project(params SpeakEntry[] speak)
    {
        var p = new ProjectFile { ProductId = 950 };
        p.Scripts.Add(new ScriptEntry { Name = "feld", Lines = ["P(hallo)"] });
        p.Speak.AddRange(speak);
        return p;
    }

    static byte[] Tone(short level) => Audio.Wav(Enumerable.Repeat(level, 2000).ToArray());

    [Fact]
    public void AufnahmeErsetztSprachausgabe()
    {
        File.WriteAllBytes(Path.Combine(_dir, "aufnahmen", "hallo.wav"), Tone(1000));
        File.WriteAllBytes(Path.Combine(_dir, "hallo.wav"), Tone(1000));
        var date = new DateTime(2026, 1, 1);
        byte[] NoSpeech(string lang, string text) => throw new InvalidOperationException("Sprachausgabe darf nicht laufen");

        var recorded = GmeBuilder.Build(Project(new SpeakEntry { Name = "hallo", Text = "Hallo", Recording = "aufnahmen/hallo.wav" }),
            _dir, NoSpeech, date);
        // Gleiches Ergebnis wie mit einer Audiodatei im Medienverzeichnis ohne Text
        var mediaFile = GmeBuilder.Build(Project(), _dir, NoSpeech, date);
        Assert.Equal(mediaFile, recorded);
    }

    [Fact]
    public void FehlendeAufnahme()
    {
        var project = Project(new SpeakEntry { Name = "hallo", Text = "Hallo", Recording = "aufnahmen/fehlt.wav" });
        var ex = Assert.Throws<GmeBuildException>(() => GmeBuilder.Build(project, _dir, (_, _) => Tone(1)));
        Assert.Contains("fehlt", ex.Message);
    }

    [Fact]
    public void YamlOhneAufgenommeneTexte()
    {
        var yaml = Path.Combine(_dir, "test.yaml");
        TttoolYaml.Export(Project(
            new SpeakEntry { Name = "hallo", Text = "Hallo", Recording = "aufnahmen/hallo.wav" },
            new SpeakEntry { Name = "tschuess", Text = "Tschüss" }), yaml);
        var text = File.ReadAllText(yaml);
        Assert.Contains("'tschuess': 'Tschüss'", text);
        Assert.DoesNotContain("'hallo': 'Hallo'", text);
    }

    [Fact]
    public void AufnahmeRelativSpeichern()
    {
        var vm = new ProjectViewModel(_ => { });
        vm.Speak.Add(new SpeakViewModel { Name = "hallo", Text = "Hallo", Recording = Path.Combine(_dir, "aufnahmen", "hallo.wav") });
        var file = vm.ToFile(_dir);
        Assert.Equal("aufnahmen/hallo.wav", file.Speak[0].Recording);

        var loaded = ProjectViewModel.FromFile(file, _dir, _ => { });
        Assert.Equal(Path.Combine(_dir, "aufnahmen", "hallo.wav"), loaded.Speak[0].Recording);
        Assert.True(loaded.Speak[0].HasRecording);
        Assert.Equal("hallo.wav", loaded.Speak[0].RecordingName);
    }

    [Fact]
    public void WavKopfReparieren()
    {
        var wav = Tone(500);
        // Wie nach einem abgebrochenen Aufnahmeprogramm: Längen ungültig
        BitConverter.TryWriteBytes(wav.AsSpan(4), int.MaxValue);
        BitConverter.TryWriteBytes(wav.AsSpan(40), 0);
        Audio.FixWavLengths(wav);
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(4000, BitConverter.ToInt32(wav, 40));
        Assert.Equal(2000.0 / Audio.SampleRate, Audio.WavSeconds(wav), 6);
        Assert.Equal(".wav", Audio.ExtensionOf(wav));
        Assert.Equal(".ogg", Audio.ExtensionOf("OggS...."u8.ToArray()));
    }

    /// <summary>Sinuston (Sprachbereich), damit der Encoder etwas zu tun hat.</summary>
    static short[] Sine(int count, int rate, double hz = 440) =>
        Enumerable.Range(0, count).Select(i => (short)(8000 * Math.Sin(2 * Math.PI * hz * i / rate))).ToArray();

    [Fact]
    public void AufnahmeAlsOggVorbis()
    {
        var wav = Audio.Wav(Sine(Audio.SampleRate * 2, Audio.SampleRate));
        var ogg = Audio.WavToOgg(wav);

        Assert.Equal(".ogg", Audio.ExtensionOf(ogg));
        Assert.Equal("OggS", System.Text.Encoding.ASCII.GetString(ogg, 0, 4));
        // Erstes Paket: Vorbis-Kennung, mono, 22050 Hz
        int header = 27 + ogg[26];
        Assert.Equal(1, ogg[header]);
        Assert.Equal("vorbis", System.Text.Encoding.ASCII.GetString(ogg, header + 1, 6));
        Assert.Equal(1, ogg[header + 11]);
        Assert.Equal(Audio.SampleRate, BitConverter.ToInt32(ogg, header + 12));
        Assert.Equal(2.0, Audio.OggSeconds(ogg), 1);
        Assert.True(ogg.Length < wav.Length / 5, $"OGG {ogg.Length} Bytes, WAV {wav.Length} Bytes");
        // Gleiche Eingabe, gleiche Datei (GME bleibt reproduzierbar)
        Assert.Equal(ogg, Audio.WavToOgg(wav));

        // Zurückgewandelt: gleiche Länge, Ton noch hörbar
        var back = Audio.OggToWav(ogg);
        Assert.Equal(2.0, Audio.WavSeconds(back), 1);
        var samples = Enumerable.Range(0, (back.Length - 44) / 2).Select(i => BitConverter.ToInt16(back, 44 + i * 2)).ToArray();
        Assert.InRange(samples.Max(s => Math.Abs((int)s)), 6000, 10000);
    }

    [Fact]
    public void OggBehaeltAnfangUndLaenge()
    {
        // Kurzer Ton nach 100 ms: nach Hin- und Rückweg an gleicher Stelle, Länge auf das Sample gleich
        // (der Encoder verbraucht sonst den ersten halben Block)
        int rate = Audio.SampleRate, start = rate / 10;
        var samples = new short[rate];
        for (int i = start; i < start + 220; i++)
            samples[i] = (short)(20000 * Math.Sin(2 * Math.PI * 1000 * (i - start) / rate));
        var back = Audio.OggToWav(Audio.WavToOgg(Audio.Wav(samples)));
        var decoded = Enumerable.Range(0, (back.Length - 44) / 2).Select(i => BitConverter.ToInt16(back, 44 + i * 2)).ToArray();
        Assert.Equal(samples.Length, decoded.Length);
        // Einsatz des Tons (erster deutlich lauter Wert); ohne Ausgleich läge er 512 Samples zu früh
        int onset = Array.FindIndex(samples, v => Math.Abs((int)v) > 10000);
        int decodedOnset = Array.FindIndex(decoded, v => Math.Abs((int)v) > 10000);
        Assert.InRange(decodedOnset - onset, -5, 5);
    }

    [Fact]
    public void AndereAbtastrateUndStereo()
    {
        // 44,1 kHz Stereo, 1,5 s → mono 22050 Hz
        var mono = Sine(66150, 44100);
        var stereo = Audio.Wav(mono.SelectMany(s => new[] { s, s }).ToArray(), 44100);
        BitConverter.TryWriteBytes(stereo.AsSpan(22), (short)2);
        BitConverter.TryWriteBytes(stereo.AsSpan(28), 44100 * 4);
        BitConverter.TryWriteBytes(stereo.AsSpan(32), (short)4);
        var ogg = Audio.WavToOgg(stereo);
        int header = 27 + ogg[26];
        Assert.Equal(1, ogg[header + 11]);
        Assert.Equal(Audio.SampleRate, BitConverter.ToInt32(ogg, header + 12));
        Assert.Equal(1.5, Audio.OggSeconds(ogg), 1);

        Assert.Throws<InvalidDataException>(() => Audio.WavToOgg("keine WAV-Datei"u8.ToArray()));
    }

    [Fact]
    public void OggAufnahmeInGme()
    {
        var ogg = Audio.WavToOgg(Audio.Wav(Sine(Audio.SampleRate, Audio.SampleRate)));
        File.WriteAllBytes(Path.Combine(_dir, "aufnahmen", "hallo.ogg"), ogg);
        byte[] NoSpeech(string lang, string text) => throw new InvalidOperationException("Sprachausgabe darf nicht laufen");
        var gme = GmeBuilder.Build(Project(new SpeakEntry { Name = "hallo", Text = "Hallo", Recording = "aufnahmen/hallo.ogg" }),
            _dir, NoSpeech, new DateTime(2026, 1, 1));
        // Unverändert eingebettet (GME-Medien sind mit einer festen Maske verschlüsselt, daher nur die Länge)
        Assert.True(gme.Length > ogg.Length);
    }

    [Fact]
    public void SchneidenUndLautstaerke()
    {
        var samples = Enumerable.Repeat(0.1f, 2000).ToArray();
        var cut = Audio.Cut(samples, 500, 1500, 2);
        Assert.Equal(1000, cut.Length);
        Assert.Equal(0.2f, cut[500], 0.0001f);
        // An den Schnittkanten wird kurz ein- und ausgeblendet
        Assert.Equal(0, cut[0]);
        Assert.True(cut[^1] < 0.01f);
        // Nicht geschnittene Kanten bleiben, zu laute Werte werden begrenzt
        var loud = Audio.Cut(samples, 0, 2000, 20);
        Assert.InRange(loud[0], 0.99f, 1f);
        Assert.InRange(loud[^1], 0.99f, 1f);
        Assert.Equal(0.1f, Audio.Peak(samples));
    }

    [Fact]
    public void AusDerMitteHerausschneiden()
    {
        var samples = Enumerable.Range(0, 3000).Select(i => i < 1000 || i >= 2000 ? 0.1f : 0.5f).ToArray();
        var spliced = Audio.Splice(samples, [(0, 1000), (2000, 3000)], 1);
        Assert.Equal(2000, spliced.Length);
        // Die laute Mitte ist weg, an der Naht wird aus- und eingeblendet
        Assert.True(Audio.Peak(spliced) <= 0.1f);
        Assert.True(spliced[999] < 0.01f);
        Assert.True(spliced[1000] < 0.01f);
        Assert.Equal(0.1f, spliced[0]);
        Assert.Equal(0.1f, spliced[^1]);
    }

    /// <summary>
    /// Erzeugt eine Ogg-Opus-Datei (wie WhatsApp-Sprachnachrichten) mit einem Ton von 1 s Länge; mit
    /// <paramref name="pause"/> folgt ein Paket aus drei leeren Rahmen (Sprechpause, 60 ms) wie bei WhatsApp.
    /// </summary>
    static byte[] OpusFile(int seconds = 1, bool pause = false)
    {
        const int preSkip = 312, frame = 960;
        var encoder = Concentus.OpusCodecFactory.CreateEncoder(48000, 1, Concentus.Enums.OpusApplication.OPUS_APPLICATION_VOIP);
        var output = new MemoryStream();
        int sequence = 0;
        void Page(byte[] packet, long granule, byte type)
        {
            var lacing = new List<byte>();
            int rest = packet.Length;
            for (; rest >= 255; rest -= 255)
                lacing.Add(255);
            lacing.Add((byte)rest);
            var header = new byte[27];
            "OggS"u8.CopyTo(header);
            header[5] = type;
            BitConverter.TryWriteBytes(header.AsSpan(6), granule);
            BitConverter.TryWriteBytes(header.AsSpan(14), 1234);
            BitConverter.TryWriteBytes(header.AsSpan(18), sequence++);
            header[26] = (byte)lacing.Count;
            output.Write(header);
            output.Write(lacing.ToArray());
            output.Write(packet);
        }
        var head = new byte[19];
        "OpusHead"u8.CopyTo(head);
        head[8] = 1;
        head[9] = 1;
        BitConverter.TryWriteBytes(head.AsSpan(10), (ushort)preSkip);
        BitConverter.TryWriteBytes(head.AsSpan(12), 16000);
        Page(head, 0, 2);
        Page([.. "OpusTags"u8, 0, 0, 0, 0, 0, 0, 0, 0], 0, 0);
        int total = 48000 * seconds;
        var pcm = new short[total + preSkip + frame];
        for (int i = 0; i < total; i++)
            pcm[preSkip + i] = (short)(8000 * Math.Sin(2 * Math.PI * 440 * i / 48000));
        var packet = new byte[4000];
        for (int pos = 0; pos < total + preSkip; pos += frame)
        {
            int n = encoder.Encode(pcm.AsSpan(pos, frame), frame, packet, packet.Length);
            long end = Math.Min(pos + frame, total + preSkip);
            if (pause && end == total + preSkip)
            {
                Page(packet[..n], end, 0);
                // Gleiche Konfiguration (20 ms), Rahmenzahl-Kennung 3, konstante Bitrate, 3 Rahmen ohne Daten
                Page([(byte)(packet[0] | 3), 3], end + 3 * frame, 4);
                break;
            }
            Page(packet[..n], end, (byte)(end == total + preSkip ? 4 : 0));
        }
        return output.ToArray();
    }

    [Fact]
    public void OpusLesen()
    {
        var opus = OpusFile();
        Assert.True(OpusReader.IsOpus(opus));
        Assert.Equal(1.0, Audio.OggSeconds(opus), 3);
        var samples = Audio.DecodeMono(opus);
        Assert.InRange(samples.Length, Audio.SampleRate - 2, Audio.SampleRate + 2);
        Assert.InRange(Audio.Peak(samples), 0.2f, 0.3f);

        // Der Stift kann Opus nicht abspielen: als Ogg Vorbis
        var vorbis = Audio.OpusToVorbis(opus);
        Assert.False(OpusReader.IsOpus(vorbis));
        Assert.Equal(1.0, Audio.OggSeconds(vorbis), 1);
        Assert.Same(vorbis, Audio.OpusToVorbis(vorbis));

        var wav = Audio.OggToWav(opus);
        Assert.Equal(48000, BitConverter.ToInt32(wav, 24));
        Assert.Equal(1.0, Audio.WavSeconds(wav), 2);

        // Leere Rahmen (Sprechpause) werden überbrückt statt den Decoder scheitern zu lassen
        var withPause = OpusReader.Decode(OpusFile(pause: true), out int channels);
        Assert.Equal(1, channels);
        Assert.Equal(48000 + 3 * 960, withPause.Length);
        Assert.InRange(Audio.Peak(withPause.AsSpan(48000 + 960)), 0f, 0.05f);
    }

    [Fact]
    public void OpusAufnahmeWirdBeimOeffnenUmgewandelt()
    {
        // Eine Opus-Aufnahme, die schon im Projekt liegt, wird beim Öffnen zu Ogg Vorbis
        var recording = Path.Combine(_dir, "aufnahmen", "willkommen.ogg");
        File.WriteAllBytes(recording, OpusFile());
        var project = new ProjectFile { ProductId = 950 };
        project.Speak.Add(new SpeakEntry { Name = "willkommen", Recording = "aufnahmen/willkommen.ogg" });
        var path = Path.Combine(_dir, "buch" + ProjectStore.LegacyExtension);
        ProjectStore.Save(project, path);

        var vm = new MainWindowViewModel();
        vm.Load(path);
        var data = File.ReadAllBytes(recording);
        Assert.False(OpusReader.IsOpus(data));
        Assert.Equal(".ogg", Audio.ExtensionOf(data));
        Assert.Equal(1.0, Audio.OggSeconds(data), 1);
        Assert.Contains("in Ogg Vorbis umgewandelt", vm.LogText);
    }

    [Fact]
    public void AufnahmeLesen()
    {
        var tone = Sine(Audio.SampleRate, 44100);
        var fromWav = Audio.DecodeMono(Audio.Wav(tone, 44100));
        Assert.InRange(fromWav.Length, Audio.SampleRate / 2 - 2, Audio.SampleRate / 2 + 2);
        var fromOgg = Audio.DecodeMono(Audio.SamplesToOgg(fromWav));
        Assert.Equal(fromWav.Length, fromOgg.Length);
        Assert.InRange(Audio.Peak(fromOgg), 0.2f, 0.3f);
        Assert.Throws<InvalidDataException>(() => Audio.DecodeMono("ID3 keine Aufnahme"u8.ToArray()));
        Assert.Throws<InvalidDataException>(() => Audio.DecodeMono("OggS kaputt"u8.ToArray()));
    }

    [Fact]
    public void SprachpegelOhnePausen()
    {
        // 0,5 s Ton (Sprachpegel 0,2) und 1 s Stille: Die Pause zählt nicht mit
        var tone = Enumerable.Range(0, Audio.SampleRate / 2).Select(i => (float)(0.2 * Math.Sqrt(2) * Math.Sin(i * 0.2))).ToArray();
        var withPause = tone.Concat(new float[Audio.SampleRate]).ToArray();
        Assert.Equal(0.2, Audio.SpeechLevel(tone), 0.005);
        Assert.Equal(0.2, Audio.SpeechLevel(withPause), 0.005);
        Assert.Equal(0, Audio.SpeechLevel(new float[1000]));
        Assert.Equal(Audio.TargetSpeechLevel / 0.2, Audio.LevelGain(withPause), 0.03);
        Assert.Equal(1, Audio.LevelGain(new float[1000]));
        // Leiser gemacht ergibt sich derselbe Pegel (leise Stellen fallen nicht aus der Messung)
        var speech = Enumerable.Range(0, Audio.SampleRate).Select(i => (float)((i < 11000 ? 0.6 : 0.02) * Math.Sin(i * 0.2))).ToArray();
        Assert.Equal(Audio.SpeechLevel(speech) * 0.1, Audio.SpeechLevel(speech.Select(v => v * 0.1f).ToArray()), 0.0001);

        // Einzelne laute Spitzen dürfen weich begrenzt werden, viele nicht: Dann wird weniger verstärkt
        var quiet = Enumerable.Range(0, 10000).Select(i => (float)(0.01 * Math.Sin(i * 0.2))).ToArray();
        quiet[5000] = 0.5f;
        Assert.InRange(Audio.LevelGain(quiet), 8.5, 12);
        var spiky = quiet.Select((v, i) => i % 100 == 0 ? 0.5f : v).ToArray();
        Assert.InRange(Audio.LevelGain(spiky), 1, 2);

        var limited = Audio.Limit([0.5f, 0.95f, -3f, 10f]);
        Assert.Equal(0.5f, limited[0]);
        Assert.InRange(limited[1], 0.9f, 0.95f);
        Assert.InRange(limited[2], -1f, -0.99f);
        Assert.True(limited[3] <= 1f);
    }
}
