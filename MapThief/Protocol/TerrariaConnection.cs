namespace MapThief.Protocol;

using System.IO.Compression;
using System.Net.Sockets;
using MapThief.Network;
using MapThief.World;

/// <summary>
/// 负责连接 TShock 服务器、完成握手、接收所有 tile section。
/// </summary>
public class TerrariaConnection : IAsyncDisposable
{
    // Terraria 1.4.5.6 版本字符串（curRelease=279）
    private const string VersionString = "Terraria279";

    private readonly TcpClient _tcp;
    private PacketReader? _reader;
    private PacketWriter? _writer;
    private int _playerSlot;

    public WorldInfo? WorldInfo { get; private set; }
    public TileData[,]? Tiles { get; private set; }

    public TerrariaConnection()
    {
        _tcp = new TcpClient { NoDelay = true };
    }

    private string _playerName = "MapThief";
    private string _uuid = Guid.NewGuid().ToString();

    public async Task ConnectAndStealAsync(string host, int port, string? password, string playerName = "MapThief", string? uuid = null, CancellationToken ct = default)
    {
        _playerName = playerName;
        if (uuid != null) _uuid = uuid;
        Logger.Info($"连接到 {host}:{port}（玩家名：{_playerName}，UUID：{_uuid}）");
        await _tcp.ConnectAsync(host, port, ct);

        var stream = _tcp.GetStream();
        _reader = new PacketReader(stream);
        _writer = new PacketWriter(stream);

        await DoHandshakeAsync(password, ct);
        await ReceiveAllSectionsAsync(ct);
    }

    // ────────────────────────────────────────────────────────────
    //  握手流程
    // ────────────────────────────────────────────────────────────

    private async Task DoHandshakeAsync(string? password, CancellationToken ct)
    {
        // 1. 发送 ConnectRequest
        Logger.Info($"发送连接请求，版本 {VersionString}");
        await _writer!.WritePacketAsync(PacketTypes.ConnectRequest, bw => bw.Write(VersionString), ct);

        // 2. 等待 ContinueConnecting 或 PasswordRequired
        bool connected = false;
        while (!connected)
        {
            var (type, payload) = await _reader!.ReadPacketAsync(ct);
            switch (type)
            {
                case PacketTypes.Disconnect:
                {
                    var reason = ReadNetworkText(payload);
                    throw new InvalidOperationException($"服务器断开连接：{reason}");
                }

                case PacketTypes.PasswordRequired:
                    if (string.IsNullOrEmpty(password))
                        throw new InvalidOperationException("服务器需要密码，但未提供密码（使用 --password 参数）");
                    Logger.Info("服务器需要密码，正在发送");
                    await _writer.WritePacketAsync(PacketTypes.PasswordSend, bw => bw.Write(password!), ct);
                    break;

                case PacketTypes.ContinueConnecting:
                    _playerSlot = payload[0]; // byte playerSlot
                    Logger.Info($"连接成功，玩家槽位 {_playerSlot}");
                    connected = true;
                    break;

                default:
                    Logger.Warn($"握手阶段收到意外包类型 {type}，忽略");
                    break;
            }
        }

        // 3. 发送 PlayerInfo（必须在 ClientUUID 之前，否则 CaiBotLite 等插件会因 player.Name 为空而踢人）
        await SendPlayerInfoAsync(ct);

        // 4. 发送 ClientUUID
        await _writer.WritePacketAsync(PacketTypes.ClientUUID,
            bw => bw.Write(_uuid), ct);

        // 5. 发送 PlayerHp (16)
        await _writer.WritePacketAsync(PacketTypes.PlayerHp, bw =>
        {
            bw.Write((byte)_playerSlot);
            bw.Write((short)100); // statLife
            bw.Write((short)100); // statLifeMax
        }, ct);

        // 6. 发送 PlayerMana (42)
        await _writer.WritePacketAsync(PacketTypes.PlayerMana, bw =>
        {
            bw.Write((byte)_playerSlot);
            bw.Write((short)20); // statMana
            bw.Write((short)20); // statManaMax
        }, ct);

        // 7. 发送 PlayerBuff (50) - 44 个 buff 全为 0
        await _writer.WritePacketAsync(PacketTypes.PlayerBuff, bw =>
        {
            bw.Write((byte)_playerSlot);
            for (int i = 0; i < 44; i++) bw.Write((short)0);
        }, ct);

        // 8. 发送 PlayerSlot (5) × 260 - 空物品栏
        for (int i = 0; i < 260; i++)
        {
            int slot = i;
            await _writer.WritePacketAsync(PacketTypes.PlayerSlot, bw =>
            {
                bw.Write((byte)_playerSlot);
                bw.Write((short)slot); // itemSlot
                bw.Write((short)0);    // stack
                bw.Write((byte)0);     // prefix
                bw.Write((short)0);    // netId (empty)
            }, ct);
        }

        // 9. 发送 ContinueConnecting2 (6)
        await _writer.WritePacketAsync(PacketTypes.ContinueConnecting2, ct);

        // 10. 等待 WorldInfo (7)
        Logger.Info("等待世界信息...");
        await WaitForWorldInfoAsync(ct);
    }

