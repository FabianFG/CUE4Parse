using System.Runtime.CompilerServices;
using CUE4Parse.UE4.Objects.Core.Misc;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Versions;

[JsonConverter(typeof(EGameConverter))]
public enum EGame : uint
{
    // bytes: 04.NN.FF.XX : 04/05=UE4/5, NN=UE4 subversion, FF=Flags (curently not used), XX=game (0=base engine)
    GAME_UE3_0 = GameUtils.GameUe3Base + (0 << 16),
    GAME_RocketLeague = GAME_UE3_0 + 1,
    GAME_SuddenAttack2 = GAME_UE3_0 + 2,
    GAME_LifeIsStrange = GAME_UE3_0 + 3,
    GAME_MortalRoyale = GAME_UE3_0 + 4,
    GAME_AmericanArmy3 = GAME_UE3_0 + 5,
    GAME_APBReloaded = GAME_UE3_0 + 6,
    GAME_ScourgeOutbreak = GAME_UE3_0 + 7,
    GAME_DirtyBomb = GAME_UE3_0 + 8,
    GAME_Dishonored = GAME_UE3_0 + 9,
    GAME_AvaGlobal = GAME_UE3_0 + 10,
    GAME_LetItDie = GAME_UE3_0 + 11,
    GAME_Paladins = GAME_UE3_0 + 12,

