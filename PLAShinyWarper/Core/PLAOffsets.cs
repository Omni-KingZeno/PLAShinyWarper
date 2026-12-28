using PKHeX.Core;

namespace PLAShinyWarper.Core;

public enum HisuiArea
{
    ObsidianFieldlands = 0,
    CrimsonMirelands = 1,
    CobaltCoastlands = 2,
    CoronetHighlands = 3,
    AlabasterIcelands = 4,
}

public static class PLAOffsets
{
    public const string TitleId = "01001F5010DFA800";
    public const string BuildId111 = "AEE8F150DDA1B5A8";
    public const ulong GroupSeedSubConst = 0x82A2B175229D6A5B;
    public const int Pa8Size = 0x168;
    public const int SpawnerStride = 0x440;
    public const int SubSpawnerStride = 0x40;
    public const int SpawnerHeaderOffset = 0x70;
    public const int MassOutbreakOffset = 0x20;
    public const int MassOutbreakSize = 0x190;
    public const int MassiveOutbreakOffset = 0x1B0;
    public const int MassiveOutbreakSize = 0x3980;
    public const int PokedexOffset = 0x1C;
    public const int PokedexSize = 0x1E460;
    public const int KeyItemsOffset = 0xAF4;
    public const int KeyItemsSize = 0x190;
    public const ushort ShinyCharmItemId = 632;
    public const int BoxCount = 32;
    public const int BoxSlots = 30;
    public const int BoxStartOffset = 0x68;

    // Verified against PLA 1.1.1 (Build ID: AEE8F150DDA1B5A8)
    public static readonly long[] PlayerCoordJumps = [0x42D4720, 0x18, 0x48, 0x1F0, 0x18, 0x370];
    public const string PlayerCoordExpr = "[[[[[[main+42D4720]+18]+48]+1F0]+18]+370]+90";
    public const long PlayerCoordFinal = 0x90;

    // Active Ride Pokemon teleport/position pointers (PLA 1.1.1, verified from exefs/main)
    public static readonly long[] RideManagerJumps = [0x42D4720, 0x18, 0xD8];
    public const string RideManagerExpr = "[[[main+42D4720]+18]+D8]+0";
    public const ulong RideIsRidingOffset = 0x80;
    public const ulong RideIndexOffset = 0x84;
    public const ulong RideArrayOffset = 0x88;
    public const ulong RideEntryStride = 0x10;
    public const int RideMountCount = 5; // Wyrdeer, Ursaluna, Basculegion, Sneasler, Braviary

    public static readonly long[] ObjectHandleManagerJumps = [0x42A6E10];
    public const string ObjectHandleManagerExpr = "[main+42A6E10]+0";
    public const ulong HandleMgrChunkArrayOffset = 0x70;
    public const ulong HandleMgrBaseOffset = 0xA8;
    public const ulong HandleMgrMaxCountOffset = 0xB0;
    public const ulong HandleChunkEntryStride = 0x20;

    public const ulong GflControlBlockObjPtrOffset = 0x18;
    public const ulong GflControlBlockObjBias = 0x50;
    public const ulong ComponentTransformCtrlOffset = 0x1A8;
    public const ulong RideObjControllerHandleOffset = 0x250; // +0x248 + 0x8
    public const ulong CharCtrlPhysicsCtrlOffset = 0xAD0;

    public const ulong TransformRotOffset = 0xC0;
    public const ulong TransformPosOffset = 0xD0;
    public const ulong TransformDirtyOffset = 0xE0;

    public const ulong PhysStateOffset = 0x7C;
    public const int PhysStateActive = 2;
    public const ulong PhysWarpFlagOffset = 0x80;
    public const ulong PhysWarpPosOffset = 0x90;
    public const ulong PhysWarpRotOffset = 0xA0;
    public const ulong PhysProxyPtrOffset = 0xD0;
    public const ulong PhysProxyPosOffset = 0x90;

    public static readonly long[] WeatherJumps = [0x42D4720, 0x18, 0xA0];
    public const string WeatherExpr = "[[[main+42D4720]+18]+A0]+0";

