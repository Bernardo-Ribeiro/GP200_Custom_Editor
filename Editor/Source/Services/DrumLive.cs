namespace Gp200.Replica;

internal sealed record DrumSnapshot(int Slot, uint Revision, bool Playing, byte[] Bytes);

// Dedicated negotiation keeps the main editor's session and catalog intact.
internal sealed partial class DrumLive
{
    internal const byte Service = 0x44;
    const int Capacity = 400;
    readonly DeviceSession session = new();
    static string L(string en, string es) => UiText.Language == "es" ? es : en;

    internal void RequireLengthSupport(bool changed)
    {
        if (changed && (session.Capabilities & (uint)Mx42Capability.DrumLength) == 0)
            throw new NotSupportedException(L("Variable length requires Drum Length firmware.",
                "La duración variable requiere el firmware Drum Length."));
    }

    internal static byte[] Encode(DrumPattern pattern)
    {
        if (pattern.Hits.GroupBy(h => h.Tick).Any(g => g.Count() > 4))
            throw new InvalidDataException(L("Live supports up to four hits per tick.", "Live admite hasta cuatro golpes por tick."));
        var bytes = DrumBank.EncodePattern(pattern);
        if (bytes.Length > Capacity)
            throw new InvalidDataException(L("Pattern exceeds 400 bytes.", "El patrón excede 400 bytes."));
        return bytes;
    }

    static async Task<DrumSnapshot> ReadActive(int? expectedSlot)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            var r = await Mx42Integration.Request(Service, 0);
            if (r.Status == 4)
            {
                await Task.Delay(12);
                continue;
            }
            if (r.Status != 0 || r.Arg0 >= 100 || r.Arg1 > 1 || r.Revision == 0 || r.Payload.Length > Capacity)
                throw new InvalidDataException(L("Invalid Drum Live response.", "Respuesta Drum Live inválida."));
            if (expectedSlot != null && r.Arg0 != expectedSlot)
                throw new IOException(L("The active pattern changed.", "Ha cambiado el patrón activo."));
            return new((int)r.Arg0, r.Revision, r.Arg1 == 1, r.Payload);
        }
        throw new IOException(L("Drum sequencer busy. Read again.", "Secuenciador ocupado. Vuelve a leer."));
    }

    internal async Task<DrumSnapshot> Connect()
    {
        using var scope = session.Enter();
        await DeviceMidi.OperationGate.WaitAsync();
        try
        {
            if (!await Mx42Integration.Probe() || !Mx42Integration.Supports(Mx42Capability.DrumLive) ||
                Mx42Integration.MaxChunk < Capacity)
                throw new NotSupportedException(L("Select Custom and install the Drum Live firmware.",
                    "Selecciona Custom e instala el firmware Drum Live."));
            return await ReadActive(null);
        }
        finally { DeviceMidi.OperationGate.Release(); }
    }

    internal async Task<(DrumSnapshot Pattern,int Bpm)> Select(int slot)
    {
        using var scope = session.Enter();
        var settings=await DeviceSettings.ApplyAsync(DeviceSettings.SetDrum(0, slot));
        await DeviceMidi.OperationGate.WaitAsync();
        try { return (await ReadActive(slot),settings.Drum(2)); }
        finally { DeviceMidi.OperationGate.Release(); }
    }

    internal async Task<DrumSnapshot> Write(DrumSnapshot before, byte[] desired)
    {
        if (before.Bytes.SequenceEqual(desired)) return before;
        RequireLengthSupport(DrumBank.DecodePattern(desired).Meter.HasValue);
        using var scope = session.Enter();
        await DeviceMidi.OperationGate.WaitAsync();
        try
        {
            var ack = await Mx42Integration.Request(Service, 1, before.Revision, (uint)before.Slot, payload:desired);
            if (ack.Status == 4)
                throw new IOException(L("Device busy. Stop the looper before changing length.",
                    "Dispositivo ocupado. Detén el looper antes de cambiar la duración."));
            if (ack.Status != 0 || ack.Arg0 != before.Slot || ack.Revision != before.Revision ||
                ack.Arg1 != 0 || ack.Payload.Length != 0)
                throw new IOException(L("Edit rejected. Read the GP-200 again.", "Edición rechazada. Vuelve a leer la GP-200."));
            var after = await ReadActive(before.Slot);
            if (after.Revision == before.Revision || !desired.SequenceEqual(after.Bytes))
                throw new IOException(L("RAM readback differs. Read again.", "La comprobación de RAM difiere. Vuelve a leer."));
            return after;
        }
        finally { DeviceMidi.OperationGate.Release(); }
    }

    internal async Task<bool> Play(DrumSnapshot before, bool on)
    {
        using var scope = session.Enter();
        await DeviceMidi.OperationGate.WaitAsync();
        try
        {
            var current = await ReadActive(before.Slot);
            if (current.Revision != before.Revision)
                throw new IOException(L("Pattern changed. Read again.", "El patrón ha cambiado. Vuelve a leer."));
            if (current.Playing == on) return on;
            var sent = await DeviceMidi.SendSettingsAsync(DeviceSettings.SetDrumPlaying(on).Record);
            if (sent.CleanupErrors.Count != 0) throw new IOException("MIDI cleanup failed.");
            var after = await ReadActive(before.Slot);
            if (after.Revision != before.Revision || after.Playing != on)
                throw new IOException(L("Playback could not be verified.", "No se pudo verificar la reproducción."));
            return after.Playing;
        }
        finally { DeviceMidi.OperationGate.Release(); }
    }
}
