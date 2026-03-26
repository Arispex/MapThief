namespace MapThief.Network;

/// <summary>
/// 从 TCP 流读取 Terraria 数据包。
/// 包格式：[ushort 总长度（含自身 2 字节）][byte 类型][payload...]
/// </summary>
public class PacketReader
{
    private readonly Stream _stream;

    public PacketReader(Stream stream)
    {
        _stream = stream;
    }

    /// <summary>
    /// 读取一个完整包，返回 (packetType, payload)。
    /// payload 不包含包头（长度字段和类型字节）。
    /// </summary>
    public async Task<(PacketTypes type, byte[] payload)> ReadPacketAsync(CancellationToken ct = default)
    {
        // 读取 2 字节长度
        var lengthBuf = new byte[2];
        await _stream.ReadExactlyAsync(lengthBuf, 0, 2, ct);
        int totalLength = BitConverter.ToUInt16(lengthBuf, 0);

        // 读取剩余字节（类型 + payload = totalLength - 2）
        int remaining = totalLength - 2;
        if (remaining < 1)
            throw new InvalidDataException($"包长度 {totalLength} 太短");

        var rest = new byte[remaining];
        await _stream.ReadExactlyAsync(rest, 0, remaining, ct);

        var type = (PacketTypes)rest[0];
        var payload = rest.AsSpan(1).ToArray();
        return (type, payload);
    }
}
