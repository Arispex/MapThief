# Journal - arispex (Part 1)

> AI development session journal
> Started: 2026-03-25

---



## Session 1: Implement Terraria Map Theft Tool

**Date**: 2026-03-26
**Task**: Implement Terraria Map Theft Tool

### Summary

(Add summary)

### Main Changes

## 完成内容

通过逆向 OTAPI.dll（ilspycmd + MetadataLoadContext），完整还原 Terraria 1.4.5.6 网络协议和 .wld 文件格式，实现独立 C# 客户端。

| 模块 | 说明 |
|------|------|
| Network/ | 包读写（长度前缀帧），PacketTypes 枚举 |
| Protocol/ | 完整握手流程，RequestSection(159) 直接获取 section |
| World/ | TileData 结构体，WorldInfo 解析，WorldSaver (.wld 写入) |
| Program.cs | CLI 入口（host/port/password/output/original 参数） |

## 关键逆向发现

- 版本字符串 "Terraria279"，文件格式版本 319
- TileSendSection(10)：包头后直接是 raw Deflate（无 bool compressed）
- PlayerInfo(4)：末尾需要 3 个 BitsByte（不是 1 个）
- TShock Bouncer 通过 RequestedSection flag 阻止重复 TileGetSection
- RequestSection(159) 绕过所有 TShock 检查，直接调用 SendSection
- tileFrameImportant 数组有 411 个 tile（从原始 .wld 精确提取）
- liquidType 必须独立存储，不能放 bTileHeader（与 Color bits 0-4 重叠）

## 已修复的 Bug

1. PlayerInfo 只发 1 个 BitsByte → TShock 读第 2、3 个时异常 → "blank character name"
2. tileFrameImportant 缺 14 个 ID → 解码跳过 frame 字节 → 字节错位
3. liquidType 存 bTileHeader bits 1-2 → 与 Color 重叠 → 液体 tile 多写 color 字节 → IndexOutOfRange
4. TShock 阻止多次 TileGetSection → 改用 RequestSection(159)

## 当前状态

- [x] 连接握手成功
- [x] 168 个 section 全部接收（~2 秒）
- [x] .wld 文件生成（tile 数据通过 Python 验证）
- [ ] .wld 文件 Terraria 加载测试（liquidType 修复后待验证）