    public static readonly long[] TimeJumps = [0x42D4720, 0x18, 0x100, 0x18];
    public const string TimeExpr = "[[[[main+42D4720]+18]+100]+18]+20";
    public static readonly long[] TimeFallbackJumps = [0x42D4720, 0x18, 0xA0, 0x78, 0x18];
    public const string TimeFallbackExpr = "[[[[[main+42D4720]+18]+A0]+78]+18]+20";
    public const long TimeFinal = 0x20;

    public static readonly long[] SpawnerTableJumps = [0x42A6EE0, 0x330];
    public const string SpawnerTableExpr = "[[main+42A6EE0]+330]+0";

    public static readonly long[] OutbreakBlockJumps = [0x42BA6B0, 0x2B0, 0x58, 0x18];
    public const string OutbreakBlockExpr = "[[[[main+42BA6B0]+2B0]+58]+18]+0";

    public static readonly long[] PokedexJumps = [0x42BA6B0, 0x248, 0x58, 0x18];
    public const string PokedexExpr = "[[[[main+42BA6B0]+248]+58]+18]+1C";

    public static readonly long[] KeyItemsJumps = [0x42BA6B0, 0x230];
    public const string KeyItemsExpr = "[[main+42BA6B0]+230]+AF4";

    public static readonly long[] BoxStartJumps = [0x42BA6B0, 0x1F0];
    public const string BoxStartExpr = "[[main+42BA6B0]+1F0]+68";

    public static readonly long[] OverworldJumps = [0x42C30E8];
    public const string OverworldExpr = "[main+42C30E8]+1A9";
    public const long OverworldFinal = 0x1A9;

    public static readonly long[] PartyJumps = [0x42A7000, 0xD0, 0x58];
    public const string PartyExpr = "[[[main+42A7000]+D0]+58]+0";

    public static readonly long[] WildBattleJumps = [0x42A6F00, 0xB0, 0xE0, 0xD0];
    public const string WildBattleExpr = "[[[[main+42A6F00]+B0]+E0]+D0]+0";

    public static readonly long[] DistortionManagerBaseJumps = [0x42CC4D8, 0xC0, 0x1C0];

    // Shaking trees, ore crystals, boxes & snow piles (save block 0x0A49F0EF)
    public const uint LandmarkBlockKey = 0x0A49F0EF;
    public const int LandmarkPairCount = 500;
    public const int LandmarkBlockBytes = LandmarkPairCount * 16; // 8000 bytes (500 x (u64 hash, u64 seed))
    public const ulong LandmarkSentinelEmpty = 0xCBF29CE484222645UL;
    public static readonly long[] SaveDataObjectJumps = [0x42BA6B0];
    public const string SaveDataObjectExpr = "[main+42BA6B0]+0";
    public const ulong LandmarkRamScanStart = 0x2300000;
    public const ulong LandmarkRamScanEnd = 0x2680000;

    // Verified main-relative code patch offsets (PLA 1.1.1)
    public const ulong ActivateDistortionCodeOffset = 0x024A0428;
    public const uint ActivateDistortionOriginal = 0x7100052A;
    public const uint ActivateDistortionPatch = 0x5280010A;

    public const ulong InvincibleTrainer1Offset = 0x024E9444;
    public const ulong InvincibleTrainer2Offset = 0x024E964C;
    public const uint InvincibleOriginal = 0x6DBD23E9;
    public const uint InvinciblePatch = 0xD65F03C0;

    public static readonly HisuiArea[] AllAreas =
    [
        HisuiArea.ObsidianFieldlands,
        HisuiArea.CrimsonMirelands,
        HisuiArea.CobaltCoastlands,
        HisuiArea.CoronetHighlands,
        HisuiArea.AlabasterIcelands,
    ];

    public static ulong GetAreaHash(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => 0xE3BBEF047A645A1D,
        HisuiArea.CrimsonMirelands => 0xE3BBEC047A645504,
        HisuiArea.CobaltCoastlands => 0xE3BBED047A6456B7,
        HisuiArea.CoronetHighlands => 0xE3BBEA047A64519E,
        HisuiArea.AlabasterIcelands => 0xE3BBEB047A645351,
        _ => 0,
    };

