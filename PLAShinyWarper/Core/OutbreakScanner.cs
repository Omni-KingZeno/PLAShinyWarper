using PermuteMMO.Lib;
using PKHeX.Core;
using MassOutbreakSet8a = PermuteMMO.Lib.MassOutbreakSet8a;
using MassiveOutbreakSet8a = PermuteMMO.Lib.MassiveOutbreakSet8a;
using MassiveOutbreakArea8a = PermuteMMO.Lib.MassiveOutbreakArea8a;
using MassiveOutbreakSpawnerStatus = PermuteMMO.Lib.MassiveOutbreakSpawnerStatus;

namespace PLAShinyWarper.Core;

public static class OutbreakScanner
{
    private static readonly object PermuteLock = new();

    public static Func<EntityResult, IReadOnlyList<Advance>, bool> BuildCriteria(PermuteCriteriaMode mode) => mode switch
    {
        PermuteCriteriaMode.Shiny => (r, _) => r.IsShiny,
        PermuteCriteriaMode.ShinyAlpha => (r, _) => r is { IsShiny: true, IsAlpha: true },
        PermuteCriteriaMode.Alpha => (r, _) => r.IsAlpha,
        PermuteCriteriaMode.ShinyOrAlpha => (r, _) => r.IsShiny || r.IsAlpha,
        _ => (r, _) => r.IsShiny,
    };

    public static async Task<List<OutbreakEntry>> ScanAllAsync(
        PLAConnection conn,
        bool runPermuter = false,
        PermuteCriteriaMode criteriaMode = PermuteCriteriaMode.Shiny,
        int maxDepth = 15,
        Action<string>? progress = null,
        CancellationToken ct = default)
    {
        progress?.Invoke("Reading Mass Outbreak & MMO blocks...");
        byte[] moData = await conn.ReadMassOutbreakBlockAsync().ConfigureAwait(false);
        byte[] mmoData = await conn.ReadMassiveMassOutbreakBlockAsync().ConfigureAwait(false);

        return await Task.Run(() =>
        {
            var entries = ParseOutbreaks(moData, mmoData);
            progress?.Invoke($"Found {entries.Count} active outbreaks. Evaluating spawns...");

            for (int i = 0; i < entries.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var entry = entries[i];
                EvaluateDirectSpawns(entry);

                if (runPermuter && entry.GroupSeed != 0 && entry.BaseCount >= 4)
                {
                    progress?.Invoke($"Permuting {i + 1}/{entries.Count}: {entry.KindText} {entry.SpeciesName} ({entry.AreaName})...");
                    PermuteEntryInternal(entry, criteriaMode, maxDepth);
                }
            }

            return entries;
        }, ct).ConfigureAwait(false);
    }

    public static List<OutbreakEntry> ParseOutbreaks(byte[] moData, byte[] mmoData)
    {
        var results = new List<OutbreakEntry>();

        if (moData.Length >= MassOutbreakSet8a.SIZE)
        {
            var moSet = new MassOutbreakSet8a(moData);
            for (int i = 0; i < MassOutbreakSet8a.AreaCount; i++)
            {
                var sp = moSet[i];
                if (!sp.HasOutbreak || !sp.IsValid)
                    continue;
                var area = PLAOffsets.GetAreaFromHash(sp.AreaHash) ?? (HisuiArea)i;
                results.Add(new OutbreakEntry
                {
                    IsMMO = false,
                    Area = area,
                    Index = i,
                    Species = sp.DisplaySpecies,
                    Form = sp.DisplayForm,
                    Status = MassiveOutbreakSpawnerStatus.Normal,
                    Position = new Vector3(sp.X, sp.Y, sp.Z),
                    GroupSeed = sp.GroupSeed,
                    CountSeed = sp.CountSeed,
                    BaseTable = sp.DisplaySpecies,
                    BonusTable = 0,
                    BaseCount = sp.BaseCount,
                    BonusCount = 0,
                    SpawnedCount = sp.SpawnedCount,
                });
            }
        }

        if (mmoData.Length >= MassiveOutbreakSet8a.SIZE)
        {
            var mmoSet = new MassiveOutbreakSet8a(mmoData);
            for (int a = 0; a < MassiveOutbreakSet8a.AreaCount; a++)
            {
                var areaBlock = mmoSet[a];
                if (!areaBlock.IsValid || !areaBlock.IsActive)
                    continue;
                var area = PLAOffsets.GetAreaFromHash(areaBlock.AreaHash) ?? (HisuiArea)a;
                for (int s = 0; s < MassiveOutbreakArea8a.SpawnerCount; s++)
                {
                    var sp = areaBlock[s];
                    if (sp.Status == MassiveOutbreakSpawnerStatus.None || sp.DisplaySpecies == 0 || !sp.HasBase)
                        continue;

                    results.Add(new OutbreakEntry
                    {
                        IsMMO = true,
                        Area = area,
                        Index = s,
                        Species = sp.DisplaySpecies,
                        Form = sp.DisplayForm,
                        Status = sp.Status,
                        Position = new Vector3(sp.X, sp.Y, sp.Z),
                        GroupSeed = sp.GroupSeed,
                        CountSeed = sp.CountSeed,
                        BaseTable = sp.BaseTable,
                        BonusTable = sp.BonusTable,
                        BaseCount = sp.BaseCount,
                        BonusCount = sp.BonusCount,
                        SpawnedCount = sp.SpawnedCount,
                        SpawnerNameHash = sp.SpawnerName,
                    });
                }
            }
        }

        return results;
    }