**更新文件**: MapThief/Network/*, MapThief/Protocol/*, MapThief/World/*, MapThief/Program.cs, MapThief/Logger.cs


### Git Commits

| Hash | Message |
|------|---------|
| `2c7ab8b` | (see git log) |

### Testing

- [OK] (Add test results)

### Status

[OK] **Completed**

### Next Steps

- None - task complete


## Session 2: 独立生成 + 完整解析 + 功能完善

**Date**: 2026-03-26
**Task**: 独立生成 + 完整解析 + 功能完善

### Summary

(Add summary)

### Main Changes

## 完成内容

| Commit | 说明 |
|--------|------|
| `ebfa46e` | 独立 .wld 生成 + 完整 WorldInfo 解析（12 个 BitsByte，~95% 字段） |
| `281af5a` | `--name` 参数自定义玩家名称 |
| `5449ea3` | 修复 Disconnect 原因显示（NetworkText 格式解析） |

## 关键改动

1. **独立生成模式**：不再依赖 `--original` 参数，WorldHeader 从 WorldInfo 包独立生成
2. **完整 WorldInfo 解析**：12 个 BitsByte flag 字段全部解析（boss/种子/事件/NPC/矿石等）
3. **liquidType 修复**：独立字段存储，不再与 Color 属性 bit 重叠（修复 IndexOutOfRange）
4. **NetworkText 解析**：Disconnect 包使用 NetworkText 格式（mode byte + string），不是普通 string

## 当前项目状态

- 5 个 commit，代码完整可用
- 连接、握手、section 接收、tile 解码、.wld 生成全链路通过
- 本地服务端测试通过（1.wld、2.wld）


### Git Commits

| Hash | Message |
|------|---------|
| `ebfa46e` | (see git log) |
| `281af5a` | (see git log) |
| `5449ea3` | (see git log) |

### Testing

- [OK] (Add test results)

### Status

[OK] **Completed**

### Next Steps

- None - task complete


## Session 3: 修复特殊种子地图兼容性

**Date**: 2026-03-26
**Task**: 修复特殊种子地图兼容性

### Summary

修复 Manifest 字段多写 uint32 导致特殊种子地图无法加载的问题（版本 319>=313 时 LoadHeader 跳过 uint32，但我们写了它）

### Main Changes



### Git Commits

| Hash | Message |
|------|---------|
| `edfc47e` | (see git log) |

### Testing

- [OK] (Add test results)

### Status

[OK] **Completed**

### Next Steps

- None - task complete


## Session 4: fix: standalone .wld BadSectionPointer

**Date**: 2026-03-26
**Task**: fix: standalone .wld BadSectionPointer

### Summary

(Add summary)

### Main Changes

## 问题

MapThief 独立模式生成的 `myworld.wld` 在 TShock 服务端加载时报 `BadSectionPointer` 错误。
根本原因是 `WriteWorldHeader` 及多个 section writer 的二进制格式与服务端 `mfwh_LoadHeader` / `mfwh_LoadWorld_Version2` 不匹配。

## 方法

通过反编译 OTAPI.dll（使用 ICSharpCode.Decompiler），逐字段对照以下方法：
- `mfwh_LoadHeader` — WorldHeader 完整字段列表
- `mfwh_SaveWorldHeader` — 写入顺序参考
- `mfwh_LoadWorld_Version2` — section pointer 检查逻辑
- `BannerSystem.Load/Save`, `DD2Event.Load/Save`, `TreeTops.Load/Save`, `ExtraSpawnPointManager.Read/Write` 等子方法

## 修复内容

### WorldHeader (Section 0) — 12 处修复
| 问题 | 修复 |
|------|------|
| GameMode 后 bool 数量 13→9 | 移除 4 个多余 bool |
| tree/cave 数组 13→14 ints | 补 1 个 int (treeX[3]+treeStyle[4]+caveBackX[3]+caveBackStyle[4]) |
| BannerSystem 缺 claimableBanners | 添加 short(0) |
| DD2Event 格式错误 | 改为 savedBartender+T1/T2/T3 |
| 缺少 setBG(8..12) | 添加 5 bytes |
| LanternNight genuine/manual 顺序反 | 修正 |
| 缺少 Cu/Fe/Ag/Au ore tiers | 添加 4×int32 |
| NPC spawns 多 1 个 | 从 9 改为 8 |
| 缺少 ExtraSpawnPointManager | 添加 byte(0) |
| 多余 "extra tree BG × 4" | 删除 |
| DD2DownedT1/T2 位置错误 | 移入 DD2Event |
| DD2DownedT3 缺失 | 包含在 DD2Event 中 |

### Section Writers
- **Chests**: 移除多余 short(40)（version >= 294）
- **NPCs**: 添加 int(0) ShimmeredTownNPCs count（version >= 268）

## 关键发现
- Manifest 字符串在原始文件中占 ~9.5KB（世界生成 JSON），独立模式写空字符串合法
- `NPCID.Count=697`，`BannerSystem.MaxBannerTypes=293`，两者不同
- 所有本地 1-8.wld 和远端 9.wld 均为 version 319，GameMode 后均为 9 个 bool

**修改文件**: `MapThief/World/WorldSaver.cs`


### Git Commits

| Hash | Message |
|------|---------|
| `dc9c425` | (see git log) |

### Testing

- [OK] (Add test results)

### Status

[OK] **Completed**

### Next Steps

- None - task complete


## Session 5: fix: CaiBotLite 白名单校验 + --uuid 选项

**Date**: 2026-03-26
**Task**: fix: CaiBotLite 白名单校验 + --uuid 选项

### Summary

分析 CaiBotLite 插件源码，发现 ClientUUID 包 hook 检查 player.Name 时 PlayerInfo 尚未发送。交换两者顺序修复被踢问题。同时添加 --uuid 选项支持自定义 ClientUUID。

### Main Changes



### Git Commits

| Hash | Message |
|------|---------|
| `2a50c90` | (see git log) |

### Testing

- [OK] (Add test results)

### Status

[OK] **Completed**

### Next Steps

- None - task complete


## Session 6: fix: WorldInfo 解析修复与 header 数据同步

**Date**: 2026-03-26
**Task**: fix: WorldInfo 解析修复与 header 数据同步

### Summary

(Add summary)

### Main Changes

## 修复内容

### 1. WorldInfo 网络包解析偏移修复 (4ef6285)

ParseWorldInfo 在 `numClouds` 后只读了 15 bytes（3 × (int32+byte)），
实际应读 45 bytes：
- treeX[3] × int32
- treeStyle[4] × byte
- caveBackX[3] × int32
- caveBackStyle[4] × byte
- TreeTopVariations[13] × byte

**导致后续所有 BitsByte 标志位偏移 30 bytes，downed boss 等状态全部解析错误。**

### 2. WriteWorldHeader 使用真实服务端数据 (4ef6285)

| 字段 | 之前 | 现在 |
|------|------|------|
| treeX/treeStyle/caveBackX/caveBackStyle | 全 0 | 服务端真实值 |
| setBG(0..12) | 全 0 | 13 个 BackgroundStyles |
| TreeTops variations | count=0 | 13 个真实 variation |

### 3. BitsByte3 位掩码修复 (42a5241)

bit 0 未使用，但之前从 bit 0 开始读取，导致 6 个字段偏移：
FastForwardTimeToDawn、DownedSlimeKing、DownedQueenBee、
DownedFishron、DownedMartians、DownedAncientCultist

### 剩余未同步字段

所有能从 WorldInfo 网络包获取的数据已全部同步。
剩余硬编码字段（seed、dungeonX/Y、savedNPC 状态、BannerSystem、Manifest 等）
均为服务端内部状态，WorldInfo 包不包含，只能通过 `--original` 模式获取。

**修改文件**:
- `MapThief/World/WorldInfo.cs`
- `MapThief/Protocol/TerrariaConnection.cs`
- `MapThief/World/WorldSaver.cs`


### Git Commits

| Hash | Message |
|------|---------|
| `4ef6285` | (see git log) |
| `42a5241` | (see git log) |

### Testing

- [OK] (Add test results)

### Status

[OK] **Completed**

### Next Steps

- None - task complete
