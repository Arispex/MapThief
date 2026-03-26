namespace MapThief.World;

using System.IO;

/// <summary>
/// 将接收到的世界数据保存为 Terraria .wld 文件。
/// 支持两种模式：
///   1. 有原始 .wld → 复制 header + 替换 tiles + 复制后续 sections
///   2. 独立生成 → 从 WorldInfo 包独立生成完整 .wld（无需原始文件）
/// </summary>
public static class WorldSaver
{
    private const int FileVersion = 319;
    private const ulong MagicNumber = 27981915666277746UL; // "relogic"
    private const ushort TileIdCount = 753;
    private const int NumSections = 11;

    public static void Save(WorldInfo info, TileData[,] tiles, string outputPath, string? originalWldPath = null)
    {
        originalWldPath ??= FindOriginalWld(info.WorldName);

        if (originalWldPath != null && File.Exists(originalWldPath))
        {
            Logger.Info($"使用原始 .wld 文件头：{originalWldPath}");
            SaveWithOriginalHeader(info, tiles, outputPath, originalWldPath);
        }
        else
        {
            Logger.Info("独立生成模式（从 WorldInfo 包生成文件头）");
            SaveStandalone(info, tiles, outputPath);
        }
    }

    private static string? FindOriginalWld(string worldName)
    {
        var candidates = new[]
        {
            $"{worldName}.wld",
            Path.Combine(Environment.CurrentDirectory, $"{worldName}.wld"),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    // ════════════════════════════════════════════════════════════
    //  模式 1：有原始文件 → 复制 header + 替换 tiles
    // ════════════════════════════════════════════════════════════

    private static void SaveWithOriginalHeader(WorldInfo info, TileData[,] tiles, string outputPath, string origPath)
    {
        Logger.Info($"正在写入 {Path.GetFileName(outputPath)}...");

        byte[] origHeader;
        int origTilesOffset;
        int[] origSectionOffsets;
        bool[] importance;

        using (var origFs = new FileStream(origPath, FileMode.Open, FileAccess.Read))
        using (var origBr = new BinaryReader(origFs))
        {
            origBr.ReadInt32(); origBr.ReadBytes(20);
            short numSections = origBr.ReadInt16();
            origSectionOffsets = new int[numSections];
            for (int i = 0; i < numSections; i++) origSectionOffsets[i] = origBr.ReadInt32();
            ushort tc = origBr.ReadUInt16();
            int impBytes = (tc + 7) / 8;
            var impData = origBr.ReadBytes(impBytes);
            importance = new bool[tc];
            for (int i = 0; i < tc; i++) importance[i] = (impData[i / 8] & (1 << (i % 8))) != 0;
            origTilesOffset = origSectionOffsets[1];
            origFs.Seek(0, SeekOrigin.Begin);
            origHeader = origBr.ReadBytes(origTilesOffset);
        }

        using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        bw.Write(origHeader);
        var newOffsets = new int[origSectionOffsets.Length];
        newOffsets[0] = origSectionOffsets[0];
        newOffsets[1] = (int)fs.Position;
        WriteWorldTiles(bw, info, tiles, importance);

        using (var origFs2 = new FileStream(origPath, FileMode.Open, FileAccess.Read))
        {
            origFs2.Seek(origSectionOffsets[2], SeekOrigin.Begin);
            var remaining = new byte[origFs2.Length - origSectionOffsets[2]];
            origFs2.ReadExactly(remaining);
            int delta = (int)fs.Position - origSectionOffsets[2];
            bw.Write(remaining);
            for (int i = 2; i < origSectionOffsets.Length; i++)
                newOffsets[i] = origSectionOffsets[i] + delta;
        }

        bw.Flush();
        fs.Seek(26, SeekOrigin.Begin);
        foreach (var o in newOffsets) bw.Write(o);

        fs.Seek(0, SeekOrigin.End);
        Logger.Info($"已保存到 {outputPath}（{fs.Length / 1024.0 / 1024.0:F1} MB）");
    }

    // ════════════════════════════════════════════════════════════
    //  模式 2：独立生成（无需原始 .wld）
    // ════════════════════════════════════════════════════════════

    private static void SaveStandalone(WorldInfo info, TileData[,] tiles, string outputPath)
    {
        Logger.Info($"正在写入 {Path.GetFileName(outputPath)}...");

        using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        // FileFormatHeader
        long sectionTablePos = WriteFileFormatHeader(bw, out bool[] importance);
        var offsets = new int[NumSections];

        offsets[0] = (int)fs.Position;
        WriteWorldHeader(bw, info);

        offsets[1] = (int)fs.Position;
        WriteWorldTiles(bw, info, tiles, importance);

        offsets[2] = (int)fs.Position; WriteChests(bw);
        offsets[3] = (int)fs.Position; WriteSigns(bw);
        offsets[4] = (int)fs.Position; WriteNPCs(bw);
        offsets[5] = (int)fs.Position; bw.Write(0); // TileEntities
        offsets[6] = (int)fs.Position; bw.Write(0); // WeightedPP
        offsets[7] = (int)fs.Position; bw.Write(0); // TownManager
        offsets[8] = (int)fs.Position; WriteBestiary(bw);
        offsets[9] = (int)fs.Position; bw.Write(false); // CreativePowers
        offsets[10] = (int)fs.Position; WriteFooter(bw, info);

        bw.Flush();
        fs.Seek(sectionTablePos, SeekOrigin.Begin);
        foreach (var o in offsets) bw.Write(o);

        fs.Seek(0, SeekOrigin.End);
        Logger.Info($"已保存到 {outputPath}（{fs.Length / 1024.0 / 1024.0:F1} MB）");
    }

    // ────────────────────────────────────────────────────────────
    //  FileFormatHeader（版本 319）
    // ────────────────────────────────────────────────────────────

    private static long WriteFileFormatHeader(BinaryWriter bw, out bool[] importance)
    {
        bw.Write(FileVersion);
        bw.Write(MagicNumber | (2UL << 56)); // World type
        bw.Write((uint)1);   // revision
        bw.Write((ulong)0);  // favorite

        bw.Write((short)NumSections);
        long tablePos = bw.BaseStream.Position;
        for (int i = 0; i < NumSections; i++) bw.Write(0); // placeholders

        bw.Write(TileIdCount);

        // importance 从硬编码集合生成
        importance = BuildImportanceArray();
        byte cur = 0; byte bit = 1;
        for (int i = 0; i < TileIdCount; i++)
        {
            if (importance[i]) cur |= bit;
            if (bit == 128) { bw.Write(cur); cur = 0; bit = 1; }
            else bit <<= 1;
        }
        if (bit != 1) bw.Write(cur);

        return tablePos;
    }

    private static bool[] BuildImportanceArray()
    {
        var imp = new bool[TileIdCount];
        // 从原始 .wld 精确提取的 411 个 important tile IDs
        int[] ids = {
            3,4,5,10,11,12,13,14,15,16,17,18,19,20,21,24,26,27,28,29,31,33,34,35,36,
            42,49,50,55,61,71,72,73,74,77,78,79,81,82,83,84,85,86,87,88,89,90,91,92,
            93,94,95,96,97,98,99,100,101,102,103,104,105,106,110,113,114,125,126,128,
            129,132,133,134,135,136,137,138,139,141,142,143,144,149,165,171,172,173,
            174,178,184,185,186,187,201,207,209,210,212,215,216,217,218,219,220,227,
            228,231,233,235,236,237,238,239,240,241,242,243,244,245,246,247,254,269,
            270,271,275,276,277,278,279,280,281,282,283,285,286,287,288,289,290,291,
            292,293,294,295,296,297,298,299,300,301,302,303,304,305,306,307,308,309,
            310,314,316,317,318,319,320,323,324,334,335,337,338,339,349,354,355,356,
            358,359,360,361,362,363,364,372,373,374,375,376,377,378,380,386,387,388,
            389,390,391,392,393,394,395,405,406,410,411,412,413,414,419,420,423,424,
            425,427,428,429,435,436,437,438,439,440,441,442,443,444,445,452,453,454,
            455,456,457,461,462,463,464,465,466,467,468,469,470,471,475,476,480,484,
            485,486,487,488,489,490,491,493,494,497,499,505,506,509,510,511,518,519,
            520,521,522,523,524,525,526,527,529,530,531,532,533,538,542,543,544,545,
            547,548,549,550,551,552,553,554,555,556,558,559,560,564,565,567,568,569,
            570,571,572,573,579,580,581,582,583,584,585,586,587,588,589,590,591,592,
            593,594,595,596,597,598,599,600,601,602,603,604,605,606,607,608,609,610,
            611,612,613,614,615,616,617,619,620,621,622,623,624,629,630,631,632,634,
            637,639,640,642,643,644,645,646,647,648,649,650,651,652,653,654,656,657,
            658,660,663,664,665,693,694,695,696,698,699,700,701,702,703,704,705,706,
            707,709,710,711,712,713,714,715,716,720,721,723,724,725,726,733,751,752
        };
        foreach (var id in ids) if (id < TileIdCount) imp[id] = true;
        return imp;
    }

    // ────────────────────────────────────────────────────────────
    //  WorldHeader（版本 319，按 mfwh_LoadHeader IL 精确排列）
    //  从 WorldInfo 包中提取已知字段，其余用 0/false
    // ────────────────────────────────────────────────────────────

    private static void WriteWorldHeader(BinaryWriter bw, WorldInfo info)
    {
        bw.Write(info.WorldName);
        bw.Write("");                        // seed（不在 WorldInfo 包中）
        bw.Write(info.WorldGeneratorVersion);
        bw.Write(info.UniqueId.ToByteArray()); // 16 bytes
        bw.Write(info.WorldId);
        bw.Write(0);                         // leftWorld
        bw.Write(info.MaxTilesX * 16);       // rightWorld
        bw.Write(0);                         // topWorld
        bw.Write(info.MaxTilesY * 16);       // bottomWorld
        bw.Write(info.MaxTilesY);
        bw.Write(info.MaxTilesX);
        bw.Write((int)info.GameMode);        // >=209
        bw.Write(info.DrunkWorld);               // >=222
        bw.Write(info.GetGoodWorld);             // >=227
        bw.Write(info.TenthAnniversaryWorld);    // >=238
        bw.Write(info.DontStarveWorld);          // >=239
        bw.Write(info.NotTheBeesWorld);          // >=241
        bw.Write(info.RemixWorld);               // >=249
        bw.Write(info.NoTrapsWorld);             // >=266
        bw.Write(info.ZenithWorld);              // >=267
        bw.Write(info.SkyblockWorld);            // >=302
        bw.Write(false);                         // >=302 (second bool)
        bw.Write(false);                         // unknown bool
        bw.Write(false);                         // unknown bool
        bw.Write(false);                         // unknown bool (第 13 个)
        bw.Write(DateTime.UtcNow.Ticks);     // >=141 creationTime
        bw.Write(DateTime.UtcNow.Ticks);     // >=284 lastPlayed
        bw.Write((byte)info.MoonType);
        for (int i = 0; i < 13; i++) bw.Write(0); // treeTopVariation × 13
        bw.Write(info.IceBackStyle);
        bw.Write(info.JungleBackStyle);
        bw.Write(info.HellBackStyle);
        bw.Write(info.SpawnTileX);
        bw.Write(info.SpawnTileY);
        bw.Write(info.WorldSurface);
        bw.Write(info.RockLayer);
        bw.Write(info.Time);                 // tempTime
        bw.Write(info.DayTime);              // tempDayTime
        bw.Write(info.MoonPhase);            // tempMoonPhase
        bw.Write(info.BloodMoon);            // tempBloodMoon
        bw.Write(info.Eclipse);              // tempEclipse
        bw.Write(info.SpawnTileX / 2);       // dungeonX (guess)
        bw.Write((int)(info.RockLayer + 50));// dungeonY (guess)
        bw.Write(info.Crimson);
        bw.Write(info.DownedBoss1);
        bw.Write(info.DownedBoss2);
        bw.Write(info.DownedBoss3);
        bw.Write(info.DownedQueenBee);
        bw.Write(info.DownedMechBoss1);
        bw.Write(info.DownedMechBoss2);
        bw.Write(info.DownedMechBoss3);
        bw.Write(info.DownedMechBossAny);
        bw.Write(info.DownedPlantBoss);
        bw.Write(info.DownedGolemBoss);
        bw.Write(info.DownedSlimeKing);
        bw.Write(false); bw.Write(false); bw.Write(false); // saved Goblin/Wizard/Mech (不在 WorldInfo 包中)
        bw.Write(info.DownedGoblins);
        bw.Write(info.DownedClown);
        bw.Write(info.DownedFrost);
        bw.Write(info.DownedPirates);
        bw.Write(info.ShadowOrbSmashed);
        bw.Write(false);                    // spawnMeteor
        bw.Write((byte)0);                  // shadowOrbCount
        bw.Write(0);                        // altarCount
        bw.Write(info.HardMode);
        bw.Write(false);                    // >=257 afterPartyOfDoom
        bw.Write(0); bw.Write(0);           // invasionDelay/Size
        bw.Write((int)info.InvasionType);   // invasionType
        bw.Write(0.0);                      // invasionX
        bw.Write(0.0);                      // slimeRainTime
        bw.Write(info.SundialCooldown);     // sundialCooldown
        bw.Write(info.Raining);
        bw.Write(0);                        // tempRainTime
        bw.Write(info.MaxRain);
        bw.Write((int)info.OreTierCobalt);
        bw.Write((int)info.OreTierMythril);
        bw.Write((int)info.OreTierAdamantite);
        for (int i = 0; i < 8; i++) bw.Write((byte)0); // BG styles × 8
        bw.Write((int)info.CloudBGActive);
        bw.Write((short)info.NumClouds);
        bw.Write(info.WindSpeedTarget);

        bw.Write(0);     // anglerQuestsFinished
        bw.Write(false); // savedAngler
        bw.Write(0);     // anglerQuestToday
        bw.Write(false); // savedStylist
        bw.Write(false); // savedTaxCollector
        bw.Write(false); // savedGolfer
        bw.Write(0);     // invasionSizeStart
        bw.Write(0);     // cultistDelay

        // NPC kill counts（NPCID.Count=293，必须写正确数量否则后续字段偏移）
        const short npcIdCount = 293;
        bw.Write(npcIdCount);
        for (int i = 0; i < npcIdCount; i++) bw.Write(0);

        bw.Write(info.FastForwardTimeToDawn);
        bw.Write(info.DownedFishron);
        bw.Write(info.DownedMartians);
        bw.Write(info.DownedAncientCultist);
        bw.Write(info.DownedMoonlord);
        bw.Write(info.DownedHalloweenKing);
        bw.Write(info.DownedHalloweenTree);
        bw.Write(info.DownedChristmasIceQueen);
        bw.Write(info.DownedChristmasSantank);
        bw.Write(info.DownedChristmasTree);

        bw.Write(info.DownedTowerSolar);
        bw.Write(info.DownedTowerVortex);
        bw.Write(info.DownedTowerNebula);
        bw.Write(info.DownedTowerStardust);
        bw.Write(false); bw.Write(false); bw.Write(false); bw.Write(false); // LunarApocalypse + complete ×3
        bw.Write(false);                    // tower stardust complete

        bw.Write(info.BirthdayPartyManual);
        bw.Write(false);                    // partyGenuine
        bw.Write(0);                        // partyCooldown
        bw.Write(0);                        // partyCelebratingNPCs count

        bw.Write(info.SandstormHappening);
        bw.Write(0);                        // sandstormTimeLeft
        bw.Write(0.0f);                     // sandstormSeverity
        bw.Write(info.SandstormIntendedSeverity);

        bw.Write((byte)0);                  // savedBartender
        bw.Write((byte)info.MoonPhase);     // redundant moonPhase byte
        bw.Write((byte)0); bw.Write((byte)0); bw.Write((byte)0); // underground BG

        bw.Write(info.CombatBookWasUsed);

        bw.Write(0);                        // lanternNightCooldown
        bw.Write(info.LanternNightManual);
        bw.Write(false);                    // lanternNightGenuine
        bw.Write(false);                    // lanternNightNextNightIsGenuine

        // TreeTopsInfo.Save: int32(count) + count×int32(variations)
        // 写 count=0 以匹配新世界的默认值（LoadHeader 只读 4 字节）
        bw.Write(0); // count = 0, 无 variations 数据

        bw.Write(info.DD2DownedT1);
        bw.Write(info.DD2DownedT2);

        bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0); // extra tree BG × 4

        bw.Write(info.ForceHalloweenForToday);
        bw.Write(info.ForceXMasForToday);
        bw.Write(info.BoughtCat);
        bw.Write(info.BoughtDog);
        bw.Write(info.BoughtBunny);

        bw.Write(info.DownedEmpressOfLight);
        bw.Write(info.DownedQueenSlime);
        bw.Write(info.DownedDeerclops);

        bw.Write(info.UnlockedSlimeBlueSpawn);

        // unlocked NPC spawns × 9
        bw.Write(false); bw.Write(false); bw.Write(false); // merchant/demo/partyGirl
        bw.Write(false); bw.Write(info.UnlockedTruffleSpawn);
        bw.Write(false); bw.Write(false); bw.Write(false); // armsDealer/nurse/princess
        bw.Write(false); // extra

        bw.Write(info.CombatBookVolumeTwoWasUsed);
        bw.Write(info.PeddlersSatchelWasUsed);

        // slime variants × 7
        bw.Write(info.UnlockedSlimeGreenSpawn);
        bw.Write(info.UnlockedSlimeOldSpawn);
        bw.Write(info.UnlockedSlimePurpleSpawn);
        bw.Write(info.UnlockedSlimeRainbowSpawn);
        bw.Write(info.UnlockedSlimeRedSpawn);
        bw.Write(info.UnlockedSlimeYellowSpawn);
        bw.Write(info.UnlockedSlimeCopperSpawn);

        bw.Write(info.FastForwardTimeToDusk);
        bw.Write(info.MoondialCooldown);

        bw.Write(false); bw.Write(false);   // forceHalloweenForever, forceXMasForever
        bw.Write(info.VampireSeed);
        bw.Write(info.InfectedSeed);
        bw.Write(0); bw.Write(0);           // tempMeteorShowerCount, tempCoinRain
        bw.Write(info.TeamBasedSpawnsSeed);
        bw.Write(info.DualDungeonsSeed);

        // Manifest: 版本 319 >= 313，所以只写 string（不写 uint32）
        // if (version >= 299 && version < 313) → write uint32 (我们不写)
        // if (version >= 299) → write string
        bw.Write("");
    }

    // ────────────────────────────────────────────────────────────
    //  WorldTiles（列优先 column-major，RLE 编码）
    // ────────────────────────────────────────────────────────────

    private static void WriteWorldTiles(BinaryWriter bw, WorldInfo info, TileData[,] tiles, bool[] importance)
    {
        for (int x = 0; x < info.MaxTilesX; x++)
            for (int y = 0; y < info.MaxTilesY; y++)
            {
                var tile = tiles[x, y];
                int rle = 0;
                while (y + rle + 1 < info.MaxTilesY && rle < 32767
                    && TilesAreEqual(tile, tiles[x, y + rle + 1])) rle++;
                WriteTile(bw, tile, rle, importance);
                y += rle;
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
        int dp = 4;
        byte f1 = 0, f2 = 0, f3 = 0, f4 = 0;

        if (tile.Active)
        {
            f1 |= 0x02;
            buf[dp++] = (byte)(tile.type & 0xFF);
            if (tile.type > 255) { buf[dp++] = (byte)(tile.type >> 8); f1 |= 0x20; }
            if (tile.type < importance.Length && importance[tile.type])
            { buf[dp++] = (byte)(tile.frameX & 0xFF); buf[dp++] = (byte)(tile.frameX >> 8);
              buf[dp++] = (byte)(tile.frameY & 0xFF); buf[dp++] = (byte)(tile.frameY >> 8); }
        }
        if (tile.Color != 0) { f3 |= 0x08; buf[dp++] = tile.Color; }
        if (tile.wall != 0)
        {
            f1 |= 0x04; buf[dp++] = (byte)(tile.wall & 0xFF);
            if (tile.WallColorValue != 0) { f3 |= 0x10; buf[dp++] = tile.WallColorValue; }
        }
        if (tile.liquid != 0)
        {
            byte lt = tile.LiquidType;
            if (lt == 3) { f3 |= 0x80; f1 |= 0x08; }
            else if (lt == 2) f1 |= 0x18;
            else if (lt == 1) f1 |= 0x10;
            else f1 |= 0x08;
            buf[dp++] = tile.liquid;
        }
        if (tile.wall > 255) { buf[dp++] = (byte)(tile.wall >> 8); f3 |= 0x40; }
        if (tile.Wire) f2 |= 0x02;
        if (tile.Wire2) f2 |= 0x04;
        if (tile.Wire3) f2 |= 0x08;
        if (tile.HalfBrick) f2 |= 0x10;
        else if (tile.Slope > 0) f2 |= (byte)(((tile.Slope + 1) & 7) << 4);
        if (tile.Actuator) f3 |= 0x02;
        if (tile.InActive) f3 |= 0x04;
        if (tile.Wire4) f3 |= 0x20;
        f4 = tile.bTileHeader3;

        if (rle > 0)
        {
            if (rle <= 255) { f1 |= 0x40; buf[dp++] = (byte)rle; }
            else { f1 |= 0x80; buf[dp++] = (byte)(rle & 0xFF); buf[dp++] = (byte)(rle >> 8); }
        }

        int hp = 3;
        if (f4 != 0) { f3 |= 0x01; buf[hp--] = f4; }
        if (f3 != 0) { f2 |= 0x01; buf[hp--] = f3; }
        if (f2 != 0) { f1 |= 0x01; buf[hp--] = f2; }
        buf[hp] = f1;
        bw.Write(buf.Slice(hp, dp - hp).ToArray());
    }

    // ── 空 sections ──
    private static void WriteChests(BinaryWriter bw) { bw.Write((short)0); bw.Write((short)40); }
    private static void WriteSigns(BinaryWriter bw) => bw.Write((short)0);
    private static void WriteNPCs(BinaryWriter bw) { bw.Write(false); bw.Write(false); }
    private static void WriteBestiary(BinaryWriter bw) { bw.Write(0); bw.Write(0); bw.Write(0); }
    private static void WriteFooter(BinaryWriter bw, WorldInfo info)
    {
        bw.Write(true);
        bw.Write(info.WorldName);
        bw.Write(info.WorldId);
    }
}