    private async Task SendPlayerInfoAsync(CancellationToken ct)
    {
        await _writer!.WritePacketAsync(PacketTypes.PlayerInfo, bw =>
        {
            bw.Write((byte)_playerSlot); // playerSlot
            bw.Write((byte)0);           // skinVariant
            bw.Write((byte)1);           // voiceVariant (1-4)
            bw.Write(0.0f);              // voicePitchOffset
            bw.Write((byte)0);           // hair
            bw.Write(_playerName);        // name
            bw.Write((byte)0);           // hairDye
            bw.Write((ushort)0);         // hideVisibleAccessory (bit-packed, all visible)
            bw.Write((byte)0);           // hideMisc
            // hairColor RGB
            bw.Write((byte)215); bw.Write((byte)90);  bw.Write((byte)55);
            // skinColor RGB
            bw.Write((byte)255); bw.Write((byte)125); bw.Write((byte)90);
            // eyeColor RGB
            bw.Write((byte)105); bw.Write((byte)90);  bw.Write((byte)75);
            // shirtColor RGB
            bw.Write((byte)0);   bw.Write((byte)105); bw.Write((byte)0);
            // underShirtColor RGB
            bw.Write((byte)0);   bw.Write((byte)82);  bw.Write((byte)0);
            // pantsColor RGB
            bw.Write((byte)0);   bw.Write((byte)69);  bw.Write((byte)0);
            // shoeColor RGB
            bw.Write((byte)59);  bw.Write((byte)30);  bw.Write((byte)0);
            // flags1：difficulty (0=softcore) + extraAccessory 等
            bw.Write((byte)0);
            // flags2：biomeTorch 相关标志（unlockedBiomeTorches 等）
            bw.Write((byte)0);
            // flags3：永久 buff 标志（usedAegisCrystal 等）
            bw.Write((byte)0);
        }, ct);
    }

    private async Task WaitForWorldInfoAsync(CancellationToken ct)
    {
        while (true)
        {
            var (type, payload) = await _reader!.ReadPacketAsync(ct);
            if (type == PacketTypes.Disconnect)
                throw new InvalidOperationException($"服务器断开连接：{ReadNetworkText(payload)}");

            if (type == PacketTypes.WorldInfo)
            {
                WorldInfo = ParseWorldInfo(payload);
                Logger.Info($"收到世界信息：名称={WorldInfo.WorldName}, " +
                            $"大小={WorldInfo.MaxTilesX}×{WorldInfo.MaxTilesY}, " +
                            $"出生点=({WorldInfo.SpawnTileX},{WorldInfo.SpawnTileY})");
                return;
            }
            // 其他包忽略（Status 等）
        }
    }

    // ────────────────────────────────────────────────────────────
    //  WorldInfo (7) 解析
    // ────────────────────────────────────────────────────────────