    GAME_UE4_0 = GameUtils.GameUe4Base + (0 << 16),
    GAME_UE4_1 = GameUtils.GameUe4Base + (1 << 16),
    GAME_UE4_2 = GameUtils.GameUe4Base + (2 << 16),
    GAME_UE4_3 = GameUtils.GameUe4Base + (3 << 16),
    GAME_UE4_4 = GameUtils.GameUe4Base + (4 << 16),
    GAME_UE4_5 = GameUtils.GameUe4Base + (5 << 16),
        GAME_ArkSurvivalEvolved = GAME_UE4_5 + 1,
    GAME_UE4_6 = GameUtils.GameUe4Base + (6 << 16),
    GAME_UE4_7 = GameUtils.GameUe4Base + (7 << 16),
    GAME_UE4_8 = GameUtils.GameUe4Base + (8 << 16),
        GAME_TheVanishingofEthanCarter = GAME_UE4_8 + 1,
    GAME_UE4_9 = GameUtils.GameUe4Base + (9 << 16),
    GAME_UE4_10 = GameUtils.GameUe4Base + (10 << 16),
        GAME_SeaOfThieves = GAME_UE4_10 + 1,
        GAME_WhatRemainsofEdithFinch = GAME_UE4_10 + 2,
    GAME_UE4_11 = GameUtils.GameUe4Base + (11 << 16),
        GAME_GearsOfWar4 = GAME_UE4_11 + 1,
        GAME_DaysGone = GAME_UE4_11 + 2,
    GAME_UE4_12 = GameUtils.GameUe4Base + (12 << 16),
        GAME_Abzu = GAME_UE4_12 + 1,
    GAME_UE4_13 = GameUtils.GameUe4Base + (13 << 16),
        GAME_StateOfDecay2 = GAME_UE4_13 + 1,
        GAME_WeHappyFew = GAME_UE4_13 + 2,
        Game_StyxShardsofDarkness = GAME_UE4_13 + 3,
    GAME_UE4_14 = GameUtils.GameUe4Base + (14 << 16),
        GAME_TEKKEN7 = GAME_UE4_14 + 1,
        GAME_TransformersOnline = GAME_UE4_14 + 2,
    GAME_UE4_15 = GameUtils.GameUe4Base + (15 << 16),
        GAME_ConanExiles = GAME_UE4_15 + 1,
    GAME_UE4_16 = GameUtils.GameUe4Base + (16 << 16),
        GAME_PlayerUnknownsBattlegrounds = GAME_UE4_16 + 1,
        GAME_TrainSimWorld2020 = GAME_UE4_16 + 2,
        GAME_NarutotoBorutoShinobiStriker = GAME_UE4_16 + 3,
        GAME_NewGundamBreaker = GAME_UE4_16 + 4,
    GAME_UE4_17 = GameUtils.GameUe4Base + (17 << 16),
        GAME_AWayOut = GAME_UE4_17 + 1,
        GAME_Overhit = GAME_UE4_17 + 2,
    GAME_UE4_18 = GameUtils.GameUe4Base + (18 << 16),
        GAME_KingdomHearts3 = GAME_UE4_18 + 1,
        GAME_FinalFantasy7Remake = GAME_UE4_18 + 2,
        GAME_AceCombat7 = GAME_UE4_18 + 3,
        GAME_FridayThe13th = GAME_UE4_18 + 4,
        GAME_GameForPeace = GAME_UE4_18 + 5,
        GAME_DragonQuestXI = GAME_UE4_18 + 6,
        GAME_CodeVein = GAME_UE4_18 + 7,
        GAME_PUBGMobile = GAME_UE4_18 + 8,
        GAME_PUBGLite = GAME_UE4_18 + 9,
    GAME_UE4_19 = GameUtils.GameUe4Base + (19 << 16),
        GAME_Paragon = GAME_UE4_19 + 1,
        GAME_Ashen = GAME_UE4_19 + 2,
    GAME_UE4_20 = GameUtils.GameUe4Base + (20 << 16),
        GAME_Borderlands3 = GAME_UE4_20 + 1,
    GAME_UE4_21 = GameUtils.GameUe4Base + (21 << 16),
        GAME_StarWarsJediFallenOrder = GAME_UE4_21 + 1,
        GAME_Undawn = GAME_UE4_21 + 2,
    GAME_UE4_22 = GameUtils.GameUe4Base + (22 << 16),
    GAME_UE4_23 = GameUtils.GameUe4Base + (23 << 16),
        GAME_ApexLegendsMobile = GAME_UE4_23 + 1,
    GAME_UE4_24 = GameUtils.GameUe4Base + (24 << 16),
        GAME_TonyHawkProSkater12 = GAME_UE4_24 + 1,
        GAME_BigRumbleBoxingCreedChampions = GAME_UE4_24 + 2,
        GAME_AssaultFireFuture = GAME_UE4_24 + 3,
    GAME_UE4_25 = GameUtils.GameUe4Base + (25 << 16),
        GAME_UE4_25_Plus = GAME_UE4_25 + 1,
        GAME_RogueCompany = GAME_UE4_25 + 2,
        GAME_DeadIsland2 = GAME_UE4_25 + 3,
        GAME_KenaBridgeofSpirits = GAME_UE4_25 + 4,
        GAME_Strinova = GAME_UE4_25 + 5,
        GAME_SYNCED = GAME_UE4_25 + 6,
        GAME_OperationApocalypse = GAME_UE4_25 + 7,
        GAME_Farlight84 = GAME_UE4_25 + 8,
        GAME_StarWarsHunters = GAME_UE4_25 + 9,
        GAME_ThePathless = GAME_UE4_25 + 10,
        GAME_SuicideSquad = GAME_UE4_25 + 11,
        GAME_HellLetLoose = GAME_UE4_25 + 12, // UE 4.25 Plus
        GAME_Placeholder3 = GAME_UE4_25 + 13,
        GAME_Back4Blood = GAME_UE4_25 + 14, // UE 4.25 Plus
        GAME_NiNoKuniCrossWorlds = GAME_UE4_25 + 15,
    GAME_UE4_26 = GameUtils.GameUe4Base + (26 << 16),
        GAME_GTATheTrilogyDefinitiveEdition = GAME_UE4_26 + 1,
        GAME_UE4_26_Plus = GAME_UE4_26 + 2,
        GAME_BladeAndSoul = GAME_UE4_26 + 3,
        GAME_TowerOfFantasy = GAME_UE4_26 + 4,
        GAME_FinalFantasy7Rebirth = GAME_UE4_26 + 5,
        GAME_TheDivisionResurgence = GAME_UE4_26 + 6,
        GAME_StarWarsJediSurvivor = GAME_UE4_26 + 7,
        GAME_Snowbreak = GAME_UE4_26 + 8,
        GAME_TorchlightInfinite = GAME_UE4_26 + 9,
        GAME_QQ = GAME_UE4_26 + 10,
        GAME_WutheringWaves = GAME_UE4_26 + 11,
        GAME_DreamStar = GAME_UE4_26 + 12,
        GAME_MidnightSuns = GAME_UE4_26 + 13,
        GAME_FragPunk = GAME_UE4_26 + 14,
        GAME_RacingMaster = GAME_UE4_26 + 15,
        GAME_StellarBlade = GAME_UE4_26 + 16,
        GAME_EtheriaRestart = GAME_UE4_26 + 17,
        GAME_EvilWest = GAME_UE4_26 + 18,
        GAME_ArenaBreakoutInfinite = GAME_UE4_26 + 19,
        GAME_Psychonauts2 = GAME_UE4_26 + 20,
        GAME_OctopathTravelerCoTC = GAME_UE4_26 + 21,
        GAME_DarkPicturesAnthologyHouseOfAshes = GAME_UE4_26 + 22,
        GAME_DarkPicturesAnthologyManofMedan = GAME_UE4_26 + 23, // UE 4.26 Plus
        GAME_DarkPicturesAnthologyTheDevilinMe = GAME_UE4_26 + 24, // UE 4.26 Plus
        GAME_DarkPicturesAnthologyLittleHope = GAME_UE4_26 + 25, // UE 4.26 Plus
        GAME_TheQuarry = GAME_UE4_26 + 26,
        GAME_RocoKingdomWorld = GAME_UE4_26 + 27,
        GAME_HonorofKingsWorld = GAME_UE4_26 + 28,
        GAME_Placeholder10 = GAME_UE4_26 + 29,
        GAME_ArenaBreakoutMobile = GAME_UE4_26 + 30,
        GAME_ValorantSource = GAME_UE4_26 + 31,
        GAME_PUBGNewState = GAME_UE4_26 + 32,
    GAME_UE4_27 = GameUtils.GameUe4Base + (27 << 16),
        GAME_Splitgate = GAME_UE4_27 + 1,
        GAME_HYENAS = GAME_UE4_27 + 2,
        GAME_HogwartsLegacy = GAME_UE4_27 + 3,
        GAME_OutlastTrials = GAME_UE4_27 + 4,
        GAME_Valorant_PRE_11_2 = GAME_UE4_27 + 5,
        GAME_Gollum = GAME_UE4_27 + 6,
        GAME_Grounded = GAME_UE4_27 + 7,
        GAME_DeltaForce = GAME_UE4_27 + 8,
        GAME_MortalKombat1 = GAME_UE4_27 + 9,
        GAME_VisionsofMana = GAME_UE4_27 + 10,
        GAME_Spectre = GAME_UE4_27 + 11,
        GAME_KartRiderDrift = GAME_UE4_27 + 12,
        GAME_ThroneAndLiberty = GAME_UE4_27 + 13,
        GAME_MotoGP24 = GAME_UE4_27 + 14,
        GAME_Stray = GAME_UE4_27 + 15,
        GAME_CrystalOfAtlan = GAME_UE4_27 + 16,
        GAME_PromiseMascotAgency = GAME_UE4_27 + 17,
        GAME_TerminullBrigade = GAME_UE4_27 + 18,
        GAME_AshEchoes = GAME_UE4_27 + 19,
        GAME_NeedForSpeedMobile = GAME_UE4_27 + 20,
        GAME_TonyHawkProSkater34 = GAME_UE4_27 + 21,
        GAME_OnePieceAmbition = GAME_UE4_27 + 22,
        GAME_UnchartedWatersOrigin = GAME_UE4_27 + 23,
        GAME_LostSoulAside = GAME_UE4_27 + 24,
        GAME_GhostsofTabor = GAME_UE4_27 + 25,
        GAME_BlueProtocol = GAME_UE4_27 + 26,
        GAME_LittleNightmares3 = GAME_UE4_27 + 27,
        GAME_Raven2 = GAME_UE4_27 + 28,
        GAME_DuetNightAbyss = GAME_UE4_27 + 29,
        GAME_LiesofP = GAME_UE4_27 + 30,
        GAME_BloodBowl3 = GAME_UE4_27 + 31,
        GAME_ChasingKaleidoRIDER = GAME_UE4_27 + 32,
        GAME_Lego2KDrive = GAME_UE4_27 + 33,
        GAME_CenturyAgeofAshes = GAME_UE4_27 + 34,
        GAME_EmbersofTheUncrowned = GAME_UE4_27 + 35,
        GAME_eBaseballProSpirit = GAME_UE4_27 + 36,
        GAME_TheFirstBerserkerKhazan = GAME_UE4_27 + 37,
        GAME_AliensFireteamElite2 = GAME_UE4_27 + 38,
        GAME_GangstarMirageCity = GAME_UE4_27 + 39,
        GAME_ArcheAgeWar = GAME_UE4_27 + 40,
        GAME_GhostwireTokyo = GAME_UE4_27 + 41,
        GAME_DeltaForceMobile = GAME_UE4_27 + 42,
    GAME_UE4_28 = GameUtils.GameUe4Base + (28 << 16),