    public static HisuiArea? GetAreaFromHash(ulong hash) => hash switch
    {
        0xE3BBEF047A645A1D => HisuiArea.ObsidianFieldlands,
        0xE3BBEC047A645504 => HisuiArea.CrimsonMirelands,
        0xE3BBED047A6456B7 => HisuiArea.CobaltCoastlands,
        0xE3BBEA047A64519E => HisuiArea.CoronetHighlands,
        0xE3BBEB047A645351 => HisuiArea.AlabasterIcelands,
        _ => null,
    };

    public static string GetAreaDisplayName(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => "Obsidian Fieldlands",
        HisuiArea.CrimsonMirelands => "Crimson Mirelands",
        HisuiArea.CobaltCoastlands => "Cobalt Coastlands",
        HisuiArea.CoronetHighlands => "Coronet Highlands",
        HisuiArea.AlabasterIcelands => "Alabaster Icelands",
        _ => area.ToString(),
    };

    public static string GetAreaJsonFile(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => "obsidianfieldlands.json",
        HisuiArea.CrimsonMirelands => "crimsonmirelands.json",
        HisuiArea.CobaltCoastlands => "cobaltcoastlands.json",
        HisuiArea.CoronetHighlands => "coronethighlands.json",
        HisuiArea.AlabasterIcelands => "alabastericelands.json",
        _ => "obsidianfieldlands.json",
    };

    public static string GetAreaMapKey(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => "obsidianfieldlands",
        HisuiArea.CrimsonMirelands => "crimsonmirelands",
        HisuiArea.CobaltCoastlands => "cobaltcoastlands",
        HisuiArea.CoronetHighlands => "coronethighlands",
        HisuiArea.AlabasterIcelands => "alabastericelands",
        _ => "obsidianfieldlands",
    };

    public static Vector3 GetDefaultCampCoords(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => new(365.36f, 52.0f, 136.10f),
        HisuiArea.CrimsonMirelands => new(242.45f, 55.64f, 435.84f),
        HisuiArea.CobaltCoastlands => new(71.06f, 45.16f, 625.38f),
        HisuiArea.CoronetHighlands => new(892.75f, 36.45f, 922.92f),
        HisuiArea.AlabasterIcelands => new(533.77f, 31.13f, 912.42f),
        _ => new(365.36f, 52.0f, 136.10f),
    };

    public static Vector3 GetProfessorCoords(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => new(HexFloat(0x43AC18AC), HexFloat(0x4242DEC9), HexFloat(0x4305C37C)),
        HisuiArea.CrimsonMirelands => new(HexFloat(0x436208ED), HexFloat(0x425FD612), HexFloat(0x43DBCD87)),
        HisuiArea.CobaltCoastlands => new(HexFloat(0x425E5D04), HexFloat(0x4237E63D), HexFloat(0x44207689)),
        HisuiArea.CoronetHighlands => new(HexFloat(0x44636F1B), HexFloat(0x420FDC78), HexFloat(0x446A1DE5)),
        HisuiArea.AlabasterIcelands => new(HexFloat(0x440B8982), HexFloat(0x41F37461), HexFloat(0x4467EAF7)),
        _ => new(HexFloat(0x43AC18AC), HexFloat(0x4242DEC9), HexFloat(0x4305C37C)),
    };

    public static readonly Vector3 JubilifeGateGuardCoords = new(HexFloat(0x4408C60D), HexFloat(0x4270D7B3), HexFloat(0x43E52E0D));

    public static readonly string[] ObsidianAlphas =
    [
        "Rapidash","Snorlax","Luxio","Floatzel","Staravia","Parasect","Kricketune","Stantler","Bibarel",
        "Scyther","Lopunny","Graveler","Blissey","Heracross","Magikarp","Infernape","Alakazam","Gyarados",
    ];

