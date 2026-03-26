# Logging Guidelines

> MapThief 的日志规范。这是一个控制台工具，日志直接输出到 stdout/stderr。

---

## Overview

- 日志风格：**Human-reading-first**（工具类程序，主要由人直接阅读）
- 统一通过 `Logger` 静态类输出，不要在业务代码里直接调用 `Console.Write`
- 时间戳：`HH:mm:ss.fff`（本地时间，带毫秒）
- 级别：`[INFO]`、`[WARN]`、`[ERROR]`

---

## Logger 入口

```csharp
// Logger.cs（统一入口，所有业务代码只调用这个）
public static class Logger
{
    public static void Info(string message)
        => Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [INFO] {message}");

    public static void Warn(string message)
        => Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [WARN] {message}");

    public static void Error(string message)
        => Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [ERROR] {message}");
}
```

---

## 关键日志位置

| 位置 | 级别 | 示例消息 |
|------|------|----------|
| 建立 TCP 连接 | INFO | `连接到 192.168.1.1:7777` |
| 发送 ConnectRequest | INFO | `发送连接请求，版本 Terraria279` |
| 收到 WorldInfo | INFO | `收到世界信息：世界名=MyWorld, 大小=4200x1200` |
| 每个 Section 接收完成 | INFO | `Section (3,5) 已接收 [42/1680]` |
| 所有 Section 接收完成 | INFO | `所有 Section 接收完毕，共 1680 个` |
| 开始写入 .wld | INFO | `正在写入 MyWorld.wld...` |
| 写入完成 | INFO | `已保存到 MyWorld.wld（12.3 MB）` |
| 服务器发送 Disconnect | WARN | `服务器断开连接：Incorrect password` |
| 超时 | WARN | `等待 Section 超时` |

---

## Log Levels

- `[INFO]`：正常流程的关键节点
- `[WARN]`：非致命异常，可继续运行
- `[ERROR]`：致命错误，程序即将退出

---

## What NOT to Log

- 每个 Tile 的数据（性能灾难）
- 服务器密码
- 高频循环内容（每帧、每包）