    GAME_UE4_LATEST = GAME_UE4_28,

    GAME_UE5_0 = GameUtils.GameUe5Base + (0 << 16),
        GAME_MeetYourMaker = GAME_UE5_0 + 1,
        GAME_BlackMythWukong = GAME_UE5_0 + 2,
        GAME_UE5_EA_Legacy = GAME_UE5_0 + 3,
        GAME_TheMatrixAwakens = GAME_UE5_EA_Legacy + 1,
        // The commit https://github.com/EpicGames/UnrealEngine/commit/cf116088ae6b65c1701eee99288e43c7310d6bb1#diff-6178e9d97c98e321fc3f53770109ea7f6a8ea7a86cac542717a81922f2f93613R723
        // changed the IoStore and its packages format which breaks backward compatibility with 5.0.0-16433597+++UE5+Release-5.0-EarlyAccess.
        // Use GAME_UE5_EA_Legacy for that version and below.
        GAME_UE5_EA = GAME_UE5_EA_Legacy + 2,
    GAME_UE5_1 = GameUtils.GameUe5Base + (1 << 16),
        GAME_3on3FreeStyleRebound = GAME_UE5_1 + 1,
        GAME_Placeholder = GAME_UE5_1 + 2,
        GAME_TheCastingofFrankStone = GAME_UE5_1 + 3,
        GAME_SilentHill2Remake = GAME_UE5_1 + 4,
        GAME_Dauntless = GAME_UE5_1 + 5,
        GAME_WorldofJadeDynasty = GAME_UE5_1 + 6,
        GAME_LordsoftheFallen = GAME_UE5_1 + 7,
        GAME_Palworld = GAME_UE5_1 + 8,
    GAME_UE5_2 = GameUtils.GameUe5Base + (2 << 16),
        GAME_Placeholder5 = GAME_UE5_2 + 1,
        GAME_PaxDei = GAME_UE5_2 + 2,
        GAME_TheFirstDescendant = GAME_UE5_2 + 3,
        GAME_MetroAwakening = GAME_UE5_2 + 4,
        GAME_LostRecordsBloomAndRage = GAME_UE5_2 + 5,
        GAME_DuneAwakening = GAME_UE5_2 + 6,
        GAME_Placeholder4 = GAME_UE5_2 + 7,
        GAME_PUBGBlackBudget = GAME_UE5_2 + 8,
    GAME_UE5_3 = GameUtils.GameUe5Base + (3 << 16),
        GAME_MarvelRivals = GAME_UE5_3 + 1,
        GAME_BlackStigma = GAME_UE5_3 + 2,
        GAME_Valorant = GAME_UE5_3 + 3,
        GAME_TheFinalsTencent = GAME_UE5_3 + 4,
        GAME_Aion2 = GAME_UE5_3 + 5,
        GAME_Placeholder6 = GAME_UE5_3 + 6,
        GAME_Avowed = GAME_UE5_3 + 7,
        GAME_MetalGearSolidDelta = GAME_UE5_3 + 8,
        GAME_Highguard = GAME_UE5_3 + 9,
        GAME_DragonSwordAwakening = GAME_UE5_3 + 10,
    GAME_UE5_4 = GameUtils.GameUe5Base + (4 << 16),
        GAME_FunkoFusion = GAME_UE5_4 + 1,
        GAME_InfinityNikki = GAME_UE5_4 + 2,
        GAME_SilverPalace = GAME_UE5_4 + 3,
        GAME_Gothic1Remake = GAME_UE5_4 + 4,
        GAME_SplitFiction = GAME_UE5_4 + 5,
        GAME_WildAssault = GAME_UE5_4 + 6,
        GAME_AceCombat8WingsofTheve = GAME_UE5_4 + 7,
        GAME_TempestRising = GAME_UE5_4 + 8,
        GAME_MindsEye = GAME_UE5_4 + 9,
        GAME_Placeholder1 = GAME_UE5_4 + 10,
        GAME_FantasyLifeTheGirlWhoStealsTime = GAME_UE5_4 + 11,
        GAME_MafiaTheOldCountry = GAME_UE5_4 + 12,
        GAME_2XKO = GAME_UE5_4 + 13,
        GAME_Reanimal = GAME_UE5_4 + 14,
        GAME_VEIN = GAME_UE5_4 + 15,
        GAME_Placeholder2 = GAME_UE5_4 + 16,
        GAME_OuterWorlds2 = GAME_UE5_4 + 17,
        GAME_OctopathTraveler0 = GAME_UE5_4 + 18,
        GAME_CodeVein2 = GAME_UE5_4 + 19,
    GAME_UE5_5 = GameUtils.GameUe5Base + (5 << 16),
        GAME_Brickadia = GAME_UE5_5 + 1,
        GAME_Splitgate2 = GAME_UE5_5 + 2,
        GAME_DeadzoneRogue = GAME_UE5_5 + 3,
        GAME_Directive8020 = GAME_UE5_5 + 4,
        GAME_Stalker2 = GAME_UE5_5 + 5,
        GAME_Placeholder7 = GAME_UE5_5 + 6,
        GAME_SleeplessWilds = GAME_UE5_5 + 7,
        GAME_FateTrigger = GAME_UE5_5 + 8,
        GAME_MARVELTokonFightingSouls = GAME_UE5_5 + 9,
        GAME_Borderlands4 = GAME_UE5_5 + 10,
        GAME_Rennsport = GAME_UE5_5 + 11,
        GAME_GrayZoneWarfare = GAME_UE5_5 + 12,
        GAME_IntotheRadius2 = GAME_UE5_5 + 13,
        GAME_HighOnLife2 = GAME_UE5_5 + 14,
        GAME_MongilStarDive = GAME_UE5_5 + 15,
        GAME_TheBloodofDawnwalker = GAME_UE5_5 + 16,
        GAME_MonsterHunterOutlanders = GAME_UE5_5 + 17,
    GAME_UE5_6 = GameUtils.GameUe5Base + (6 << 16),
        GAME_Placeholder8 = GAME_UE5_6 + 1,
        GAME_AshesOfCreation = GAME_UE5_6 + 2,
        GAME_Solasta2 = GAME_UE5_6 + 3,
        GAME_NevernessToEverness = GAME_UE5_6 + 4,
        GAME_DeadByDaylight_Old = GAME_UE5_6 + 5,
        GAME_DeadzoneRogue2 = GAME_UE5_6 + 6,
        GAME_Placeholder9 = GAME_UE5_6 + 7,
        GAME_LEGOBatmanLegacyoftheDarkKnight = GAME_UE5_6 + 8,
        GAME_Fatekeeper = GAME_UE5_6 + 9,
        GAME_Enginefall = GAME_UE5_6 + 10,
        GAME_TamasShadowveil = GAME_UE5_6 + 11,
        GAME_GearsofWarEDay = GAME_UE5_6 + 12,
        GAME_Zeus = GAME_UE5_6 + 13,
        GAME_InZOI = GAME_UE5_6 + 14,
        GAME_DestroyAllHumans2Reprobed = GAME_UE5_6 + 15,
    GAME_UE5_7 = GameUtils.GameUe5Base + (7 << 16),
        GAME_TitanQuest2 = GAME_UE5_7 + 1,
        GAME_Squad = GAME_UE5_7 + 2,
        GAME_Empulse = GAME_UE5_7 + 3,
        GAME_LordOfMysteries = GAME_UE5_7 + 4,
        GAME_Wildgate = GAME_UE5_7 + 5,
        GAME_TheFinals = GAME_UE5_7 + 6,
        GAME_DeadByDaylight = GAME_UE5_7 + 7,
        GAME_Bringer = GAME_UE5_7 + 8,
        GAME_ArcRaiders = GAME_UE5_7 + 9,
        GAME_MarchofGiants = GAME_UE5_7 + 10,
        GAME_StarWarsGalacticRacer = GAME_UE5_7 + 11,
        GAME_ArcheAgeChronicles = GAME_UE5_7 + 12,
        GAME_Grounded2 = GAME_UE5_7 + 13,
        GAME_Subnautica2 = GAME_UE5_7 + 14,
        GAME_PhantomBladeZero = GAME_UE5_7 + 15,
    GAME_UE5_8 = GameUtils.GameUe5Base + (8 << 16),
        GAME_ConanExilesEnhanced = GAME_UE5_8 + 1,
        GAME_ARKSurvivalAscended = GAME_UE5_8 + 2,
        GAME_MisaOnline = GAME_UE5_8 + 3,
        GAME_CinderCity = GAME_UE5_8 + 4,
    GAME_UE5_9 = GameUtils.GameUe5Base + (9 << 16),

