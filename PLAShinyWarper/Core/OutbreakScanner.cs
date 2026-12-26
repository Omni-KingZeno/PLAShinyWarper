using System.Text.Json;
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

    public static bool MatchesPathFilter(IReadOnlyList<Advance> advances, PermutePathFilter pathFilter)
    {
        if (pathFilter == PermutePathFilter.AllPaths)
            return true;

        for (int i = 0; i < advances.Count; i++)
        {
            var a = advances[i];
            switch (pathFilter)
            {
                case PermutePathFilter.FeasibleOnly:
                    if (a.IsMultiOblivious || a.IsMultiBeta || a.IsMultiScare)
                        return false;
                    break;
                case PermutePathFilter.FeasibleNoGhosts:
                    if (a.IsMultiOblivious || a.IsMultiBeta || a.IsMultiScare || a >= Advance.G1)
                        return false;
                    break;
                case PermutePathFilter.NoMultiBattles:
                    if (a.IsMultiAny())
                        return false;
                    break;
                case PermutePathFilter.SingleAdvancesOnly:
                    if (a.IsMultiAny() || a >= Advance.G1)
                        return false;
                    break;
            }
        }
        return true;
    }

    public static Func<EntityResult, IReadOnlyList<Advance>, bool> BuildCriteria(
        PermuteCriteriaMode mode,
        PermutePathFilter pathFilter = PermutePathFilter.AllPaths) => mode switch
    {
        PermuteCriteriaMode.Shiny => (r, adv) => r.IsShiny && MatchesPathFilter(adv, pathFilter),
        PermuteCriteriaMode.ShinyAlpha => (r, adv) => r is { IsShiny: true, IsAlpha: true } && MatchesPathFilter(adv, pathFilter),
        PermuteCriteriaMode.Alpha => (r, adv) => r.IsAlpha && MatchesPathFilter(adv, pathFilter),
        PermuteCriteriaMode.ShinyOrAlpha => (r, adv) => (r.IsShiny || r.IsAlpha) && MatchesPathFilter(adv, pathFilter),
        _ => (r, adv) => r.IsShiny && MatchesPathFilter(adv, pathFilter),
    };

    public static async Task<List<OutbreakEntry>> ScanAllAsync(
        PLAConnection conn,
        bool runPermuter = false,
        PermuteCriteriaMode criteriaMode = PermuteCriteriaMode.Shiny,
        PermutePathFilter pathFilter = PermutePathFilter.FeasibleOnly,
        int maxDepth = 15,
        Action<string>? progress = null,
        CancellationToken ct = default,
        HisuiArea? currentArea = null)
    {
        bool onOverworld = await conn.IsOnOverworldAsync().ConfigureAwait(false);
        if (!onOverworld)
        {
            progress?.Invoke("Waiting for overworld load...");
            for (int wait = 0; wait < 5 && !onOverworld; wait++)
            {
                await Task.Delay(1000, ct).ConfigureAwait(false);
                onOverworld = await conn.IsOnOverworldAsync().ConfigureAwait(false);
            }
        }

        progress?.Invoke("Reading Mass Outbreak & MMO blocks...");
        byte[] moData = await conn.ReadMassOutbreakBlockAsync().ConfigureAwait(false);
        byte[] mmoData = await conn.ReadMassiveMassOutbreakBlockAsync().ConfigureAwait(false);
        byte[] spawnerRaw = [];
        try
        {
            (_, spawnerRaw) = await conn.ReadSpawnerTableRawAsync(AreaSpawnerSet8a.EntryCount).ConfigureAwait(false);
        }
        catch { }

        var entries = ParseOutbreaks(moData, mmoData);
        if (spawnerRaw.Length >= Spawner8a.SIZE)
            ReconcileWithLiveSpawners(entries, spawnerRaw, currentArea);

        if (onOverworld && entries.Any(e => (!currentArea.HasValue || e.Area == currentArea.Value) && e.LiveSpawnerGroupId == null))
        {
            int[] retryDelays = [1500, 1200];
            for (int attempt = 0; attempt < retryDelays.Length; attempt++)
            {
                progress?.Invoke("Waiting for live outbreak spawners to initialize...");
                await Task.Delay(retryDelays[attempt], ct).ConfigureAwait(false);

                moData = await conn.ReadMassOutbreakBlockAsync().ConfigureAwait(false);
                mmoData = await conn.ReadMassiveMassOutbreakBlockAsync().ConfigureAwait(false);
                try
                {
                    (_, spawnerRaw) = await conn.ReadSpawnerTableRawAsync(AreaSpawnerSet8a.EntryCount).ConfigureAwait(false);
                }
                catch { }

                entries = ParseOutbreaks(moData, mmoData);
                if (spawnerRaw.Length >= Spawner8a.SIZE)
                    ReconcileWithLiveSpawners(entries, spawnerRaw, currentArea);

                bool allMatched = !entries.Any(e => (!currentArea.HasValue || e.Area == currentArea.Value) && e.LiveSpawnerGroupId == null);
                int activeCount = spawnerRaw.Length >= Spawner8a.SIZE ? CountActiveSpawners(spawnerRaw) : 0;
                if (allMatched || activeCount == 0)
                    break;
            }
        }

        if (!onOverworld)
        {
            foreach (var entry in entries)
            {
                if (entry.LiveSpawnerGroupId == null)
                {
                    entry.IsVerifiedWave1Seed = false;
                    entry.SeedSource = "Outbreak Block (Scanned off-overworld — wait until loaded into camp or Jubilife & rescan!)";
                }
            }
        }

        return await Task.Run(() =>
        {
            progress?.Invoke($"Found {entries.Count} active outbreaks. Evaluating spawns...");

            for (int i = 0; i < entries.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var entry = entries[i];
                EvaluateDirectSpawns(entry);

                if (runPermuter && entry.GroupSeed != 0 && entry.BaseCount >= 4)
                {
                    progress?.Invoke($"Permuting {i + 1}/{entries.Count}: {entry.KindText} {entry.SpeciesName} ({entry.AreaName})...");
                    PermuteEntryInternal(entry, criteriaMode, pathFilter, maxDepth);
                }
            }

            return entries;
        }, ct).ConfigureAwait(false);
    }

    public static async Task<bool> ReconcileSingleEntryAsync(
        PLAConnection conn,
        OutbreakEntry entry,
        HisuiArea? currentArea = null,
        CancellationToken ct = default)
    {
        if (!conn.IsConnected)
            return false;

        if (!await conn.IsOnOverworldAsync().ConfigureAwait(false))
            return false;

        ct.ThrowIfCancellationRequested();

        byte[] spawnerRaw = [];
        try
        {
            (_, spawnerRaw) = await conn.ReadSpawnerTableRawAsync(AreaSpawnerSet8a.EntryCount).ConfigureAwait(false);
        }
        catch
        {
            return false;
        }

        if (spawnerRaw.Length < Spawner8a.SIZE)
            return false;

        ulong oldSeed = entry.GroupSeed;
        string oldSource = entry.SeedSource;
        bool oldVerified = entry.IsVerifiedWave1Seed;

        ReconcileWithLiveSpawners([entry], spawnerRaw, currentArea);

        if (entry.GroupSeed != oldSeed)
            EvaluateDirectSpawns(entry);

        return entry.GroupSeed != oldSeed
            || entry.SeedSource != oldSource
            || entry.IsVerifiedWave1Seed != oldVerified;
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
                    BlockAreaIndex = i,
                    Index = i,
                    Species = sp.DisplaySpecies,
                    Form = sp.DisplayForm,
                    Status = MassiveOutbreakSpawnerStatus.Normal,
                    Position = new Vector3(sp.X, sp.Y, sp.Z),
                    GroupSeed = sp.GroupSeed,
                    RawBlockGroupSeed = sp.GroupSeed,
                    IsVerifiedWave1Seed = sp.SpawnedCount == 0,
                    SeedSource = sp.SpawnedCount == 0
                        ? "Outbreak Block (Untouched Wave-1)"
                        : $"Outbreak Block (Spawned={sp.SpawnedCount})",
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
                        BlockAreaIndex = a,
                        Index = s,
                        Species = sp.DisplaySpecies,
                        Form = sp.DisplayForm,
                        Status = sp.Status,
                        Position = new Vector3(sp.X, sp.Y, sp.Z),
                        GroupSeed = sp.GroupSeed,
                        RawBlockGroupSeed = sp.GroupSeed,
                        IsVerifiedWave1Seed = sp.SpawnedCount == 0,
                        SeedSource = sp.SpawnedCount == 0
                            ? "Outbreak Block (Untouched Wave-1)"
                            : $"Outbreak Block (Spawned={sp.SpawnedCount})",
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

    private static bool IsValidCoord(float x, float y, float z)
        => float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z)
           && x >= -100 && x <= 1500 && z >= -100 && z <= 1500
           && (MathF.Abs(x) >= 0.01f || MathF.Abs(z) >= 0.01f);

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    private static ulong AdvanceAfterInitial4(ulong origSeed)
    {
        var rng = new Xoroshiro128Plus(origSeed);
        for (int i = 0; i < 4; i++)
        {
            _ = rng.Next();
            _ = rng.Next();
        }
        return rng.Next();
    }

    private static int CountActiveSpawners(byte[] spawnerRaw)
    {
        int groupCount = spawnerRaw.Length / Spawner8a.SIZE;
        int active = 0;
        for (int g = 0; g < groupCount; g++)
        {
            var sp = new Spawner8a(spawnerRaw.AsSpan(g * Spawner8a.SIZE, Spawner8a.SIZE));
            if (sp[0].GenerateSeed != 0)
                active++;
        }
        return active;
    }

    public static void ReconcileWithLiveSpawners(List<OutbreakEntry> entries, byte[] spawnerRaw, HisuiArea? currentArea = null)
    {
        int groupCount = spawnerRaw.Length / Spawner8a.SIZE;
        if (groupCount <= 0 || entries.Count == 0)
            return;

        int activeSpawners = CountActiveSpawners(spawnerRaw);

        var candidates = new List<(int GroupId, ulong SpawnerHash, ulong OrigSeed, ulong MetaSeed, bool IsOriginal, bool IsOutbreak, Vector3 Pos)>();
        for (int g = 0; g < groupCount; g++)
        {
            var sp = new Spawner8a(spawnerRaw.AsSpan(g * Spawner8a.SIZE, Spawner8a.SIZE));
            var e0 = sp[0];
            if (e0.GenerateSeed == 0)
                continue;
            var meta = sp.Meta;
            if (!meta.IsOutbreak)
                continue;

            ulong orig = sp.ComputeGroupSeed();
            bool isOrig = sp.IsOriginalSeed(orig);
            var pos = IsValidCoord(e0.Coordinate_00, e0.Coordinate_04, e0.Coordinate_08)
                ? new Vector3(e0.Coordinate_00, e0.Coordinate_04, e0.Coordinate_08)
                : new Vector3(0, 0, 0);

            candidates.Add((g, meta.SpawnerHash, orig, meta.GroupSeed, isOrig, meta.IsOutbreak, pos));
        }

        var usedGroups = new HashSet<int>();

        void ApplyMatch(OutbreakEntry entry, (int GroupId, ulong SpawnerHash, ulong OrigSeed, ulong MetaSeed, bool IsOriginal, bool IsOutbreak, Vector3 Pos) c)
        {
            usedGroups.Add(c.GroupId);
            entry.LiveSpawnerGroupId = c.GroupId;
            if (c.IsOriginal)
            {
                ulong post4 = AdvanceAfterInitial4(c.OrigSeed);
                bool matchesBlock = entry.RawBlockGroupSeed == 0
                    || entry.RawBlockGroupSeed == c.OrigSeed
                    || entry.RawBlockGroupSeed == post4
                    || entry.RawBlockGroupSeed == c.MetaSeed;

                if (matchesBlock)
                {
                    entry.GroupSeed = c.OrigSeed;
                    entry.IsVerifiedWave1Seed = true;
                    if (entry.RawBlockGroupSeed == c.OrigSeed)
                        entry.SeedSource = $"Live Spawner #{c.GroupId} (Verified Wave-1)";
                    else if (entry.RawBlockGroupSeed == post4 || entry.RawBlockGroupSeed == c.MetaSeed)
                        entry.SeedSource = $"Live Spawner #{c.GroupId} (Recovered Wave-1; Block was post-init)";
                    else
                        entry.SeedSource = $"Live Spawner #{c.GroupId} (Recovered Wave-1)";
                }
                else
                {
                    entry.SeedSource = $"Outbreak Block (Live Spawner #{c.GroupId} seed differed: {c.OrigSeed:X16})";
                }
            }
            else
            {
                entry.IsVerifiedWave1Seed = false;
                entry.SeedSource = $"Live Spawner #{c.GroupId} (Partially Cleared — reload pre-approach save!)";
            }
        }

        if (candidates.Count > 0)
        {
            // Pass 1a: MMOs exact SpawnerNameHash match across all areas
            foreach (var entry in entries)
            {
                if (!entry.IsMMO || entry.SpawnerNameHash == 0)
                    continue;

                for (int i = 0; i < candidates.Count; i++)
                {
                    var c = candidates[i];
                    if (usedGroups.Contains(c.GroupId))
                        continue;
                    if (c.SpawnerHash == entry.SpawnerNameHash)
                    {
                        ApplyMatch(entry, c);
                        break;
                    }
                }
            }

            // Pass 1b: MMOs coordinate proximity fallback (currentArea guarded)
            foreach (var entry in entries)
            {
                if (!entry.IsMMO || entry.LiveSpawnerGroupId.HasValue)
                    continue;
                if (currentArea.HasValue && entry.Area != currentArea.Value)
                    continue;

                int matchIdx = -1;
                if (IsValidCoord(entry.Position.x, entry.Position.y, entry.Position.z))
                {
                    float bestDist = 40f;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        var c = candidates[i];
                        if (usedGroups.Contains(c.GroupId) || !c.IsOutbreak)
                            continue;
                        if (!IsValidCoord(c.Pos.x, c.Pos.y, c.Pos.z))
                            continue;
                        float dist = HorizontalDistance(c.Pos, entry.Position);
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            matchIdx = i;
                        }
                    }
                }

                if (matchIdx >= 0)
                    ApplyMatch(entry, candidates[matchIdx]);
            }

            // Pass 2: MOs (proximity match first, then single unmatched outbreak spawner fallback)
            int moTotalCount = entries.Count(e => !e.IsMMO && (!currentArea.HasValue || e.Area == currentArea.Value));
            foreach (var entry in entries)
            {
                if (entry.IsMMO)
                    continue;
                if (currentArea.HasValue && entry.Area != currentArea.Value)
                    continue;

                int matchIdx = -1;
                if (IsValidCoord(entry.Position.x, entry.Position.y, entry.Position.z))
                {
                    float bestDist = 60f;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        var c = candidates[i];
                        if (usedGroups.Contains(c.GroupId) || !c.IsOutbreak)
                            continue;
                        if (!IsValidCoord(c.Pos.x, c.Pos.y, c.Pos.z))
                            continue;
                        float dist = HorizontalDistance(c.Pos, entry.Position);
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            matchIdx = i;
                        }
                    }
                }

                if (matchIdx < 0)
                {
                    var unmatchedOutbreaks = new List<int>();
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        var c = candidates[i];
                        if (!usedGroups.Contains(c.GroupId) && c.IsOutbreak)
                            unmatchedOutbreaks.Add(i);
                    }

                    if (unmatchedOutbreaks.Count == 1)
                    {
                        var c = candidates[unmatchedOutbreaks[0]];
                        ulong post4 = AdvanceAfterInitial4(c.OrigSeed);
                        if (entry.RawBlockGroupSeed == c.OrigSeed ||
                            entry.RawBlockGroupSeed == post4 ||
                            entry.RawBlockGroupSeed == c.MetaSeed ||
                            moTotalCount == 1)
                        {
                            matchIdx = unmatchedOutbreaks[0];
                        }
                    }
                }

                if (matchIdx >= 0)
                    ApplyMatch(entry, candidates[matchIdx]);
            }
        }

        if (activeSpawners >= 10)
        {
            HisuiArea? loadedFieldArea = entries.FirstOrDefault(e => e.LiveSpawnerGroupId.HasValue)?.Area ?? currentArea;
            if (loadedFieldArea.HasValue)
            {
                foreach (var entry in entries)
                {
                    if (entry.Area == loadedFieldArea.Value && entry.LiveSpawnerGroupId == null)
                    {
                        entry.IsVerifiedWave1Seed = false;
                        entry.SeedSource = $"Outbreak Block (Live spawner not loaded yet — wait 2s in overworld & rescan! Spawned={entry.SpawnedCount})";
                    }
                }
            }
        }
    }

    public static string BuildSpawnerJson(OutbreakEntry entry)
    {
        ulong baseTable = entry.IsMMO ? entry.BaseTable : 0UL;
        ulong bonusTable = entry.IsMMO && entry.HasBonus ? entry.BonusTable : 0UL;
        int bonusCount = entry.IsMMO && entry.HasBonus ? entry.BonusCount : 0;

        var obj = new UserEnteredSpawnInfo
        {
            Species = entry.Species,
            Seed = entry.GroupSeed.ToString(),
            BaseCount = entry.BaseCount,
            BaseTable = $"0x{baseTable:X16}",
            BonusCount = bonusCount,
            BonusTable = $"0x{bonusTable:X16}",
        };
        return JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true });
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
        PermutePathFilter pathFilter = PermutePathFilter.FeasibleOnly,
        int maxDepth = 15)
    {
        return Task.Run(() =>
        {
            PermuteEntryInternal(entry, criteriaMode, pathFilter, maxDepth);
            return entry.PermuteLines;
        });
    }

    private static void PermuteEntryInternal(
        OutbreakEntry entry,
        PermuteCriteriaMode criteriaMode,
        PermutePathFilter pathFilter,
        int maxDepth)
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
                PermuteMeta.SatisfyCriteria = BuildCriteria(criteriaMode, pathFilter);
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
            : (pathFilter != PermutePathFilter.AllPaths ? $"No matching paths ({pathFilter})." : "No matching paths found.");
        if (meta.Results.Any(r => r.Advances.Any(a => a >= Advance.G1)))
            entry.PermuteLines.Insert(0, "ℹ Ghost step tip: G1/G2/G3 = clear 1–3 of the last 4 in Wave 1, move out of render distance & return, then CR.");

        if (!SaveFileParameter.UseSaveFileShinyRolls)
            entry.PermuteLines.Insert(0, "ℹ Note: Trainer Pokédex/Charm not synced — using max default shiny rolls. Click 'Sync Dex/Charm' for exact rolls.");

        if (!entry.IsVerifiedWave1Seed)
        {
            entry.PermuteLines.Insert(0, $"⚠ WARNING: Unverified Wave-1 seed ({entry.SeedSource}). Wait until loaded in camp/Jubilife & rescan, or reload a pre-approach save.");
            entry.Summary += " (unverified seed)";
        }
    }
}