    public static readonly string[] CrimsonAlphas =
    [
        "Tangrowth","Hippowdon","Skuntank","Onix","Rhyhorn","Honchkrow","Roserade","Lickilicky","Pachirisu",
        "Carnivine","Vespiquen","Yanmega","Ursaring","Toxicroak","Torterra","Sliggoo","Raichu","Ursaring","Whiscash",
    ];

    public static readonly string[] CobaltAlphas =
    [
        "Walrein","Drapion","Purugly","Ambipom","Golduck","Dusknoir","Machoke","Octillery","Mantine",
        "Tentacruel","Ninetales","Chansey","Lumineon","Gyarados","Gastrodon","Qwilfish","Empoleon","Mothim",
    ];

    public static readonly string[] CoronetAlphas =
    [
        "Mothim","Bronzong","Carnivine","Gligar","Gabite","Luxray","Electivire","Goodra","Steelix",
        "Clefable","Golem","Mismagius","Rhyperior","Probopass","Gliscor",
    ];

    public static readonly string[] AlabasterAlphas =
    [
        "Glalie","Abomasnow","Mamoswine","Gardevoir","Sneasel","Chimecho","Machamp","Swinub","Piloswine",
        "Lucario","Electabuzz","Froslass","Garchomp",
    ];

    public static string[] GetStaticAlphas(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => ObsidianAlphas,
        HisuiArea.CrimsonMirelands => CrimsonAlphas,
        HisuiArea.CobaltCoastlands => CobaltAlphas,
        HisuiArea.CoronetHighlands => CoronetAlphas,
        HisuiArea.AlabasterIcelands => AlabasterAlphas,
        _ => [],
    };

    public static readonly Dictionary<ulong, string> KnownLegendHashes = new()
    {
        [0x88AF9BCFDD5FCD8F] = "Landorus",
        [0xA468ADF5964CCE65] = "Enamorus",
        [0xB8B7D33AB95F7A11] = "Tornadus",
        [0x08398514506FBE25] = "Thundurus",
        [0xCDE0EAB0B0192256] = "Shaymin",
        [0x14044B0D5D36E4B6] = "Darkrai",
        [0x80E30B44446F80BE] = "Cresselia",
        [0xDA1BB574FA53D58C] = "Heatran",
        [0x375CE0719E93B5CF] = "Mesprit",
        [0x5A67A8230FAF4B95] = "Uxie",
        [0x33DB175E98E892F7] = "Azelf",
        [0xE1CBACBBA2D63665] = "Manaphy",
        [0x97D85B3BB18FD0AB] = "Phione #1",
        [0x7C9E6D810B343908] = "Phione #2",
        [0x162F766DB48FC6D8] = "Phione #3",
    };

    public static (int Count, int BaseOffset, int RareSum, int CommonSum) GetDistortionInfo(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => (16, 0x990, 112, 546),
        HisuiArea.CrimsonMirelands => (25, 0xC78, 276, 480),
        HisuiArea.CobaltCoastlands => (20, 0xCC0, 163, 580),
        HisuiArea.CoronetHighlands => (20, 0x818, 382, 529),
        HisuiArea.AlabasterIcelands => (24, 0x948, 259, 675),
        _ => (0, 0, 0, 0),
    };

    private static float HexFloat(uint bits) => BitConverter.Int32BitsToSingle(unchecked((int)bits));

