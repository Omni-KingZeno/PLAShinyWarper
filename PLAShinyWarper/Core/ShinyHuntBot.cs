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
        float teleportYOffset = 2.0f)
    {
        if (IsRunning)
            return;

        _cts = new CancellationTokenSource();
        _paused = false;
        Attempts = 0;
        MatchesFound = 0;
        StartedAt = DateTime.UtcNow;

        OnStateChanged?.Invoke($"Running: {mode}");
        OnLog?.Invoke($"Starting {mode} in {PLAOffsets.GetAreaDisplayName(area)}...");

        var ct = _cts.Token;
        _loopTask = Task.Run(async () =>
        {
            try
            {
                if (useInvincible)
                {
                    await _conn.SetInvincibleAsync(true).ConfigureAwait(false);
                    OnLog?.Invoke("Invincible trainer patch enabled.");
                }

                switch (mode)
                {
                    case HuntMode.LiveRadarMonitor:
                        await RunLiveRadarMonitorAsync(area, filter, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
                        break;
                    case HuntMode.OutbreakMmoReset:
                        await RunOutbreakResetAsync(outbreakCriteria, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
                        break;
                    case HuntMode.StaticAlphaReset:
                        await RunStaticAlphaResetAsync(area, filter, campPos, spawnPos, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
                        break;
                    case HuntMode.DistortionReset:
                        await RunDistortionResetAsync(area, filter, pollDelayMs, teleportOnMatch, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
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
            var spawns = await LiveRadarScanner.ScanAreaSpawnersAsync(_conn, area, false, 0, 480, ct).ConfigureAwait(false);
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

    private async Task RunOutbreakResetAsync(PermuteCriteriaMode criteria, int pollDelayMs, bool teleport, bool homeOnMatch, float teleportYOffset, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            Attempts++;
            OnLog?.Invoke($"Outbreak Check #{Attempts}...");
            var outbreaks = await OutbreakScanner.ScanAllAsync(_conn, runPermuter: true, criteriaMode: criteria, maxDepth: 15, progress: null, ct).ConfigureAwait(false);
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

    private async Task RunStaticAlphaResetAsync(HisuiArea area, HuntFilter filter, Vector3 campPos, Vector3 spawnPos, int pollDelayMs, bool teleport, bool homeOnMatch, float teleportYOffset, CancellationToken ct)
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

        while (!ct.IsCancellationRequested)
        {
            Attempts++;
            OnLog?.Invoke($"Static Alpha Reset #{Attempts}...");
            var spawns = await LiveRadarScanner.ScanAreaSpawnersAsync(_conn, area, false, 0, 480, ct).ConfigureAwait(false);
            var hits = spawns.Where(s => LiveRadarScanner.MatchesFilter(s, alphaFilter)).ToList();
            RaiseStats();

            if (hits.Count > 0)
            {
                var hit = hits[0];
                await PauseOnMatchAsync($"{hit.ShinyTag} {hit.Label} ({hit.IVString}, {hit.NatureName})", hit.Position, teleport, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
            }
            else
            {
                OnLog?.Invoke("Returning to Jubilife via Professor Laventon...");
                await _conn.SetPlayerPosAsync(campPos, 0.0f).ConfigureAwait(false);
                await _conn.SetStickAsync(SwitchStick.LEFT, -30_000, 0, 1000, ct).ConfigureAwait(false);
                await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                for (int i = 0; i < 40 && !ct.IsCancellationRequested; i++)
                {
                    if (await _conn.IsOnOverworldAsync().ConfigureAwait(false))
                        break;
                    await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                }

                OnLog?.Invoke("Re-entering area via Jubilife Gate Guard...");
                await _conn.SetPlayerPosAsync(spawnPos, 0.0f).ConfigureAwait(false);
                await _conn.SetStickAsync(SwitchStick.LEFT, 0, -30_000, 1000, ct).ConfigureAwait(false);
                await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                for (int i = 0; i < 40 && !ct.IsCancellationRequested; i++)
                {
                    if (await _conn.IsOnOverworldAsync().ConfigureAwait(false))
                        break;
                    await _conn.ClickAsync(SwitchButton.A, 1000, ct).ConfigureAwait(false);
                }

                await Task.Delay(Math.Max(1500, pollDelayMs), ct).ConfigureAwait(false);
            }
        }
    }

    private async Task RunDistortionResetAsync(HisuiArea area, HuntFilter filter, int pollDelayMs, bool teleport, bool homeOnMatch, float teleportYOffset, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            Attempts++;
            OnLog?.Invoke($"Distortion Reset #{Attempts} in {PLAOffsets.GetAreaDisplayName(area)}...");
            var spawns = await LiveRadarScanner.ScanDistortionsAsync(_conn, area, ct).ConfigureAwait(false);
            var hits = spawns.Where(s => LiveRadarScanner.MatchesFilter(s, filter)).ToList();
            RaiseStats();

            if (hits.Count > 0)
            {
                var hit = hits[0];
                await PauseOnMatchAsync($"{hit.ShinyTag} {hit.Label} ({hit.IVString})", hit.Position, teleport, homeOnMatch, teleportYOffset, ct).ConfigureAwait(false);
            }
            else
            {
                OnLog?.Invoke($"No match in {spawns.Count} distortion slots. Restarting game...");
                await _conn.CloseAndRestartGameAsync(OnLog, ct).ConfigureAwait(false);
                await Task.Delay(Math.Max(1000, pollDelayMs), ct).ConfigureAwait(false);
            }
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

            var spawns = await LiveRadarScanner.ScanAreaSpawnersAsync(_conn, area, false, 0, 480, ct).ConfigureAwait(false);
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

