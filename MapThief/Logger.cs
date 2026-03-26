namespace MapThief;

public static class Logger
{
    public static void Info(string message)
        => Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [INFO] {message}");

    public static void Warn(string message)
        => Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [WARN] {message}");

    public static void Error(string message)
        => Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [ERROR] {message}");
}