    public static Vector3 GetDistortionCoords(HisuiArea area, int id) => (area, id) switch
    {
        (HisuiArea.ObsidianFieldlands, <= 4) => new(HexFloat(0x4402d333), HexFloat(0x4206c0a0), HexFloat(0x43296666)),
        (HisuiArea.ObsidianFieldlands, <= 8) => new(HexFloat(0x43de0ccd), HexFloat(0x41e94aea), HexFloat(0x43f97333)),
        (HisuiArea.ObsidianFieldlands, <= 12) => new(HexFloat(0x44206666), HexFloat(0x4207a9b0), HexFloat(0x4430b333)),
        (HisuiArea.ObsidianFieldlands, _) => new(HexFloat(0x43154ccd), HexFloat(0x42094701), HexFloat(0x443e3333)),

        (HisuiArea.CrimsonMirelands, <= 4) => new(HexFloat(0x44553333), HexFloat(0x42167c7d), HexFloat(0x4433e000)),
        (HisuiArea.CrimsonMirelands, <= 8) => new(HexFloat(0x43d9d99a), HexFloat(0x4215872e), HexFloat(0x445de666)),
        (HisuiArea.CrimsonMirelands, <= 12) => new(HexFloat(0x44374666), HexFloat(0x4214dc82), HexFloat(0x4449eccd)),
        (HisuiArea.CrimsonMirelands, <= 20) => new(HexFloat(0x444b8000), HexFloat(0x42876336), HexFloat(0x43e72666)),
        (HisuiArea.CrimsonMirelands, _) => new(HexFloat(0x438b3333), HexFloat(0x4226454b), HexFloat(0x44200666)),

        (HisuiArea.CobaltCoastlands, <= 4) => new(HexFloat(0x4367b333), HexFloat(0x41da6666), HexFloat(0x44014ccd)),
        (HisuiArea.CobaltCoastlands, <= 8) => new(HexFloat(0x4373cccd), HexFloat(0x41df9edd), HexFloat(0x4439999a)),
        (HisuiArea.CobaltCoastlands, <= 12) => new(HexFloat(0x441866e1), HexFloat(0x41eba8a7), HexFloat(0x445d8480)),
        (HisuiArea.CobaltCoastlands, <= 16) => new(HexFloat(0x438ac000), HexFloat(0x421cc140), HexFloat(0x432e4ccd)),
        (HisuiArea.CobaltCoastlands, _) => new(HexFloat(0x43a12666), HexFloat(0x4291b53c), HexFloat(0x43b02666)),

        (HisuiArea.CoronetHighlands, <= 4) => new(HexFloat(0x44166000), HexFloat(0x428c2f78), HexFloat(0x442cd333)),
        (HisuiArea.CoronetHighlands, <= 8) => new(HexFloat(0x44048002), HexFloat(0x42ac8fe6), HexFloat(0x444cb99a)),
        (HisuiArea.CoronetHighlands, <= 12) => new(HexFloat(0x43e7aa3d), HexFloat(0x430248a7), HexFloat(0x43f90666)),
        (HisuiArea.CoronetHighlands, <= 16) => new(HexFloat(0x439a41ec), HexFloat(0x430803fe), HexFloat(0x44159ba6)),
        (HisuiArea.CoronetHighlands, _) => new(HexFloat(0x43426666), HexFloat(0x42eb01e5), HexFloat(0x44211333)),

        (HisuiArea.AlabasterIcelands, <= 4) => new(HexFloat(0x4427f333), HexFloat(0x4210645d), HexFloat(0x4405c000)),
        (HisuiArea.AlabasterIcelands, <= 8) => new(HexFloat(0x43e8599a), HexFloat(0x420ca920), HexFloat(0x43f7c000)),
        (HisuiArea.AlabasterIcelands, <= 12) => new(HexFloat(0x440ea000), HexFloat(0x41fe8750), HexFloat(0x4435c000)),
        (HisuiArea.AlabasterIcelands, <= 16) => new(HexFloat(0x43b6b333), HexFloat(0x42073571), HexFloat(0x4422999a)),
        (HisuiArea.AlabasterIcelands, <= 20) => new(HexFloat(0x444f999a), HexFloat(0x41f13987), HexFloat(0x43bf6666)),
        (HisuiArea.AlabasterIcelands, _) => new(HexFloat(0x433ecccd), HexFloat(0x4206563e), HexFloat(0x4428199a)),
        _ => new(512f, 50f, 512f),
    };

