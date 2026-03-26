# Database Guidelines

> MapThief 不使用数据库。本文件记录等效的"数据持久化"规范。

---

## Overview

MapThief 不涉及任何数据库。数据持久化方式为：

- **输入**：通过 TCP 接收 Terraria 服务器的网络包
- **输出**：将世界数据写入 `.wld` 二进制文件

---

## .wld 文件格式（Terraria World File v2）

写入顺序（必须严格按此顺序）：

| 节 | 写入方法 | 说明 |
|----|----------|------|
| FileFormatHeader | `SaveFileFormatHeader` | 魔法字节 + 版本 + 节偏移量表 |
| WorldHeader | `SaveWorldHeader` | 世界名、种子、宽高、各种标志 |
| WorldTiles | `SaveWorldTiles` | 所有 Tile 数据（RLE 压缩）|
| Chests | `SaveChests` | 箱子内容 |
| Signs | `SaveSigns` | 告示牌文字 |
| NPCs | `SaveNPCs` | NPC 数据 |
| TileEntities | `SaveTileEntities` | 物品展示框等 |
| WeightedPressurePlates | `SaveWeightedPressurePlates` | 压力板 |
| TownManager | `SaveTownManager` | NPC 住宅 |
| Bestiary | `SaveBestiary` | 图鉴 |
| CreativePowers | `SaveCreativePowers` | 创意模式能力 |
| Footer | `SaveFooter` | 验证签名 |

每一节的返回值是该节在文件中的起始偏移量，需要在 FileFormatHeader 中记录。

---

## Tile 内存结构

```csharp
struct TileData
{
    public ushort type;        // Tile 类型 ID
    public ushort wall;        // 墙壁类型 ID
    public byte liquid;        // 液体量 (0-255)
    public ushort sTileHeader; // 标志位：active, inActive, wire, wire2, wire3, halfBrick, actuator, slope
    public byte bTileHeader;   // 颜色、液体类型标志
    public byte bTileHeader2;  // 额外标志
    public byte bTileHeader3;  // 额外标志
    public short frameX;       // 动画帧 X
    public short frameY;       // 动画帧 Y
}
```

---

## 常见错误

- 节偏移量表必须在写完所有数据后回填（用 `Seek`）
- Tile 数据是列优先（column-major）存储：外层循环 X，内层循环 Y
- RLE 编码：连续相同的 Tile 只存储一次，后跟重复次数
