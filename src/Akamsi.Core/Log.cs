using System.Collections.Concurrent;
using System.Text;

namespace Akamsi.Core;

public enum LogLevel : byte { Trace, Debug, Info, Warn, Error }

/// <summary>
/// Lightweight logger: console + optional rolling file, flushed by a background writer so the game loop never blocks on I/O.
/// </summary>
public static class Log
{
    private static readonly BlockingCollection<string> s_queue = new(new ConcurrentQueue<string>(), 4096);
    private static StreamWriter? s_file;
    private static Thread? s_writer;
    public static LogLevel MinLevel { get; set; } = LogLevel.Info;
    public static bool Console { get; set; } = true;

    public static void Initialize(string? logDirectory, string fileName = "akamsi.log")
    {
        if (logDirectory is not null)
        {
            Directory.CreateDirectory(logDirectory);
            s_file = new StreamWriter(Path.Combine(logDirectory, fileName), append: false, Encoding.UTF8) { AutoFlush = false };
        }
        if (s_writer is null)
        {
            s_writer = new Thread(WriterLoop) { IsBackground = true, Name = "Akamsi.Log" };
            s_writer.Start();
        }
    }

    private static void WriterLoop()
    {
        foreach (string line in s_queue.GetConsumingEnumerable())
        {
            if (Console) System.Console.WriteLine(line);
            if (s_file is not null)
            {
                s_file.WriteLine(line);
                if (s_queue.Count == 0) s_file.Flush();
            }
        }
    }

    public static void Write(LogLevel level, string category, string message)
    {
        if (level < MinLevel) return;
        string line = $"{DateTime.Now:HH:mm:ss.fff} [{level.ToString().ToUpperInvariant()[..4]}] {category}: {message}";
        if (s_writer is null)
        {
            if (Console) System.Console.WriteLine(line);
            return;
        }
        s_queue.TryAdd(line);
    }

    public static void Info(string category, string message) => Write(LogLevel.Info, category, message);
    public static void Warn(string category, string message) => Write(LogLevel.Warn, category, message);
    public static void Error(string category, string message) => Write(LogLevel.Error, category, message);
    public static void Debug(string category, string message) => Write(LogLevel.Debug, category, message);

    public static void Shutdown()
    {
        s_queue.CompleteAdding();
        s_writer?.Join(500);
        s_file?.Flush();
        s_file?.Dispose();
        s_file = null;
    }
}
