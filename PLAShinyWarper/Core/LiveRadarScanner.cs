using System.Buffers.Binary;
using PermuteMMO.Lib;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public static class LiveRadarScanner
{
    private static Dictionary<ulong, string>? _multiHashLabels;

    private static Dictionary<ulong, string> GetMultiHashLabels()
    {
        if (_multiHashLabels is not null)
            return _multiHashLabels;
        var map = new Dictionary<ulong, string>();
        foreach (var preset in MultiSpawnerPermuter.Presets)
        {
            foreach (var h in preset.KnownHashes)
                map.TryAdd(h, preset.Name);
        }
        _multiHashLabels = map;
        return map;
    }

    private static bool IsValidCoord(float x, float y, float z)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z))
            return false;
        if (x < -100 || x > 1500 || z < -100 || z > 1500 || y < -200 || y > 1500)
            return false;
        return MathF.Abs(x) >= 0.01f || MathF.Abs(z) >= 0.01f;
    }

    public static async Task<List<LiveSpawnEntry>> ScanAreaSpawnersAsync(
        PLAConnection conn,
        HisuiArea area,
        bool computeLookahead = false,
        int maxLookahead = 120,
        int maxGroups = AreaSpawnerSet8a.EntryCount,
        CancellationToken ct = default)
    {
        var (_, raw) = await conn.ReadSpawnerTableRawAsync(maxGroups).ConfigureAwait(false);
        return await Task.Run(() => ParseSpawnerTable(raw, area, computeLookahead, maxLookahead, ct), ct).ConfigureAwait(false);
    }

    public static List<LiveSpawnEntry> ParseSpawnerTable(
        byte[] raw,
        HisuiArea area,
        bool computeLookahead = false,
        int maxLookahead = 120,
        CancellationToken ct = default)
    {
        var entries = new List<LiveSpawnEntry>();
        var alphas = PLAOffsets.GetStaticAlphas(area);
        var multiLabels = GetMultiHashLabels();
        int groupCount = raw.Length / Spawner8a.SIZE;

        for (int g = 0; g < groupCount; g++)
        {
            ct.ThrowIfCancellationRequested();
            int baseOff = g * Spawner8a.SIZE;
            var span = raw.AsSpan(baseOff, Spawner8a.SIZE);
            var spawner = new Spawner8a(span);
            var meta = spawner.Meta;

            string category = "Regular";
            string baseLabel = $"Group #{g}";
            ushort species = 0;
            bool guaranteedAlpha = false;
            int guaranteedIVs = 0;

            if (PLAOffsets.KnownLegendHashes.TryGetValue(meta.SpawnerHash, out var legendName))
            {
                category = "Legend";
                baseLabel = legendName;
                guaranteedIVs = legendName.StartsWith("Phione", StringComparison.OrdinalIgnoreCase) ? 0 : 3;
                species = ResolveSpeciesByName(legendName.Split(' ')[0]);
            }
            else if (g < alphas.Length)
            {
                category = "StaticAlpha";
                baseLabel = $"α-{alphas[g]}";
                guaranteedAlpha = true;
                guaranteedIVs = 3;
                species = ResolveSpeciesByName(alphas[g]);
            }
            else if (meta.IsOutbreak)
            {
                category = "Outbreak";
                baseLabel = $"Outbreak Group #{g}";
            }
            else if (multiLabels.TryGetValue(meta.SpawnerHash, out var presetName))
            {
                baseLabel = $"Multi: {presetName} (#{g})";
            }

            ulong slot0GenSeed = spawner[0].GenerateSeed;
            ulong origGroupSeed = slot0GenSeed != 0 ? spawner.ComputeGroupSeed() : meta.GroupSeed;
            bool isOrig = slot0GenSeed != 0 && spawner.IsOriginalSeed(origGroupSeed);
            ulong displayGroupSeed = isOrig ? origGroupSeed : (meta.GroupSeed != 0 ? meta.GroupSeed : origGroupSeed);

            var e0 = spawner[0];
            Vector3 fallbackCoords = IsValidCoord(e0.Coordinate_00, e0.Coordinate_04, e0.Coordinate_08)
                ? new Vector3(e0.Coordinate_00, e0.Coordinate_04, e0.Coordinate_08)
                : new Vector3(0, 0, 0);

            bool emittedForGroup = false;
            for (int s = 0; s < Spawner8a.EntryCount; s++)
            {
                var slot = spawner[s];
                if (slot.IsEmpty != 0 || slot.IsDead != 0 || slot.GenerateSeed == 0)
                    continue;

                Vector3 pos = IsValidCoord(slot.Coordinate_00, slot.Coordinate_04, slot.Coordinate_08)
                    ? new Vector3(slot.Coordinate_00, slot.Coordinate_04, slot.Coordinate_08)
                    : fallbackCoords;

                var spawnType = category == "Outbreak" ? SpawnType.MMO : SpawnType.Regular;
                int rolls;
                bool usedSeenRolls = false;
                if (category == "Legend")
                {
                    rolls = 1;
                }
                else if (slot.IsSeen != 0 && slot.FixedShinyRolls > 0)
                {
                    rolls = slot.FixedShinyRolls;
                    usedSeenRolls = true;
                }
                else if (species != 0)
                {
                    rolls = RngUtil.GetShinyRollsForSpecies(species, spawnType);
                }
                else
                {
                    rolls = RngUtil.GetMaxPossibleRolls(spawnType);
                }

                var slotRng = new Xoroshiro128Plus(slot.GenerateSeed);
                _ = slotRng.Next();
                ulong fixedSeed = slotRng.Next();
                int genderRatio = species != 0 ? PersonalTable.LA.GetFormEntry(species, 0).Gender : 127;
                var roll = RngUtil.GenerateFixed(fixedSeed, rolls, guaranteedIVs, genderRatio);

                int nextShiny = -1;
                if (!emittedForGroup && computeLookahead && category != "Legend")
                {
                    ulong lookaheadSeed = meta.GroupSeed != 0 ? meta.GroupSeed : displayGroupSeed;
                    nextShiny = RngUtil.FindNextShinyAdvance(lookaheadSeed, rolls, guaranteedIVs, maxLookahead, genderRatio);
                }
                emittedForGroup = true;

                string label = spawner.Count > 1 || s > 0 ? $"{baseLabel} [Slot {s + 1}]" : baseLabel;
                bool isShiny = category != "Legend" && roll.IsShiny;
                bool isSquareShiny = category != "Legend" && roll.IsSquareShiny;
                int baseUnseenRolls = SaveFileParameter.HasCharm ? 4 : 1;
                string extra = usedSeenRolls
                    ? $"Seen (Rolls:{rolls}) | Hash: {meta.SpawnerHash:X16}"
                    : (isShiny && species == 0 && roll.RollCountUsed > baseUnseenRolls)
                        ? $"Needs Lv10/Perf (Roll {roll.RollCountUsed}/{rolls}) | Hash: {meta.SpawnerHash:X16}"
                        : $"Hash: {meta.SpawnerHash:X16}";

                entries.Add(new LiveSpawnEntry
                {
                    GroupId = g,
                    SpawnerHash = meta.SpawnerHash,
                    GeneratorSeed = slot.GenerateSeed,
                    GroupSeed = displayGroupSeed,
                    MmoSeed = meta.GroupSeed,
                    Position = pos,
                    Label = label,
                    Category = category,
                    Species = species,
                    SpeciesName = species != 0 ? SpeciesName.GetSpeciesName(species, 2) : label,
                    IsShiny = isShiny,
                    IsSquareShiny = isSquareShiny,
                    IsAlpha = guaranteedAlpha,
                    EC = roll.EC,
                    PID = roll.PID,
                    ShinyXor = roll.ShinyXor,
                    RollCountUsed = roll.RollCountUsed,
                    RollCountAllowed = roll.RollCountAllowed,
                    IVs = roll.IVs,
                    NatureName = RngUtil.GetNatureName(roll.Nature),
                    Ability = roll.Ability,
                    Gender = roll.Gender,
                    NextShinyAdvance = nextShiny,
                    Extra = extra,
                });
            }
        }

        return entries;
    }

    public static async Task<List<LiveSpawnEntry>> ScanDistortionsAsync(
        PLAConnection conn,
        HisuiArea area,
        CancellationToken ct = default)
    {
        var list = new List<LiveSpawnEntry>();
        var (count, _, rareSum, commonSum) = PLAOffsets.GetDistortionInfo(area);

        for (int i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            ulong groupSeed = await conn.ReadDistortionSeedAsync(area, i).ConfigureAwait(false);
            if (groupSeed == 0)
                continue;

            int effRareSum = (area == HisuiArea.CrimsonMirelands && i >= 13 && i <= 15) ? 118 : rareSum;
            var mainRng = new Xoroshiro128Plus(groupSeed);
            ulong slotSeed = mainRng.Next();
            var slotRng = new Xoroshiro128Plus(slotSeed);
            double slotRoll = slotRng.Next() / 18446744073709551616.0;
            ulong genSeed = slotRng.Next();

            // Match NotForkBot.NET ReadDistortionSeed: slots 0, 4, 8, 12, 16, 20, 24 are Common; all others are Rare.
            bool isCommon = (i % 4 == 0);
            bool isRare = !isCommon;
            var (species, isAlpha) = isRare
                ? PLAOffsets.GetRareDistortionSpecies(area, slotRoll * effRareSum)
                : PLAOffsets.GetCommonDistortionSpecies(area, slotRoll * commonSum);

            int rolls = RngUtil.GetShinyRollsForSpecies(species, SpawnType.Regular);
            int gIvs = isAlpha ? 3 : 0;
            int genderRatio = species != 0 ? PersonalTable.LA.GetFormEntry(species, 0).Gender : 127;
            var roll = RngUtil.GenerateFixed(genSeed, rolls, gIvs, genderRatio);
            var pos = PLAOffsets.GetDistortionCoords(area, i + 1);
            string locName = PLAOffsets.GetDistortionLocationName(area, i + 1);
            string spName = species != 0 ? SpeciesName.GetSpeciesName(species, 2) : $"Slot #{i}";

            list.Add(new LiveSpawnEntry
            {
                GroupId = i,
                GeneratorSeed = unchecked(groupSeed + PLAOffsets.GroupSeedSubConst),
                GroupSeed = groupSeed,
                Position = pos,
                Label = $"{(isAlpha ? "α-" : "")}{spName} ({locName})",
                Category = "Distortion",
                Species = species,
                SpeciesName = spName,
                IsShiny = roll.IsShiny,
                IsSquareShiny = roll.IsSquareShiny,
                IsAlpha = isAlpha,
                EC = roll.EC,
                PID = roll.PID,
                ShinyXor = roll.ShinyXor,
                RollCountUsed = roll.RollCountUsed,
                RollCountAllowed = roll.RollCountAllowed,
                IVs = roll.IVs,
                NatureName = RngUtil.GetNatureName(roll.Nature),
                Ability = roll.Ability,
                Gender = roll.Gender,
                Extra = $"{(isRare ? "Rare" : "Common")} Distortion @ {locName}",
            });
        }

        return list;
    }

    public sealed class StaticAlphaMatch
    {
        public int GroupId { get; init; }
        public ushort Species { get; init; }
        public string SpeciesName { get; init; } = "";
        public string Label { get; init; } = "";
        public int Advance { get; init; }
        public ulong GroupSeed { get; init; }
        public Vector3 Position { get; init; }
        public FixedRollResult Roll { get; init; }
        public string ShinyTag => Roll.IsSquareShiny ? "■" : Roll.IsShiny ? "★" : "";
        public string IVString => string.Join("/", Roll.IVs);
        public string NatureName => RngUtil.GetNatureName(Roll.Nature);
    }

    public sealed record StaticAlphaScanSummary(int TotalAlphas, int CheckedAlphas, int ActiveSeeds, List<StaticAlphaMatch> Matches);

    public static async Task<StaticAlphaScanSummary> ScanStaticAlphasAsync(
        PLAConnection conn,
        HisuiArea area,
        int maxAdvances,
        HuntFilter filter,
        CancellationToken ct = default)
    {
        var alphas = PLAOffsets.GetStaticAlphas(area);
        if (alphas.Length == 0)
            return new StaticAlphaScanSummary(0, 0, 0, []);

        var (_, raw) = await conn.ReadSpawnerTableRawAsync(alphas.Length).ConfigureAwait(false);
        return await Task.Run(() => ParseStaticAlphas(raw, area, maxAdvances, filter, ct), ct).ConfigureAwait(false);
    }

    public static StaticAlphaScanSummary ParseStaticAlphas(
        byte[] raw,
        HisuiArea area,
        int maxAdvances,
        HuntFilter filter,
        CancellationToken ct = default)
    {
        var alphas = PLAOffsets.GetStaticAlphas(area);
        int groupCount = Math.Min(alphas.Length, raw.Length / Spawner8a.SIZE);
        int checkedAlphas = 0;
        int activeSeeds = 0;
        var matches = new List<StaticAlphaMatch>();

        for (int g = 0; g < groupCount; g++)
        {
            ct.ThrowIfCancellationRequested();
            ushort species = ResolveSpeciesByName(alphas[g]);
            if (filter.SpeciesFilter.Count > 0 && !filter.SpeciesFilter.Contains(species))
                continue;

            checkedAlphas++;
            var spawner = new Spawner8a(raw.AsSpan(g * Spawner8a.SIZE, Spawner8a.SIZE));
            var meta = spawner.Meta;
            var slot0 = spawner[0];
            bool slot0Active = slot0.IsEmpty == 0 && slot0.IsDead == 0 && slot0.GenerateSeed != 0;
            if (!slot0Active && meta.GroupSeed == 0)
                continue;

            activeSeeds++;
            int rolls = (slot0.IsSeen != 0 && slot0.FixedShinyRolls > 0)
                ? slot0.FixedShinyRolls
                : RngUtil.GetShinyRollsForSpecies(species, SpawnType.Regular);
            int genderRatio = species != 0 ? PersonalTable.LA.GetFormEntry(species, 0).Gender : 127;
            const int guaranteedIVs = 3;
            Vector3 pos = IsValidCoord(slot0.Coordinate_00, slot0.Coordinate_04, slot0.Coordinate_08)
                ? new Vector3(slot0.Coordinate_00, slot0.Coordinate_04, slot0.Coordinate_08)
                : new Vector3(0, 0, 0);
            ulong displayGroupSeed = slot0.GenerateSeed != 0 ? spawner.ComputeGroupSeed() : meta.GroupSeed;
            string spName = species != 0 ? SpeciesName.GetSpeciesName(species, 2) : alphas[g];
            string label = $"α-{alphas[g]}";

            if (slot0Active)
            {
                var slotRng = new Xoroshiro128Plus(slot0.GenerateSeed);
                _ = slotRng.Next();
                ulong fixedSeed = slotRng.Next();
                var roll0 = RngUtil.GenerateFixed(fixedSeed, rolls, guaranteedIVs, genderRatio);
                if (RngUtil.MatchesRollFilter(roll0, filter))
                {
                    matches.Add(new StaticAlphaMatch
                    {
                        GroupId = g,
                        Species = species,
                        SpeciesName = spName,
                        Label = label,
                        Advance = 0,
                        GroupSeed = displayGroupSeed,
                        Position = pos,
                        Roll = roll0,
                    });
                    continue;
                }
            }

            ulong lookaheadSeed = 0;
            int startAdv = slot0Active ? 1 : 0;
            if (meta.GroupSeed != 0)
            {
                lookaheadSeed = meta.GroupSeed;
            }
            else if (slot0Active)
            {
                ulong orig = spawner.ComputeGroupSeed();
                var r = new Xoroshiro128Plus(orig);
                _ = r.Next();
                _ = r.Next();
                lookaheadSeed = r.Next();
                startAdv = 1;
            }

            if (maxAdvances >= startAdv && lookaheadSeed != 0)
            {
                var hit = RngUtil.FindFirstMatchingAdvance(lookaheadSeed, startAdv, maxAdvances, rolls, guaranteedIVs, genderRatio, filter);
                if (hit is { } h)
                {
                    matches.Add(new StaticAlphaMatch
                    {
                        GroupId = g,
                        Species = species,
                        SpeciesName = spName,
                        Label = label,
                        Advance = h.Advance,
                        GroupSeed = displayGroupSeed,
                        Position = pos,
                        Roll = h.Roll,
                    });
                }
            }
        }

        matches.Sort((a, b) =>
        {
            int c = a.Advance.CompareTo(b.Advance);
            return c != 0 ? c : a.GroupId.CompareTo(b.GroupId);
        });

        return new StaticAlphaScanSummary(alphas.Length, checkedAlphas, activeSeeds, matches);
    }

    public static bool MatchesFilter(LiveSpawnEntry e, HuntFilter f)
    {
        if (f.RequireShiny && !e.IsShiny) return false;
        if (f.SquareShinyOnly && !e.IsSquareShiny) return false;
        if (f.RequireAlpha && !e.IsAlpha) return false;
        if (f.StaticAlphasOnly && e.Category != "StaticAlpha") return false;
        if (f.OutbreaksOnly && e.Category != "Outbreak") return false;
        if (f.MinPerfectIVs > 0 && e.PerfectIVCount < f.MinPerfectIVs) return false;
        if (f.SpeciesFilter.Count > 0 && !f.SpeciesFilter.Contains(e.Species)) return false;
        return true;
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