    private static WorldInfo ParseWorldInfo(byte[] payload)
    {
        using var ms = new MemoryStream(payload);
        using var br = new BinaryReader(ms);

        var info = new WorldInfo { RawPacketBytes = payload };

        info.Time        = br.ReadInt32();
        byte flags0      = br.ReadByte();
        info.DayTime     = (flags0 & 0x01) != 0;
        info.BloodMoon   = (flags0 & 0x02) != 0;
        info.Eclipse     = (flags0 & 0x04) != 0;
        info.MoonPhase   = br.ReadByte();
        info.MaxTilesX   = br.ReadInt16();
        info.MaxTilesY   = br.ReadInt16();
        info.SpawnTileX  = br.ReadInt16();
        info.SpawnTileY  = br.ReadInt16();
        info.WorldSurface = br.ReadInt16();
        info.RockLayer   = br.ReadInt16();
        info.WorldId     = br.ReadInt32();
        info.WorldName   = br.ReadString();
        info.GameMode    = br.ReadByte();
        info.UniqueId    = new Guid(br.ReadBytes(16));
        info.WorldGeneratorVersion = br.ReadUInt64();
        info.MoonType    = br.ReadByte();

        for (int i = 0; i < 13; i++) info.BackgroundStyles[i] = br.ReadByte();
        info.IceBackStyle    = br.ReadByte();
        info.JungleBackStyle = br.ReadByte();
        info.HellBackStyle   = br.ReadByte();
        info.WindSpeedTarget = br.ReadSingle();
        info.NumClouds       = br.ReadByte();

        // treeX[3] + treeStyle[4] + caveBackX[3] + caveBackStyle[4]
        for (int i = 0; i < 3; i++) info.TreeX[i] = br.ReadInt32();
        for (int i = 0; i < 4; i++) info.TreeStyle[i] = br.ReadByte();
        for (int i = 0; i < 3; i++) info.CaveBackX[i] = br.ReadInt32();
        for (int i = 0; i < 4; i++) info.CaveBackStyle[i] = br.ReadByte();

        // TreeTopsInfo.SyncReceive: 13 × byte
        for (int i = 0; i < 13; i++) info.TreeTopVariations[i] = br.ReadByte();

        info.MaxRain = br.ReadSingle();
        info.Raining = info.MaxRain > 0;

        // ── BitsByte1 ──
        byte b1 = br.ReadByte();
        info.ShadowOrbSmashed  = (b1 & 0x01) != 0;
        info.DownedBoss1       = (b1 & 0x02) != 0;
        info.DownedBoss2       = (b1 & 0x04) != 0;
        info.DownedBoss3       = (b1 & 0x08) != 0;
        info.HardMode          = (b1 & 0x10) != 0;
        info.DownedClown       = (b1 & 0x20) != 0;
        info.ServerSideChar    = (b1 & 0x40) != 0;
        info.DownedPlantBoss   = (b1 & 0x80) != 0;

        // ── BitsByte2 ──
        byte b2 = br.ReadByte();
        info.DownedMechBoss1   = (b2 & 0x01) != 0;
        info.DownedMechBoss2   = (b2 & 0x02) != 0;
        info.DownedMechBoss3   = (b2 & 0x04) != 0;
        info.DownedMechBossAny = (b2 & 0x08) != 0;
        info.CloudBGActive     = (b2 & 0x10) != 0 ? 1.0f : 0.0f;
        info.Crimson           = (b2 & 0x20) != 0;
        info.PumpkinMoon       = (b2 & 0x40) != 0;
        info.SnowMoon          = (b2 & 0x80) != 0;

        // ── BitsByte3 ──
        // bit 0 未使用，bit 1 起始
        byte b3 = br.ReadByte();
        info.FastForwardTimeToDawn = (b3 & 0x02) != 0;
        // bit 2 = slimeRain（临时状态，不写入 .wld）
        info.DownedSlimeKing      = (b3 & 0x08) != 0;
        info.DownedQueenBee       = (b3 & 0x10) != 0;
        info.DownedFishron        = (b3 & 0x20) != 0;
        info.DownedMartians       = (b3 & 0x40) != 0;
        info.DownedAncientCultist = (b3 & 0x80) != 0;

        // ── BitsByte4 ──
        byte b4 = br.ReadByte();
        info.DownedMoonlord          = (b4 & 0x01) != 0;
        info.DownedHalloweenKing     = (b4 & 0x02) != 0;
        info.DownedHalloweenTree     = (b4 & 0x04) != 0;
        info.DownedChristmasIceQueen = (b4 & 0x08) != 0;
        info.DownedChristmasSantank  = (b4 & 0x10) != 0;
        info.DownedChristmasTree     = (b4 & 0x20) != 0;
        info.DownedGolemBoss         = (b4 & 0x40) != 0;
        info.BirthdayPartyManual     = (b4 & 0x80) != 0;

        // ── BitsByte5 ──
        byte b5 = br.ReadByte();
        info.DownedPirates       = (b5 & 0x01) != 0;
        info.DownedFrost         = (b5 & 0x02) != 0;
        info.DownedGoblins       = (b5 & 0x04) != 0;
        info.SandstormHappening  = (b5 & 0x08) != 0;
        info.DD2Ongoing          = (b5 & 0x10) != 0;
        info.DD2DownedT1         = (b5 & 0x20) != 0;
        info.DD2DownedT2         = (b5 & 0x40) != 0;
        info.DD2DownedT3         = (b5 & 0x80) != 0;

        // ── BitsByte6 ──
        byte b6 = br.ReadByte();
        info.CombatBookWasUsed     = (b6 & 0x01) != 0;
        info.LanternNightManual    = (b6 & 0x02) != 0;
        info.DownedTowerSolar      = (b6 & 0x04) != 0;
        info.DownedTowerVortex     = (b6 & 0x08) != 0;
        info.DownedTowerNebula     = (b6 & 0x10) != 0;
        info.DownedTowerStardust   = (b6 & 0x20) != 0;
        info.ForceHalloweenForToday = (b6 & 0x40) != 0;
        info.ForceXMasForToday     = (b6 & 0x80) != 0;

        // ── BitsByte7 ──
        byte b7 = br.ReadByte();
        info.BoughtCat           = (b7 & 0x01) != 0;
        info.BoughtDog           = (b7 & 0x02) != 0;
        info.BoughtBunny         = (b7 & 0x04) != 0;
        info.FreeCake            = (b7 & 0x08) != 0;
        info.DrunkWorld          = (b7 & 0x10) != 0;
        info.DownedEmpressOfLight = (b7 & 0x20) != 0;
        info.DownedQueenSlime    = (b7 & 0x40) != 0;
        info.GetGoodWorld        = (b7 & 0x80) != 0;

        // ── BitsByte8 ──
        byte b8 = br.ReadByte();
        info.TenthAnniversaryWorld      = (b8 & 0x01) != 0;
        info.DontStarveWorld            = (b8 & 0x02) != 0;
        info.DownedDeerclops            = (b8 & 0x04) != 0;
        info.NotTheBeesWorld            = (b8 & 0x08) != 0;
        info.RemixWorld                 = (b8 & 0x10) != 0;
        info.UnlockedSlimeBlueSpawn     = (b8 & 0x20) != 0;
        info.CombatBookVolumeTwoWasUsed = (b8 & 0x40) != 0;
        info.PeddlersSatchelWasUsed     = (b8 & 0x80) != 0;

        // ── BitsByte9 ──
        byte b9 = br.ReadByte();
        info.UnlockedSlimeGreenSpawn   = (b9 & 0x01) != 0;
        info.UnlockedSlimeOldSpawn     = (b9 & 0x02) != 0;
        info.UnlockedSlimePurpleSpawn  = (b9 & 0x04) != 0;
        info.UnlockedSlimeRainbowSpawn = (b9 & 0x08) != 0;
        info.UnlockedSlimeRedSpawn     = (b9 & 0x10) != 0;
        info.UnlockedSlimeYellowSpawn  = (b9 & 0x20) != 0;
        info.UnlockedSlimeCopperSpawn  = (b9 & 0x40) != 0;
        info.FastForwardTimeToDusk     = (b9 & 0x80) != 0;

        // ── BitsByte10 ──
        byte b10 = br.ReadByte();
        info.NoTrapsWorld          = (b10 & 0x01) != 0;
        info.ZenithWorld           = (b10 & 0x02) != 0;
        info.UnlockedTruffleSpawn  = (b10 & 0x04) != 0;
        info.VampireSeed           = (b10 & 0x08) != 0;
        info.InfectedSeed          = (b10 & 0x10) != 0;
        info.TeamBasedSpawnsSeed   = (b10 & 0x20) != 0;
        info.SkyblockWorld         = (b10 & 0x40) != 0;
        info.DualDungeonsSeed      = (b10 & 0x80) != 0;

        // ── BitsByte11 (Skyblock.lowTiles) ──
        br.ReadByte(); // skyblock flags (不需要存储)

        // ── 剩余标量字段 ──
        info.SundialCooldown  = br.ReadByte();
        info.MoondialCooldown = br.ReadByte();
        info.OreTierCopper    = br.ReadInt16();
        info.OreTierIron      = br.ReadInt16();
        info.OreTierSilver    = br.ReadInt16();
        info.OreTierGold      = br.ReadInt16();
        info.OreTierCobalt    = br.ReadInt16();
        info.OreTierMythril   = br.ReadInt16();
        info.OreTierAdamantite = br.ReadInt16();
        info.InvasionType     = br.ReadSByte();
        br.ReadUInt64(); // LobbyId（不需要）
        info.SandstormIntendedSeverity = br.ReadSingle();

        return info;
    }

