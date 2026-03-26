# MapThief

伪装成 Terraria 客户端连接 TShock 服务器，接收完整地图数据，保存为可直接加载的 `.wld` 文件。

## 工作原理

MapThief 实现了 Terraria 1.4.5.6 的客户端连接协议：

1. 与服务器完成握手（ConnectRequest → PlayerInfo → ClientUUID → 角色数据 → ContinueConnecting2）
2. 接收 WorldInfo 包，获取世界元数据（大小、背景、Boss 击杀状态等）
3. 通过 RequestSection 请求所有地图 section，接收并解码 TileSendSection（Deflate 压缩的 tile 数据）
4. 将世界元数据 + tile 数据写入标准 `.wld` 文件（版本 319，格式逆向自 OTAPI.dll）

生成的 `.wld` 文件可被 TShock / Terraria Server 直接加载。

## 环境要求

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

## 编译

```bash
dotnet build MapThief
```

## 用法

```
MapThief <host> [port] [选项]
```

### 参数

| 参数 | 说明 | 默认值 |
|------|------|--------|
| `<host>` | 服务器地址（必填） | — |
| `[port]` | 服务器端口 | `7777` |
| `--password <密码>` | 服务器密码 | 无 |
| `--output <路径>` | 输出 .wld 文件路径 | `<世界名>.wld` |
| `--name <玩家名>` / `-n` | 连接使用的玩家名 | `MapThief` |
| `--uuid <UUID>` | 自定义 ClientUUID | 随机生成 |
| `--original <路径>` | 原始 .wld 文件路径（使用其 header） | 自动查找 |

### 示例

```bash
# 基本用法
dotnet run --project MapThief -- 192.168.1.100

# 指定端口和密码
dotnet run --project MapThief -- 192.168.1.100 7777 --password mypass

# 自定义玩家名和输出路径
dotnet run --project MapThief -- 192.168.1.100 --name Steve --output stolen.wld

# 使用特定 UUID（用于通过白名单插件校验）
dotnet run --project MapThief -- 192.168.1.100 --name Steve --uuid 12345678-1234-1234-1234-123456789abc
```

## 保存模式

### 独立模式（默认）

从 WorldInfo 网络包中提取所有可用的世界元数据，独立生成完整的 `.wld` 文件头。无需任何额外文件。

已同步的数据包括：世界基本信息、所有 Boss 击杀状态、背景样式、Tree/Cave 边界和样式、TreeTops 变体、矿石等级、天气参数、世界种子类型标志等。

部分字段因服务端不通过 WorldInfo 包发送，使用合理默认值（如 seed、dungeonX/Y、BannerSystem 击杀统计等）。

### 原始 Header 模式（`--original`）

提供服务端的原始 `.wld` 文件，程序会复制其完整 header 并仅替换 tile 数据。此模式下 header 100% 精确。

```bash
dotnet run --project MapThief -- 192.168.1.100 --original server_world.wld
```

## 项目结构

```
MapThief/
├── Program.cs                      # 入口，命令行参数解析
├── Logger.cs                       # 日志输出
├── Network/
│   ├── PacketReader.cs             # 网络包读取
│   ├── PacketWriter.cs             # 网络包写入
│   └── PacketTypes.cs              # 包类型枚举
├── Protocol/
│   ├── TerrariaConnection.cs       # 连接握手、WorldInfo 解析、Section 接收
│   └── SectionTracker.cs           # Section 接收进度追踪
└── World/
    ├── WorldInfo.cs                # 世界元数据模型
    ├── TileData.cs                 # Tile 数据结构
    └── WorldSaver.cs               # .wld 文件写入（独立模式 + 原始 Header 模式）
```

## 兼容性

- Terraria 1.4.5.6（连接版本字符串 `Terraria279`，.wld 文件版本 319）
- 兼容 CaiBotLite 等白名单插件

## 已知限制

- TileEntity 解析未实现（不影响地图地形，但箱子内容、告示牌文字等实体数据为空）
- 独立模式下部分 header 字段使用默认值（seed、NPC 存档状态、BannerSystem、Manifest 等）
- Chests / Signs / NPCs section 在独立模式下为空（这些数据不通过 TileSendSection 完整传输）

## 许可证

仅供学习和研究用途。