    GAME_UE5_LATEST = GAME_UE5_9,

    // TODO: May have similar situation to UE5-EA, unknown just yet
    // Initial UE6 Integration commit is: https://github.com/EpicGames/UnrealEngine/commit/99fa46e69402e077880c43fc7c99d697c236b29b
    GAME_UE6_0 = GameUtils.GameUe6Base + (0 << 16),

    GAME_UE6_LATEST = GAME_UE6_0
}

public static class GameUtils
{
    public const int GameUe3Base = 0x3000000;
    public const int GameUe4Base = 0x4000000;
    public const int GameUe5Base = 0x5000000;
    public const int GameUe6Base = 0x6000000;

    public static string GetVersionLabel(this EGame game)
    {
        var name = game.ToString();
        return name.StartsWith("GAME_", StringComparison.Ordinal) ? name[5..] : name;
    }

    public static FEngineVersionBase GetEngineVersion(this EGame game) => new((ushort) ((uint) game >> 24), (ushort) (((uint) game >> 16) & 0xFF), 0, 0);

    public static EGame? FromEngineVersion(int major, int minor)
    {
        EGame? latest = major switch
        {
            3 => GAME_UE3_0,
            4 => GAME_UE4_LATEST,
            5 => GAME_UE5_LATEST,
            6 => GAME_UE6_LATEST,
            _ => null
        };

        if (latest is null || minor < 0)
            return null;

        var version = (major << 24) + ((long) minor << 16);
        return (EGame) Math.Min(version, (long) latest.Value);
    }

