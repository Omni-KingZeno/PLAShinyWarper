using System.Text;
using PermuteMMO.Lib;
using PKHeX.Core;
using MassOutbreakSpawner8a = PermuteMMO.Lib.MassOutbreakSpawner8a;
using MassiveOutbreakSpawner8a = PermuteMMO.Lib.MassiveOutbreakSpawner8a;
using MassiveOutbreakSpawnerStatus = PermuteMMO.Lib.MassiveOutbreakSpawnerStatus;

namespace PLAShinyWarper.Core;

public sealed class MmoTraceRecorder
{
    private readonly object _logLock = new();
    private readonly StringBuilder _sb = new();
    private CancellationTokenSource? _cts;
    private Task? _pollTask;
    private OutbreakEntry? _entry;

    public bool IsRecording => _pollTask is { IsCompleted: false };
    public int EventCount { get; private set; }
    public string? LastSavedFilePath { get; private set; }

    public event Action<string>? OnStatus;

    public void Start(
        PLAConnection conn,
        OutbreakEntry entry,
        HisuiArea currentArea,
        PermuteCriteriaMode criteria,
        PermutePathFilter pathFilter,
        int maxDepth)
    {
        if (IsRecording)
            return;

        _entry = entry;
        EventCount = 0;
        LastSavedFilePath = null;
        lock (_logLock)
            _sb.Clear();

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        WriteHeader(conn, entry, currentArea, criteria, pathFilter, maxDepth);
        OnStatus?.Invoke($"Recording trace for {entry.KindText} {entry.SpeciesName} (0 events)...");

        _pollTask = Task.Run(() => PollLoopAsync(conn, entry, ct), ct);
    }

    public async Task<string?> StopAndSaveAsync()
    {
        var cts = _cts;
        var task = _pollTask;
        _cts = null;
        _pollTask = null;

        if (cts is not null)
        {
            cts.Cancel();
            if (task is not null)
            {
                try { await task.ConfigureAwait(false); } catch { }
            }
            cts.Dispose();
        }

        string safeSpecies = MakeSafeFileName(_entry?.SpeciesName ?? "Unknown");
        string fileName = $"mmo_trace_{safeSpecies}_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Traces");
        Directory.CreateDirectory(dir);
        string fullPath = Path.Combine(dir, fileName);

        string content;
        lock (_logLock)
        {
            _sb.AppendLine();
            _sb.AppendLine("========================================================================");
            _sb.AppendLine($"TRACE STOPPED: {DateTime.Now:yyyy-MM-dd HH:mm:ss} | Total events: {EventCount}");
            _sb.AppendLine("========================================================================");
            content = _sb.ToString();
        }

