namespace MapThief.World;

using System.IO;

/// <summary>
/// 将接收到的世界数据保存为 Terraria .wld 文件格式。
/// 策略：从原始 .wld 复制 FileFormatHeader + WorldHeader（保证字段序列完全正确），
/// 仅替换 Tiles 数据和后续 sections。
/// 若无原始文件，则回退到独立生成模式。
/// </summary>
public static class WorldSaver
{
    public static void Save(WorldInfo info, TileData[,] tiles, string outputPath, string? originalWldPath = null)
    {
        // 尝试从服务端目录找到原始 .wld 文件
        originalWldPath ??= FindOriginalWld(info.WorldName);

        if (originalWldPath != null && File.Exists(originalWldPath))
        {
            Logger.Info($"使用原始 .wld 文件头：{originalWldPath}");
            SaveWithOriginalHeader(info, tiles, outputPath, originalWldPath);
        }
        else
        {
            Logger.Warn("未找到原始 .wld 文件，使用独立生成模式（文件可能不兼容）");
            SaveStandalone(info, tiles, outputPath);
        }
    }

    private static string? FindOriginalWld(string worldName)
    {
        // 在常见位置搜索世界文件
        var candidates = new[]
        {
            $"{worldName}.wld",
            Path.Combine(Environment.CurrentDirectory, $"{worldName}.wld"),
            Path.Combine(Environment.CurrentDirectory, "worlds", $"{worldName}.wld"),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// 从原始 .wld 复制 header，只替换 tile 数据。
    /// </summary>
    private static void SaveWithOriginalHeader(WorldInfo info, TileData[,] tiles, string outputPath, string origPath)
    {
        Logger.Info($"正在写入 {Path.GetFileName(outputPath)}...");

        // 读取原始文件的 header 数据
        byte[] origHeader;
        int origTilesOffset;
        int[] origSectionOffsets;
        bool[] importance;

        using (var origFs = new FileStream(origPath, FileMode.Open, FileAccess.Read))
        using (var origBr = new BinaryReader(origFs))
        {
            // 解析 FileFormatHeader
            int version = origBr.ReadInt32();
            origBr.ReadBytes(20); // magic + revision + favorite
            short numSections = origBr.ReadInt16();
            origSectionOffsets = new int[numSections];
            for (int i = 0; i < numSections; i++)
                origSectionOffsets[i] = origBr.ReadInt32();

            ushort tileIdCount = origBr.ReadUInt16();
            int impBytes = (tileIdCount + 7) / 8;
            var impData = origBr.ReadBytes(impBytes);

            // 解析 importance
            importance = new bool[tileIdCount];
            for (int i = 0; i < tileIdCount; i++)
                importance[i] = (impData[i / 8] & (1 << (i % 8))) != 0;

            // header = FileFormatHeader + WorldHeader = 从文件开始到 Tiles section 开始
            origTilesOffset = origSectionOffsets[1]; // sectionOffsets[1] = WorldTiles start
            origFs.Seek(0, SeekOrigin.Begin);
            origHeader = origBr.ReadBytes(origTilesOffset);
        }

        // 写入新文件
        using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        // 1. 写入原始 header（FileFormatHeader + WorldHeader）
        bw.Write(origHeader);

        // 记录各 section 起始位置
        var newOffsets = new int[origSectionOffsets.Length];
        newOffsets[0] = origSectionOffsets[0]; // FileFormatHeader 结束 = WorldHeader 开始（不变）

        // 2. 写入 Tiles
        newOffsets[1] = (int)fs.Position; // 应该等于 origTilesOffset
        WriteWorldTiles(bw, info, tiles, importance);

        // 3-11. 从原始文件复制剩余 sections（chests, signs, NPCs, etc. + footer）
        using (var origFs2 = new FileStream(origPath, FileMode.Open, FileAccess.Read))
        {
            // 跳到原始文件的 Chests section 开始位置
            origFs2.Seek(origSectionOffsets[2], SeekOrigin.Begin);
            // 读取剩余所有数据（chests → footer）
            var remaining = new byte[origFs2.Length - origSectionOffsets[2]];
            origFs2.ReadExactly(remaining);

            // 计算偏移量差：我们的 tiles section 结束位置 vs 原始
            int delta = (int)fs.Position - origSectionOffsets[2];

            // 写入剩余数据
            bw.Write(remaining);

            // 更新后续 section offsets（加上偏移量差）
            for (int i = 2; i < origSectionOffsets.Length; i++)
                newOffsets[i] = origSectionOffsets[i] + delta;
        }

        // 回填 section offsets（在 FileFormatHeader 中）
        bw.Flush();
        // offset table 位置：version(4) + magic(8) + revision(4) + favorite(8) + numSections(2) = 26
        fs.Seek(26, SeekOrigin.Begin);
        for (int i = 0; i < newOffsets.Length; i++)
            bw.Write(newOffsets[i]);

        fs.Seek(0, SeekOrigin.End);
        long fileSize = fs.Length;
        Logger.Info($"已保存到 {outputPath}（{fileSize / 1024.0 / 1024.0:F1} MB）");
    }

    /// <summary>
    /// 列优先 (column-major) 写入 Tiles，RLE 编码。
    /// 使用从原始文件读取的正确 importance 数组。
    /// </summary>
    private static void WriteWorldTiles(BinaryWriter bw, WorldInfo info, TileData[,] tiles, bool[] importance)
    {
        for (int x = 0; x < info.MaxTilesX; x++)
        {
            for (int y = 0; y < info.MaxTilesY; y++)
            {
                var tile = tiles[x, y];

                // RLE：计算连续相同 tile 数量
                int rle = 0;
                while (y + rle + 1 < info.MaxTilesY
                    && rle < 32767
                    && TilesAreEqual(tile, tiles[x, y + rle + 1]))
                    rle++;

                WriteTile(bw, tile, rle, importance);
                y += rle;
            }
        }
    }

    private static bool TilesAreEqual(TileData a, TileData b)
    {
        return a.type == b.type && a.wall == b.wall && a.liquid == b.liquid
            && a.liquidType == b.liquidType
            && a.sTileHeader == b.sTileHeader && a.bTileHeader == b.bTileHeader
            && a.bTileHeader2 == b.bTileHeader2 && a.bTileHeader3 == b.bTileHeader3
            && a.frameX == b.frameX && a.frameY == b.frameY;
    }

    private static void WriteTile(BinaryWriter bw, TileData tile, int rle, bool[] importance)
    {
        Span<byte> buf = stackalloc byte[32];
        int dataPos = 4;
        byte flags1 = 0, flags2 = 0, flags3 = 0, flags4 = 0;

        if (tile.Active)
        {
            flags1 |= 0x02;
            buf[dataPos++] = (byte)(tile.type & 0xFF);
            if (tile.type > 255)
            {
                buf[dataPos++] = (byte)((tile.type >> 8) & 0xFF);
                flags1 |= 0x20;
            }
            // 只有 important tiles 才写 frameX/frameY
            if (tile.type < importance.Length && importance[tile.type])
            {
                buf[dataPos++] = (byte)(tile.frameX & 0xFF);
                buf[dataPos++] = (byte)((tile.frameX >> 8) & 0xFF);
                buf[dataPos++] = (byte)(tile.frameY & 0xFF);
                buf[dataPos++] = (byte)((tile.frameY >> 8) & 0xFF);
            }
        }

        if (tile.Color != 0) { flags3 |= 0x08; buf[dataPos++] = tile.Color; }

        if (tile.wall != 0)
        {
            flags1 |= 0x04;
            buf[dataPos++] = (byte)(tile.wall & 0xFF);
            if (tile.WallColorValue != 0) { flags3 |= 0x10; buf[dataPos++] = tile.WallColorValue; }
        }

        if (tile.liquid != 0)
        {
            byte lt = tile.LiquidType;
            if (lt == 3) { flags3 |= 0x80; flags1 |= 0x08; }
            else if (lt == 2) flags1 |= 0x18;
            else if (lt == 1) flags1 |= 0x10;
            else flags1 |= 0x08;
            buf[dataPos++] = tile.liquid;
        }

        if (tile.wall > 255) { buf[dataPos++] = (byte)((tile.wall >> 8) & 0xFF); flags3 |= 0x40; }

        if (tile.Wire) flags2 |= 0x02;
        if (tile.Wire2) flags2 |= 0x04;
        if (tile.Wire3) flags2 |= 0x08;
        if (tile.HalfBrick) flags2 |= 0x10;
        else if (tile.Slope > 0) flags2 |= (byte)(((tile.Slope + 1) & 0x07) << 4);
        if (tile.Actuator) flags3 |= 0x02;
        if (tile.InActive) flags3 |= 0x04;
        if (tile.Wire4) flags3 |= 0x20;
        flags4 = tile.bTileHeader3;

        if (rle > 0)
        {
            if (rle <= 255) { flags1 |= 0x40; buf[dataPos++] = (byte)rle; }
            else { flags1 |= 0x80; buf[dataPos++] = (byte)(rle & 0xFF); buf[dataPos++] = (byte)((rle >> 8) & 0xFF); }
        }

        int headerPos = 3;
        if (flags4 != 0) { flags3 |= 0x01; buf[headerPos--] = flags4; }
        if (flags3 != 0) { flags2 |= 0x01; buf[headerPos--] = flags3; }
        if (flags2 != 0) { flags1 |= 0x01; buf[headerPos--] = flags2; }
        buf[headerPos] = flags1;

        bw.Write(buf.Slice(headerPos, dataPos - headerPos).ToArray());
    }

    // ── 空 sections ──

    private static void WriteChests(BinaryWriter bw)
    {
        bw.Write((short)0);  // chestCount
        bw.Write((short)40); // maxItems
    }

    private static void WriteSigns(BinaryWriter bw) => bw.Write((short)0);

    private static void WriteNPCs(BinaryWriter bw) { bw.Write(false); bw.Write(false); }

    private static void WriteTileEntities(BinaryWriter bw) => bw.Write(0);

    private static void WriteWeightedPressurePlates(BinaryWriter bw) => bw.Write(0);

    private static void WriteTownManager(BinaryWriter bw) => bw.Write(0);

    private static void WriteBestiary(BinaryWriter bw) { bw.Write(0); bw.Write(0); bw.Write(0); }

    private static void WriteCreativePowers(BinaryWriter bw) => bw.Write(false);

    private static void WriteFooter(BinaryWriter bw, WorldInfo info)
    {
        bw.Write(true);
        bw.Write(info.WorldName);
        bw.Write(info.WorldId);
    }

    // ── 独立生成（无原始文件时的 fallback） ──

    private static void SaveStandalone(WorldInfo info, TileData[,] tiles, string outputPath)
    {
        Logger.Error("独立生成模式尚未完善，请提供原始 .wld 文件");
    }
}
