# Directory Structure

> MapThief 是一个 C# .NET 9 控制台程序，伪装成客户端连接 TShock/Terraria 服务器，接收完整地图数据并保存为 .wld 文件。

---

## Project Layout

```
MapThief/
├── Program.cs                  # 入口点：解析参数，启动客户端
├── Network/
│   ├── TerrariaClient.cs       # TCP 连接管理，握手流程驱动
│   ├── PacketReader.cs         # 从 TCP 流读取并解析传入数据包
│   ├── PacketWriter.cs         # 构造并发送传出数据包
│   └── PacketTypes.cs          # PacketTypes 枚举（镜像服务端）
├── Protocol/
│   ├── HandshakeHandler.cs     # 连接握手状态机（ConnectRequest → WorldInfo → TileSection）
│   └── SectionTracker.cs       # 跟踪哪些 Section 已接收完成
├── World/
│   ├── WorldData.cs            # 世界状态：Tile[,] 数组、世界元数据
│   ├── TileData.cs             # Tile 结构体（镜像 Terraria.Tile）
│   └── WorldSaver.cs           # 将 WorldData 序列化为 .wld 文件
└── MapThief.csproj
```

---

## Module Responsibilities

| Module | 职责 |
|--------|------|
| `Network/` | TCP 连接、数据包的读/写、字节流处理 |
| `Protocol/` | 握手状态机、Section 请求调度 |
| `World/` | 地图数据存储、.wld 文件格式序列化 |
| `Program.cs` | 参数解析、顶层流程编排 |

---

## Naming Conventions

- 类名：PascalCase，如 `TerrariaClient`、`WorldSaver`
- 文件名与类名一致
- 私有字段：`_camelCase`，如 `_tcpClient`、`_worldData`
- 方法名：PascalCase，如 `SendConnectRequest()`
- 常量：PascalCase，如 `SectionWidth = 200`

---

## Key Constants

```csharp
// Section 尺寸（来自 Terraria 源码）
public const int SectionWidth = 200;   // tiles per section, X
public const int SectionHeight = 150;  // tiles per section, Y

// Terraria 1.4.5.6 版本号
public const string VersionString = "Terraria279";  // 用于 ConnectRequest 包

// 默认端口
public const int DefaultPort = 7777;
```

---

## Examples

- 数据包读取示例：`Network/PacketReader.cs`
- 握手流程示例：`Protocol/HandshakeHandler.cs`
- .wld 写入示例：`World/WorldSaver.cs`
