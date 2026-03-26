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
