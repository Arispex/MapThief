# Quality Guidelines

> MapThief C# .NET 9 代码质量规范。

---

## Overview

- 语言：C# 12 / .NET 9
- 启用 Nullable：`<Nullable>enable</Nullable>`
- 启用隐式 Using：`<ImplicitUsings>enable</ImplicitUsings>`
- 构建方式：`dotnet build`

---

## Forbidden Patterns

```csharp
// 禁止：吞掉异常
try { ... } catch { }
try { ... } catch (Exception) { return null; }

// 禁止：在高频路径（tile循环）中打日志
for (int y = 0; y < maxTilesY; y++) {
    Logger.Info($"处理tile {y}"); // ← 绝对不能这样做
}

// 禁止：裸 Console.Write（必须走 Logger）
Console.WriteLine("something"); // ← 用 Logger.Info()

// 禁止：同步阻塞网络 IO
socket.Receive(buffer); // ← 必须用 async/await

// 禁止：ReadAsync 不检查短读
await stream.ReadAsync(buffer, 0, 4); // ← 必须用 ReadExactlyAsync
```

---

## Required Patterns

```csharp
// 必须：ReadExactlyAsync 处理短读
await stream.ReadExactlyAsync(buffer, 0, length);

// 必须：async/await 贯穿网络层
public async Task ConnectAsync(string host, int port) { ... }

// 必须：using 确保资源释放
await using var stream = tcpClient.GetStream();

// 必须：所有 nullable 类型显式标注
public string? Password { get; set; }

// 必须：数据包类型用 PacketTypes 枚举，不用魔法数字
if (packetType == (byte)PacketTypes.WorldInfo) { ... }
```

---

## Testing Requirements

本项目是工具类程序，不要求单元测试。但以下场景需手工验证：

- [ ] 连接无密码的 TShock 服务器成功
- [ ] 连接有密码的 TShock 服务器成功
- [ ] 所有 Section 接收完毕
- [ ] 生成的 .wld 文件能被 Terraria 客户端正常打开

---

## Code Review Checklist

- [ ] 没有吞掉异常
- [ ] 网络读取使用 `ReadExactlyAsync`
- [ ] 日志通过 `Logger` 类输出
- [ ] 没有数字字面量做包类型判断（用枚举）
- [ ] Tile 循环顺序正确（外层 X，内层 Y）
