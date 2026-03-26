# Error Handling

> MapThief 的错误处理约定。

---

## Overview

这是一个控制台工具，错误处理策略以"快速失败、清晰报错"为原则。

---

## Error Types

| 场景 | 处理方式 |
|------|----------|
| 无法连接服务器 | 抛出 `IOException`，顶层 catch 打印并退出 |
| 服务器拒绝连接（密码错误/版本不匹配） | 抛出 `InvalidOperationException` with 明确消息 |
| 数据包解析失败 | 抛出 `InvalidDataException` |
| 超时（Section 未在规定时间内全部到达） | 抛出 `TimeoutException` |
| .wld 文件写入失败 | 抛出 `IOException` |

---

## Error Handling Patterns

### 顶层捕获（Program.cs）

```csharp
try
{
    await client.ConnectAndStealAsync(host, port, password);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"[ERROR] {ex.Message}");
    return 1;
}
return 0;
```

### 网络层：不要吞掉异常

```csharp
// 正确：让异常传播
var length = await _stream.ReadExactlyAsync(buffer, 0, 2);

// 错误：吞掉异常
try { ... } catch { return null; }
```

### 数据包类型检查

```csharp
if (packetType == PacketTypes.Disconnect)
{
    var reason = reader.ReadString();
    throw new InvalidOperationException($"服务器断开连接：{reason}");
}
```

---

## API Error Responses

本项目无 HTTP API，不适用。

---

## Common Mistakes

- 忘记处理 `Disconnect (2)` 包——服务器可能在握手任何阶段断开
- 忘记处理 `PasswordRequired (37)` 包——需要先发密码再继续握手
- 版本字符串不匹配时服务器会直接断开，要打印清晰错误
- TCP 流 ReadAsync 可能短读，必须用 `ReadExactlyAsync`