    public static void EvaluateDirectSpawns(OutbreakEntry entry)
    {
        entry.DirectSpawns.Clear();
        entry.BonusSpawns.Clear();
        entry.DirectShinyCount = 0;
        entry.DirectShalphaCount = 0;

        if (entry.GroupSeed == 0 || entry.BaseCount == 0)
            return;

        var type = entry.IsMMO ? SpawnType.MMO : SpawnType.Outbreak;
        ulong table = entry.IsMMO ? entry.BaseTable : entry.Species;

        if (entry.IsMMO && !SpawnGenerator.EncounterTables.ContainsKey(table))
            table = entry.Species;

        try
        {
            var mainRng = new Xoroshiro128Plus(entry.GroupSeed);
            int initCount = Math.Min(4, (int)entry.BaseCount);
            for (int i = 1; i <= initCount; i++)
            {
                ulong subSeed = mainRng.Next();
                ulong alphaSeed = mainRng.Next();
                var ent = SpawnGenerator.Generate(entry.GroupSeed, i, subSeed, alphaSeed, table, type, noAlpha: false);
                if (ent is null) continue;
                entry.DirectSpawns.Add(ent);
                if (ent.IsShiny)
                {
                    entry.DirectShinyCount++;
                    if (ent.IsAlpha) entry.DirectShalphaCount++;
                }
            }

            ulong waveSeed = mainRng.Next();
            var respawnRng = new Xoroshiro128Plus(waveSeed);
            for (int r = 0; r < entry.BaseCount - initCount; r++)
            {
                ulong subSeed = respawnRng.Next();
                ulong alphaSeed = respawnRng.Next();
                ulong nextWaveSeed = respawnRng.Next();
                var ent = SpawnGenerator.Generate(waveSeed, initCount + r + 1, subSeed, alphaSeed, table, type, noAlpha: false);
                if (ent is not null)
                {
                    entry.DirectSpawns.Add(ent);
                    if (ent.IsShiny)
                    {
                        entry.DirectShinyCount++;
                        if (ent.IsAlpha) entry.DirectShalphaCount++;
                    }
                }
                waveSeed = nextWaveSeed;
                respawnRng = new Xoroshiro128Plus(nextWaveSeed);
            }

            if (entry.IsMMO && entry.HasBonus && SpawnGenerator.EncounterTables.ContainsKey(entry.BonusTable))
            {
                ulong bonusSeed = waveSeed;
                var bonusMain = new Xoroshiro128Plus(bonusSeed);
                int bInit = Math.Min(4, (int)entry.BonusCount);
                for (int i = 1; i <= bInit; i++)
                {
                    ulong subSeed = bonusMain.Next();
                    ulong alphaSeed = bonusMain.Next();
                    var ent = SpawnGenerator.Generate(bonusSeed, i, subSeed, alphaSeed, entry.BonusTable, SpawnType.MMO, noAlpha: false);
                    if (ent is null) continue;
                    entry.BonusSpawns.Add(ent);
                    if (ent.IsShiny)
                    {
                        entry.DirectShinyCount++;
                        if (ent.IsAlpha) entry.DirectShalphaCount++;
                    }
                }

                ulong bWave = bonusMain.Next();
                var bRespawn = new Xoroshiro128Plus(bWave);
                for (int r = 0; r < entry.BonusCount - bInit; r++)
                {
                    ulong subSeed = bRespawn.Next();
                    ulong alphaSeed = bRespawn.Next();
                    ulong nextB = bRespawn.Next();
                    var ent = SpawnGenerator.Generate(bWave, bInit + r + 1, subSeed, alphaSeed, entry.BonusTable, SpawnType.MMO, noAlpha: false);
                    if (ent is not null)
                    {
                        entry.BonusSpawns.Add(ent);
                        if (ent.IsShiny)
                        {
                            entry.DirectShinyCount++;
                            if (ent.IsAlpha) entry.DirectShalphaCount++;
                        }
                    }
                    bWave = nextB;
                    bRespawn = new Xoroshiro128Plus(nextB);
                }
            }
        }
        catch (Exception ex)
        {
            entry.Summary = $"Direct eval error: {ExceptionUtil.FormatShort(ex)}";
        }
    }

