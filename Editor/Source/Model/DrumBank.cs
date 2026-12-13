using System.Buffers.Binary;

namespace Gp200.Replica;

internal sealed record DrumHit(int Tick, int Voice, int Value);
internal readonly record struct DrumMeter(int Beats, int Unit)
{
    internal const int MaxBars = 16;
    internal int BeatTicks => Unit == 8 ? 60 : 120;
    internal int BarTicks => BeatTicks * Beats;
    internal bool Accepts(int ticks) => Beats is >= 1 and <= 12 && Unit is 4 or 8 &&
        ticks > 0 && ticks <= MaxBars * BarTicks && ticks % BarTicks == 0;
    // Same mapping as SyncGrid.bar_ticks. Position numbers here are zero-based.
    internal static DrumMeter Factory(int slot) => slot switch
    {
        >= 90 and <= 96 => new(slot - 89, 4),
        97 => new(6, 8), 98 => new(7, 8), 99 => new(9, 8),
        29 => new(5, 4),
        43 or 61 or 79 or 82 or 83 or 86 => new(3, 4),
        _ => new(4, 4)
    };
    public override string ToString() => $"{Beats}/{Unit}";
}

internal sealed record DrumPattern(int Duration, List<DrumHit> Hits, DrumMeter? Meter = null)
{
    internal bool ValidLength(int original) => Meter?.Accepts(Duration) ?? (Duration == original);
    internal DrumPattern Resize(DrumMeter meter, int bars, int slot, int original)
    {
        int ticks = checked(meter.BarTicks * bars);
        if (!meter.Accepts(ticks)) throw new InvalidDataException("Invalid drum length.");
        return new(ticks, Hits.Where(h => h.Tick < ticks).ToList(),
            ticks == original && meter == DrumMeter.Factory(slot) ? null : meter);
    }
}

internal static class DrumBank
{
    internal static readonly int[] Voices = [0, 1, 2, 3, 4, 5, 6, 8, 9];
    const int Count = 100;
    const int Header = (Count + 1) * 4;
    internal static DrumPattern[] Load(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length < Header || file.Length > 4_000_000) throw Invalid();
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        int Offset(int index) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(index * 4));
        if (Offset(0) != Count || Offset(1) != Header) throw Invalid();
        var patterns = new DrumPattern[Count];
        for (int i = 0; i < Count; i++)
        {
            int start = Offset(i + 1), end = i + 1 == Count ? bytes.Length : Offset(i + 2);
            if (end <= start || end > bytes.Length || (end & 1) != 0) throw Invalid();
            patterns[i] = DecodePattern(bytes.AsSpan(start, end-start));
        }
        return patterns;
    }

    static InvalidDataException Invalid() => new("Invalid GP-200 drum bank.");

    internal static DrumPattern DecodePattern(ReadOnlySpan<byte> bytes)
    {
        // Retimed slots alone carry a meter word after the native end marker.
        DrumMeter? meter = null;
        if (bytes.Length >= 6 && bytes[^1] == 0xda && (bytes[^2] & 0xe0) == 0)
        {
            meter = new DrumMeter(bytes[^2] & 15, (bytes[^2] & 16) != 0 ? 8 : 4);
            bytes = bytes[..^2];
        }
        if (bytes.Length < 4 || (bytes.Length & 1) != 0 ||
            BinaryPrimitives.ReadUInt16LittleEndian(bytes[^2..]) != ushort.MaxValue) throw Invalid();
        var hits = new List<DrumHit>();
        int tick = 0;
        for (int pos = 0; pos < bytes.Length - 2; pos += 2)
        {
            int word = BinaryPrimitives.ReadUInt16LittleEndian(bytes[pos..]);
            if (word < 32768)
            {
                tick += word;
                if (word == 0 || tick > 32767) throw Invalid();
                continue;
            }
            int voice = (word >> 8) & 127, value = word & 255;
            if (!Voices.Contains(voice) || value > 127) throw Invalid();
            hits.Add(new(tick, voice, value));
        }
        if (tick == 0 || (hits.Count > 0 && hits[^1].Tick >= tick)) throw Invalid();
        if (meter.HasValue && !meter.Value.Accepts(tick)) throw Invalid();
        return new(tick, hits, meter);
    }

    internal static byte[] EncodePattern(DrumPattern pattern)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        int previous = 0;
        if (pattern.Duration is < 1 or > 32767) throw Invalid();
        foreach (var hit in pattern.Hits.OrderBy(h => h.Tick))
        {
            if (hit.Tick < 0 || hit.Tick >= pattern.Duration || !Voices.Contains(hit.Voice) || hit.Value is < 0 or > 127) throw Invalid();
            if (hit.Tick > previous) writer.Write((ushort)(hit.Tick - previous));
            writer.Write((ushort)(0x8000 | hit.Voice << 8 | hit.Value));
            previous = hit.Tick;
        }
        writer.Write((ushort)(pattern.Duration - previous));
        writer.Write(ushort.MaxValue);
        if (pattern.Meter is DrumMeter meter)
        {
            if (!meter.Accepts(pattern.Duration)) throw Invalid();
            writer.Write((ushort)(0xda00 | (meter.Unit == 8 ? 16 : 0) | meter.Beats));
        }
        return stream.ToArray();
    }

    internal static byte[] Encode(DrumPattern[] patterns)
    {
        if (patterns.Length != Count) throw Invalid();
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Count);
        stream.SetLength(Header);
        stream.Position = Header;
        for (int i = 0; i < Count; i++)
        {
            long start = stream.Position;
            stream.Position = 4 * (i + 1);
            writer.Write((int)start);
            stream.Position = start;
            writer.Write(EncodePattern(patterns[i]));
        }
        if (stream.Length > 4_000_000) throw Invalid();
        return stream.ToArray();
    }

    internal static void Save(string path, DrumPattern[] patterns)
    {
        var bytes = Encode(patterns);
        var temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Guid.NewGuid() + ".tmp");
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
