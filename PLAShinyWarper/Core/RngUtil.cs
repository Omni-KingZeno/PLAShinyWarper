using System.Runtime.CompilerServices;
using PermuteMMO.Lib;
using PKHeX.Core;

namespace PLAShinyWarper.Core;

public readonly record struct FixedRollResult(
    uint EC,
    uint FakeTID,
    uint PID,
    uint ShinyXor,
    bool IsShiny,
    bool IsSquareShiny,
    int RollCountUsed,
    int RollCountAllowed,
    byte[] IVs,
    byte Ability,
    byte Gender,
    byte Nature);

public static class RngUtil
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetShinyXor(uint pid, uint oid)
    {
        uint xor = pid ^ oid;
        return (xor ^ (xor >> 16)) & 0xFFFF;
    }

    public static FixedRollResult GenerateFixed(ulong genSeed, int shinyRolls, int guaranteedIVs = 0, int genderRatio = 127)
    {
        shinyRolls = Math.Max(1, shinyRolls);
        var rng = new Xoroshiro128Plus(genSeed);

        uint ec = (uint)rng.NextInt();
        uint fakeTid = (uint)rng.NextInt();

        uint pid = 0;
        uint shinyXor = 0xFFFF;
        bool isShiny = false;
        int ctr = 0;
        do
        {
            ctr++;
            pid = (uint)rng.NextInt();
            shinyXor = GetShinyXor(pid, fakeTid);
            if (shinyXor < 16)
            {
                isShiny = true;
                break;
            }
        } while (ctr < shinyRolls);

        const byte UNSET = byte.MaxValue;
        var ivs = new byte[] { UNSET, UNSET, UNSET, UNSET, UNSET, UNSET };
        for (int i = 0; i < guaranteedIVs; i++)
        {
            int idx;
            do { idx = (int)rng.NextInt(6); }
            while (ivs[idx] != UNSET);
            ivs[idx] = 31;
        }
        for (int i = 0; i < 6; i++)
        {
            if (ivs[i] == UNSET)
                ivs[i] = (byte)rng.NextInt(32);
        }

        byte ability = (byte)rng.NextInt(2);
        byte gender = genderRatio switch
        {
            PersonalInfo.RatioMagicGenderless => 2,
            PersonalInfo.RatioMagicFemale => 1,
            PersonalInfo.RatioMagicMale => 0,
            _ => (int)rng.NextInt(253) + 1 < genderRatio ? (byte)1 : (byte)0,
        };
        byte nature = (byte)rng.NextInt(25);

        return new FixedRollResult(
            ec, fakeTid, pid, shinyXor,
            isShiny, isShiny && shinyXor == 0,
            ctr, shinyRolls, ivs, ability, gender, nature);
    }

    public static int GetShinyRollsForSpecies(ushort species, SpawnType spawnType = SpawnType.Regular)
    {
        if (species == 0 || !SaveFileParameter.UseSaveFileShinyRolls)
            return SaveFileParameter.HasCharm ? 4 : 1;

        try
        {
            return SaveFileParameter.GetRerollCount(species, spawnType);
        }
        catch
        {
            return SaveFileParameter.HasCharm ? 4 : 1;
        }
    }

    public static int GetMaxPossibleRolls(SpawnType spawnType = SpawnType.Regular)
    {
        int charm = SaveFileParameter.HasCharm ? 3 : 0;
        return spawnType switch
        {
            SpawnType.Outbreak => 1 + 1 + 2 + charm + (int)(SpawnType.Outbreak - 7),
            SpawnType.MMO => 1 + 1 + 2 + charm + (int)(SpawnType.MMO - 7),
            _ => 1 + 1 + 2 + charm,
        };
    }

    public static FixedRollResult PeekSpawnerFirstRoll(ulong groupSeed, int shinyRolls, int guaranteedIVs = 0, int genderRatio = 127)
    {
        var mainRng = new Xoroshiro128Plus(groupSeed);
        ulong subSeed = mainRng.Next();
        _ = mainRng.Next(); // alpha seed
        var slotRng = new Xoroshiro128Plus(subSeed);
        _ = slotRng.Next(); // encounter slot roll
        ulong genSeed = slotRng.Next();
        return GenerateFixed(genSeed, shinyRolls, guaranteedIVs, genderRatio);
    }

    public static bool MatchesRollFilter(FixedRollResult roll, HuntFilter filter)
    {
        if (filter.RequireShiny && !roll.IsShiny)
            return false;
        if (filter.SquareShinyOnly && !roll.IsSquareShiny)
            return false;
        if (filter.MinPerfectIVs > 0 && roll.IVs.Count(v => v == 31) < filter.MinPerfectIVs)
            return false;
        return true;
    }

    public static (int Advance, FixedRollResult Roll)? FindFirstMatchingAdvance(
        ulong nextGroupSeed,
        int startAdvance,
        int maxAdvance,
        int shinyRolls,
        int guaranteedIVs,
        int genderRatio,
        HuntFilter filter)
    {
        if (nextGroupSeed == 0 || startAdvance > maxAdvance)
            return null;

        var mainRng = new Xoroshiro128Plus(nextGroupSeed);
        for (int adv = startAdvance; adv <= maxAdvance; adv++)
        {
            ulong subSeed = mainRng.Next();
            _ = mainRng.Next(); // alpha seed
            var slotRng = new Xoroshiro128Plus(subSeed);
            _ = slotRng.Next(); // encounter slot
            ulong fixedSeed = slotRng.Next();
            var roll = GenerateFixed(fixedSeed, shinyRolls, guaranteedIVs, genderRatio);
            if (MatchesRollFilter(roll, filter))
                return (adv, roll);
            mainRng = new Xoroshiro128Plus(mainRng.Next());
        }
        return null;
    }

    public static int FindNextShinyAdvance(ulong groupSeed, int shinyRolls, int guaranteedIVs = 0, int maxAdvances = 250, int genderRatio = 127)
    {
        var mainRng = new Xoroshiro128Plus(groupSeed);
        for (int adv = 0; adv <= maxAdvances; adv++)
        {
            ulong subSeed = mainRng.Next();
            _ = mainRng.Next();
            var slotRng = new Xoroshiro128Plus(subSeed);
            _ = slotRng.Next();
            ulong genSeed = slotRng.Next();
            var res = GenerateFixed(genSeed, shinyRolls, guaranteedIVs, genderRatio);
            if (res.IsShiny)
                return adv;
            mainRng = new Xoroshiro128Plus(mainRng.Next());
        }
        return -1;
    }

    public static string GetNatureName(byte nature)
    {
        var natures = GameInfo.GetStrings(GameLanguage.DefaultLanguage).Natures;
        return nature < natures.Count ? natures[nature] : nature.ToString();
    }
}
