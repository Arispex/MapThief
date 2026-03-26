namespace MapThief.World;

/// <summary>
/// 存储从 WorldInfo (7) 包中解析的世界元数据。
/// </summary>
public class WorldInfo
{
    // 基本维度
    public int MaxTilesX { get; set; }
    public int MaxTilesY { get; set; }
    public int SpawnTileX { get; set; }
    public int SpawnTileY { get; set; }
    public double WorldSurface { get; set; }
    public double RockLayer { get; set; }

    // 世界标识
    public int WorldId { get; set; }
    public string WorldName { get; set; } = "Unknown";
    public Guid UniqueId { get; set; }
    public ulong WorldGeneratorVersion { get; set; }

    // 时间和天气
    public double Time { get; set; }
    public bool DayTime { get; set; }
    public bool BloodMoon { get; set; }
    public bool Eclipse { get; set; }
    public int MoonPhase { get; set; }
    public int MoonType { get; set; }
    public bool Raining { get; set; }
    public float MaxRain { get; set; }
    public float WindSpeedTarget { get; set; }
    public int NumClouds { get; set; }

    // 游戏模式
    public byte GameMode { get; set; }
    public bool HardMode { get; set; }
    public bool ServerSideCharacter { get; set; }
    public bool Crimson { get; set; }

    // 背景 ID（setBG 调用的结果，共 13 个）
    // [0]=treeBG1 [1]=treeBG2 [2]=treeBG3 [3]=treeBG4 [4]=corruptBG [5]=jungleBG
    // [6]=snowBG [7]=hallowBG [8]=crimsonBG [9]=desertBG [10]=oceanBG [11]=mushroomBG [12]=underworldBG
    public byte[] BackgroundStyles { get; set; } = new byte[13];
    public int IceBackStyle { get; set; }
    public int JungleBackStyle { get; set; }
    public int HellBackStyle { get; set; }

    // tree/cave boundaries and styles（从 WorldInfo 网络包获取）
    public int[] TreeX { get; set; } = new int[3];
    public byte[] TreeStyle { get; set; } = new byte[4];
    public int[] CaveBackX { get; set; } = new int[3];
    public byte[] CaveBackStyle { get; set; } = new byte[4];
    public byte[] TreeTopVariations { get; set; } = new byte[13];

    // 云背景
    public float CloudBGActive { get; set; }

    // ── BitsByte1 (从 WorldInfo 包第一个 flag byte) ──
    public bool ShadowOrbSmashed { get; set; }
    public bool DownedBoss1 { get; set; }
    public bool DownedBoss2 { get; set; }
    public bool DownedBoss3 { get; set; }
    public bool DownedClown { get; set; }
    public bool ServerSideChar { get; set; }
    public bool DownedPlantBoss { get; set; }

    // ── BitsByte2 ──
    public bool DownedMechBoss1 { get; set; }
    public bool DownedMechBoss2 { get; set; }
    public bool DownedMechBoss3 { get; set; }
    public bool DownedMechBossAny { get; set; }
    public bool PumpkinMoon { get; set; }
    public bool SnowMoon { get; set; }

    // ── BitsByte3 ──
    public bool FastForwardTimeToDawn { get; set; }
    public bool DownedSlimeKing { get; set; }
    public bool DownedQueenBee { get; set; }
    public bool DownedFishron { get; set; }
    public bool DownedMartians { get; set; }
    public bool DownedAncientCultist { get; set; }

    // ── BitsByte4 ──
    public bool DownedMoonlord { get; set; }
    public bool DownedHalloweenKing { get; set; }
    public bool DownedHalloweenTree { get; set; }
    public bool DownedChristmasIceQueen { get; set; }
    public bool DownedChristmasSantank { get; set; }
    public bool DownedChristmasTree { get; set; }
    public bool DownedGolemBoss { get; set; }
    public bool BirthdayPartyManual { get; set; }

    // ── BitsByte5 ──
    public bool DownedPirates { get; set; }
    public bool DownedFrost { get; set; }
    public bool DownedGoblins { get; set; }
    public bool SandstormHappening { get; set; }
    public bool DD2Ongoing { get; set; }
    public bool DD2DownedT1 { get; set; }
    public bool DD2DownedT2 { get; set; }
    public bool DD2DownedT3 { get; set; }

    // ── BitsByte6 ──
    public bool CombatBookWasUsed { get; set; }
    public bool LanternNightManual { get; set; }
    public bool DownedTowerSolar { get; set; }
    public bool DownedTowerVortex { get; set; }
    public bool DownedTowerNebula { get; set; }
    public bool DownedTowerStardust { get; set; }
    public bool ForceHalloweenForToday { get; set; }
    public bool ForceXMasForToday { get; set; }

    // ── BitsByte7 ──
    public bool BoughtCat { get; set; }
    public bool BoughtDog { get; set; }
    public bool BoughtBunny { get; set; }
    public bool FreeCake { get; set; }
    public bool DrunkWorld { get; set; }
    public bool DownedEmpressOfLight { get; set; }
    public bool DownedQueenSlime { get; set; }
    public bool GetGoodWorld { get; set; }

    // ── BitsByte8 ──
    public bool TenthAnniversaryWorld { get; set; }
    public bool DontStarveWorld { get; set; }
    public bool DownedDeerclops { get; set; }
    public bool NotTheBeesWorld { get; set; }
    public bool RemixWorld { get; set; }
    public bool UnlockedSlimeBlueSpawn { get; set; }
    public bool CombatBookVolumeTwoWasUsed { get; set; }
    public bool PeddlersSatchelWasUsed { get; set; }

    // ── BitsByte9 (slime spawns + fastForwardDusk) ──
    public bool UnlockedSlimeGreenSpawn { get; set; }
    public bool UnlockedSlimeOldSpawn { get; set; }
    public bool UnlockedSlimePurpleSpawn { get; set; }
    public bool UnlockedSlimeRainbowSpawn { get; set; }
    public bool UnlockedSlimeRedSpawn { get; set; }
    public bool UnlockedSlimeYellowSpawn { get; set; }
    public bool UnlockedSlimeCopperSpawn { get; set; }
    public bool FastForwardTimeToDusk { get; set; }

    // ── BitsByte10 ──
    public bool NoTrapsWorld { get; set; }
    public bool ZenithWorld { get; set; }
    public bool UnlockedTruffleSpawn { get; set; }
    public bool VampireSeed { get; set; }
    public bool InfectedSeed { get; set; }
    public bool TeamBasedSpawnsSeed { get; set; }
    public bool SkyblockWorld { get; set; }
    public bool DualDungeonsSeed { get; set; }

    // ── 其他 ──
    public byte SundialCooldown { get; set; }
    public byte MoondialCooldown { get; set; }
    public short OreTierCopper { get; set; }
    public short OreTierIron { get; set; }
    public short OreTierSilver { get; set; }
    public short OreTierGold { get; set; }
    public short OreTierCobalt { get; set; }
    public short OreTierMythril { get; set; }
    public short OreTierAdamantite { get; set; }
    public sbyte InvasionType { get; set; }
    public float SandstormIntendedSeverity { get; set; }

    // 原始 WorldInfo 包字节
    public byte[] RawPacketBytes { get; set; } = Array.Empty<byte>();

    // Section 尺寸常量（来自逆向分析）
    public const int SectionWidth = 200;
    public const int SectionHeight = 150;

    public int MaxSectionsX => (MaxTilesX + SectionWidth - 1) / SectionWidth;
    public int MaxSectionsY => (MaxTilesY + SectionHeight - 1) / SectionHeight;
    public int TotalSections => MaxSectionsX * MaxSectionsY;
}