        await File.WriteAllTextAsync(fullPath, content, Encoding.UTF8).ConfigureAwait(false);
        LastSavedFilePath = fullPath;
        OnStatus?.Invoke($"Trace saved ({EventCount} events): {fileName}");
        return fullPath;
    }

    private void WriteHeader(
        PLAConnection conn,
        OutbreakEntry entry,
        HisuiArea currentArea,
        PermuteCriteriaMode criteria,
        PermutePathFilter pathFilter,
        int maxDepth)
    {
        lock (_logLock)
        {
            _sb.AppendLine("========================================================================");
            _sb.AppendLine("PLAShinyWarper MMO / Outbreak Forensic Step Trace");
            _sb.AppendLine("========================================================================");
            _sb.AppendLine($"Started:            {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
            _sb.AppendLine($"Connection:         {conn.ConnectionLabel}");
            _sb.AppendLine($"UI CurrentArea:     {PLAOffsets.GetAreaDisplayName(currentArea)}");
            _sb.AppendLine($"Outbreak Kind:      {entry.KindText} ({(entry.IsMMO ? "MMO" : "MO")})");
            _sb.AppendLine($"Outbreak Area:      {entry.AreaName} (BlockAreaIndex={entry.BlockAreaIndex}, Index={entry.Index})");
            _sb.AppendLine($"Species / Form:     {entry.SpeciesName} (#{entry.Species}, Form {entry.Form})");
            _sb.AppendLine($"Status:             {entry.StatusText}");
            _sb.AppendLine($"Wave Counts:        Base={entry.BaseCount}, Bonus={entry.BonusCount}, Spawned={entry.SpawnedCount}");
            _sb.AppendLine($"Coords:             {entry.CoordsText}");
            _sb.AppendLine($"BaseTable:          0x{entry.BaseTable:X16} (InDict={SpawnGenerator.EncounterTables.ContainsKey(entry.BaseTable)})");
            _sb.AppendLine($"BonusTable:         0x{entry.BonusTable:X16} (InDict={SpawnGenerator.EncounterTables.ContainsKey(entry.BonusTable)})");
            _sb.AppendLine($"SpawnerNameHash:    0x{entry.SpawnerNameHash:X16}");
            _sb.AppendLine($"RawBlockGroupSeed:  0x{entry.RawBlockGroupSeed:X16}");
            _sb.AppendLine($"Active GroupSeed:   0x{entry.GroupSeed:X16}");
            _sb.AppendLine($"SeedSource:         {entry.SeedSource}");
            _sb.AppendLine($"IsVerifiedWave1:    {entry.IsVerifiedWave1Seed}");
            _sb.AppendLine($"LiveSpawnerGroupId: {(entry.LiveSpawnerGroupId.HasValue ? entry.LiveSpawnerGroupId.Value.ToString() : "null")}");
            _sb.AppendLine($"Filter Settings:    Criteria={criteria}, PathFilter={pathFilter}, MaxDepth={maxDepth}");
            _sb.AppendLine();

            _sb.AppendLine("--- TRAINER & POKEDEX ROLL BREAKDOWN ---");
            _sb.AppendLine($"HasSyncedTrainer={conn.HasSyncedTrainer}, Conn.HasShinyCharm={conn.HasShinyCharm}, Complete={conn.CompleteDexCount}, Perfect={conn.PerfectDexCount}");
            _sb.AppendLine($"SaveFileParameter.UseSaveFileShinyRolls={SaveFileParameter.UseSaveFileShinyRolls}, SaveFileParameter.HasCharm={SaveFileParameter.HasCharm}");
            foreach (string line in BuildDexBreakdownLines(entry))
                _sb.AppendLine("  " + line);
            _sb.AppendLine();

            _sb.AppendLine("--- PERMUTEMMO spawner.json ---");
            _sb.AppendLine(OutbreakScanner.BuildSpawnerJson(entry));
            _sb.AppendLine();

            _sb.AppendLine($"--- PERMUTE LINES ({entry.PermuteLines.Count} total, showing up to 80) ---");
            foreach (var line in entry.PermuteLines.Take(80))
                _sb.AppendLine("  " + line);
            _sb.AppendLine();

            if (entry.DirectSpawns.Count > 0)
            {
                _sb.AppendLine($"--- DIRECT WAVE 1 SPAWNS ({entry.DirectSpawns.Count}) ---");
                foreach (var ent in entry.DirectSpawns)
                    _sb.AppendLine($"  #{ent.Index,2}: {ent.GetSummary()}");
                _sb.AppendLine();
            }
            if (entry.BonusSpawns.Count > 0)
            {
                _sb.AppendLine($"--- DIRECT BONUS WAVE SPAWNS ({entry.BonusSpawns.Count}) ---");
                foreach (var ent in entry.BonusSpawns)
                    _sb.AppendLine($"  #{ent.Index,2}: {ent.GetSummary()}");
                _sb.AppendLine();
            }

            _sb.AppendLine("--- LIVE TIMELINE EVENTS ---");
        }
    }

    public static List<string> BuildDexBreakdownLines(OutbreakEntry entry)
    {
        var speciesSet = new SortedSet<ushort>();
        if (entry.Species != 0)
            speciesSet.Add(entry.Species);

        if (entry.IsMMO)
        {
            if (SpawnGenerator.EncounterTables.TryGetValue(entry.BaseTable, out var baseSlots))
                foreach (var s in baseSlots)
                    if (s.Species != 0) speciesSet.Add(s.Species);
            if (entry.HasBonus && SpawnGenerator.EncounterTables.TryGetValue(entry.BonusTable, out var bonusSlots))
                foreach (var s in bonusSlots)
                    if (s.Species != 0) speciesSet.Add(s.Species);
        }

        var spawnType = entry.IsMMO ? SpawnType.MMO : SpawnType.Outbreak;
        var lines = new List<string>();
        foreach (ushort sp in speciesSet)
        {
            string name = SpeciesName.GetSpeciesName(sp, 2);
            bool complete = false, perfect = false;
            try
            {
                complete = SaveFileParameter.Pokedex.IsComplete(sp);
                perfect = SaveFileParameter.Pokedex.IsPerfect(sp);
            }
            catch { }
            int rolls = SaveFileParameter.GetRerollCount(sp, spawnType);
            lines.Add($"{name} (#{sp}): Complete={complete}, Perfect={perfect}, {spawnType}Rolls={rolls}");
        }
        return lines;
    }

    public static string? DetectRngAdvance(ulong prevSeed, ulong curSeed, string label)
    {
        if (prevSeed == 0 || curSeed == 0 || prevSeed == curSeed)
            return null;

        for (int k = 1; k <= 4; k++)
        {
            if (Calculations.GetGroupSeed(prevSeed, k) == curSeed)
                return $">>> {label} RNG ADVANCE: +{k} simultaneous respawn(s) (0x{prevSeed:X16} -> 0x{curSeed:X16})";
        }
        return $">>> {label} RNG JUMP: 0x{prevSeed:X16} -> 0x{curSeed:X16} (non-standard advance — possible Bonus Wave transition, ghost advance, or save reload)";
    }

    private async Task PollLoopAsync(PLAConnection conn, OutbreakEntry entry, CancellationToken ct)
    {
        int? liveGroupId = entry.LiveSpawnerGroupId;
        int tick = 0;
        string prevFingerprint = "";
        ulong prevMetaSeed = 0;
        ulong prevBlockSeed = 0;
        bool rawHexLogged = false;
        bool seedMismatchWarned = false;

        while (!ct.IsCancellationRequested)
        {
            tick++;
            try
            {
                bool onOverworld = await conn.IsOnOverworldAsync().ConfigureAwait(false);
                Vector3? playerPos = null;
                try { playerPos = await conn.GetPlayerPosAsync().ConfigureAwait(false); } catch { }

                byte[] blockRaw = await conn.ReadSingleOutbreakRawAsync(entry.IsMMO, entry.BlockAreaIndex, entry.Index).ConfigureAwait(false);
                if (!rawHexLogged && blockRaw.Length > 0)
                {
                    rawHexLogged = true;
                    lock (_logLock)
                        _sb.AppendLine($"[INIT RAW] OutbreakStruct ({blockRaw.Length}B): {Convert.ToHexString(blockRaw)}");
                }

                if (!liveGroupId.HasValue && onOverworld)
                    liveGroupId = await TryLocateLiveSpawnerAsync(conn, entry).ConfigureAwait(false);

                byte[] spawnerRaw = [];
                if (liveGroupId is int gid)
                {
                    try { spawnerRaw = await conn.ReadSingleSpawnerRawAsync(gid).ConfigureAwait(false); } catch { }
                    if (!seedMismatchWarned && spawnerRaw.Length >= Spawner8a.SIZE)
                    {
                        var sp = new Spawner8a(spawnerRaw);
                        ulong orig = sp.ComputeGroupSeed();
                        bool isOrig = sp.IsOriginalSeed(orig);
                        if (isOrig && orig != 0 && orig != entry.GroupSeed)
                        {
                            seedMismatchWarned = true;
                            string warn = $"!!! SEED MISMATCH DETECTED: Live Spawner #{gid} OrigSeed=0x{orig:X16} != Scanned GroupSeed=0x{entry.GroupSeed:X16} (Scanned seed was post-init/stale; rescan in Tab 3 after loading into the overworld!)";
                            lock (_logLock)
                                _sb.AppendLine(warn);
                            OnStatus?.Invoke($"⚠ SEED MISMATCH! Live OrigSeed={orig:X16} != Scanned {entry.GroupSeed:X16} — rescan in Tab 3!");
                        }
                    }
                }

                var snap = BuildSnapshot(entry, onOverworld, playerPos, blockRaw, liveGroupId, spawnerRaw);
                if (tick == 1 || snap.Fingerprint != prevFingerprint)
                {
                    prevFingerprint = snap.Fingerprint;
                    EventCount++;

                    string? blockAdv = DetectRngAdvance(prevBlockSeed, snap.BlockGroupSeed, "BLOCK");
                    string? metaAdv = DetectRngAdvance(prevMetaSeed, snap.MetaGroupSeed, "SPAWNER");

                    if (snap.BlockGroupSeed != 0) prevBlockSeed = snap.BlockGroupSeed;
                    if (snap.MetaGroupSeed != 0) prevMetaSeed = snap.MetaGroupSeed;

                    lock (_logLock)
                    {
                        _sb.AppendLine();
                        _sb.AppendLine($"[#{EventCount:D3} @ {DateTime.Now:HH:mm:ss.fff}] {snap.Summary}");
                        if (blockAdv is not null) _sb.AppendLine("  " + blockAdv);
                        if (metaAdv is not null) _sb.AppendLine("  " + metaAdv);
                        foreach (string line in snap.DetailLines)
                            _sb.AppendLine("  " + line);
                    }

                    OnStatus?.Invoke($"Recording {entry.KindText} {entry.SpeciesName}: {EventCount} event(s)...");
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                lock (_logLock)
                    _sb.AppendLine($"[WARN @ {DateTime.Now:HH:mm:ss.fff}] Poll error: {ExceptionUtil.FormatShort(ex)}");
            }

            try
            {
                await Task.Delay(1500, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static async Task<int?> TryLocateLiveSpawnerAsync(PLAConnection conn, OutbreakEntry entry)
    {
        try
        {
            var (_, raw) = await conn.ReadSpawnerTableRawAsync(AreaSpawnerSet8a.EntryCount).ConfigureAwait(false);
            int groupCount = raw.Length / Spawner8a.SIZE;
            int? bestNear = null;
            float bestDist = 45f;

            for (int g = 0; g < groupCount; g++)
            {
                var sp = new Spawner8a(raw.AsSpan(g * Spawner8a.SIZE, Spawner8a.SIZE));
                var meta = sp.Meta;
                if (!meta.IsOutbreak)
                    continue;
                if (entry.IsMMO && entry.SpawnerNameHash != 0 && meta.SpawnerHash == entry.SpawnerNameHash)
                    return g;

                var e0 = sp[0];
                if (MathF.Abs(e0.Coordinate_00) >= 0.01f || MathF.Abs(e0.Coordinate_08) >= 0.01f)
                {
                    float dx = e0.Coordinate_00 - entry.Position.x;
                    float dz = e0.Coordinate_08 - entry.Position.z;
                    float dist = MathF.Sqrt(dx * dx + dz * dz);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestNear = g;
                    }
                }
            }
            return bestNear;
        }
        catch
        {
            return null;
        }
    }

    public sealed record TraceSnapshot(string Fingerprint, ulong BlockGroupSeed, ulong MetaGroupSeed, string Summary, List<string> DetailLines);

    public static TraceSnapshot BuildSnapshot(
        OutbreakEntry entry,
        bool onOverworld,
        Vector3? playerPos,
        byte[] blockRaw,
        int? liveGroupId,
        byte[] spawnerRaw)
    {
        var fp = new StringBuilder();
        var details = new List<string>();

        float dist = -1f;
        bool far = false;
        string posText = "N/A";
        if (playerPos is { } pp)
        {
            float dx = pp.x - entry.Position.x;
            float dz = pp.z - entry.Position.z;
            dist = MathF.Sqrt(dx * dx + dz * dz);
            far = dist > 120f;
            posText = $"{pp.ToDisplayString()} (dist={dist:F1}m)";
        }

        fp.Append(onOverworld ? '1' : '0').Append('|').Append(far ? '1' : '0').Append('|');

        ulong blockGroupSeed = 0;
        string blockDesc = "Block=N/A";
        if (entry.IsMMO && blockRaw.Length >= MassiveOutbreakSpawner8a.SIZE)
        {
            var mmo = new MassiveOutbreakSpawner8a(blockRaw);
            blockGroupSeed = mmo.GroupSeed;
            blockDesc = $"Status={mmo.Status} Spawned={mmo.SpawnedCount} Base={mmo.BaseCount} Bonus={mmo.BonusCount} BlockSeed=0x{mmo.GroupSeed:X16} CountSeed=0x{mmo.CountSeed:X16}";
            fp.Append((byte)mmo.Status).Append('|').Append(mmo.SpawnedCount).Append('|')
              .Append(mmo.BaseCount).Append('|').Append(mmo.BonusCount).Append('|')
              .Append(mmo.GroupSeed.ToString("X16")).Append('|').Append(mmo.CountSeed.ToString("X16")).Append('|');
        }
        else if (!entry.IsMMO && blockRaw.Length >= MassOutbreakSpawner8a.SIZE)
        {
            var mo = new MassOutbreakSpawner8a(blockRaw);
            blockGroupSeed = mo.GroupSeed;
            blockDesc = $"Has={mo.HasOutbreak} Spawned={mo.SpawnedCount} Base={mo.BaseCount} BlockSeed=0x{mo.GroupSeed:X16} CountSeed=0x{mo.CountSeed:X16}";
            fp.Append(mo.HasOutbreak ? '1' : '0').Append('|').Append(mo.SpawnedCount).Append('|')
              .Append(mo.BaseCount).Append('|').Append(mo.GroupSeed.ToString("X16")).Append('|')
              .Append(mo.CountSeed.ToString("X16")).Append('|');
        }

        ulong metaGroupSeed = 0;
        if (spawnerRaw.Length >= Spawner8a.SIZE)
        {
            var sp = new Spawner8a(spawnerRaw);
            var meta = sp.Meta;
            metaGroupSeed = meta.GroupSeed;
            ulong orig = sp[0].GenerateSeed != 0 ? sp.ComputeGroupSeed() : 0;
            bool isOrig = orig != 0 && sp.IsOriginalSeed(orig);

            details.Add($"Spawner #{liveGroupId}: Count={meta.Count} Flags=0x{meta.Flags:X} MetaSeed=0x{meta.GroupSeed:X16} OrigSeed=0x{orig:X16} IsOrig={isOrig}");
            fp.Append(liveGroupId ?? -1).Append('|').Append(meta.Count).Append('|')
              .Append(meta.Flags.ToString("X")).Append('|').Append(meta.GroupSeed.ToString("X16")).Append('|');

            var spawnType = entry.IsMMO ? SpawnType.MMO : SpawnType.Outbreak;
            ulong baseTable = entry.IsMMO && SpawnGenerator.EncounterTables.ContainsKey(entry.BaseTable) ? entry.BaseTable : entry.Species;
            bool hasValidBonus = entry.IsMMO && entry.HasBonus && SpawnGenerator.EncounterTables.ContainsKey(entry.BonusTable);

            for (int s = 0; s < Spawner8a.EntryCount; s++)
            {
                var slot = sp[s];
                if (slot.IsEmpty != 0 && slot.GenerateSeed == 0)
                    continue;

                fp.Append(s).Append(':').Append(slot.IsEmpty).Append(slot.IsDead).Append(slot.IsSeen)
                  .Append(':').Append(slot.FixedShinyRolls).Append(':').Append(slot.GenerateSeed.ToString("X16")).Append('|');

                string decoded = DecodeSlotEntity(slot.GenerateSeed, slot.AlphaSeed, s + 1, baseTable, spawnType, hasValidBonus ? entry.BonusTable : 0UL);
                details.Add($"Slot[{s}]: Empty={slot.IsEmpty} Dead={slot.IsDead} Seen={slot.IsSeen} FixedRolls={slot.FixedShinyRolls} GenSeed=0x{slot.GenerateSeed:X16} AlphaSeed=0x{slot.AlphaSeed:X16}{decoded}");
            }
        }
        else
        {
            details.Add("Live Spawner: not located / not loaded");
        }

        string summary = $"Overworld={onOverworld} Pos={posText} | {blockDesc}";
        return new TraceSnapshot(fp.ToString(), blockGroupSeed, metaGroupSeed, summary, details);
    }

    private static string DecodeSlotEntity(ulong genSeed, ulong alphaSeed, int index, ulong baseTable, SpawnType spawnType, ulong bonusTable)
    {
        if (genSeed == 0)
            return "";
        var parts = new List<string>();
        try
        {
            var baseEnt = SpawnGenerator.Generate(0, index, genSeed, alphaSeed, baseTable, spawnType, noAlpha: false);
            if (baseEnt is not null)
                parts.Add($"Base=[{baseEnt.GetSummary()} R:{baseEnt.RollCountUsed}/{baseEnt.RollCountAllowed}]");
        }
        catch { }
        if (bonusTable != 0)
        {
            try
            {
                var bonusEnt = SpawnGenerator.Generate(0, index, genSeed, alphaSeed, bonusTable, SpawnType.MMO, noAlpha: false);
                if (bonusEnt is not null)
                    parts.Add($"Bonus=[{bonusEnt.GetSummary()} R:{bonusEnt.RollCountUsed}/{bonusEnt.RollCountAllowed}]");
            }
            catch { }
        }
        return parts.Count > 0 ? " | " + string.Join(" ", parts) : "";
    }

    private static string MakeSafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(Array.IndexOf(invalid, c) >= 0 || c == ' ' ? '_' : c);
        return sb.Length == 0 ? "Outbreak" : sb.ToString();
    }
}

