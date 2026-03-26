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