    // ────────────────────────────────────────────────────────────
    //  接收所有 Section
    // ────────────────────────────────────────────────────────────

    private async Task ReceiveAllSectionsAsync(CancellationToken ct)
    {
        var world = WorldInfo!;
        Tiles = new TileData[world.MaxTilesX, world.MaxTilesY];

        // 初始化帧为 -1
        for (int x = 0; x < world.MaxTilesX; x++)
            for (int y = 0; y < world.MaxTilesY; y++)
                { Tiles[x, y].frameX = -1; Tiles[x, y].frameY = -1; }

        var tracker = new SectionTracker(world);

        // 1. 发一次 TileGetSection（spawn 坐标），触发服务端发送 spawn 区域 sections
        Logger.Info("发送 TileGetSection（spawn 坐标）");
        await _writer!.WritePacketAsync(PacketTypes.TileGetSection, bw =>
        {
            bw.Write(world.SpawnTileX);
            bw.Write(world.SpawnTileY);
            bw.Write((byte)0);
        }, ct);

        // 2. 发 PlayerSpawn 完成握手
        // 格式：byte slot, int16 spawnX, int16 spawnY, int32 respawnTimer,
        //       int16 deathsPVE, int16 deathsPVP, byte team, byte context
        Logger.Info("发送 PlayerSpawn");
        await _writer.WritePacketAsync(PacketTypes.PlayerSpawn, bw =>
        {
            bw.Write((byte)_playerSlot);
            bw.Write((short)world.SpawnTileX);
            bw.Write((short)world.SpawnTileY);
            bw.Write(0);        // respawnTimer
            bw.Write((short)0); // numberOfDeathsPVE
            bw.Write((short)0); // numberOfDeathsPVP
            bw.Write((byte)0);  // team
            bw.Write((byte)0);  // context (SpawnedFromItem=0)
        }, ct);

        Logger.Info($"等待所有 {tracker.TotalSections} 个 section...");

        var timeout = TimeSpan.FromMinutes(10);
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

        // 并行任务：后台直接用 RequestSection (159) 请求所有 section
        var senderTask = Task.Run(() => RequestAllSectionsDirectlyAsync(world, tracker, linked.Token), linked.Token);

        // 主循环：接收所有 TileSendSection
        int lastLogged = 0;
        while (!tracker.AllReceived)
        {
            (PacketTypes type, byte[] payload) pkt;
            try { pkt = await _reader!.ReadPacketAsync(linked.Token); }
            catch (OperationCanceledException) { break; }

            var (type, payload) = pkt;
            switch (type)
            {
                case PacketTypes.Disconnect:
                    throw new InvalidOperationException($"服务器断开连接：{ReadNetworkText(payload)}");

                case PacketTypes.TileSendSection:
                    try { DecodeTileSection(payload, tracker); }
                    catch (Exception ex)
                    {
                        Logger.Warn($"TileSendSection 解码失败（{payload.Length}B）：{ex.Message}");
                    }
                    break;
            }

            if (tracker.ReceivedCount >= lastLogged + 20 || tracker.AllReceived)
            {
                Logger.Info($"Section 进度：{tracker.ReceivedCount}/{tracker.TotalSections}");
                lastLogged = tracker.ReceivedCount;
            }
        }

        timeoutCts.Cancel(); // 停止后台 sender
        try { await senderTask; } catch { /* ignore */ }

        Logger.Info($"所有 {tracker.TotalSections} 个 section 接收完毕");
    }

