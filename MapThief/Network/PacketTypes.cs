namespace MapThief.Network;

// 来源：TerrariaServer.dll 反编译 PacketTypes 枚举
public enum PacketTypes : byte
{
    ConnectRequest = 1,
    Disconnect = 2,
    ContinueConnecting = 3,
    PlayerInfo = 4,
    PlayerSlot = 5,
    ContinueConnecting2 = 6,
    WorldInfo = 7,
    TileGetSection = 8,
    Status = 9,
    TileSendSection = 10,
    TileFrameSection = 11,
    PlayerSpawn = 12,
    PlayerUpdate = 13,
    PlayerActive = 14,
    PlayerHp = 16,
    Tile = 17,
    PlayerMana = 42,
    PlayerBuff = 50,
    PasswordRequired = 37,
    PasswordSend = 38,
    ClientUUID = 68,
    FinishedConnectingToServer = 129,
    RequestSection = 159,
}