    public static Task<List<string>> PermuteSingleOutbreakAsync(
        OutbreakEntry entry,
        PermuteCriteriaMode criteriaMode = PermuteCriteriaMode.Shiny,
        int maxDepth = 15)
    {
        return Task.Run(() =>
        {
            PermuteEntryInternal(entry, criteriaMode, maxDepth);
            return entry.PermuteLines;
        });
    }

    private static void PermuteEntryInternal(OutbreakEntry entry, PermuteCriteriaMode criteriaMode, int maxDepth)
    {
        entry.PermuteLines.Clear();
        entry.PermuteResultCount = 0;
        entry.HasPermutedShiny = false;
        entry.HasPermutedShalpha = false;

        if (entry.GroupSeed == 0 || entry.BaseCount == 0)
            return;

        SpawnInfo spawner;
        if (entry.IsMMO)
        {
            ulong baseTable = SpawnGenerator.EncounterTables.ContainsKey(entry.BaseTable) ? entry.BaseTable : entry.Species;
            if (entry.HasBonus && SpawnGenerator.EncounterTables.ContainsKey(entry.BonusTable))
                spawner = SpawnInfo.GetMMO(baseTable, entry.BaseCount, entry.BonusTable, entry.BonusCount);
            else
                spawner = new SpawnInfo(new SpawnCount(4, 4), new SpawnSet(baseTable, entry.BaseCount), SpawnType.MMO);
        }
        else
        {
            spawner = SpawnInfo.GetMO(entry.Species, entry.BaseCount);
        }

        PermuteMeta meta;
        lock (PermuteLock)
        {
            var prev = PermuteMeta.SatisfyCriteria;
            try
            {
                PermuteMeta.SatisfyCriteria = BuildCriteria(criteriaMode);
                meta = Permuter.Permute(spawner, entry.GroupSeed, maxDepth);
            }
            finally
            {
                PermuteMeta.SatisfyCriteria = prev;
            }
        }

        entry.PermuteResultCount = meta.Results.Count;
        entry.HasPermutedShiny = meta.Results.Any(r => r.Entity.IsShiny);
        entry.HasPermutedShalpha = meta.Results.Any(r => r.Entity is { IsShiny: true, IsAlpha: true });
        entry.PermuteLines = meta.GetLines().ToList();
        entry.Summary = meta.HasResults
            ? $"{meta.Results.Count} path(s) found."
            : "No matching paths found.";
        if (entry.SpawnedCount > 0)
        {
            entry.PermuteLines.Insert(0, $"⚠ WARNING: Outbreak already started (SpawnedCount={entry.SpawnedCount}). Reload a save from before approaching it for exact paths.");
            entry.Summary += " (already started)";
        }
    }
}
