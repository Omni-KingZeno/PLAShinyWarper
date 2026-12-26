using System.Globalization;
using PermuteMMO.Lib;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public struct Vector3
{
    public float x, y, z;

    public Vector3(float x, float y, float z)
    {
        this.x = x;
        this.y = y;
        this.z = z;
    }

    public override string ToString() => $"{x.ToString(CultureInfo.InvariantCulture)},{y.ToString(CultureInfo.InvariantCulture)},{z.ToString(CultureInfo.InvariantCulture)}";

    public string ToDisplayString() => $"({x:F1}, {y:F1}, {z:F1})";

    public float DistanceTo(Vector3 other)
    {
        float dx = x - other.x, dy = y - other.y, dz = z - other.z;
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    public static Vector3 FromString(string s)
    {
        var spl = s.Split(',');
        return new Vector3
        {
            x = float.Parse(spl[0], CultureInfo.InvariantCulture),
            y = float.Parse(spl[1], CultureInfo.InvariantCulture),
            z = float.Parse(spl[2], CultureInfo.InvariantCulture),
        };
    }
}

public enum WeatherType : int
{
    Natural = 0,
    Sunny = 1,
    Cloudy = 2,
    Rain = 3,
    Snow = 4,
    Drought = 5,
    Mist = 6,
    Storm = 7,
    Snowstorm = 8,
}

public sealed class WeatherOption(WeatherType value, string label)
{
    public WeatherType Value { get; } = value;
    public string Label { get; } = label;
    public override string ToString() => Label;
}

public struct GameTime
{
    public int Hour;
    public int Minute;
    public int Second;
    public double TotalMinutes;

    public readonly string PeriodName => GetPeriodName(Hour);

    public static string GetPeriodName(int hour) => hour switch
    {
        >= 5 and <= 11 => "Morning",
        >= 12 and <= 18 => "Midday",
        >= 19 and <= 20 => "Evening",
        _ => "Night",
    };

    public override readonly string ToString() => $"{Hour:D2}:{Minute:D2}:{Second:D2} ({PeriodName})";
}

public enum HuntMode
{
    LiveRadarMonitor,
    OutbreakMmoReset,
    StaticAlphaReset,
    DistortionReset,
    WarpLoop,
}

public enum PermuteCriteriaMode
{
    Shiny,
    ShinyAlpha,
    Alpha,
    ShinyOrAlpha,
}

public enum PermutePathFilter
{
    FeasibleOnly,
    FeasibleNoGhosts,
    NoMultiBattles,
    SingleAdvancesOnly,
    AllPaths,
}

public sealed class HuntFilter
{
    public bool RequireShiny { get; set; } = true;
    public bool RequireAlpha { get; set; }
    public HashSet<ushort> SpeciesFilter { get; set; } = [];
    public int MinPerfectIVs { get; set; }
    public bool SquareShinyOnly { get; set; }
    public bool StaticAlphasOnly { get; set; }
    public bool OutbreaksOnly { get; set; }
}

public sealed class LiveSpawnEntry
{
    public int GroupId { get; init; }
    public ulong SpawnerHash { get; init; }
    public ulong GeneratorSeed { get; init; }
    public ulong GroupSeed { get; init; }
    public ulong MmoSeed { get; init; }
    public Vector3 Position { get; init; }
    public string Label { get; init; } = "";
    public string Category { get; init; } = "Regular"; // Regular, StaticAlpha, Legend, Outbreak, Distortion
    public ushort Species { get; init; }
    public byte Form { get; init; }
    public string SpeciesName { get; init; } = "";
    public bool IsShiny { get; init; }
    public bool IsSquareShiny { get; init; }
    public bool IsAlpha { get; init; }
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
    public string Extra { get; init; } = "";

    public string IVString => $"{IVs[0]:00}/{IVs[1]:00}/{IVs[2]:00}/{IVs[3]:00}/{IVs[4]:00}/{IVs[5]:00}";
    public int PerfectIVCount => IVs.Count(v => v == 31);
    public string ShinyTag => !IsShiny ? "" : IsSquareShiny ? "■" : "★";
    public string GenderText => Gender switch { 0 => "M", 1 => "F", _ => "-" };
    public string CoordsText => Position.ToDisplayString();
}

public sealed class OutbreakEntry
{
    public bool IsMMO { get; init; }
    public HisuiArea Area { get; init; }
    public string AreaName => PLAOffsets.GetAreaDisplayName(Area);
    public int BlockAreaIndex { get; init; }
    public int Index { get; init; }
    public ushort Species { get; init; }
    public ushort Form { get; init; }
    public string SpeciesName => PKHeX.Core.SpeciesName.GetSpeciesName(Species, 2);
    public PermuteMMO.Lib.MassiveOutbreakSpawnerStatus Status { get; init; }
    public Vector3 Position { get; init; }
    public ulong GroupSeed { get; set; }
    public ulong RawBlockGroupSeed { get; init; }
    public string SeedSource { get; set; } = "Outbreak Block";
    public bool IsVerifiedWave1Seed { get; set; } = true;
    public int? LiveSpawnerGroupId { get; set; }
    public ulong CountSeed { get; init; }
    public ulong BaseTable { get; init; }
    public ulong BonusTable { get; init; }
    public byte BaseCount { get; init; }
    public byte BonusCount { get; init; }
    public uint SpawnedCount { get; init; }
    public ulong SpawnerNameHash { get; init; }
    public bool HasBonus => BonusTable is not (0 or 0xCBF29CE484222645) && BonusCount > 0;

    public int DirectShinyCount { get; set; }
    public int DirectShalphaCount { get; set; }
    public bool HasPermutedShiny { get; set; }
    public bool HasPermutedShalpha { get; set; }
    public int PermuteResultCount { get; set; }
    public string Summary { get; set; } = "";
    public List<EntityResult> DirectSpawns { get; set; } = [];
    public List<EntityResult> BonusSpawns { get; set; } = [];
    public List<string> PermuteLines { get; set; } = [];

    public string KindText => IsMMO ? (HasBonus ? "MMO+" : "MMO") : "MO";
    public string StatusText => IsMMO ? Status.ToString() : "Active";
    public string CountText => HasBonus ? $"{BaseCount}+{BonusCount}" : $"{BaseCount}";
    public string CoordsText => Position.ToDisplayString();
    public string DirectHitsText => DirectShalphaCount > 0 ? $"★α {DirectShalphaCount} (★ {DirectShinyCount})"
        : DirectShinyCount > 0 ? $"★ {DirectShinyCount}" : "-";
    public string PermuteHitsText => PermuteResultCount == 0 ? "-"
        : HasPermutedShalpha ? $"★α! ({PermuteResultCount})"
        : $"★ ({PermuteResultCount})";
}

public sealed class BattleWildEntry
{
    public int SlotIndex { get; init; }
    public PA8 Entity { get; init; } = null!;
    public string SpeciesName => PKHeX.Core.SpeciesName.GetSpeciesName(Entity.Species, 2);
    public bool IsShiny => Entity.IsShiny;
    public bool IsSquareShiny => Entity.ShinyXor == 0;
    public bool IsAlpha => Entity.IsAlpha;
    public string ShinyTag => !IsShiny ? "" : IsSquareShiny ? "■" : "★";
    public string IVString => $"{Entity.IV_HP:00}/{Entity.IV_ATK:00}/{Entity.IV_DEF:00}/{Entity.IV_SPA:00}/{Entity.IV_SPD:00}/{Entity.IV_SPE:00}";
    public string NatureName => GameInfo.GetStrings(GameLanguage.DefaultLanguage).Natures[(int)Entity.Nature];
}

public static class ExceptionUtil
{
    public static string FormatShort(Exception ex)
    {
        var parts = new List<string>();
        for (Exception? cur = ex; cur is not null; cur = cur.InnerException)
            parts.Add($"{cur.GetType().Name}: {cur.Message}");
        return string.Join(" --> ", parts);
    }

    public static string FormatFull(Exception ex)
    {
        var lines = new List<string>();
        Exception deepest = ex;
        for (Exception? cur = ex; cur is not null; cur = cur.InnerException)
        {
            lines.Add($"{cur.GetType().FullName}: {cur.Message}");
            deepest = cur;
        }

        if (!string.IsNullOrWhiteSpace(deepest.StackTrace))
        {
            lines.Add("");
            var stackLines = deepest.StackTrace.Split('\n');
            int take = Math.Min(10, stackLines.Length);
            for (int i = 0; i < take; i++)
                lines.Add(stackLines[i].TrimEnd('\r'));
        }

        return string.Join(Environment.NewLine, lines);
    }
}
