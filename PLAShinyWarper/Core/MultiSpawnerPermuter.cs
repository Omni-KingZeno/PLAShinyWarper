using PermuteMMO.Lib;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public sealed record MultiSpawnerPreset(
    int Index,
    string Name,
    string AreaLabel,
    int Count,
    string Conditions,
    ulong TableKey,
    SlotDetail[] Slots,
    ulong[] KnownHashes,
    int? DefaultGroupId = null)
{
    public override string ToString() => $"{Name} ({AreaLabel}, {Count}-{Count})";
}

public static class MultiSpawnerPermuter
{
    private static readonly object InitLock = new();
    private static readonly object PermuteLock = new();
    private static List<MultiSpawnerPreset>? _presets;

    public static IReadOnlyList<MultiSpawnerPreset> Presets
    {
        get
        {
            EnsureInitialized();
            return _presets!;
        }
    }

    public static void EnsureInitialized()
    {
        if (_presets is not null)
            return;
        lock (InitLock)
        {
            if (_presets is not null)
                return;

            var list = new List<MultiSpawnerPreset>
            {
                Make(0, "Eevee / Bidoof", "Obsidian Fieldlands", 2, "Not Night; Sunny/Cloudy/Drought/Fog/Storm",
                    [new(100, "Bidoof", false, [3, 6], 0), new(2, "Bidoof", true, [18, 21], 3), new(20, "Eevee", false, [3, 6], 0), new(1, "Eevee", true, [18, 21], 3)],
                    [0x87F39EBD429BF90C], defaultGroupId: 49),
                Make(1, "Combee", "Crimson Mirelands", 2, "Not Night; All weather (Group IDs 389 / 390)",
                    [new(100, "Combee", false, [17, 20], 0), new(2, "Combee", true, [32, 35], 3)],
                    [0x0D8EAAF095C52F35, 0xE1ABFA12F052870F], defaultGroupId: 389),
                Make(2, "Qwilfish (Hisui)", "Cobalt Coastlands", 3, "Not Night; All weather",
                    [new(100, "Qwilfish-1", false, [41, 44], 0), new(1, "Qwilfish-1", true, [56, 59], 3)],
                    [0x98377DDDC282361F, 0xA6E9A110EBF37C0D, 0xBFDB454F1B881B09, 0x3B2E318D82A87165]),
                Make(3, "Abra / Kadabra", "Obsidian Fieldlands", 2, "Not Night; All weather",
                    [new(100, "Abra", false, [12, 15], 0), new(2, "Abra", true, [27, 30], 3), new(30, "Kadabra", false, [16, 19], 0), new(1, "Kadabra", true, [31, 34], 3)],
                    [0xB829961431D954A4]),
                Make(4, "Basculin (White - Male)", "Cobalt Coastlands", 2, "Not Night; All weather (Group ID 342)",
                    [new(100, "Basculin-2", false, [41, 44], 0), new(1, "Basculin-2", true, [56, 59], 3)],
                    [0xD8AB0E11253761F3, 0x2630CA408C60BE57, 0x617CED822144D04A], 0x123456B0, defaultGroupId: 342),
                Make(5, "Magikarp / Gyarados", "Obsidian Fieldlands", 2, "All times; Sunny/Cloudy/Fog",
                    [new(100, "Magikarp", false, [16, 19], 0), new(2, "Magikarp", true, [31, 34], 3), new(30, "Gyarados", false, [53, 56], 0), new(1, "Gyarados", true, [68, 71], 3)],
                    [0xA677C613CF0236A7], defaultGroupId: 284),
                Make(6, "Shellos / Gastrodon", "Obsidian Fieldlands", 2, "All times; All weather",
                    [new(100, "Shellos", false, [26, 29], 0), new(2, "Shellos", true, [41, 44], 3), new(50, "Gastrodon", false, [33, 36], 0), new(1, "Gastrodon", true, [48, 51], 3)],
                    [0x264C1AE897749DE3]),
                Make(7, "Ralts / Budew / Roselia", "Crimson Mirelands", 2, "Not Night; Cloudy/Rain/Storm",
                    [new(40, "Ralts", false, [19, 22], 0), new(1, "Ralts", true, [34, 37], 3), new(100, "Budew", false, [19, 22], 0), new(2, "Budew", true, [34, 37], 3), new(50, "Roselia", false, [19, 22], 0), new(1, "Roselia", true, [34, 37], 3)],
                    [0xDFDE7E3B3FFEF5C9]),
                Make(8, "Hippopotas / Hippowdon", "Crimson Mirelands", 2, "Not Night; All weather",
                    [new(100, "Hippopotas", false, [21, 24], 0), new(2, "Hippopotas", true, [36, 39], 3), new(30, "Hippowdon", false, [34, 37], 0), new(1, "Hippowdon", true, [49, 52], 3)],
                    [0x3402DE384DC3A82A]),
                Make(9, "Aipom", "Obsidian Fieldlands", 2, "Not Night; All weather",
                    [new(100, "Aipom", false, [24, 27], 0), new(2, "Aipom", true, [39, 42], 3)],
                    [0x0E4264E9B8F2E85F]),
                Make(10, "Kricketot / Pichu / Pikachu", "Obsidian Fieldlands", 2, "Not Night; All weather",
                    [new(20, "Pikachu", false, [9, 12], 0), new(1, "Pikachu", true, [24, 27], 3), new(10, "Pichu", false, [9, 12], 0), new(1, "Pichu", true, [24, 27], 3), new(100, "Kricketot", false, [6, 9], 0), new(2, "Kricketot", true, [21, 24], 3)],
                    [0x7F13E7A756EAECEA]),
                Make(11, "Psyduck / Buneary", "Obsidian Fieldlands", 2, "All times; Sunny/Cloudy/Fog",
                    [new(25, "Psyduck", false, [13, 16], 0), new(2, "Psyduck", true, [28, 31], 3), new(25, "Buneary", false, [13, 16], 0), new(2, "Buneary", true, [28, 31], 3)],
                    [0x371EA9452422392A], defaultGroupId: 183),
                Make(12, "Petilil (Day)", "Crimson Mirelands", 3, "Not Night; Not Sunny",
                    [new(100, "Petilil", false, [33, 36], 0), new(2, "Petilil", true, [48, 51], 3)],
                    [0x90B205067060D0BC]),
                Make(13, "Petilil / Gastly / Haunter (Night)", "Crimson Mirelands", 3, "Night; Not Sunny",
                    [new(100, "Petilil", false, [33, 36], 0), new(2, "Petilil", true, [48, 51], 3), new(50, "Gastly", false, [21, 24], 0), new(2, "Gastly", true, [36, 39], 3), new(30, "Haunter", false, [33, 36], 0), new(1, "Haunter", true, [48, 51], 3)],
                    [0x90B205067060D0BC]),
                Make(14, "Glameow / Purugly", "Cobalt Coastlands", 2, "All times; All weather",
                    [new(100, "Glameow", false, [34, 37], 0), new(1, "Glameow", true, [49, 52], 3), new(40, "Purugly", false, [41, 44], 0), new(1, "Purugly", true, [56, 59], 3)],
                    [0x3BC31AA6F5337A4D]),
                Make(15, "Teddiursa / Ursaring", "Coronet Highlands", 2, "All times; All weather",
                    [new(30, "Teddiursa", false, [26, 29], 0), new(2, "Teddiursa", true, [41, 44], 3), new(100, "Ursaring", false, [37, 40], 0), new(1, "Ursaring", true, [52, 55], 3)],
                    [0x8A628649D2AB899C]),
                Make(16, "Beautifly / Mothim (Day)", "Obsidian Fieldlands", 2, "Not Night; All weather",
                    [new(100, "Beautifly", false, [15, 18], 0), new(1, "Beautifly", true, [30, 33], 3), new(100, "Mothim", false, [20, 23], 0), new(1, "Mothim", true, [35, 38], 3)],
                    [0xA366202BD3643B7E]),
                Make(17, "Dustox / Mothim (Night)", "Obsidian Fieldlands", 2, "Night; All weather",
                    [new(100, "Dustox", false, [15, 18], 0), new(1, "Dustox", true, [30, 33], 3), new(100, "Mothim", false, [20, 23], 0), new(1, "Mothim", true, [35, 38], 3)],
                    [0xA366202BD3643B7E]),
                Make(18, "Murkrow", "Cobalt Coastlands", 2, "Night; All weather",
                    [new(100, "Murkrow", false, [31, 34], 0), new(2, "Murkrow", true, [46, 49], 3)],
                    [0x1FB2A7A1C1FBFEBD]),
                Make(19, "Swinub / Piloswine", "Alabaster Icelands", 2, "Not Night; Sunny/Cloudy",
                    [new(100, "Swinub", false, [29, 32], 0), new(2, "Swinub", true, [44, 47], 3), new(50, "Piloswine", false, [47, 50], 0), new(1, "Piloswine", true, [62, 65], 3)],
                    [0x81AB7DC29C2E5AB3]),
                Make(20, "Paras / Parasect (Day)", "Crimson Mirelands", 2, "Not Night; Cloudy/Rain/Fog/Storm",
                    [new(100, "Paras", false, [20, 23], 0), new(2, "Paras", true, [35, 38], 3), new(50, "Parasect", false, [25, 28], 0), new(1, "Parasect", true, [40, 43], 3)],
                    [0xA3C27A3A01165FE6]),
                Make(21, "Paras / Parasect / Zubat / Golbat (Night)", "Crimson Mirelands", 2, "Night; Cloudy/Rain/Fog/Storm",
                    [new(100, "Paras", false, [20, 23], 0), new(2, "Paras", true, [35, 38], 3), new(50, "Parasect", false, [25, 28], 0), new(1, "Parasect", true, [40, 43], 3), new(70, "Zubat", false, [18, 21], 0), new(2, "Zubat", true, [33, 36], 3), new(30, "Golbat", false, [25, 28], 0), new(1, "Golbat", true, [40, 43], 3)],
                    [0xA3C27A3A01165FE6]),
                Make(22, "Rufflet", "Alabaster Icelands", 2, "All times; All weather",
                    [new(100, "Rufflet", false, [55, 58], 0), new(1, "Rufflet", true, [70, 73], 3)],
                    [0xF4A47B912D22A05A, 0xF91217341C696F1F]),
                Make(23, "Basculin (White - Female)", "Cobalt Coastlands", 2, "Not Night; All weather (Group ID 344)",
                    [new(100, "Basculin-2", false, [41, 44], 0), new(1, "Basculin-2", true, [56, 59], 3)],
                    [0xD8AB0E11253761F3, 0x2630CA408C60BE57, 0x617CED822144D04A], 0x123456B1, defaultGroupId: 344),
                Make(24, "Hippopotas / Hippowdon (3-3)", "Crimson Mirelands", 3, "Not Night; All weather (Group IDs 160 / 166)",
                    [new(30, "Hippopotas", false, [30, 33], 0), new(2, "Hippopotas", true, [45, 48], 3), new(100, "Hippowdon", false, [43, 46], 0), new(1, "Hippowdon", true, [58, 61], 3)],
                    [], defaultGroupId: 160),
            };

            foreach (var preset in list)
            {
                if (!SpawnGenerator.EncounterTables.ContainsKey(preset.TableKey))
                    SpawnGenerator.EncounterTables.TryAdd(preset.TableKey, preset.Slots);
            }

            _presets = list;
        }
    }