    public static string GetDistortionLocationName(HisuiArea area, int id) => (area, id) switch
    {
        (HisuiArea.ObsidianFieldlands, <= 4) => "Horseshoe Plains",
        (HisuiArea.ObsidianFieldlands, <= 8) => "Windswept Run",
        (HisuiArea.ObsidianFieldlands, <= 12) => "Nature's Pantry",
        (HisuiArea.ObsidianFieldlands, _) => "Sandgem Flats",

        (HisuiArea.CrimsonMirelands, <= 4) => "Droning Meadow",
        (HisuiArea.CrimsonMirelands, <= 8) => "Holm of Trials",
        (HisuiArea.CrimsonMirelands, <= 12) => "Location Unknown",
        (HisuiArea.CrimsonMirelands, <= 16) => "North of Ursa's Ring",
        (HisuiArea.CrimsonMirelands, <= 20) => "Right of Bolderoll Slope",
        (HisuiArea.CrimsonMirelands, _) => "Gapejaw Bog",

        (HisuiArea.CobaltCoastlands, <= 4) => "Below Windbreak Stand",
        (HisuiArea.CobaltCoastlands, <= 8) => "Right of Crossing Slope",
        (HisuiArea.CobaltCoastlands, <= 12) => "Right of Bather's Lagoon",
        (HisuiArea.CobaltCoastlands, <= 16) => "Left of Islespy Shore",
        (HisuiArea.CobaltCoastlands, _) => "Right of Windbreak Stand",

        (HisuiArea.CoronetHighlands, <= 4) => "Sonorous Path / Celestica Trail",
        (HisuiArea.CoronetHighlands, <= 8) => "Ancient Quarry",
        (HisuiArea.CoronetHighlands, <= 12) => "North of Primeval Grotto",
        (HisuiArea.CoronetHighlands, <= 16) => "South of Sacred Plaza",
        (HisuiArea.CoronetHighlands, _) => "Bolderoll Ravine / Stonetooth Rows",

        (HisuiArea.AlabasterIcelands, <= 4) => "Bonechill / Avalugg's Legacy",
        (HisuiArea.AlabasterIcelands, <= 8) => "Left of Avalugg's Legacy",
        (HisuiArea.AlabasterIcelands, <= 12) => "Bonechill / Whiteout Valley",
        (HisuiArea.AlabasterIcelands, <= 16) => "Right of Arena's Approach",
        (HisuiArea.AlabasterIcelands, <= 20) => "Heart's Crag",
        (HisuiArea.AlabasterIcelands, _) => "North of Avalanche Slopes",
        _ => "Unknown",
    };

