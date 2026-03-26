namespace MapThief.World;

/// <summary>
/// 镜像 Terraria.Tile 的核心字段，用于接收和保存地图数据。
/// </summary>
public struct TileData
{
    public ushort type;        // Tile 类型 ID
    public ushort wall;        // 墙壁类型 ID
    public byte   liquid;      // 液体量 (0-255)
    public ushort sTileHeader; // 包含 active/inActive/wire/halfBrick/actuator/slope 等 bit 标志
    public byte   bTileHeader; // 颜色（bits 0-4）
    public byte   bTileHeader2;
    public byte   bTileHeader3;
    public byte   liquidType;  // 0=water, 1=lava, 2=honey, 3=shimmer（独立存储，不放 bTileHeader）
    public short  frameX;      // 动画帧 X（-1 表示无帧）
    public short  frameY;      // 动画帧 Y（-1 表示无帧）

    // sTileHeader bit 访问器（与 Terraria.ITile 接口一致）
    public bool Active
    {
        get => (sTileHeader & 0x0020) != 0;
        set { if (value) sTileHeader |= 0x0020; else sTileHeader = (ushort)(sTileHeader & ~0x0020); }
    }
    public bool InActive
    {
        get => (sTileHeader & 0x0040) != 0;
        set { if (value) sTileHeader |= 0x0040; else sTileHeader = (ushort)(sTileHeader & ~0x0040); }
    }
    public bool Wire
    {
        get => (sTileHeader & 0x0004) != 0;
        set { if (value) sTileHeader |= 0x0004; else sTileHeader = (ushort)(sTileHeader & ~0x0004); }
    }
    public bool Wire2
    {
        get => (sTileHeader & 0x0008) != 0;
        set { if (value) sTileHeader |= 0x0008; else sTileHeader = (ushort)(sTileHeader & ~0x0008); }
    }
    public bool Wire3
    {
        get => (sTileHeader & 0x0010) != 0;
        set { if (value) sTileHeader |= 0x0010; else sTileHeader = (ushort)(sTileHeader & ~0x0010); }
    }
    public bool Wire4
    {
        get => (sTileHeader & 0x0080) != 0;
        set { if (value) sTileHeader |= 0x0080; else sTileHeader = (ushort)(sTileHeader & ~0x0080); }
    }
    public bool HalfBrick
    {
        get => (sTileHeader & 0x0400) != 0;
        set { if (value) sTileHeader |= 0x0400; else sTileHeader = (ushort)(sTileHeader & ~0x0400); }
    }
    public bool Actuator
    {
        get => (sTileHeader & 0x0800) != 0;
        set { if (value) sTileHeader |= 0x0800; else sTileHeader = (ushort)(sTileHeader & ~0x0800); }
    }
    public byte Slope
    {
        get => (byte)((sTileHeader >> 12) & 0x07);
        set { sTileHeader = (ushort)((sTileHeader & 0x8FFF) | ((value & 0x07) << 12)); }
    }

    // bTileHeader bit 访问器
    public byte Color
    {
        get => (byte)(bTileHeader & 0x1F);
        set { bTileHeader = (byte)((bTileHeader & 0xE0) | (value & 0x1F)); }
    }
    public byte WallColor
    {
        get => (byte)((bTileHeader >> 5) & 0x1F); // 暂存，在 bTileHeader2 里
        // Note: 实际 wall color 在 bTileHeader2 里，这里只是占位
    }

    // 液体类型访问器（使用独立字段，不存在 bTileHeader 中）
    public byte LiquidType => liquidType;

    // bTileHeader2 wall color
    public byte WallColorValue
    {
        get => (byte)(bTileHeader2 & 0x1F);
        set { bTileHeader2 = (byte)((bTileHeader2 & 0xE0) | (value & 0x1F)); }
    }

    // 是否有 wall
    public bool HasWall => wall != 0;

    // 是否有液体
    public bool HasLiquid => liquid != 0;

    // 清除所有数据
    public void Clear()
    {
        type = 0;
        wall = 0;
        liquid = 0;
        sTileHeader = 0;
        bTileHeader = 0;
        bTileHeader2 = 0;
        bTileHeader3 = 0;
        frameX = -1;
        frameY = -1;
    }
}
