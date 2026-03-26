using MapThief;
using MapThief.Protocol;
using MapThief.World;

// ────────────────────────────────────────────────────────────
//  用法：MapThief <host> [port] [--password <pwd>] [--output <file.wld>]
// ────────────────────────────────────────────────────────────

if (args.Length == 0)
{
    Console.Error.WriteLine("用法：MapThief <host> [port] [--password <密码>] [--output <输出.wld>] [--name <玩家名>] [--uuid <UUID>]");
    Console.Error.WriteLine("示例：MapThief 192.168.1.100 7777 --password mypass --output stolen.wld --name Steve --uuid 12345678-1234-1234-1234-123456789abc");
    return 1;
}

string host = args[0];
int port = 7777;
string? password = null;
string? outputPath = null;
string? originalWld = null;
string playerName = "MapThief";
string? uuid = null;

for (int i = 1; i < args.Length; i++)
{
    if (args[i] == "--password" && i + 1 < args.Length)
    {
        password = args[++i];
    }
    else if (args[i] == "--output" && i + 1 < args.Length)
    {
        outputPath = args[++i];
    }
    else if (args[i] == "--original" && i + 1 < args.Length)
    {
        originalWld = args[++i];
    }
    else if ((args[i] == "--name" || args[i] == "-n") && i + 1 < args.Length)
    {
        playerName = args[++i];
    }
    else if (args[i] == "--uuid" && i + 1 < args.Length)
    {
        uuid = args[++i];
    }
    else if (int.TryParse(args[i], out int p))
    {
        port = p;
    }
}

await using var client = new TerrariaConnection();

try
{
    await client.ConnectAndStealAsync(host, port, password, playerName, uuid);

    var worldInfo = client.WorldInfo!;
    var tiles = client.Tiles!;

    // 默认输出文件名使用世界名
    outputPath ??= $"{SanitizeFileName(worldInfo.WorldName)}.wld";

    WorldSaver.Save(worldInfo, tiles, outputPath, originalWld);
    Logger.Info($"完成！地图已保存到 {Path.GetFullPath(outputPath)}");
    return 0;
}
catch (OperationCanceledException)
{
    Logger.Error("操作已取消");
    return 1;
}
catch (Exception ex)
{
    Logger.Error(ex.Message);
    return 1;
}

static string SanitizeFileName(string name)
{
    var invalid = Path.GetInvalidFileNameChars();
    return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
}