    /// <summary>
    /// 后台任务：用 RequestSection (159) 直接请求每个 section。
    /// 服务端收到后直接调用 SendSection(whoAmI, sectionX, sectionY)，无需 CheckSection。
    /// 格式：uint16 sectionX, uint16 sectionY
    /// </summary>
    private async Task RequestAllSectionsDirectlyAsync(WorldInfo world, SectionTracker tracker, CancellationToken ct)
    {
        // 等 PlayerSpawn 先被处理（State 升到 10，所有包才被允许）
        await Task.Delay(500, ct);

        Logger.Info($"使用 RequestSection (159) 请求所有 {world.MaxSectionsX}×{world.MaxSectionsY} sections...");

        for (int sx = 0; sx < world.MaxSectionsX && !ct.IsCancellationRequested; sx++)
        {
            for (int sy = 0; sy < world.MaxSectionsY && !ct.IsCancellationRequested; sy++)
            {
                if (tracker.IsSectionReceived(sx, sy)) continue;

                await _writer!.WritePacketAsync(PacketTypes.RequestSection, bw =>
                {
                    bw.Write((ushort)sx);
                    bw.Write((ushort)sy);
                }, ct);
            }
            // 每列之间稍等一下，避免网络拥塞
            await Task.Delay(50, ct);
        }
    }

