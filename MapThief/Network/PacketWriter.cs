namespace MapThief.Network;

/// <summary>
/// 向 TCP 流写入 Terraria 数据包。
/// 包格式：[ushort 总长度（含自身 2 字节）][byte 类型][payload...]
/// </summary>
public class PacketWriter
{
    private readonly Stream _stream;

    public PacketWriter(Stream stream)
    {
        _stream = stream;
    }

    public async Task WritePacketAsync(PacketTypes type, Action<BinaryWriter> writePayload, CancellationToken ct = default)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true);

        // 预留 2 字节用于长度
        bw.Write((ushort)0);
        // 写类型
        bw.Write((byte)type);
        // 写 payload
        writePayload(bw);
        bw.Flush();

        // 回填长度
        var buf = ms.GetBuffer();
        int totalLen = (int)ms.Length;
        buf[0] = (byte)(totalLen & 0xFF);
        buf[1] = (byte)((totalLen >> 8) & 0xFF);

        await _stream.WriteAsync(buf.AsMemory(0, totalLen), ct);
        await _stream.FlushAsync(ct);
    }

    // 快捷方法：发送无 payload 的包
    public Task WritePacketAsync(PacketTypes type, CancellationToken ct = default)
        => WritePacketAsync(type, _ => { }, ct);
}
