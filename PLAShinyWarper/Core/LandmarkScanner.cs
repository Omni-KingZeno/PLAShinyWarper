using System.Buffers.Binary;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using PermuteMMO.Lib;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public sealed class LandmarkNode
{
    public HisuiArea Area { get; init; }
    public string AreaName => PLAOffsets.GetAreaDisplayName(Area);
    public string Identifier { get; init; } = "";
    public string Kind { get; init; } = "Tree"; // Tree, Crystal, Box, Snow, ItemOnly
    public Vector3 Position { get; init; }
    public int ActivationRate { get; init; }
    public int RareRate { get; init; }
    public int ItemRewardMin { get; init; }
    public int ItemRewardMax { get; init; }
    public string RewardSummary { get; init; } = "";
    public bool MultipleUniqueItems { get; init; }
    public ulong EncounterTableHash { get; init; }
    public string EncounterTableName { get; init; } = "";
    public string EncounterSummary { get; init; } = "";
    public Dictionary<string, Dictionary<string, double>> RawSlots { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<ushort> PossibleSpecies { get; init; } = [];
    public ulong Field01Hash { get; set; }

    public bool HasEncounter => EncounterTableHash is not (0 or PLAOffsets.LandmarkSentinelEmpty) && RawSlots.Count > 0;
    public string CoordsText => Position.ToDisplayString();
    public string RateText => HasEncounter ? $"{ActivationRate}%" : "-";
    public string HashHex => Field01Hash != 0 ? $"0x{Field01Hash:X16}" : "(unmapped)";
}

public sealed class LandmarkLiveEntry
{
    public int SlotIndex { get; init; }
    public ulong LandmarkHash { get; init; }
    public ulong Seed { get; init; }
    public string Identifier { get; init; } = "";
    public string Kind { get; init; } = "Unknown";
    public string TableName { get; init; } = "";
    public Vector3 Position { get; init; }
    public bool HasCoords { get; init; }
    public int ActivationRate { get; init; } = 10;
    public int ActivationRoll { get; init; }
    public int RareRate { get; init; }
    public int RareRoll { get; init; } = -1;
    public bool IsSparkling { get; init; }
    public bool CanEncounter { get; init; } = true;
    public bool IsArmed { get; init; }
    public ushort Species { get; init; }
    public string SpeciesName { get; init; } = "";
    public bool IsAlpha { get; init; }
    public bool IsShiny { get; init; }
    public bool IsSquareShiny { get; init; }
    public uint EC { get; init; }
    public uint PID { get; init; }
    public uint ShinyXor { get; init; }
    public int RollCountUsed { get; init; }
    public int RollCountAllowed { get; init; }
    public byte[] IVs { get; init; } = new byte[6];
    public string NatureName { get; init; } = "";
    public byte Ability { get; init; }
    public byte Gender { get; init; }
    public int NextShinyAdvance { get; set; } = -1;
    public string NextShinySummary { get; set; } = "";
    public string Extra { get; init; } = "";
    public LandmarkNode? CatalogNode { get; init; }

    public string ShinyTag => !IsShiny ? "" : IsSquareShiny ? "■" : "★";
    public string StateText => !CanEncounter ? (HasCoords ? "Item Only" : "Unmapped") : IsSparkling ? "SPARKLING" : IsArmed ? "SHAKING" : "Idle";
    public string SpeciesDisplay => !CanEncounter
        ? (HasCoords ? "(Item Only)" : "(Non-Catalog / Snow Pile)")
        : IsSparkling
            ? "(Sparkling - Rare Item)"
            : Species != 0
                ? $"{(IsAlpha ? "α-" : "")}{SpeciesName}"
                : (string.IsNullOrEmpty(Kind) ? "Unmapped" : $"Unmapped ({Kind})");
    public string IVString => CanEncounter && !IsSparkling ? $"{IVs[0]:00}/{IVs[1]:00}/{IVs[2]:00}/{IVs[3]:00}/{IVs[4]:00}/{IVs[5]:00}" : "-";
    public string RollsText => RollCountAllowed > 0 ? $"{RollCountUsed}/{RollCountAllowed}" : "-";
    public string CoordsText => HasCoords ? Position.ToDisplayString() : "(non-catalog / sub-area)";
    public string HashHex => $"0x{LandmarkHash:X16}";
    public string SeedHex => $"0x{Seed:X16}";
    public string GenderText => Gender switch { 0 => "M", 1 => "F", _ => "-" };
    public string NextShinyText => NextShinyAdvance >= 0 ? $"Adv +{NextShinyAdvance}" : "-";
}

public static class LandmarkScanner
{
    private static readonly object CacheLock = new();
    private static readonly Dictionary<HisuiArea, List<LandmarkNode>> CatalogCache = new();
    private static Dictionary<string, ulong>? _savedHashMap; // key: "{area}|{identifier}" -> Field01Hash

    private const ulong SentinelZero = 0UL;
    private const ulong SentinelMax = 0xFFFFFFFFFFFFFFFFUL;
    private const ulong SentinelEmpty = PLAOffsets.LandmarkSentinelEmpty; // 0xCBF29CE484222645UL

    public static ulong Fnv1a64(string text)
    {
        ulong hash = 0xCBF29CE484222645UL;
        for (int i = 0; i < text.Length; i++)
        {
            hash ^= (byte)text[i];
            hash *= 0x100000001B3UL;
        }
        return hash;
    }

    private static string? ResolveResourcePath(string relativePath)
    {
        string baseDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath);
        if (File.Exists(baseDir))
            return baseDir;
        string cwd = Path.Combine(Directory.GetCurrentDirectory(), relativePath);
        if (File.Exists(cwd))
            return cwd;
        return null;
    }

    private static string? ReadResourceText(string relativePath, string embeddedResourceName)
    {
        string? diskPath = ResolveResourcePath(relativePath);
        if (diskPath is not null)
            return File.ReadAllText(diskPath);

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(embeddedResourceName);
        if (stream is null)
            return null;

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string GetHashMapSavePath()
        => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Landmarks", "landmark_hashes.json");

    private static Dictionary<string, ulong> LoadSavedHashMap()
    {
        if (_savedHashMap is not null)
            return _savedHashMap;

        var map = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
        string? json = ReadResourceText(
            Path.Combine("Resources", "Landmarks", "landmark_hashes.json"),
            "PLAShinyWarper.Resources.Landmarks.landmark_hashes.json");
        if (json is not null)
        {
            try
            {
                var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (raw is not null)
                {
                    foreach (var kv in raw)
                    {
                        if (TryParseHexU64(kv.Value, out ulong h) && h != 0)
                            map[kv.Key] = h;
                    }
                }
            }
            catch { }
        }

        _savedHashMap = map;
        return map;
    }

    private static bool TryParseHexU64(string? text, out ulong value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        string s = text.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            s = s[2..];
        return ulong.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseU64(string? text, out ulong value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        string s = text.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        if (ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            return true;
        return ulong.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    private static void ClearCache()
    {
        lock (CacheLock)
        {
            CatalogCache.Clear();
            _savedHashMap = null;
        }
    }

    private static string ClassifyKind(string tableName, bool hasEncounter)
    {
        if (!hasEncounter || string.IsNullOrWhiteSpace(tableName))
            return "ItemOnly";
        if (tableName.StartsWith("gmk_tree", StringComparison.OrdinalIgnoreCase))
            return "Tree";
        if (tableName.StartsWith("gmk_crystal", StringComparison.OrdinalIgnoreCase))
            return "Crystal";
        if (tableName.StartsWith("gmk_box", StringComparison.OrdinalIgnoreCase))
            return "Box";
        if (tableName.StartsWith("gmk_snow", StringComparison.OrdinalIgnoreCase))
            return "Snow";
        return "Other";
    }

    public static List<LandmarkNode> GetAreaCatalog(HisuiArea area)
    {
        lock (CacheLock)
        {
            if (CatalogCache.TryGetValue(area, out var cached))
                return cached;

            var list = new List<LandmarkNode>();
            string fileName = PLAOffsets.GetAreaJsonFile(area);
            string areaKey = Path.GetFileNameWithoutExtension(fileName);
            string? lmJson = ReadResourceText(
                Path.Combine("Resources", "Landmarks", fileName),
                $"PLAShinyWarper.Resources.Landmarks.{fileName}");
            if (lmJson is null)
            {
                CatalogCache[area] = list;
                return list;
            }

            // Build FNV-1a-64 hash -> (tableName, rawSlots) map from Resources/Maps/{area}.json
            var encByHash = new Dictionary<ulong, (string Name, Dictionary<string, Dictionary<string, double>> Slots)>();
            string? mapJson = ReadResourceText(
                Path.Combine("Resources", "Maps", fileName),
                $"PLAShinyWarper.Resources.Maps.{fileName}");
            if (mapJson is not null)
            {
                try
                {
                    var parsed = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Dictionary<string, double>>>>(mapJson);
                    if (parsed is not null)
                    {
                        foreach (var kv in parsed)
                            encByHash[Fnv1a64(kv.Key)] = (kv.Key, kv.Value);
                    }
                }
                catch { }
            }

            var savedHashes = LoadSavedHashMap();

            try
            {
                using var doc = JsonDocument.Parse(lmJson);
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    var val = prop.Value;
                    string id = val.TryGetProperty("identifier", out var idEl) && idEl.ValueKind == JsonValueKind.String
                        ? (idEl.GetString() ?? prop.Name)
                        : prop.Name;

                    float x = 0, y = 0, z = 0;
                    if (val.TryGetProperty("position", out var posEl) && posEl.ValueKind == JsonValueKind.Array && posEl.GetArrayLength() >= 3)
                    {
                        x = posEl[0].GetSingle();
                        y = posEl[1].GetSingle();
                        z = posEl[2].GetSingle();
                    }

                    int actRate = val.TryGetProperty("activationRate", out var arEl) && arEl.TryGetInt32(out int ar) ? ar : 10;
                    int rMin = val.TryGetProperty("itemRewardMin", out var rMinEl) && rMinEl.TryGetInt32(out int rmn) ? rmn : 0;
                    int rMax = val.TryGetProperty("itemRewardMax", out var rMaxEl) && rMaxEl.TryGetInt32(out int rmx) ? rmx : 0;

                    var rewards = new List<string>();
                    int rewardCount = 0;
                    if (val.TryGetProperty("rewardTable", out var rwEl) && rwEl.ValueKind == JsonValueKind.Array)
                    {
                        rewardCount = rwEl.GetArrayLength();
                        foreach (var r in rwEl.EnumerateArray())
                        {
                            string item = r.TryGetProperty("item", out var itEl) ? (itEl.GetString() ?? "") : "";
                            int prob = r.TryGetProperty("probability", out var prEl) && prEl.TryGetInt32(out int pv) ? pv : 0;
                            if (!string.IsNullOrEmpty(item))
                                rewards.Add($"{item} ({prob}%)");
                        }
                    }

                    ulong encHash = val.TryGetProperty("encounterTable", out var encEl) && encEl.TryGetUInt64(out ulong eh) ? eh : SentinelEmpty;
                    string tableName = "";
                    var rawSlots = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);
                    var possibleSpecies = new HashSet<ushort>();
                    string encSummary = "Item drop only";

                    if (encHash is not (0 or SentinelEmpty) && encByHash.TryGetValue(encHash, out var tableInfo))
                    {
                        tableName = tableInfo.Name;
                        rawSlots = tableInfo.Slots;
                        var bestTable = FindEncounterSlots(rawSlots, "Day", "Sunny");
                        if (bestTable is not null)
                        {
                            double total = bestTable.Values.Sum();
                            var parts = new List<string>();
                            foreach (var skv in bestTable)
                            {
                                var (sp, isAlpha, spName) = ParseSlotKey(skv.Key);
                                if (sp != 0) possibleSpecies.Add(sp);
                                double pct = total > 0 ? skv.Value / total * 100.0 : 0;
                                string disp = $"{(isAlpha ? "α-" : "")}{(sp != 0 ? spName : skv.Key)}";
                                parts.Add($"{disp} ({pct:F1}%)");
                            }
                            encSummary = string.Join(", ", parts);
                        }

                        // Ensure species from any time/weather slot are searchable
                        foreach (var slotDict in rawSlots.Values)
                        {
                            foreach (var key in slotDict.Keys)
                            {
                                var (sp, _, _) = ParseSlotKey(key);
                                if (sp != 0) possibleSpecies.Add(sp);
                            }
                        }
                    }

                    savedHashes.TryGetValue($"{areaKey}|{id}", out ulong field01Hash);
                    bool hasEnc = encHash is not (0 or SentinelEmpty) && rawSlots.Count > 0;
                    string kind = ClassifyKind(tableName, hasEnc);
                    int rareRate = val.TryGetProperty("rareRate", out var rrEl) && rrEl.TryGetInt32(out int rr)
                        ? rr
                        : (kind is "Crystal" or "Box" ? 5 : 0);

                    list.Add(new LandmarkNode
                    {
                        Area = area,
                        Identifier = id,
                        Kind = kind,
                        Position = new Vector3(x, y, z),
                        ActivationRate = actRate,
                        RareRate = rareRate,
                        ItemRewardMin = rMin,
                        ItemRewardMax = rMax,
                        RewardSummary = rewards.Count > 0 ? $"{rMin}-{rMax}: " + string.Join(", ", rewards) : "-",
                        MultipleUniqueItems = rewardCount > 1,
                        EncounterTableHash = encHash,
                        EncounterTableName = tableName,
                        EncounterSummary = encSummary,
                        RawSlots = rawSlots,
                        PossibleSpecies = possibleSpecies,
                        Field01Hash = field01Hash,
                    });
                }
            }
            catch { }

            CatalogCache[area] = list;
            return list;
        }
    }

    public static IReadOnlySet<ulong> GetKnownField01Hashes(HisuiArea area)
    {
        var set = new HashSet<ulong>();
        foreach (var node in GetAreaCatalog(area))
        {
            if (node.Field01Hash != 0)
                set.Add(node.Field01Hash);
        }
        return set;
    }

    public static (int MappedCount, int TotalRows) ImportAllLandMarksCsv(string csvPath)
    {
        if (!File.Exists(csvPath))
            throw new FileNotFoundException("allLandMarks.csv file not found.", csvPath);

        string[] lines = File.ReadAllLines(csvPath);
        if (lines.Length < 2)
            return (0, 0);

        char delim = lines[0].Contains('\t') ? '\t' : ',';
        string[] headers = SplitCsvLine(lines[0], delim);
        int colId = FindColumn(headers, "Field00", "Field_00", "Identifier", "ID");
        int colHash = FindColumn(headers, "Field01", "Field_01", "Hash");
        int colParams = FindColumn(headers, "Parameters", "Coordinates", "Position");
        int colX = FindColumn(headers, "X");
        int colY = FindColumn(headers, "Y");
        int colZ = FindColumn(headers, "Z");

        if (colId < 0 || colHash < 0)
            throw new InvalidDataException("CSV does not contain expected pkNX columns (Field00, Field01).");

        var allNodes = new List<(string AreaKey, LandmarkNode Node)>();
        foreach (var a in PLAOffsets.AllAreas)
        {
            string areaKey = Path.GetFileNameWithoutExtension(PLAOffsets.GetAreaJsonFile(a));
            foreach (var n in GetAreaCatalog(a))
                allNodes.Add((areaKey, n));
        }

        var mapped = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int totalRows = 0;

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cols = SplitCsvLine(line, delim);
            if (cols.Length <= Math.Max(colId, colHash))
                continue;

            string id = cols[colId].Trim().Trim('"');
            if (!TryParseHexU64(cols[colHash].Trim().Trim('"'), out ulong hash) || hash == 0 || hash is SentinelEmpty or SentinelMax)
                continue;

            totalRows++;
            bool hasPos = false;
            bool hasY = false;
            float rx = 0, ry = 0, rz = 0;

            if (colX >= 0 && colZ >= 0 && cols.Length > Math.Max(colX, colZ)
                && float.TryParse(cols[colX].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out rx)
                && float.TryParse(cols[colZ].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out rz))
            {
                hasPos = true;
                if (colY >= 0 && cols.Length > colY
                    && float.TryParse(cols[colY].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out ry))
                    hasY = true;
            }
            else if (colParams >= 0 && cols.Length > colParams)
            {
                string pText = cols[colParams];
                string[] pipeParts = pText.Split('|');
                if (pipeParts.Length >= 10
                    && float.TryParse(pipeParts[7].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out rx)
                    && float.TryParse(pipeParts[8].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out ry)
                    && float.TryParse(pipeParts[9].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out rz))
                {
                    hasPos = true;
                    hasY = true;
                }
                else
                {
                    int vIdx = pText.IndexOf("V3f(", StringComparison.OrdinalIgnoreCase);
                    if (vIdx >= 0)
                    {
                        int end = pText.IndexOf(')', vIdx + 4);
                        if (end > vIdx + 4)
                        {
                            var nums = pText[(vIdx + 4)..end].Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
                            if (nums.Length >= 3
                                && float.TryParse(nums[0], NumberStyles.Float, CultureInfo.InvariantCulture, out rx)
                                && float.TryParse(nums[1], NumberStyles.Float, CultureInfo.InvariantCulture, out ry)
                                && float.TryParse(nums[2], NumberStyles.Float, CultureInfo.InvariantCulture, out rz))
                            {
                                hasPos = true;
                                hasY = true;
                            }
                        }
                    }
                }
            }

            (string AreaKey, LandmarkNode Node)? best = null;
            float bestDist = 5.0f;
            foreach (var cand in allNodes)
            {
                if (!string.Equals(cand.Node.Identifier, id, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (hasPos)
                {
                    float dx = cand.Node.Position.x - rx;
                    float dy = hasY ? cand.Node.Position.y - ry : 0f;
                    float dz = cand.Node.Position.z - rz;
                    float d = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = cand;
                    }
                }
                else
                {
                    best ??= cand;
                }
            }

            if (best is { } hit)
                mapped[$"{hit.AreaKey}|{hit.Node.Identifier}"] = $"0x{hash:X16}";
        }

        string savePath = GetHashMapSavePath();
        Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
        File.WriteAllText(savePath, JsonSerializer.Serialize(mapped, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        ClearCache();
        return (mapped.Count, totalRows);
    }

    private static int FindColumn(string[] headers, params string[] candidates)
    {
        for (int c = 0; c < candidates.Length; c++)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i].Trim().Trim('"');
                if (string.Equals(h, candidates[c], StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        return -1;
    }

    private static string[] SplitCsvLine(string line, char delim)
    {
        if (delim == '\t')
            return line.Split('\t');

        var result = new List<string>();
        var cur = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    cur.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == delim && !inQuotes)
            {
                result.Add(cur.ToString());
                cur.Clear();
            }
            else
            {
                cur.Append(ch);
            }
        }
        result.Add(cur.ToString());
        return result.ToArray();
    }

    private static bool IsSentinel(ulong value)
        => value == SentinelZero || value == SentinelMax || value == SentinelEmpty;

    private static bool IsHighEntropySeed(ulong s)
        => !IsSentinel(s) && (s >> 48) != 0;

    private static bool IsPaddingPair(ulong h, ulong s)
        => (h == SentinelEmpty && (s == SentinelMax || s == SentinelZero))
           || (h == SentinelZero && s == SentinelZero)
           || (h == SentinelMax && s == SentinelMax);

    public static bool LooksLikeLandmarkBlock(ReadOnlySpan<byte> data, IReadOnlySet<ulong>? knownHashes = null)
    {
        if (data.Length < 16 * 64)
            return false;

        int pairs = Math.Min(PLAOffsets.LandmarkPairCount, data.Length / 16);
        int knownMatches = 0;
        int validPairs = 0;
        int paddingPairs = 0;
        int highEntropySeeds = 0;

        for (int k = 0; k < pairs; k++)
        {
            ulong h = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(k * 16, 8));
            ulong s = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(k * 16 + 8, 8));

            if (IsPaddingPair(h, s))
            {
                paddingPairs++;
                continue;
            }
            if (!IsSentinel(h) && !IsSentinel(s) && h > 0x01000000UL && s > 0x1000UL)
            {
                validPairs++;
                if (IsHighEntropySeed(s))
                    highEntropySeeds++;
                if (knownHashes is not null && knownHashes.Contains(h))
                    knownMatches++;
            }
        }

        if (paddingPairs < 20 || highEntropySeeds < Math.Max(4, validPairs / 2))
            return false;

        if (knownHashes is not null && knownHashes.Count > 0 && knownMatches >= 4)
            return true;

        return validPairs >= 40 && (validPairs + paddingPairs) >= (int)(pairs * 0.90);
    }

    public static int FindLandmarkBlockOffsetInChunk(ReadOnlySpan<byte> chunk, IReadOnlySet<ulong>? knownHashes = null)
    {
        int len = chunk.Length;
        if (len < 16 * 64)
            return -1;

        // Strategy 1: exact match against imported Field01 hashes
        if (knownHashes is not null && knownHashes.Count > 0)
        {
            int maxOffset = len - 16 * 64;
            for (int off = 0; off <= maxOffset; off += 8)
            {
                ulong h = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(off, 8));
                if (!knownHashes.Contains(h))
                    continue;
                int hits = 0;
                int valid = 0;
                int paddingPairs = 0;
                int highEntropy = 0;
                int checkPairs = Math.Min(PLAOffsets.LandmarkPairCount, (len - off) / 16);
                for (int k = 0; k < checkPairs; k++)
                {
                    ulong ph = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(off + k * 16, 8));
                    ulong ps = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(off + k * 16 + 8, 8));
                    if (IsPaddingPair(ph, ps))
                    {
                        paddingPairs++;
                        continue;
                    }
                    if (!IsSentinel(ph) && !IsSentinel(ps) && ps != 0)
                    {
                        valid++;
                        if (IsHighEntropySeed(ps))
                            highEntropy++;
                        if (knownHashes.Contains(ph))
                            hits++;
                    }
                }
                if (hits >= 4 && valid >= 10 && paddingPairs >= 20 && highEntropy >= Math.Max(4, valid / 2))
                {
                    // Walk backwards to the real start of the populated array
                    int start = off;
                    while (start >= 16)
                    {
                        ulong prevH = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(start - 16, 8));
                        ulong prevS = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(start - 8, 8));
                        if (!IsSentinel(prevH) && !IsSentinel(prevS) && prevH > 0x01000000UL && IsHighEntropySeed(prevS) && (off - start) < (PLAOffsets.LandmarkPairCount - 1) * 16)
                            start -= 16;
                        else
                            break;
                    }
                    return start;
                }
            }
        }

        // Strategy 2: sentinel-signature scan (works out of the box without allLandMarks.csv)
        int pairLimit = (len / 16);
        int p = 0;
        while (p < pairLimit)
        {
            ulong h = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(p * 16, 8));
            ulong s = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(p * 16 + 8, 8));
            if (h == SentinelEmpty && (s == SentinelMax || s == SentinelZero))
            {
                int runStart = p;
                while (p < pairLimit)
                {
                    ulong rh = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(p * 16, 8));
                    ulong rs = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(p * 16 + 8, 8));
                    if (rh == SentinelEmpty && (rs == SentinelMax || rs == SentinelZero))
                        p++;
                    else
                        break;
                }

                int padRun = p - runStart;
                if (padRun >= 24)
                {
                    int startPair = runStart;
                    int validBefore = 0;
                    while (startPair > 0 && validBefore < 480)
                    {
                        ulong bh = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice((startPair - 1) * 16, 8));
                        ulong bs = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice((startPair - 1) * 16 + 8, 8));
                        if (!IsSentinel(bh) && !IsSentinel(bs) && bh > 0x01000000UL && bs > 0x1000UL)
                        {
                            startPair--;
                            validBefore++;
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (validBefore >= 40)
                        return startPair * 16;
                }
                continue;
            }
            p++;
        }

        // Also check 8-byte shifted alignment in case base isn't 16-byte aligned
        if (len > 24)
        {
            int shifted = FindLandmarkBlockOffsetInChunkAligned8(chunk[8..], knownHashes);
            if (shifted >= 0)
                return shifted + 8;
        }

        return -1;
    }

    private static int FindLandmarkBlockOffsetInChunkAligned8(ReadOnlySpan<byte> chunk, IReadOnlySet<ulong>? knownHashes)
    {
        if (chunk.Length < 16 * 64)
            return -1;

        int pairLimit = chunk.Length / 16;
        int p = 0;
        while (p < pairLimit)
        {
            ulong h = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(p * 16, 8));
            ulong s = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(p * 16 + 8, 8));
            if (h == SentinelEmpty && (s == SentinelMax || s == SentinelZero))
            {
                int runStart = p;
                while (p < pairLimit)
                {
                    ulong rh = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(p * 16, 8));
                    ulong rs = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice(p * 16 + 8, 8));
                    if (rh == SentinelEmpty && (rs == SentinelMax || rs == SentinelZero))
                        p++;
                    else
                        break;
                }

                if (p - runStart >= 24)
                {
                    int startPair = runStart;
                    int validBefore = 0;
                    while (startPair > 0 && validBefore < 480)
                    {
                        ulong bh = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice((startPair - 1) * 16, 8));
                        ulong bs = BinaryPrimitives.ReadUInt64LittleEndian(chunk.Slice((startPair - 1) * 16 + 8, 8));
                        if (!IsSentinel(bh) && !IsSentinel(bs) && bh > 0x01000000UL && bs > 0x1000UL)
                        {
                            startPair--;
                            validBefore++;
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (validBefore >= 40)
                        return startPair * 16;
                }
                continue;
            }
            p++;
        }

        return -1;
    }

    public static async Task<(ulong BlockAddr, List<LandmarkLiveEntry> Entries)> ScanLiveFromRamAsync(
        PLAConnection conn,
        HisuiArea area,
        bool computeLookahead = false,
        int maxLookahead = 30,
        Action<string>? progress = null,
        CancellationToken ct = default)
    {
        var knownHashes = GetKnownField01Hashes(area);
        var (addr, raw) = await conn.ReadLandmarkBlockRawAsync(knownHashes, progress, ct).ConfigureAwait(false);
        GameTime? currentTime = null;
        WeatherType? currentWeather = null;
        try { currentTime = await conn.GetTimeAsync().ConfigureAwait(false); } catch { }
        try { currentWeather = (await conn.GetWeatherAsync().ConfigureAwait(false)).Weather; } catch { }

        progress?.Invoke("Decoding landmark block...");
        var entries = await Task.Run(() => ParseLandmarkBlock(raw, area, currentTime, currentWeather, computeLookahead, maxLookahead), ct).ConfigureAwait(false);
        return (addr, entries);
    }

    public static List<LandmarkLiveEntry> LoadFromSaveFile(
        string savePath,
        HisuiArea area,
        bool computeLookahead = false,
        int maxLookahead = 30)
    {
        if (!SaveUtil.TryGetSaveFile(savePath, out var sav) || sav is not SAV8LA sav8la)
            throw new InvalidDataException("Selected file is not a valid Pokémon Legends: Arceus (SAV8LA) save file.");

        var block = sav8la.Accessor.GetBlock(PLAOffsets.LandmarkBlockKey);
        return ParseLandmarkBlock(block.Data.ToArray(), area, null, null, computeLookahead, maxLookahead);
    }

    public static List<LandmarkLiveEntry> ParseLandmarkBlock(
        byte[] blockBytes,
        HisuiArea area,
        GameTime? currentTime = null,
        WeatherType? currentWeather = null,
        bool computeLookahead = false,
        int maxLookahead = 30)
    {
        var results = new List<LandmarkLiveEntry>();
        var catalog = GetAreaCatalog(area);
        var nodeByHash = new Dictionary<ulong, LandmarkNode>();
        foreach (var node in catalog)
        {
            if (node.Field01Hash != 0)
                nodeByHash.TryAdd(node.Field01Hash, node);
        }

        string timeKey = MapTimeKey(currentTime);
        string weatherKey = MapWeatherKey(currentWeather);
        int pairCount = Math.Min(PLAOffsets.LandmarkPairCount, blockBytes.Length / 16);

        for (int k = 0; k < pairCount; k++)
        {
            ulong hash = BinaryPrimitives.ReadUInt64LittleEndian(blockBytes.AsSpan(k * 16, 8));
            ulong seed = BinaryPrimitives.ReadUInt64LittleEndian(blockBytes.AsSpan(k * 16 + 8, 8));
            if (IsSentinel(hash) || IsSentinel(seed))
                continue;

            nodeByHash.TryGetValue(hash, out var node);
            if (node is null)
            {
                results.Add(new LandmarkLiveEntry
                {
                    SlotIndex = k,
                    LandmarkHash = hash,
                    Seed = seed,
                    Identifier = $"Slot #{k}",
                    Kind = "Unmapped",
                    TableName = "",
                    Position = new Vector3(0, 0, 0),
                    HasCoords = false,
                    ActivationRate = 0,
                    ActivationRoll = 0,
                    RareRate = 0,
                    RareRoll = -1,
                    IsSparkling = false,
                    CanEncounter = false,
                    IsArmed = false,
                    Species = 0,
                    SpeciesName = "",
                    IsAlpha = false,
                    IsShiny = false,
                    IsSquareShiny = false,
                    RollCountUsed = 0,
                    RollCountAllowed = 0,
                    NatureName = "-",
                    Gender = 255,
                    NextShinyAdvance = -1,
                    NextShinySummary = "",
                    Extra = "Non-catalog / item-only gimmick (e.g. snow pile or sub-area node — no overworld Pokémon encounter)",
                    CatalogNode = null,
                });
                continue;
            }

            if (!node.HasEncounter)
            {
                results.Add(new LandmarkLiveEntry
                {
                    SlotIndex = k,
                    LandmarkHash = hash,
                    Seed = seed,
                    Identifier = node.Identifier,
                    Kind = node.Kind,
                    TableName = "",
                    Position = node.Position,
                    HasCoords = true,
                    ActivationRate = 0,
                    ActivationRoll = 0,
                    CanEncounter = false,
                    IsArmed = false,
                    Species = 0,
                    SpeciesName = "",
                    IsAlpha = false,
                    IsShiny = false,
                    IsSquareShiny = false,
                    RollCountUsed = 0,
                    RollCountAllowed = 0,
                    NatureName = "-",
                    Gender = 255,
                    NextShinyAdvance = -1,
                    NextShinySummary = "",
                    Extra = $"Item-only node (no Pokémon encounter) | {node.RewardSummary}",
                    CatalogNode = node,
                });
                continue;
            }

            int actRate = node.ActivationRate;
            int rareRate = node.RareRate;

            var rng = new Xoroshiro128Plus(seed);
            int rareRoll = -1;
            if (rareRate > 0)
            {
                rareRoll = (int)rng.NextInt(100);
                bool isSparkling = rareRoll < rareRate;
                if (isSparkling)
                {
                    int spkNextShinyAdv = -1;
                    string spkNextShinySummary = "";
                    if (computeLookahead && maxLookahead > 0)
                    {
                        var (adv, summary) = FindNextShinyAdvance(seed, node, timeKey, weatherKey, maxLookahead);
                        spkNextShinyAdv = adv;
                        spkNextShinySummary = summary;
                    }

                    results.Add(new LandmarkLiveEntry
                    {
                        SlotIndex = k,
                        LandmarkHash = hash,
                        Seed = seed,
                        Identifier = node.Identifier,
                        Kind = node.Kind,
                        TableName = node.EncounterTableName,
                        Position = node.Position,
                        HasCoords = true,
                        ActivationRate = actRate,
                        ActivationRoll = -1,
                        RareRate = rareRate,
                        RareRoll = rareRoll,
                        IsSparkling = true,
                        CanEncounter = true,
                        IsArmed = false,
                        Species = 0,
                        SpeciesName = "",
                        IsAlpha = false,
                        IsShiny = false,
                        IsSquareShiny = false,
                        RollCountUsed = 0,
                        RollCountAllowed = 0,
                        NatureName = "-",
                        Gender = 255,
                        NextShinyAdvance = spkNextShinyAdv,
                        NextShinySummary = spkNextShinySummary,
                        Extra = $"{node.EncounterTableName} | {node.RewardSummary}",
                        CatalogNode = node,
                    });
                    continue;
                }
            }

            ulong actRoll = rng.NextInt(100);
            bool isArmed = actRoll < (ulong)actRate;
            ulong slotRaw = rng.Next();
            ulong fixedSeed = rng.Next();

            ushort species = 0;
            string spName = "";
            bool isAlpha = false;
            int guaranteedIVs = 0;
            int rolls;

            var slotTable = FindEncounterSlots(node.RawSlots, timeKey, weatherKey);
            if (slotTable is not null)
            {
                (species, isAlpha, spName) = ResolveSlotEntry(slotTable, slotRaw);
                guaranteedIVs = isAlpha ? 3 : 0;
            }

            if (species != 0)
                rolls = RngUtil.GetShinyRollsForSpecies(species, SpawnType.Regular);
            else
                rolls = RngUtil.GetMaxPossibleRolls(SpawnType.Regular);

            int genderRatio = species != 0 ? PersonalTable.LA.GetFormEntry(species, 0).Gender : 127;
            var roll = RngUtil.GenerateFixed(fixedSeed, rolls, guaranteedIVs, genderRatio);

            int nextShinyAdv = -1;
            string nextShinySummary = "";
            if (computeLookahead && maxLookahead > 0)
            {
                var (adv, summary) = FindNextShinyAdvance(seed, node, timeKey, weatherKey, maxLookahead);
                nextShinyAdv = adv;
                nextShinySummary = summary;
            }

            string extra = $"{node.EncounterTableName} | {node.RewardSummary}";

            results.Add(new LandmarkLiveEntry
            {
                SlotIndex = k,
                LandmarkHash = hash,
                Seed = seed,
                Identifier = node.Identifier,
                Kind = node.Kind,
                TableName = node.EncounterTableName,
                Position = node.Position,
                HasCoords = true,
                ActivationRate = actRate,
                ActivationRoll = (int)actRoll,
                RareRate = rareRate,
                RareRoll = rareRoll,
                IsSparkling = false,
                CanEncounter = true,
                IsArmed = isArmed,
                Species = species,
                SpeciesName = spName,
                IsAlpha = isAlpha,
                IsShiny = roll.IsShiny,
                IsSquareShiny = roll.IsSquareShiny,
                EC = roll.EC,
                PID = roll.PID,
                ShinyXor = roll.ShinyXor,
                RollCountUsed = roll.RollCountUsed,
                RollCountAllowed = roll.RollCountAllowed,
                IVs = roll.IVs,
                NatureName = RngUtil.GetNatureName(roll.Nature),
                Ability = roll.Ability,
                Gender = roll.Gender,
                NextShinyAdvance = nextShinyAdv,
                NextShinySummary = nextShinySummary,
                Extra = extra,
                CatalogNode = node,
            });
        }

        results.Sort((a, b) =>
        {
            int rankA = !a.CanEncounter ? 4 : (a.IsArmed && a.IsShiny) ? 0 : a.IsArmed ? 1 : a.IsShiny ? 2 : 3;
            int rankB = !b.CanEncounter ? 4 : (b.IsArmed && b.IsShiny) ? 0 : b.IsArmed ? 1 : b.IsShiny ? 2 : 3;
            int c = rankA.CompareTo(rankB);
            return c != 0 ? c : a.SlotIndex.CompareTo(b.SlotIndex);
        });

        return results;
    }

    private static (int Advance, string Summary) FindNextShinyAdvance(
        ulong startSeed,
        LandmarkNode? node,
        string timeKey,
        string weatherKey,
        int maxLookahead)
    {
        int actRate = node?.ActivationRate ?? 10;
        int rareRate = node?.RareRate ?? 0;
        int rMin = node?.ItemRewardMin ?? 1;
        int rMax = node?.ItemRewardMax ?? 1;
        bool multiItems = node?.MultipleUniqueItems ?? false;

        ulong seed = startSeed;
        for (int adv = 0; adv <= maxLookahead; adv++)
        {
            var rng = new Xoroshiro128Plus(seed);
            bool isSparkling = rareRate > 0 && rng.NextInt(100) < (ulong)rareRate;
            bool hasEnc = !isSparkling && rng.NextInt(100) < (ulong)actRate;
            if (hasEnc)
            {
                ulong slotRaw = rng.Next();
                ulong fixedSeed = rng.Next();
                ushort sp = 0;
                bool isAlpha = false;
                string spName = "Unmapped";
                if (node is not null && node.HasEncounter)
                {
                    var slotTable = FindEncounterSlots(node.RawSlots, timeKey, weatherKey);
                    if (slotTable is not null)
                        (sp, isAlpha, spName) = ResolveSlotEntry(slotTable, slotRaw);
                }

                int rolls = sp != 0 ? RngUtil.GetShinyRollsForSpecies(sp, SpawnType.Regular) : RngUtil.GetMaxPossibleRolls(SpawnType.Regular);
                int gIvs = isAlpha ? 3 : 0;
                int gRatio = sp != 0 ? PersonalTable.LA.GetFormEntry(sp, 0).Gender : 127;
                var roll = RngUtil.GenerateFixed(fixedSeed, rolls, gIvs, gRatio);
                if (roll.IsShiny)
                {
                    string ivStr = string.Join("/", roll.IVs);
                    string tag = roll.IsSquareShiny ? "■" : "★";
                    return (adv, $"{tag} {(isAlpha ? "α-" : "")}{spName} ({ivStr} {RngUtil.GetNatureName(roll.Nature)})");
                }
            }

            int count = rMin != rMax ? (int)rng.NextInt((ulong)(rMax - rMin + 1)) + rMin : rMin;
            if (hasEnc)
                count = 10;
            if (multiItems)
            {
                for (int r = 0; r < count; r++)
                    _ = rng.NextInt(100);
            }
            seed = rng.Next();
        }
        return (-1, "");
    }

    private static string MapTimeKey(GameTime? currentTime)
    {
        if (currentTime is not { } t)
            return "Day";
        return t.Hour switch
        {
            >= 5 and <= 7 => "Dawn",
            >= 8 and <= 16 => "Day",
            >= 17 and <= 19 => "Dusk",
            _ => "Night",
        };
    }

    private static string MapWeatherKey(WeatherType? currentWeather) => (int)(currentWeather ?? WeatherType.Sunny) switch
    {
        0 => "None",
        1 => "Sunny",
        2 => "Cloudy",
        3 => "Rain",
        4 => "Snow",
        5 => "Drought",
        6 => "Fog",
        7 => "Rainstorm",
        8 => "Snowstorm",
        _ => "Sunny",
    };

    private static Dictionary<string, double>? FindEncounterSlots(
        Dictionary<string, Dictionary<string, double>> spSlots,
        string time,
        string weather)
    {
        if (spSlots.TryGetValue($"{time}/{weather}", out var exact) && exact.Count > 0)
            return exact;
        if (spSlots.TryGetValue($"Any Time/{weather}", out var anyTime) && anyTime.Count > 0)
            return anyTime;
        if (spSlots.TryGetValue($"{time}/All Weather", out var anyWeather) && anyWeather.Count > 0)
            return anyWeather;
        if (spSlots.TryGetValue("Any Time/All Weather", out var anyBoth) && anyBoth.Count > 0)
            return anyBoth;
        if (spSlots.TryGetValue("Day/Sunny", out var daySunny) && daySunny.Count > 0)
            return daySunny;

        foreach (var kv in spSlots)
        {
            if (kv.Value.Count > 0)
                return kv.Value;
        }
        return null;
    }

    private static (ushort Species, bool IsAlpha, string DisplayName) ParseSlotKey(string rawKey)
    {
        bool isAlpha = false;
        string rawName = rawKey.Trim();
        if (rawName.StartsWith("Alpha", StringComparison.Ordinal) && rawName.Length > 5)
        {
            isAlpha = true;
            rawName = rawName[5..].Trim();
        }

        string lookup = rawName;
        int paren = lookup.IndexOf('(');
        if (paren > 0)
            lookup = lookup[..paren].Trim();

        ushort species = ResolveSpeciesByName(lookup);
        if (species == 0)
        {
            int dash = lookup.IndexOf('-');
            if (dash > 0)
                species = ResolveSpeciesByName(lookup[..dash].Trim());
        }

        string display = species != 0 ? SpeciesName.GetSpeciesName(species, 2) : rawName;
        return (species, isAlpha, display);
    }

    private static (ushort Species, bool IsAlpha, string DisplayName) ResolveSlotEntry(
        Dictionary<string, double> table,
        ulong slotRandRaw)
    {
        double total = 0;
        foreach (var v in table.Values)
            total += v;
        if (total <= 0)
            return (0, false, "");

        double roll = (slotRandRaw / 18446744073709551616.0) * total;
        string? chosen = null;
        foreach (var kv in table)
        {
            if (roll < kv.Value)
            {
                chosen = kv.Key;
                break;
            }
            roll -= kv.Value;
        }
        chosen ??= table.Keys.LastOrDefault();
        if (string.IsNullOrWhiteSpace(chosen))
            return (0, false, "");
        return ParseSlotKey(chosen);
    }

    private static ushort ResolveSpeciesByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return 0;
        var names = GameInfo.GetStrings(GameLanguage.DefaultLanguage).Species;
        for (int i = 1; i < names.Count; i++)
        {
            if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase))
                return (ushort)i;
        }
        return 0;
    }
}