    public static (ushort Species, bool IsAlpha) GetCommonDistortionSpecies(HisuiArea area, double slot) => area switch
    {
        HisuiArea.ObsidianFieldlands => slot switch
        {
            < 75 => ((ushort)Species.Onix, false),
            < 76 => ((ushort)Species.Onix, true),
            < 86 => ((ushort)Species.Steelix, false),
            < 87 => ((ushort)Species.Steelix, true),
            < 187 => ((ushort)Species.Haunter, false),
            < 188 => ((ushort)Species.Haunter, true),
            < 198 => ((ushort)Species.Gengar, false),
            < 199 => ((ushort)Species.Gengar, true),
            < 299 => ((ushort)Species.Lickitung, false),
            < 300 => ((ushort)Species.Lickitung, true),
            < 350 => ((ushort)Species.Lickilicky, false),
            < 351 => ((ushort)Species.Lickilicky, true),
            < 451 => ((ushort)Species.Ursaring, false),
            < 452 => ((ushort)Species.Ursaring, true),
            < 472 => ((ushort)Species.Toxicroak, false),
            < 473 => ((ushort)Species.Toxicroak, true),
            < 523 => ((ushort)Species.Eevee, false),
            < 524 => ((ushort)Species.Eevee, true),
            < 534 => ((ushort)Species.Leafeon, false),
            < 535 => ((ushort)Species.Leafeon, true),
            < 545 => ((ushort)Species.Sylveon, false),
            _ => ((ushort)Species.Sylveon, true),
        },
        HisuiArea.CrimsonMirelands => slot switch
        {
            < 100 => ((ushort)Species.Floatzel, false),
            < 101 => ((ushort)Species.Floatzel, true),
            < 111 => ((ushort)Species.Snorlax, false),
            < 112 => ((ushort)Species.Snorlax, true),
            < 212 => ((ushort)Species.Drifblim, false),
            < 213 => ((ushort)Species.Drifblim, true),
            < 233 => ((ushort)Species.Lopunny, false),
            < 234 => ((ushort)Species.Lopunny, true),
            < 334 => ((ushort)Species.Luxio, false),
            < 335 => ((ushort)Species.Luxio, true),
            < 375 => ((ushort)Species.Luxray, false),
            < 376 => ((ushort)Species.Luxray, true),
            < 406 => ((ushort)Species.Heracross, false),
            < 407 => ((ushort)Species.Heracross, true),
            < 457 => ((ushort)Species.Eevee, false),
            < 458 => ((ushort)Species.Eevee, true),
            < 468 => ((ushort)Species.Umbreon, false),
            < 469 => ((ushort)Species.Umbreon, true),
            < 479 => ((ushort)Species.Flareon, false),
            _ => ((ushort)Species.Flareon, true),
        },
        HisuiArea.CobaltCoastlands => slot switch
        {
            < 100 => ((ushort)Species.Kadabra, false),
            < 101 => ((ushort)Species.Kadabra, true),
            < 111 => ((ushort)Species.Alakazam, false),
            < 112 => ((ushort)Species.Alakazam, true),
            < 212 => ((ushort)Species.Rhydon, false),
            < 213 => ((ushort)Species.Rhydon, true),
            < 223 => ((ushort)Species.Rhyperior, false),
            < 224 => ((ushort)Species.Rhyperior, true),
            < 324 => ((ushort)Species.Skuntank, false),
            < 325 => ((ushort)Species.Skuntank, true),
            < 425 => ((ushort)Species.Carnivine, false),
            < 426 => ((ushort)Species.Carnivine, true),
            < 526 => ((ushort)Species.MrMime, false),
            < 527 => ((ushort)Species.MrMime, true),
            < 557 => ((ushort)Species.Eevee, false),
            < 558 => ((ushort)Species.Eevee, true),
            < 568 => ((ushort)Species.Vaporeon, false),
            < 569 => ((ushort)Species.Vaporeon, true),
            < 579 => ((ushort)Species.Flareon, false),
            _ => ((ushort)Species.Flareon, true),
        },
        HisuiArea.CoronetHighlands => slot switch
        {
            < 100 => ((ushort)Species.Magmar, false),
            < 101 => ((ushort)Species.Magmar, true),
            < 201 => ((ushort)Species.Dusclops, false),
            < 202 => ((ushort)Species.Dusclops, true),
            < 212 => ((ushort)Species.Dusknoir, false),
            < 213 => ((ushort)Species.Dusknoir, true),
            < 313 => ((ushort)Species.Octillery, false),
            < 314 => ((ushort)Species.Octillery, true),
            < 414 => ((ushort)Species.Drapion, false),
            < 415 => ((ushort)Species.Drapion, true),
            < 455 => ((ushort)Species.Ambipom, false),
            < 456 => ((ushort)Species.Ambipom, true),
            < 506 => ((ushort)Species.Eevee, false),
            < 507 => ((ushort)Species.Eevee, true),
            < 517 => ((ushort)Species.Jolteon, false),
            < 518 => ((ushort)Species.Jolteon, true),
            < 528 => ((ushort)Species.Sylveon, false),
            _ => ((ushort)Species.Sylveon, true),
        },
        HisuiArea.AlabasterIcelands => slot switch
        {
            < 100 => ((ushort)Species.Electabuzz, false),
            < 102 => ((ushort)Species.Electabuzz, true),
            < 112 => ((ushort)Species.Electivire, false),
            < 113 => ((ushort)Species.Electivire, true),
            < 173 => ((ushort)Species.Pikachu, false),
            < 175 => ((ushort)Species.Pikachu, true),
            < 195 => ((ushort)Species.Raichu, false),
            < 196 => ((ushort)Species.Raichu, true),
            < 296 => ((ushort)Species.Sealeo, false),
            < 298 => ((ushort)Species.Sealeo, true),
            < 378 => ((ushort)Species.Walrein, false),
            < 379 => ((ushort)Species.Walrein, true),
            < 459 => ((ushort)Species.Rapidash, false),
            < 460 => ((ushort)Species.Rapidash, true),
            < 500 => ((ushort)Species.Tangrowth, false),
            < 501 => ((ushort)Species.Tangrowth, true),
            < 601 => ((ushort)Species.Scyther, false),
            < 602 => ((ushort)Species.Scyther, true),
            < 652 => ((ushort)Species.Eevee, false),
            < 653 => ((ushort)Species.Eevee, true),
            < 663 => ((ushort)Species.Glaceon, false),
            < 664 => ((ushort)Species.Glaceon, true),
            < 674 => ((ushort)Species.Espeon, false),
            _ => ((ushort)Species.Espeon, true),
        },
        _ => (0, false),
    };