    // ────────────────────────────────────────────────────────────
    //  TileSendSection (10) 解码
    // ────────────────────────────────────────────────────────────

    private void DecodeTileSection(byte[] payload, SectionTracker tracker)
    {
        // payload 是 raw Deflate 数据（无压缩 bool，1.4.5.6 始终压缩）
        using var ms = new MemoryStream(payload);
        using var deflate = new DeflateStream(ms, CompressionMode.Decompress);
        using var br = new BinaryReader(deflate);

        int xStart = br.ReadInt32();
        int yStart = br.ReadInt32();
        int width  = br.ReadInt16();
        int height = br.ReadInt16();

        DecodeTileData(br, xStart, yStart, width, height);
        DecodeChestData(br, xStart, yStart, width, height);
        DecodeSignData(br, xStart, yStart, width, height);
        DecodeEntityData(br, xStart, yStart, width, height);

        tracker.MarkReceived(xStart, yStart, width, height);
    }

    /// <summary>
    /// 解码 tile 数据。格式与 mfwh_DecompressTileBlock_Inner IL 一致。
    /// 循环顺序：Y 外层，X 内层（与 CompressTileBlock_Inner 相同）。
    /// </summary>
    private void DecodeTileData(BinaryReader br, int xStart, int yStart, int width, int height)
    {
        var world = WorldInfo!;
        int rle = 0;
        TileData prevTile = default;

        for (int y = yStart; y < yStart + height && y < world.MaxTilesY; y++)
        {
            for (int x = xStart; x < xStart + width && x < world.MaxTilesX; x++)
            {
                if (rle > 0)
                {
                    Tiles![x, y] = prevTile;
                    rle--;
                    continue;
                }

                var tile = new TileData { frameX = -1, frameY = -1 };

                // 读取 flag bytes
                byte flags1 = br.ReadByte();
                byte flags2 = 0, flags3 = 0, flags4 = 0;
                bool hasFlags2 = (flags1 & 0x01) != 0;
                if (hasFlags2)
                {
                    flags2 = br.ReadByte();
                    bool hasFlags3 = (flags2 & 0x01) != 0;
                    if (hasFlags3)
                    {
                        flags3 = br.ReadByte();
                        bool hasFlags4 = (flags3 & 0x01) != 0;
                        if (hasFlags4) flags4 = br.ReadByte();
                    }
                }

                // active (bit 1 of flags1)
                if ((flags1 & 0x02) != 0)
                {
                    tile.Active = true;
                    // type: 1 byte，或 2 bytes（bit 5 of flags1）
                    ushort ttype;
                    if ((flags1 & 0x20) != 0)
                    {
                        byte lo = br.ReadByte();
                        byte hi = br.ReadByte();
                        ttype = (ushort)((hi << 8) | lo);
                    }
                    else
                    {
                        ttype = br.ReadByte();
                    }
                    tile.type = ttype;

                    // frameX, frameY（如果 tileFrameImportant，但我们不知道，所以检查：
                    // 如果从网络接收，important tiles 总是有 frame 数据）
                    // 实际上，因为服务端直接写 frame，我们只能靠字段存在与否来判断。
                    // 这里我们直接读——caller 保证数据格式正确。
                    // 注意：我们用 "importance" = true for ALL tiles 策略，所以总是读 frame。
                    // 实际上在 CompressTileBlock_Inner 中，只有 tileFrameImportant[type] 才写 frame。
                    // 因此我们需要知道哪些类型是 important 才能正确解码。
                    // 由于我们无法确定，使用 "not important by default" 并在有 frame 时读取。
                    // 这里我们通过检查数据来推断：实际上我们必须知道哪些 tile 是 important。
                    // 使用硬编码的 tileFrameImportant 数组。
                    if (IsTileFrameImportant(ttype))
                    {
                        tile.frameX = br.ReadInt16();
                        tile.frameY = br.ReadInt16();
                    }
                }

                // block color (bit 3 of flags3)
                if ((flags3 & 0x08) != 0) tile.Color = br.ReadByte();

                // wall (bit 2 of flags1)
                if ((flags1 & 0x04) != 0)
                {
                    tile.wall = br.ReadByte(); // low byte

                    // wall color (bit 4 of flags3)
                    if ((flags3 & 0x10) != 0) tile.WallColorValue = br.ReadByte();
                }

                // liquid (bits 3,4 of flags1)
                if ((flags1 & 0x08) != 0 || (flags1 & 0x10) != 0)
                {
                    tile.liquid = br.ReadByte();
                    // 液体类型存到独立字段，不放 bTileHeader
                    if ((flags3 & 0x80) != 0) tile.liquidType = 3; // shimmer
                    else if ((flags1 & 0x10) != 0 && (flags1 & 0x08) != 0) tile.liquidType = 2; // honey
                    else if ((flags1 & 0x10) != 0) tile.liquidType = 1; // lava
                    else tile.liquidType = 0; // water
                }

                // wall high byte (bit 6 of flags3, wall >= 256)
                if ((flags3 & 0x40) != 0)
                    tile.wall |= (ushort)(br.ReadByte() << 8);

                // wire (bit 1 of flags2)
                if ((flags2 & 0x02) != 0) tile.Wire  = true;
                // wire2 (bit 2 of flags2)
                if ((flags2 & 0x04) != 0) tile.Wire2 = true;
                // wire3 (bit 3 of flags2)
                if ((flags2 & 0x08) != 0) tile.Wire3 = true;

                // slope (bits 4-6 of flags2)
                byte slopeEncoded = (byte)((flags2 >> 4) & 0x07);
                if (slopeEncoded == 1) tile.HalfBrick = true;
                else if (slopeEncoded >= 2) tile.Slope = (byte)(slopeEncoded - 1);

                // actuator (bit 1 of flags3)
                if ((flags3 & 0x02) != 0) tile.Actuator = true;
                // inActive (bit 2 of flags3)
                if ((flags3 & 0x04) != 0) tile.InActive = true;
                // wire4 (bit 5 of flags3)
                if ((flags3 & 0x20) != 0) tile.Wire4 = true;

                // invisibleBlock (bit 1 of flags4)
                // invisibleWall (bit 2 of flags4)
                // fullbrightBlock (bit 3 of flags4)
                // fullbrightWall (bit 4 of flags4)
                // 这些存储在 bTileHeader3 中（简化处理）
                tile.bTileHeader3 = (byte)(flags4 & 0x1E);

                // RLE count
                rle = 0;
                if ((flags1 & 0x40) != 0)
                    rle = br.ReadByte();
                else if ((flags1 & 0x80) != 0)
                {
                    byte lo = br.ReadByte();
                    byte hi = br.ReadByte();
                    rle = (hi << 8) | lo;
                }

                Tiles![x, y] = tile;
                prevTile = tile;
            }
        }
    }