    private static MultiSpawnerPreset Make(
        int index,
        string name,
        string area,
        int count,
        string conditions,
        SlotDetail[] slots,
        ulong[] hashes,
        ulong? overrideKey = null,
        int? defaultGroupId = null)
    {
        foreach (var s in slots)
            s.SetSpecies();
        ulong key = overrideKey ?? (ulong)(0x694201020 + index);
        return new MultiSpawnerPreset(index, name, area, count, conditions, key, slots, hashes, defaultGroupId);
    }

    public static bool TryParseSeed(string text, out ulong seed)
    {
        seed = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        string s = text.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(s[2..], System.Globalization.NumberStyles.HexNumber, null, out seed);
        if (s.Any(c => (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
            return ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out seed);
        return ulong.TryParse(s, out seed);
    }

    public static Task<(int Count, List<string> Lines)> PermuteAsync(
        MultiSpawnerPreset preset,
        ulong groupSeed,
        PermuteCriteriaMode criteriaMode = PermuteCriteriaMode.Shiny,
        int? maxDepthOverride = null)
    {
        EnsureInitialized();
        return Task.Run(() =>
        {
            var details = new SpawnCount(preset.Count, preset.Count);
            var set = new SpawnSet(preset.TableKey, preset.Count);
            var spawner = SpawnInfo.GetLoop(details, set, SpawnType.Regular);
            int maxDepth = maxDepthOverride ?? (preset.Count >= 3 ? 13 : 20);

            PermuteMeta meta;
            lock (PermuteLock)
            {
                var prev = PermuteMeta.SatisfyCriteria;
                try
                {
                    PermuteMeta.SatisfyCriteria = OutbreakScanner.BuildCriteria(criteriaMode);
                    meta = Permuter.Permute(spawner, groupSeed, maxDepth);
                }
                finally
                {
                    PermuteMeta.SatisfyCriteria = prev;
                }
            }

            return (meta.Results.Count, meta.GetLines().ToList());
        });
    }
}

