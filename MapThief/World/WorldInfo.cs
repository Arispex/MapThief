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
    public byte[] BackgroundStyles { get; set; } = new byte[13];
    public int IceBackStyle { get; set; }
    public int JungleBackStyle { get; set; }
    public int HellBackStyle { get; set; }

    // 云背景
    public float CloudBGActive { get; set; }

    // 所有 boss/事件状态（从 WorldInfo 包解析）
    public bool ShadowOrbSmashed { get; set; }
    public bool DownedBoss1 { get; set; }
    public bool DownedBoss2 { get; set; }
    public bool DownedBoss3 { get; set; }

    // Section 尺寸常量（来自逆向分析）
    public const int SectionWidth = 200;
    public const int SectionHeight = 150;

    public int MaxSectionsX => (MaxTilesX + SectionWidth - 1) / SectionWidth;
    public int MaxSectionsY => (MaxTilesY + SectionHeight - 1) / SectionHeight;
    public int TotalSections => MaxSectionsX * MaxSectionsY;
}
