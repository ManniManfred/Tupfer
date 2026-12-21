using System.Text;
using Concentus;

namespace Tupfer.Designer.Services;

/// <summary>
/// Liest Ogg-Opus-Dateien (RFC 7845), wie sie z. B. WhatsApp für Sprachnachrichten verwendet.
/// Der Stift kann Opus nicht abspielen; die Samples werden deshalb als Ogg Vorbis neu kodiert.
/// </summary>
public static class OpusReader
{
    /// <summary>Opus dekodiert immer mit 48 kHz.</summary>
    public const int SampleRate = 48000;

    /// <summary>Ob die Daten eine Ogg-Datei mit Opus-Audio sind (Kopfpaket „OpusHead“ auf der ersten Seite).</summary>
    public static bool IsOpus(byte[] data)
    {
        if (data.Length < 36 || Encoding.ASCII.GetString(data, 0, 4) != "OggS")
            return false;
        int start = 27 + data[26];
        return start + 8 <= data.Length && Encoding.ASCII.GetString(data, start, 8) == "OpusHead";
    }

    /// <summary>
    /// Dekodiert die Datei zu Samples (-1 … 1, Kanäle verschränkt) mit 48 kHz.
    /// Nicht lesbare Daten ergeben eine InvalidDataException.
    /// </summary>
    public static float[] Decode(byte[] data, out int channels)
    {
        using var packets = Packets(data).GetEnumerator();
        if (!packets.MoveNext() || packets.Current.Packet.Length < 19
            || Encoding.ASCII.GetString(packets.Current.Packet, 0, 8) != "OpusHead")
            throw new InvalidDataException(Loc.T("Kein Opus-Kopf gefunden."));
        var head = packets.Current.Packet;
        channels = head[9];
        int preSkip = BitConverter.ToUInt16(head, 10);
        float gain = MathF.Pow(10, BitConverter.ToInt16(head, 16) / (20f * 256));
        if (channels is < 1 or > 2 || head[18] != 0)
            throw new InvalidDataException(Loc.T("Opus mit mehr als zwei Kanälen wird nicht unterstützt."));
        // Zweites Paket: Kommentare („OpusTags“)
        if (!packets.MoveNext())
            return [];

        var decoder = OpusCodecFactory.CreateDecoder(SampleRate, channels);
        var buffer = new short[5760 * channels];
        var samples = new List<float>();
        long lastGranule = -1;
        while (packets.MoveNext())
        {
            var (packet, granule) = packets.Current;
            if (granule >= 0)
                lastGranule = granule;
            if (packet.Length == 0)
                continue;
            // Jeden Rahmen einzeln dekodieren: WhatsApp schreibt in Pakete mit mehreren Rahmen leere Rahmen
            // (Sprechpause), an denen Concentus scheitert. libopus überbrückt sie wie verlorene Pakete; das hier
            // ebenso tun, sonst bleibt der Decoder danach noch kurz stumm.
            foreach (var frame in Frames(packet))
            {
                int n = frame.Length > 1
                    ? decoder.Decode(frame, buffer, 5760)
                    : decoder.Decode(ReadOnlySpan<byte>.Empty, buffer, FrameSamples(frame[0]));
                for (int i = 0; i < n * channels; i++)
                    samples.Add(buffer[i] / 32768f * gain);
            }
        }
        // Granulposition der letzten Seite = Ende des Audios (in 48-kHz-Samples, einschließlich Vorlauf)
        long total = samples.Count / channels;
        long end = lastGranule >= 0 ? Math.Min(total, lastGranule) : total;
        long start = Math.Min(preSkip, end);
        return samples.GetRange((int)(start * channels), (int)((end - start) * channels)).ToArray();
    }

    /// <summary>Samples (48 kHz) eines Rahmens laut Konfiguration im TOC-Byte (RFC 6716, Abschnitt 3.1).</summary>
    static int FrameSamples(byte toc)
    {
        int config = toc >> 3;
        int tenths = config switch
        {
            < 12 => (config & 3) switch { 0 => 100, 1 => 200, 2 => 400, _ => 600 },  // SILK: 10, 20, 40, 60 ms
            < 16 => (config & 1) == 0 ? 100 : 200,                                  // Hybrid: 10, 20 ms
            _ => (config & 3) switch { 0 => 25, 1 => 50, 2 => 100, _ => 200 },      // CELT: 2,5 … 20 ms
        };
        return SampleRate * tenths / 10000;
    }

