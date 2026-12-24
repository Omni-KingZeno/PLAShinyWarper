using EtumrepMMO.Lib;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public static class SeedReverserService
{
    public static Task<(ulong Seed, int FirstIndex)> FindSeedFromFilesAsync(
        IEnumerable<string> files,
        byte maxRolls = GroupSeedFinder.MaxRolls,
        SpawnerType mode = SpawnerType.All)
    {
        var arr = files.ToArray();
        return Task.Run(() => GroupSeedFinder.FindSeed(arr, maxRolls, mode));
    }

    public static Task<(ulong Seed, int FirstIndex)> FindSeedFromEntitiesAsync(
        IEnumerable<PKM> entities,
        byte maxRolls = GroupSeedFinder.MaxRolls,
        SpawnerType mode = SpawnerType.All)
    {
        var arr = entities.ToArray();
        return Task.Run(() => GroupSeedFinder.FindSeed(arr, maxRolls, mode));
    }
}

