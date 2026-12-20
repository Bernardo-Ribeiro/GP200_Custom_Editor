namespace Gp200.Replica;

internal sealed partial class DrumLive
{
    const int Count = 100, Pair = 2 * Capacity;
    const byte Info = 2, ReadPair = 3, Begin = 4, Chunk = 5, Commit = 6;
    byte[]? stored;
    internal bool SupportsBank => (session.Capabilities & (uint)Mx42Capability.DrumBank) != 0;
    internal bool HasBank => stored != null;
    internal bool Differs(int slot, byte[] pattern)
    {
        if (stored == null) return true;
        var saved = stored.AsSpan(slot * Capacity, Capacity);
        return pattern.Length > Capacity || !saved[..pattern.Length].SequenceEqual(pattern)
            || saved[pattern.Length..].ContainsAnyExcept((byte)0);
    }
    static readonly string StopFirst = L("Stop drums and looper first.", "Detén primero la batería y el looper.");

    static void CheckBankReply(Mx42Reply r, bool valid)
    {
        if (r.Status == 4) throw new IOException(StopFirst);
        if (r.Status != 0 || !valid)
            throw new InvalidDataException(L("Drum bank verification failed", "Error de verificación del banco") + $" ({r.Status}).");
    }

    static async Task<Mx42Reply> BankInfo(bool afterCommit = false)
    {
        for (int i = 0; ; i++)
        {
            var r = await Mx42Integration.Request(Service, Info);
            if (afterCommit && r.Status == 4 && i < 15) { await Task.Delay(40); continue; }
            CheckBankReply(r, r.Arg0 <= 2 && r.Arg1 <= 1 && (r.Arg0 == 0) == (r.Revision == 0) && r.Payload.Length == 0);
            return r;
        }
    }

    static async Task<Mx42Reply> ProbeBank()
    {
        if (!await Mx42Integration.Probe() || !Mx42Integration.Supports(Mx42Capability.DrumBank) ||
            Mx42Integration.MaxChunk < Pair)
            throw new NotSupportedException(L("Check the USB connection, Custom profile and Drum Bank firmware.",
                "Comprueba la conexión USB, el perfil Custom y el firmware Drum Bank."));
        return await BankInfo();
    }

    static async Task<byte[]> ReadAll(Mx42Reply info, Action<string> progress)
    {
        var bytes = new byte[Count * Capacity];
        for (int i = 0; i < Count; i += 2)
        {
            var r = await Mx42Integration.Request(Service, ReadPair, info.Revision, (uint)i);
            CheckBankReply(r, r.Revision == info.Revision && r.Arg0 == i && r.Arg1 == 0 && r.Payload.Length == Pair);
            r.Payload.CopyTo(bytes, i * Capacity);
            progress(L("Reading", "Leyendo") + $" · {i + 2}/{Count}");
        }
        return bytes;
    }

    static byte[] Pack(DrumPattern[] patterns, int[] lengths)
    {
        if (patterns.Length != Count || lengths.Length != Count) throw new InvalidDataException();
        var data = new byte[Count * Capacity];
        for (int i = 0; i < Count; i++)
        {
            try
            {
                if (!patterns[i].ValidLength(lengths[i]))
                    throw new InvalidDataException(L("Unexpected loop duration.", "Duración de bucle inesperada."));
                Encode(patterns[i]).CopyTo(data, i * Capacity);
            }
            catch (InvalidDataException ex) { throw new InvalidDataException($"{i + 1:00} · {ex.Message}", ex); }
        }
        return data;
    }

    static DrumPattern[] DecodeBank(byte[] data, int[] lengths)
    {
        var result = new DrumPattern[Count];
        for (int i = 0; i < Count; i++)
        {
            var slot = data.AsSpan(i * Capacity, Capacity);
            int n = Capacity;
            while (n > 0 && slot[n - 1] == 0 && slot[n - 2] == 0) n -= 2;
            result[i] = DrumBank.DecodePattern(slot[..n]);
        }
        // The in-memory copy must reproduce the device bank byte for byte.
        if (!Pack(result, lengths).SequenceEqual(data)) throw new InvalidDataException("Drum bank round-trip failed.");
        return result;
    }