    public static (ushort Species, bool IsAlpha) GetRareDistortionSpecies(HisuiArea area, double slot) => area switch
    {
        HisuiArea.ObsidianFieldlands => slot switch
        {
            <= 100 => ((ushort)Species.Sneasel, false),
            < 101 => ((ushort)Species.Sneasel, true),
            < 111 => ((ushort)Species.Weavile, false),
            _ => ((ushort)Species.Weavile, true),
        },
        HisuiArea.CrimsonMirelands => slot switch
        {
            <= 100 => ((ushort)Species.Porygon, false),
            < 101 => ((ushort)Species.Porygon, true),
            < 111 => ((ushort)Species.Porygon2, false),
            < 112 => ((ushort)Species.Porygon2, true),
            < 117 => ((ushort)Species.PorygonZ, false),
            < 118 => ((ushort)Species.PorygonZ, true),
            < 218 => ((ushort)Species.Cyndaquil, false),
            < 219 => ((ushort)Species.Cyndaquil, true),
            < 269 => ((ushort)Species.Quilava, false),
            < 270 => ((ushort)Species.Quilava, true),
            < 275 => ((ushort)Species.Typhlosion, false),
            _ => ((ushort)Species.Typhlosion, true),
        },
        HisuiArea.CobaltCoastlands => slot switch
        {
            <= 100 => ((ushort)Species.Magnemite, false),
            < 101 => ((ushort)Species.Magnemite, true),
            < 151 => ((ushort)Species.Magneton, false),
            < 152 => ((ushort)Species.Magneton, true),
            < 162 => ((ushort)Species.Magnezone, false),
            _ => ((ushort)Species.Magnezone, true),
        },
        HisuiArea.CoronetHighlands => slot switch
        {
            <= 100 => ((ushort)Species.Cranidos, false),
            < 101 => ((ushort)Species.Cranidos, true),
            < 111 => ((ushort)Species.Rampardos, false),
            < 112 => ((ushort)Species.Rampardos, true),
            < 212 => ((ushort)Species.Shieldon, false),
            < 213 => ((ushort)Species.Shieldon, true),
            < 223 => ((ushort)Species.Bastiodon, false),
            < 224 => ((ushort)Species.Bastiodon, true),
            < 324 => ((ushort)Species.Rowlet, false),
            < 325 => ((ushort)Species.Rowlet, true),
            < 375 => ((ushort)Species.Dartrix, false),
            < 376 => ((ushort)Species.Dartrix, true),
            < 381 => ((ushort)Species.Decidueye, false),
            _ => ((ushort)Species.Decidueye, true),
        },
        HisuiArea.AlabasterIcelands => slot switch
        {
            <= 100 => ((ushort)Species.Scizor, false),
            < 101 => ((ushort)Species.Scizor, true),
            < 201 => ((ushort)Species.Oshawott, false),
            < 202 => ((ushort)Species.Oshawott, true),
            < 252 => ((ushort)Species.Dewott, false),
            < 253 => ((ushort)Species.Dewott, true),
            < 258 => ((ushort)Species.Samurott, false),
            _ => ((ushort)Species.Samurott, true),
        },
        _ => (0, false),
    };
}
