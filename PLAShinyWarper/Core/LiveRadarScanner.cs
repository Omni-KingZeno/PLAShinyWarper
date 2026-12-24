using System.Buffers.Binary;
using PermuteMMO.Lib;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public static class LiveRadarScanner
{
    public static async Task<List<LiveSpawnEntry>> ScanAreaSpawnersAsync(
        PLAConnection conn,
        HisuiArea area,
        bool computeLookahead = false,
        int maxLookahead = 120,
        int maxGroups = 480,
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
        int groupCount = raw.Length / PLAOffsets.SpawnerStride;

        for (int g = 0; g < groupCount; g++)
        {
            ct.ThrowIfCancellationRequested();
            int baseOff = g * PLAOffsets.SpawnerStride;
            var span = raw.AsSpan(baseOff, PLAOffsets.SpawnerStride);

            ulong genSeed = BinaryPrimitives.ReadUInt64LittleEndian(span[0x20..]);
            if (genSeed == 0)
                continue;

            float x = BinaryPrimitives.ReadSingleLittleEndian(span[0x00..]);
            float y = BinaryPrimitives.ReadSingleLittleEndian(span[0x04..]);
            float z = BinaryPrimitives.ReadSingleLittleEndian(span[0x08..]);
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z))
                continue;
            if (x < -100 || x > 1500 || z < -100 || z > 1500 || y < -200 || y > 1500)
                continue;
            if (MathF.Abs(x) < 0.01f && MathF.Abs(z) < 0.01f)
                continue;

            ulong mmoSeed = BinaryPrimitives.ReadUInt64LittleEndian(span[0x408..]);
            ulong spawnerHash = BinaryPrimitives.ReadUInt64LittleEndian(span[0x410..]);
            ulong groupSeed = unchecked(genSeed - PLAOffsets.GroupSeedSubConst);

            string category = "Regular";
            string label = $"Group #{g}";
            ushort species = 0;
            bool guaranteedAlpha = false;
            int guaranteedIVs = 0;

            if (PLAOffsets.KnownLegendHashes.TryGetValue(spawnerHash, out var legendName))
            {
                category = "Legend";
                label = legendName;
                guaranteedIVs = legendName.StartsWith("Phione", StringComparison.OrdinalIgnoreCase) ? 0 : 3;
                species = ResolveSpeciesByName(legendName.Split(' ')[0]);
            }
            else if (g < alphas.Length)
            {
                category = "StaticAlpha";
                label = $"α-{alphas[g]}";
                guaranteedAlpha = true;
                guaranteedIVs = 3;
                species = ResolveSpeciesByName(alphas[g]);
            }
            else if (mmoSeed != 0)
            {
                category = "Outbreak";
                label = $"Outbreak Group #{g}";
            }

            int rolls = category == "Legend"
                ? 1
                : species != 0
                    ? RngUtil.GetShinyRollsForSpecies(species, category == "Outbreak" ? SpawnType.MMO : SpawnType.Regular)
                    : (SaveFileParameter.HasCharm ? 4 : 1);

            int genderRatio = species != 0 ? PersonalTable.LA.GetFormEntry(species, 0).Gender : 127;
            var roll = RngUtil.PeekSpawnerFirstRoll(groupSeed, rolls, guaranteedIVs, genderRatio);

            int nextShiny = -1;
            if (computeLookahead && category != "Legend")
                nextShiny = RngUtil.FindNextShinyAdvance(groupSeed, rolls, guaranteedIVs, maxLookahead, genderRatio);

            entries.Add(new LiveSpawnEntry
            {
                GroupId = g,
                SpawnerHash = spawnerHash,
                GeneratorSeed = genSeed,
                GroupSeed = groupSeed,
                MmoSeed = mmoSeed,
                Position = new Vector3(x, y, z),
                Label = label,
                Category = category,
                Species = species,
                SpeciesName = species != 0 ? SpeciesName.GetSpeciesName(species, 2) : label,
                IsShiny = category != "Legend" && roll.IsShiny,
                IsSquareShiny = category != "Legend" && roll.IsSquareShiny,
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
                Extra = mmoSeed != 0 ? $"MMO Seed: {mmoSeed:X16}" : $"Hash: {spawnerHash:X16}",
            });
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