    internal async Task<DrumPattern[]> ReadBank(int[] lengths, Action<string> progress)
    {
        using var scope = session.Enter();
        await DeviceMidi.OperationGate.WaitAsync();
        try
        {
            var data = await ReadAll(await ProbeBank(), progress);
            var patterns = DecodeBank(data, lengths);
            stored = data;
            return patterns;
        }
        finally { DeviceMidi.OperationGate.Release(); }
    }

    internal async Task<bool> WriteBank(DrumPattern[] patterns, int[] lengths, Func<int,bool> confirm, Action<string> progress)
    {
        if (stored == null) throw new InvalidOperationException("No verified drum bank.");
        byte[] wanted = Pack(patterns, lengths);
        using var scope = session.Enter();
        await DeviceMidi.OperationGate.WaitAsync();
        bool committing = false;
        try
        {
            var info = await ProbeBank();
            RequireLengthSupport(patterns.Any(p => p.Meter.HasValue));
            if (info.Arg1 != 1) throw new IOException(StopFirst);
            byte[] old = await ReadAll(info, progress);
            if (old.SequenceEqual(wanted)) { stored = old; return true; }
            if (!old.SequenceEqual(stored))
                throw new IOException(L("The stored bank changed. Reopen the grid before saving.",
                    "El banco guardado ha cambiado. Vuelve a abrir el editor de ritmos antes de guardar."));
            int changed = Enumerable.Range(0, Count).Count(i =>
                !wanted.AsSpan(i * Capacity, Capacity).SequenceEqual(old.AsSpan(i * Capacity, Capacity)));
            if (!confirm(changed)) return false;
            Directory.CreateDirectory(AppPaths.Backups);
            File.WriteAllBytes(Path.Combine(AppPaths.Backups, $"drums-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bin"), old);
            var fresh = await BankInfo();
            if (fresh.Arg1 != 1) throw new IOException(StopFirst);
            if (fresh.Revision != info.Revision || fresh.Arg0 != info.Arg0)
                throw new IOException(L("Bank changed before upload.", "El banco cambió antes de la carga."));
            uint crc = Crc32.Compute(wanted), g = info.Revision;
            var begin = await Mx42Integration.Request(Service, Begin, g, crc);
            CheckBankReply(begin, begin.Revision == g && begin.Arg0 == 0 && begin.Arg1 != 0 && begin.Payload.Length == 0);
            uint token = begin.Arg1;
            for (int i = 0; i < Count; i += 2)
            {
                var chunk = await Mx42Integration.Request(Service, Chunk, g, (uint)i, token, wanted.AsSpan(i * Capacity, Pair).ToArray());
                CheckBankReply(chunk, chunk.Revision == g && chunk.Arg0 == i + 2 && chunk.Arg1 == token && chunk.Payload.Length == 0);
                progress(L("Sending", "Enviando") + $" · {i + 2}/{Count}");
            }
            progress(L("Writing bank. Keep the GP-200 on.", "Grabando banco. No apagues la GP-200."));
            committing = true;
            var ack = await Mx42Integration.Request(Service, Commit, g, Count, token);
            uint id = info.Arg0 == 1 ? 2u : 1u;
            CheckBankReply(ack, ack.Revision == g + 1 && ack.Arg0 == id && ack.Arg1 == crc && ack.Payload.Length == 0);
            var after = await BankInfo(true);
            CheckBankReply(after, after.Revision == ack.Revision && after.Arg0 == id);
            var readback = await ReadAll(after, progress);
            if (!wanted.SequenceEqual(readback)) throw new IOException("Bank readback mismatch.");
            stored = readback;
            return true;
        }
        catch (Exception ex) when (committing)
        {
            throw new IOException(L("Write unconfirmed. Reopen the grid to verify.", "Grabación sin confirmar. Vuelve a abrir el editor de ritmos para verificar.")+" "+ex.Message, ex);
        }
        finally { DeviceMidi.OperationGate.Release(); }
    }
}
