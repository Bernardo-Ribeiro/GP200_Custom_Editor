using System.Buffers.Binary;

namespace Gp200.Replica;

/// <summary>TEMPORARY demo bank for capturing PR screenshots only. Never commit to PR branch.</summary>
internal static class DemoMockBank
{
    static void SetSlot(PresetDocument doc, ushort index)
    {
        var rec = doc.Find(2, 92);
        byte[] raw = doc.ToBytes();
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(rec.Offset + 4, 2), index);
        uint sum = 0;
        foreach (byte b in raw.AsSpan(0, raw.Length - 4)) sum = unchecked(sum + b);
        BinaryPrimitives.WriteUInt32BigEndian(raw.AsSpan(raw.Length - 4), sum);
    }

    internal static List<LibraryEntry> Create(Catalog catalog)
    {
        string templatePath = Path.Combine(AppContext.BaseDirectory, "Data", "clear-default-gp200-1.8.2.prst");
        if (!File.Exists(templatePath)) return [];
        byte[] template = File.ReadAllBytes(templatePath);

        var specs = new (int Slot, string Name, int Style, int Tempo, int Volume, int Pan, string Author, string Note, bool PreOn, bool WahOn, bool DstOn, bool ModOn)[]
        {
            (0,  "It's GP-200",      0, 120, 50, 0, "Valeton", "High-gain flagship preset.",     true,  false, false, false),
            (1,  "50s Plexi",        1, 116, 56, 0, "Valeton", "Classic British crunch tone.",   true,  false, true,  false),
            (2,  "Clean FUZZ",       2, 108, 52, 0, "Valeton", "Sparkling clean with grit.",     false, false, true,  true),
            (3,  "Hi Sweety",        2, 124, 54, 0, "Valeton", "Bright pop rhythm preset.",      true,  false, false, true),
            (4,  "Rock Soul",        1, 128, 58, 0, "Valeton", "Warm overdrive lead.",           true,  false, true,  false),
            (5,  "Wild Fruit (Wah)", 1, 118, 55, 0, "Valeton", "Expressive wah groove.",         false, true,  true,  false),
            (6,  "70s Blues",        3, 92,  60, 0, "Valeton", "Dynamic blues breakup.",         false, false, true,  false),
            (7,  "Pure Clean",       2, 100, 62, 0, "Valeton", "Wide studio clean.",             false, false, false, true),
            (8,  "Love of God",      1, 112, 57, 0, "Valeton", "Sustained melodic lead.",        true,  false, true,  true),
            (9,  "Vintage OD",       2, 110, 53, 0, "Valeton", "Classic tube overdrive.",        false, false, true,  false),
        };

        string[][] preferredNames =
        [
            ["Boost", "Micro Boost", "COMP"],
            ["P-Wah", "V-Wah", "C-Wah"],
            ["Green OD", "OD 9", "Super OD"],
            ["Mess4 LD 3", "EV 51", "UK 800"],
            ["Gate 1", "Gate 2"],
            ["Mess", "EV", "4x12"],
            ["Mess EQ", "Guitar EQ", "Parametric EQ"],
            ["C-Chorus", "S-Phase", "G-Chorus"],
            ["Vintage Rack", "Ping Pong", "Analog"],
            ["Plate", "Room", "Hall"],
            ["Volume"]
        ];

        var list = new List<LibraryEntry>(specs.Length);
        foreach (var spec in specs)
        {
            var raw = (byte[])template.Clone();
            var tmp = new PresetDocument(raw);
            int recOffset = tmp.Find(2, 92).Offset;
            BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(recOffset + 4, 2), (ushort)spec.Slot);
            uint sum = 0;
            foreach (byte b in raw.AsSpan(0, raw.Length - 4)) sum = unchecked(sum + b);
            BinaryPrimitives.WriteUInt32BigEndian(raw.AsSpan(raw.Length - 4), sum);

            var doc = new PresetDocument(raw);
            doc.SetGeneral(spec.Name, spec.Volume, spec.Tempo);
            doc.SetPatchOptions(pan: spec.Pan);
            doc.SetPatchStyle(spec.Style);
            doc.SetMetadata(spec.Author, spec.Note);
            doc.SetChain([4, 10, 0, 1, 2, 3, 5, 6, 7, 8, 9]);

            bool[] enabled = [spec.PreOn, spec.WahOn, spec.DstOn, true, true, true, true, spec.ModOn, true, true, true];
            for (int mod = 0; mod < 11; mod++)
            {
                var options = catalog.ForModule(mod).Where(a => !a.IsNone && a.ParametersKnown).ToArray();
                AlgorithmInfo? pick = null;
                foreach (var candidate in preferredNames[mod])
                {
                    pick = options.FirstOrDefault(a => a.Name.Equals(candidate, StringComparison.OrdinalIgnoreCase))
                        ?? options.FirstOrDefault(a => a.Name.Contains(candidate, StringComparison.OrdinalIgnoreCase));
                    if (pick != null) break;
                }
                pick ??= options.FirstOrDefault();
                if (pick != null) { try { doc.SetAlgorithm(mod, pick); } catch { } }
                var eff = doc.GetEffect(mod);
                try { doc.SetEffect(mod, enabled[mod], eff.Parameters); } catch { }
            }

            try { doc.SetDestination(true, 0, 0, 0, catalog); } catch { }
            try { doc.SetDestination(true, 1, 8, 0, catalog); } catch { }
            try { doc.SetDestination(true, 2, 11, 0, catalog); } catch { }

            byte[] bytes = doc.ToBytes();
            list.Add(new LibraryEntry
            {
                Path = $"Demo · {BankService.Position(spec.Slot)}",
                Original = bytes,
                Document = new PresetDocument(bytes),
                PresetCatalog = catalog
            });
        }
        return list;
    }
}
