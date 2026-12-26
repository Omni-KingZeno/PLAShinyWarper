using NHSE.Injection;
using PermuteMMO.Lib;

namespace PLAShinyWarper.Core;

public sealed class ShinyHuntBot
{
    private readonly PLAConnection _conn;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private volatile bool _paused;

    public bool IsRunning => _loopTask is { IsCompleted: false };
    public bool IsPaused => _paused;
    public int Attempts { get; private set; }
    public int MatchesFound { get; private set; }
    public DateTime StartedAt { get; private set; }

    public event Action<string>? OnLog;
    public event Action<string, Vector3?>? OnMatchFound;
    public event Action<int, int, TimeSpan>? OnStatsChanged;
    public event Action<string>? OnStateChanged;

    public ShinyHuntBot(PLAConnection conn)
    {
        _conn = conn;
    }

    public void Start(
        HuntMode mode,
        HisuiArea area,
        HuntFilter filter,
        Vector3 campPos,
        Vector3 spawnPos,
        int pollDelayMs,
        bool teleportOnMatch,
        bool useInvincible,
        bool homeOnMatch,
        PermuteCriteriaMode outbreakCriteria = PermuteCriteriaMode.Shiny,
        float teleportYOffset = 2.0f,
        int maxAdvances = 50,
        bool runToProfessor = false,
        PermutePathFilter outbreakPathFilter = PermutePathFilter.FeasibleOnly)
    {
        if (IsRunning)
            return;

        _cts = new CancellationTokenSource();
        _paused = false;
        Attempts = 0;
        MatchesFound = 0;
        StartedAt = DateTime.UtcNow;

        string areaName = PLAOffsets.GetAreaDisplayName(area);
        if (mode == HuntMode.StaticAlphaReset)
        {
            OnStateChanged?.Invoke($"Running: StaticAlphaReset (0..{maxAdvances} adv)");
            OnLog?.Invoke($"Starting StaticAlphaReset in {areaName} (searching 0..{maxAdvances} advances)...");
        }
        else if (mode == HuntMode.DistortionReset)
        {
            int totalSlots = PLAOffsets.GetDistortionInfo(area).Count;
            OnStateChanged?.Invoke($"Running: DistortionReset ({totalSlots} slots)");
            OnLog?.Invoke($"Starting DistortionReset in {areaName} ({totalSlots} distortion slots)...");
        }
        else
        {
            OnStateChanged?.Invoke($"Running: {mode}");
            OnLog?.Invoke($"Starting {mode} in {areaName}...");
        }

        bool usesController = mode is HuntMode.StaticAlphaReset or HuntMode.DistortionReset or HuntMode.OutbreakMmoReset;

        var ct = _cts.Token;
        _loopTask = Task.Run(async () =>
        {
            try
            {
                if (!_conn.HasSyncedTrainer)
                {
                    try
                    {
                        var (hasCharm, complete, perfect) = await _conn.SyncTrainerSaveDataAsync().ConfigureAwait(false);
                        OnLog?.Invoke($"Synced trainer data: Charm={(hasCharm ? "Yes" : "No")}, Dex Complete={complete}, Perfect={perfect}.");
                    }
                    catch (Exception ex)
                    {
                        OnLog?.Invoke($"Warning: could not auto-sync trainer data ({ExceptionUtil.FormatShort(ex)}).");
                    }
                }

                if (useInvincible)
                {
                    await _conn.SetInvincibleAsync(true).ConfigureAwait(false);
                    OnLog?.Invoke("Invincible trainer patch enabled.");
                }

                if (usesController)
                {
                    await _conn.InitializeControllerAsync(OnLog, ct).ConfigureAwait(false);
                }

                switch (mode)
                {
                    case HuntMode.LiveRadarMonitor:
                        await RunLiveRadarMonitorAsync(area, filter, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
                        break;
                    case HuntMode.OutbreakMmoReset:
                        await RunOutbreakResetAsync(outbreakCriteria, outbreakPathFilter, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, useInvincible, ct).ConfigureAwait(false);
                        break;
                    case HuntMode.StaticAlphaReset:
                        await RunStaticAlphaResetAsync(area, filter, campPos, spawnPos, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, maxAdvances, runToProfessor, ct).ConfigureAwait(false);
                        break;
                    case HuntMode.DistortionReset:
                        await RunDistortionResetAsync(area, filter, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, useInvincible, ct).ConfigureAwait(false);
                        break;
                    case HuntMode.WarpLoop:
                        await RunWarpLoopAsync(area, filter, campPos, spawnPos, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                OnLog?.Invoke("Bot stopped.");
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"ERROR: {ExceptionUtil.FormatShort(ex)}");
            }
            finally
            {
                if (usesController)
                {
                    try { await _conn.ResetStickAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                    try { await _conn.DetachControllerAsync().ConfigureAwait(false); } catch { }
                }
                OnStateChanged?.Invoke("Idle");
                RaiseStats();
            }
        }, ct);
    }

    public void Stop()
    {
        _paused = false;
        _cts?.Cancel();
    }

    public void Continue()
    {
        if (_paused)
        {
            _paused = false;
            OnLog?.Invoke("Continuing hunt...");
        }
    }

    private void RaiseStats()
    {
        OnStatsChanged?.Invoke(Attempts, MatchesFound, DateTime.UtcNow - StartedAt);
    }

    private async Task PauseOnMatchAsync(string description, Vector3? targetPos, bool teleport, bool pressHome, float teleportYOffset, CancellationToken ct)
    {
        MatchesFound++;
        RaiseStats();
        OnLog?.Invoke($"★ MATCH FOUND: {description}");
        OnMatchFound?.Invoke(description, targetPos);

        if (teleport && targetPos.HasValue)
        {
            OnLog?.Invoke($"Teleporting to {targetPos.Value.ToDisplayString()}...");
            await _conn.SetPlayerPosAsync(targetPos.Value, teleportYOffset).ConfigureAwait(false);
        }

        if (pressHome)
        {
            await _conn.ClickAsync(SwitchButton.HOME, 500, ct).ConfigureAwait(false);
        }

        _paused = true;
        OnLog?.Invoke("PAUSED ON MATCH — click 'Continue' to resume (leave map / reset), or 'Stop'.");
        OnStateChanged?.Invoke("Paused (Match Found)");
        while (_paused && !ct.IsCancellationRequested)
            await Task.Delay(500, ct).ConfigureAwait(false);

        if (pressHome && !ct.IsCancellationRequested)
            await _conn.ClickAsync(SwitchButton.HOME, 1000, ct).ConfigureAwait(false);
        OnStateChanged?.Invoke("Running");
    }

    private async Task RunLiveRadarMonitorAsync(HisuiArea area, HuntFilter filter, int pollDelayMs, bool teleport, bool homeOnMatch, float teleportYOffset, CancellationToken ct)
    {
        var alertedSeeds = new HashSet<ulong>();
        while (!ct.IsCancellationRequested)
        {
            Attempts++;
            var spawns = await LiveRadarScanner.ScanAreaSpawnersAsync(_conn, area, false, 0, 512, ct).ConfigureAwait(false);
            var hits = spawns.Where(s => LiveRadarScanner.MatchesFilter(s, filter) && !alertedSeeds.Contains(s.GroupSeed)).ToList();
            RaiseStats();

            if (hits.Count > 0)
            {
                var hit = hits[0];
                alertedSeeds.Add(hit.GroupSeed);
                await PauseOnMatchAsync($"{hit.ShinyTag} {hit.Label} ({hit.IVString}, {hit.NatureName})", hit.Position, teleport, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
            }
            else
            {
                if (Attempts % 5 == 1)
                    OnLog?.Invoke($"Scan #{Attempts}: {spawns.Count} active spawners checked, no new matches.");
                await Task.Delay(Math.Max(500, pollDelayMs), ct).ConfigureAwait(false);
            }
        }
    }

    private async Task RunOutbreakResetAsync(PermuteCriteriaMode criteria, PermutePathFilter pathFilter, int pollDelayMs, bool teleport, bool homeOnMatch, float teleportYOffset, bool useInvincible, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            Attempts++;
            OnLog?.Invoke($"Outbreak Check #{Attempts}...");
            var outbreaks = await OutbreakScanner.ScanAllAsync(_conn, runPermuter: true, criteriaMode: criteria, pathFilter: pathFilter, maxDepth: 15, progress: null, ct).ConfigureAwait(false);
            var hits = outbreaks.Where(o => o.PermuteResultCount > 0 || (criteria == PermuteCriteriaMode.ShinyAlpha ? o.DirectShalphaCount > 0 : o.DirectShinyCount > 0)).ToList();
            RaiseStats();

            if (hits.Count > 0)
            {
                var hit = hits[0];
                await PauseOnMatchAsync($"{hit.KindText} {hit.SpeciesName} in {hit.AreaName} — {hit.DirectHitsText} / {hit.PermuteHitsText}", hit.Position, teleport, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
            }
            else
            {
                OnLog?.Invoke($"No matching outbreak paths across {outbreaks.Count} outbreaks. Restarting game...");
                await _conn.ClickAsync(SwitchButton.B, 1000, ct).ConfigureAwait(false);
                await _conn.CloseAndRestartGameAsync(OnLog, ct).ConfigureAwait(false);
                if (useInvincible && !ct.IsCancellationRequested)
                    await _conn.SetInvincibleAsync(true).ConfigureAwait(false);

                OnLog?.Invoke("Departing Jubilife gate to roll fresh outbreaks...");
                await _conn.ClickAsync(SwitchButton.Y, 1000, ct).ConfigureAwait(false);
                await Task.Delay(1500, ct).ConfigureAwait(false);
                for (int i = 0; i < 30 && !ct.IsCancellationRequested; i++)
                {
                    if (await _conn.IsOnOverworldAsync().ConfigureAwait(false))
                        break;
                    await _conn.ClickAsync(SwitchButton.A, 800, ct).ConfigureAwait(false);
                }

                await Task.Delay(Math.Max(1000, pollDelayMs), ct).ConfigureAwait(false);
            }
        }
    }

    private async Task<Vector3?> TryGetPlayerPosSafeAsync()
    {
        try
        {
            return await _conn.GetPlayerPosAsync().ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    private async Task<bool> WaitForOverworldReturnAsync(string label, CancellationToken ct)
    {
        for (int i = 0; i < 45 && !ct.IsCancellationRequested; i++)
        {
            if (await _conn.IsOnOverworldAsync().ConfigureAwait(false))
            {
                await Task.Delay(1200, ct).ConfigureAwait(false);
                if (await _conn.IsOnOverworldAsync().ConfigureAwait(false))
                {
                    OnLog?.Invoke($"{label}: arrived on overworld.");
                    return true;
                }
            }
            await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
        }
        OnLog?.Invoke($"Warning: {label} timed out waiting to return to overworld.");
        return false;
    }

    private async Task<bool> LeaveToJubilifeViaTeleportAsync(Vector3 laventonPos, CancellationToken ct)
    {
        for (int attempt = 1; attempt <= 2 && !ct.IsCancellationRequested; attempt++)
        {
            OnLog?.Invoke($"Leaving map: teleporting to Professor Laventon (attempt {attempt}/2)...");
            await _conn.SetPlayerPosAsync(laventonPos, 0.0f).ConfigureAwait(false);
            await Task.Delay(1000, ct).ConfigureAwait(false);

            bool openedDialogue = false;
            await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
            openedDialogue = !await _conn.IsOnOverworldAsync().ConfigureAwait(false);

            if (!openedDialogue && !ct.IsCancellationRequested)
            {
                await _conn.SetStickAsync(SwitchStick.LEFT, -30_000, 0, 800, ct).ConfigureAwait(false);
                await Task.Delay(400, ct).ConfigureAwait(false);
                await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                openedDialogue = !await _conn.IsOnOverworldAsync().ConfigureAwait(false);
            }

            if (!openedDialogue && !ct.IsCancellationRequested)
            {
                (int X, int Y)[] turns = [(0, 20_000), (30_000, 0), (0, -20_000)];
                foreach (var (tx, ty) in turns)
                {
                    if (ct.IsCancellationRequested) break;
                    await _conn.SetPlayerPosAsync(laventonPos, 0.0f).ConfigureAwait(false);
                    await Task.Delay(600, ct).ConfigureAwait(false);
                    await _conn.SetStickAsync(SwitchStick.LEFT, tx, ty, 400, ct).ConfigureAwait(false);
                    await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                    openedDialogue = !await _conn.IsOnOverworldAsync().ConfigureAwait(false);
                    if (openedDialogue) break;
                }
            }

            if (!openedDialogue)
            {
                OnLog?.Invoke($"Warning: Laventon dialogue did not open (attempt {attempt}/2).");
                await _conn.ClickAsync(SwitchButton.B, 500, ct).ConfigureAwait(false);
                continue;
            }

            if (attempt == 2)
            {
                // In case player caught Pokémon and Laventon offers "Report Pokédex" before "Return to village"
                await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                await _conn.ClickAsync(SwitchButton.DDOWN, 800, ct).ConfigureAwait(false);
            }

            await WaitForOverworldReturnAsync("Return to Jubilife", ct).ConfigureAwait(false);

            var posAfter = await TryGetPlayerPosSafeAsync().ConfigureAwait(false);
            if (posAfter is { } p && (p.DistanceTo(PLAOffsets.JubilifeGateGuardCoords) < 140f || p.DistanceTo(laventonPos) > 120f))
            {
                OnLog?.Invoke("Arrived in Jubilife Village.");
                return true;
            }

            OnLog?.Invoke(posAfter is { } p2
                ? $"Still near camp ({p2.ToDisplayString()}); retrying Laventon dialogue with DDOWN..."
                : "Could not verify Jubilife coords; retrying...");
        }

        return false;
    }

    private async Task<bool> EnterAreaFromJubilifeViaTeleportAsync(Vector3 gatePos, string areaName, CancellationToken ct)
    {
        for (int attempt = 1; attempt <= 2 && !ct.IsCancellationRequested; attempt++)
        {
            OnLog?.Invoke($"Re-entering {areaName} via Jubilife Gate Guard (attempt {attempt}/2)...");
            await _conn.SetPlayerPosAsync(gatePos, 0.0f).ConfigureAwait(false);
            await Task.Delay(1000, ct).ConfigureAwait(false);
            await _conn.SetStickAsync(SwitchStick.LEFT, 0, -30_000, 1000, ct).ConfigureAwait(false);
            await Task.Delay(500, ct).ConfigureAwait(false);

            await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
            bool opened = !await _conn.IsOnOverworldAsync().ConfigureAwait(false);
            if (!opened && !ct.IsCancellationRequested)
            {
                await _conn.ClickAsync(SwitchButton.Y, 1500, ct).ConfigureAwait(false);
                opened = !await _conn.IsOnOverworldAsync().ConfigureAwait(false);
            }
            if (!opened && !ct.IsCancellationRequested)
            {
                await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                opened = !await _conn.IsOnOverworldAsync().ConfigureAwait(false);
            }

            if (!opened)
            {
                OnLog?.Invoke($"Warning: Gate prompt did not open (attempt {attempt}/2).");
                await _conn.ClickAsync(SwitchButton.B, 500, ct).ConfigureAwait(false);
                continue;
            }

            await WaitForOverworldReturnAsync($"Re-enter {areaName}", ct).ConfigureAwait(false);

            var posAfter = await TryGetPlayerPosSafeAsync().ConfigureAwait(false);
            if (posAfter is { } p && p.DistanceTo(PLAOffsets.JubilifeGateGuardCoords) > 60f)
            {
                OnLog?.Invoke($"Re-entered {areaName}.");
                return true;
            }

            OnLog?.Invoke(posAfter is { } p2
                ? $"Still near Jubilife gate ({p2.ToDisplayString()}); retrying re-entry..."
                : "Could not verify hunting area coords; retrying...");
        }

        return false;
    }

    private async Task RoundTripViaRunToProfessorAsync(HisuiArea area, string areaName, CancellationToken ct)
    {
        OnLog?.Invoke("Running to Professor Laventon (no-teleport mode)...");
        switch (area)
        {
            case HisuiArea.ObsidianFieldlands:
                await _conn.SetStickAsync(SwitchStick.LEFT, 30_000, 32_767, 1000, ct).ConfigureAwait(false);
                break;
            case HisuiArea.CrimsonMirelands:
                await _conn.SetStickAsync(SwitchStick.RIGHT, 19_500, 5000, 1000, ct).ConfigureAwait(false);
                await Task.Delay(1000, ct).ConfigureAwait(false);
                await _conn.SetStickAsync(SwitchStick.LEFT, 0, 4000, 200, ct).ConfigureAwait(false);
                await _conn.ClickAsync(SwitchButton.Y, 1500, ct).ConfigureAwait(false);
                break;
            case HisuiArea.CobaltCoastlands:
                await _conn.SetStickAsync(SwitchStick.RIGHT, 20_000, 5000, 1000, ct).ConfigureAwait(false);
                await Task.Delay(1000, ct).ConfigureAwait(false);
                await _conn.SetStickAsync(SwitchStick.LEFT, 0, 32_767, 1000, ct).ConfigureAwait(false);
                break;
            case HisuiArea.CoronetHighlands:
                await _conn.SetStickAsync(SwitchStick.RIGHT, 19_000, 5000, 1000, ct).ConfigureAwait(false);
                await Task.Delay(1000, ct).ConfigureAwait(false);
                await _conn.SetStickAsync(SwitchStick.LEFT, 0, 32_767, 1200, ct).ConfigureAwait(false);
                break;
            case HisuiArea.AlabasterIcelands:
                await _conn.SetStickAsync(SwitchStick.RIGHT, 19_000, 5000, 1000, ct).ConfigureAwait(false);
                await Task.Delay(1000, ct).ConfigureAwait(false);
                await _conn.SetStickAsync(SwitchStick.LEFT, 0, 32_767, 800, ct).ConfigureAwait(false);
                break;
        }

        await _conn.ResetStickAsync(ct).ConfigureAwait(false);
        for (int i = 0; i < 3; i++)
            await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
        await _conn.ClickAsync(SwitchButton.DDOWN, 1000, ct).ConfigureAwait(false);
        await WaitForOverworldReturnAsync("Return to Jubilife", ct).ConfigureAwait(false);

        OnLog?.Invoke($"Re-entering {areaName} from Jubilife gate...");
        await _conn.SetStickAsync(SwitchStick.LEFT, 0, -30_000, 1000, ct).ConfigureAwait(false);
        await _conn.ResetStickAsync(ct).ConfigureAwait(false);
        await _conn.ClickAsync(SwitchButton.Y, 1800, ct).ConfigureAwait(false);
        await WaitForOverworldReturnAsync($"Re-enter {areaName}", ct).ConfigureAwait(false);
    }

    private async Task RunStaticAlphaResetAsync(HisuiArea area, HuntFilter filter, Vector3 campPos, Vector3 spawnPos, int pollDelayMs, bool teleport, bool homeOnMatch, float teleportYOffset, int maxAdvances, bool runToProfessor, CancellationToken ct)
    {
        var alphaFilter = new HuntFilter
        {
            RequireShiny = filter.RequireShiny,
            RequireAlpha = true,
            StaticAlphasOnly = true,
            SquareShinyOnly = filter.SquareShinyOnly,
            MinPerfectIVs = filter.MinPerfectIVs,
            SpeciesFilter = filter.SpeciesFilter,
        };

        string areaName = PLAOffsets.GetAreaDisplayName(area);
        OnLog?.Invoke(runToProfessor
            ? "Mode: Run to Professor (no teleport)"
            : $"Laventon coords: {campPos.ToDisplayString()}  |  Gate Guard coords: {spawnPos.ToDisplayString()}");
        await _conn.ClickAsync(SwitchButton.B, 500, ct).ConfigureAwait(false);

        while (!ct.IsCancellationRequested)
        {
            Attempts++;
            OnLog?.Invoke($"Static Alpha Reset #{Attempts} in {areaName} (searching advances 0..{maxAdvances})...");
            var scan = await LiveRadarScanner.ScanStaticAlphasAsync(_conn, area, maxAdvances, alphaFilter, ct).ConfigureAwait(false);
            RaiseStats();
            OnLog?.Invoke($"Scanned {scan.ActiveSeeds}/{scan.CheckedAlphas} active static alphas (of {scan.TotalAlphas} in area) across 0..{maxAdvances} advances. Matches: {scan.Matches.Count}.");

            if (scan.Matches.Count > 0)
            {
                foreach (var m in scan.Matches)
                    OnLog?.Invoke($"  -> {m.ShinyTag} {m.Label} @ Adv #{m.Advance} ({m.IVString}, {m.NatureName}) | Seed: {m.GroupSeed:X16}");

                var best = scan.Matches[0];
                string advNote = best.Advance == 0 ? "Adv #0 (CURRENT SPAWN)" : $"Adv #{best.Advance} (respawn {best.Advance}x)";
                Vector3? targetPos = (best.Position.x != 0 || best.Position.z != 0) ? best.Position : null;
                await PauseOnMatchAsync($"{best.ShinyTag} {best.Label} @ {advNote} ({best.IVString}, {best.NatureName})", targetPos, teleport, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
            }

            if (ct.IsCancellationRequested)
                break;

            if (runToProfessor)
            {
                await RoundTripViaRunToProfessorAsync(area, areaName, ct).ConfigureAwait(false);
            }
            else
            {
                await LeaveToJubilifeViaTeleportAsync(campPos, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested)
                    break;
                await EnterAreaFromJubilifeViaTeleportAsync(spawnPos, areaName, ct).ConfigureAwait(false);
            }

            await Task.Delay(Math.Max(1500, pollDelayMs), ct).ConfigureAwait(false);
        }
    }

    private async Task RunDistortionResetAsync(HisuiArea area, HuntFilter filter, int pollDelayMs, bool teleport, bool homeOnMatch, float teleportYOffset, bool useInvincible, CancellationToken ct)
    {
        int totalSlots = PLAOffsets.GetDistortionInfo(area).Count;
        string areaName = PLAOffsets.GetAreaDisplayName(area);

        while (!ct.IsCancellationRequested)
        {
            Attempts++;
            OnLog?.Invoke($"Distortion Reset #{Attempts} in {areaName} (scanning {totalSlots} distortion slots)...");
            var spawns = await LiveRadarScanner.ScanDistortionsAsync(_conn, area, ct).ConfigureAwait(false);
            if (spawns.Count == 0 && !ct.IsCancellationRequested)
            {
                await Task.Delay(2000, ct).ConfigureAwait(false);
                spawns = await LiveRadarScanner.ScanDistortionsAsync(_conn, area, ct).ConfigureAwait(false);
            }

            var validSpawns = spawns.Where(s => !s.Extra.Contains("Location Unknown", StringComparison.OrdinalIgnoreCase)).ToList();
            var hits = validSpawns.Where(s => LiveRadarScanner.MatchesFilter(s, filter)).ToList();
            RaiseStats();

            int rareCount = validSpawns.Count(s => s.Extra.StartsWith("Rare", StringComparison.OrdinalIgnoreCase));
            int commonCount = validSpawns.Count - rareCount;
            int alphaCount = validSpawns.Count(s => s.IsAlpha);
            int shinyCount = validSpawns.Count(s => s.IsShiny);
            OnLog?.Invoke($"Scanned {spawns.Count}/{totalSlots} active distortion slots ({commonCount} common, {rareCount} rare | {alphaCount} alpha, {shinyCount} shiny).");

            if (spawns.Count == 0)
            {
                OnLog?.Invoke("Warning: 0 active distortion slots read — ensure your save is inside the selected hunting area (not Jubilife Village).");
            }
            else
            {
                var notables = validSpawns.Where(s => s.IsShiny || s.IsAlpha).Take(8).ToList();
                foreach (var n in notables)
                    OnLog?.Invoke($"  • {(n.IsShiny ? n.ShinyTag + " " : "")}{n.Label} ({n.IVString}, {n.NatureName})");
            }

            bool matched = hits.Count > 0;
            if (matched)
            {
                foreach (var h in hits)
                    OnLog?.Invoke($"  -> MATCH: {h.ShinyTag} {h.Label} ({h.IVString}, {h.NatureName})");

                var hit = hits[0];
                await PauseOnMatchAsync($"{hit.ShinyTag} {hit.Label} ({hit.IVString}, {hit.NatureName})", hit.Position, teleport, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
            }

            if (ct.IsCancellationRequested)
                break;

            OnLog?.Invoke(matched
                ? "Resetting game for fresh distortions..."
                : $"No target match across {spawns.Count}/{totalSlots} distortion slots. Closing & restarting game...");
            await _conn.CloseAndRestartGameAsync(OnLog, ct).ConfigureAwait(false);
            if (useInvincible && !ct.IsCancellationRequested)
                await _conn.SetInvincibleAsync(true).ConfigureAwait(false);
            await Task.Delay(Math.Max(1500, pollDelayMs), ct).ConfigureAwait(false);
        }
    }

    private async Task RunWarpLoopAsync(HisuiArea area, HuntFilter filter, Vector3 campPos, Vector3 spawnPos, int pollDelayMs, bool teleport, bool homeOnMatch, float teleportYOffset, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            Attempts++;
            OnLog?.Invoke($"Warp Loop #{Attempts} -> Spawn Zone...");
            await _conn.SetPlayerPosAsync(spawnPos, 1.5f).ConfigureAwait(false);
            await Task.Delay(Math.Max(1200, pollDelayMs), ct).ConfigureAwait(false);

            var spawns = await LiveRadarScanner.ScanAreaSpawnersAsync(_conn, area, false, 0, 512, ct).ConfigureAwait(false);
            var hits = spawns.Where(s => LiveRadarScanner.MatchesFilter(s, filter)).ToList();
            RaiseStats();

            if (hits.Count > 0)
            {
                var hit = hits[0];
                await PauseOnMatchAsync($"{hit.ShinyTag} {hit.Label} ({hit.IVString})", hit.Position, teleport, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
            }
            else
            {
                OnLog?.Invoke($"No match. Returning to Camp Zone...");
                await _conn.SetPlayerPosAsync(campPos, 1.5f).ConfigureAwait(false);
                await Task.Delay(Math.Max(1000, pollDelayMs), ct).ConfigureAwait(false);
            }
        }
    }
}