    private static void DecodeChestData(BinaryReader br, int xStart, int yStart, int width, int height)
    {
        // TileSendSection 中内嵌的箱子数量（我们只需要跳过）
        short chestCount = br.ReadInt16();
        for (int i = 0; i < chestCount; i++)
        {
            br.ReadInt16(); // chest index
            br.ReadInt16(); // x
            br.ReadInt16(); // y
            br.ReadString(); // name
        }
    }

    private static void DecodeSignData(BinaryReader br, int xStart, int yStart, int width, int height)
    {
        short signCount = br.ReadInt16();
        for (int i = 0; i < signCount; i++)
        {
            br.ReadInt16(); // sign index
            br.ReadInt16(); // x
            br.ReadInt16(); // y
            br.ReadString(); // text
        }
    }

    private static void DecodeEntityData(BinaryReader br, int xStart, int yStart, int width, int height)
    {
        // TileEntity 格式较复杂，暂未实现完整解析。
        // entity 数量已读取，但内容跳过（entity 对地形可视化无影响）。
        short entityCount = br.ReadInt16();
        if (entityCount > 0)
        {
            // TODO: 实现 TileEntity.Write 的逆向解析
        }
    }

    // ────────────────────────────────────────────────────────────
    //  tileFrameImportant 表（Terraria 1.4.5.6 已知 important tiles）
    // ────────────────────────────────────────────────────────────
    // 这些是需要写入 frameX/frameY 的 tile 类型。
    // 来自 Terraria 源码中 Main.tileFrameImportant[] 的赋值。
    private static readonly HashSet<int> _importantTiles = BuildImportantTilesSet();