    public static FPackageFileVersion GetVersion(this EGame game)
    {
        // Custom UE Games
        // If a game needs an even more specific custom version than the major release version you can add it below

        if (game >= GAME_UE5_0)
        {
            return game switch
            {
                // Early Access never had EUnrealEngineObjectUE5Version
                    GAME_UE5_EA_Legacy or GAME_UE5_EA or GAME_TheMatrixAwakens => new FPackageFileVersion(522, 0),
                < GAME_UE5_1 => new FPackageFileVersion(522, 1004), // Some early ++UE5+Release-5.0 builds had 1002.
                < GAME_UE5_2 => new FPackageFileVersion(522, 1008),
                    GAME_TheFirstDescendant => new FPackageFileVersion(522, 1002),
                < GAME_UE5_4 => new FPackageFileVersion(522, 1009),
                < GAME_UE5_5 => new FPackageFileVersion(522, 1012),
                < GAME_UE5_6 => new FPackageFileVersion(522, 1013),
                < GAME_UE5_7 => new FPackageFileVersion(522, 1017),
                _ => new FPackageFileVersion((int) EUnrealEngineObjectUE4Version.AUTOMATIC_VERSION, (int) EUnrealEngineObjectUE5Version.AUTOMATIC_VERSION)
            };
        }

        if (game >= GAME_UE4_0)
        {
            return FPackageFileVersion.CreateUE4Version(game switch
            {
                // General UE4 Versions
                < GAME_UE4_1 => 342,
                < GAME_UE4_2 => 352,
                < GAME_UE4_3 => 363,
                < GAME_UE4_4 => 382,
                < GAME_UE4_5 => 385,
                < GAME_UE4_6 => 401,
                < GAME_UE4_7 => 413,
                < GAME_UE4_8 => 434,
                < GAME_UE4_9 => 451,
                < GAME_UE4_10 => 482,
                < GAME_UE4_11 => 482,
                < GAME_UE4_12 => 498,
                < GAME_UE4_13 => 504,
                < GAME_UE4_14 => 505,
                < GAME_UE4_15 => 508,
                < GAME_UE4_16 => 510,
                < GAME_UE4_17 => 513,
                < GAME_UE4_18 => 513,
                < GAME_UE4_19 => 514,
                < GAME_UE4_20 => 516,
                < GAME_UE4_21 => 516,
                < GAME_UE4_22 => 517,
                < GAME_UE4_23 => 517,
                < GAME_UE4_24 => 517,
                < GAME_UE4_25 => 518,
                < GAME_UE4_26 => 518,
                < GAME_UE4_27 => 522,
                _ => (int) EUnrealEngineObjectUE4Version.AUTOMATIC_VERSION
            });
        }

        return FPackageFileVersion.CreateUE3Version(game switch
        {
            GAME_DirtyBomb => 840,
            GAME_LifeIsStrange => 832,
            _ => (int)EUnrealEngineObjectUE3Version.AUTOMATIC_VERSION
        });
    }
}

public class EGameConverter : JsonConverter<EGame>
{
    public override void WriteJson(JsonWriter writer, EGame value, JsonSerializer serializer)
    {
        writer.WriteValue(value);
    }

    public override EGame ReadJson(JsonReader reader, Type objectType, EGame existingValue, bool hasExistingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Integer)
        {
            uint value = Convert.ToUInt32(reader.Value);
            return value > 0xFFFFFFF ? (EGame) ((value >> 28) + 3 << 24 | ((value >> 4) & 0xFF) << 16 | value & 0xF) : (EGame) value;
        }
        else if (reader is { TokenType: JsonToken.String, Value: string str })
        {
            return Enum.Parse<EGame>(str);
        }

        return GAME_UE4_LATEST;
    }
}