    /// <summary>
    /// Zerlegt ein Opus-Paket in einzelne Pakete mit je einem Rahmen (RFC 6716, Abschnitt 3.2):
    /// gleiches TOC-Byte, aber Rahmenzahl-Kennung 0.
    /// </summary>
    static List<byte[]> Frames(byte[] packet)
    {
        byte toc = packet[0];
        byte single = (byte)(toc & ~3);
        int pos = 1;

        int Length()
        {
            if (pos >= packet.Length)
                throw new InvalidDataException(Loc.T("Opus-Paket beschädigt."));
            int b = packet[pos++];
            if (b < 252)
                return b;
            if (pos >= packet.Length)
                throw new InvalidDataException(Loc.T("Opus-Paket beschädigt."));
            return b + 4 * packet[pos++];
        }

        var lengths = new List<int>();
        int end = packet.Length;
        switch (toc & 3)
        {
            case 0:
                return [packet];
            case 1:
                lengths.Add((end - pos) / 2);
                lengths.Add((end - pos) / 2);
                break;
            case 2:
                lengths.Add(Length());
                lengths.Add(end - pos - lengths[0]);
                break;
            default:
                if (pos >= end)
                    throw new InvalidDataException(Loc.T("Opus-Paket beschädigt."));
                byte info = packet[pos++];
                int count = info & 63;
                if ((info & 64) != 0)
                {
                    // Auffüllbytes am Ende: 255 heißt 254 und es folgt ein weiteres Längenbyte
                    int padding = 0, b;
                    do
                    {
                        if (pos >= end)
                            throw new InvalidDataException(Loc.T("Opus-Paket beschädigt."));
                        b = packet[pos++];
                        padding += b == 255 ? 254 : b;
                    } while (b == 255);
                    end -= padding;
                }
                if ((info & 128) != 0)
                {
                    for (int i = 0; i < count - 1; i++)
                        lengths.Add(Length());
                    lengths.Add(end - pos - lengths.Sum());
                }
                else
                    for (int i = 0; i < count; i++)
                        lengths.Add(count == 0 ? 0 : (end - pos) / count);
                break;
        }
        var frames = new List<byte[]>();
        foreach (int length in lengths)
        {
            if (length < 0 || pos + length > end)
                throw new InvalidDataException(Loc.T("Opus-Paket beschädigt."));
            frames.Add([single, .. packet.AsSpan(pos, length)]);
            pos += length;
        }
        return frames;
    }

    /// <summary>Pakete des ersten logischen Datenstroms; Granulposition der Seite beim letzten auf ihr endenden Paket, sonst -1.</summary>
    static IEnumerable<(byte[] Packet, long Granule)> Packets(byte[] data)
    {
        var current = new MemoryStream();
        int? serial = null;
        int pos = 0;
        while (pos + 27 <= data.Length)
        {
            if (Encoding.ASCII.GetString(data, pos, 4) != "OggS")
                throw new InvalidDataException(Loc.T("Ogg-Seite beschädigt."));
            long granule = BitConverter.ToInt64(data, pos + 6);
            int pageSerial = BitConverter.ToInt32(data, pos + 14);
            int segments = data[pos + 26];
            int body = pos + 27 + segments;
            if (body > data.Length)
                throw new InvalidDataException(Loc.T("Ogg-Seite unvollständig."));
            serial ??= pageSerial;
            int offset = body;
            // Index des letzten Segments, mit dem auf dieser Seite ein Paket endet
            int lastEnd = -1;
            for (int i = 0; i < segments; i++)
                if (data[pos + 27 + i] < 255)
                    lastEnd = i;
            for (int i = 0; i < segments; i++)
            {
                int length = data[pos + 27 + i];
                if (offset + length > data.Length)
                    throw new InvalidDataException(Loc.T("Ogg-Seite unvollständig."));
                if (pageSerial == serial)
                    current.Write(data, offset, length);
                offset += length;
                if (length < 255 && pageSerial == serial)
                {
                    yield return (current.ToArray(), i == lastEnd ? granule : -1);
                    current.SetLength(0);
                }
            }
            pos = offset;
        }
    }
}