    private static bool IsTileFrameImportant(ushort type)
        => _importantTiles.Contains(type);

    private static HashSet<int> BuildImportantTilesSet()
    {
        // 从原始 .wld 文件精确提取，TileIdCount=753，共 411 个 important tile
        return new HashSet<int>
        {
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
    }

    // ────────────────────────────────────────────────────────────
    //  工具方法
    // ────────────────────────────────────────────────────────────

    /// <summary>
    /// 读取 Terraria NetworkText 格式：byte mode + string text [+ substitutions]
    /// mode: 0=Literal, 1=Formattable, 2=LocalizationKey
    /// </summary>
    private static string ReadNetworkText(byte[] payload)
    {
        if (payload.Length == 0) return "";
        using var ms = new MemoryStream(payload);
        using var br = new BinaryReader(ms);
        try
        {
            byte mode = br.ReadByte(); // 0=Literal, 1=Formattable, 2=LocalizationKey
            string text = br.ReadString();
            if (mode != 0 && ms.Position < ms.Length)
            {
                // 读取替换参数
                byte count = br.ReadByte();
                for (int i = 0; i < count && ms.Position < ms.Length; i++)
                {
                    br.ReadByte(); // sub mode
                    string sub = br.ReadString();
                    text = text.Replace($"{{{i}}}", sub);
                }
            }
            return text;
        }
        catch { return System.Text.Encoding.UTF8.GetString(payload); }
    }

    public async ValueTask DisposeAsync()
    {
        _tcp.Dispose();
        await ValueTask.CompletedTask;
    }
}
