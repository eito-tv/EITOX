using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModLoader.Logging;

public enum LogLevel
{
    Debug,
    Info,
    Warning,
    Error,
}

public sealed record OperationLogEntry(
    DateTimeOffset Timestamp,
    LogLevel Level,
    string Operation,
    string Message,
    IReadOnlyDictionary<string, string>? Data = null);

/// <summary>Structured record of every operation and error. Implementations must be thread-safe.</summary>
public interface IOperationLog
{
    void Write(OperationLogEntry entry);
}

public static class OperationLogExtensions
{
    public static void Info(this IOperationLog log, string operation, string message, IReadOnlyDictionary<string, string>? data = null) =>
        Write(log, LogLevel.Info, operation, message, data);

    public static void Warn(this IOperationLog log, string operation, string message, IReadOnlyDictionary<string, string>? data = null) =>
        Write(log, LogLevel.Warning, operation, message, data);

    public static void Error(this IOperationLog log, string operation, string message, Exception? ex = null)
    {
        var data = ex is null ? null : new Dictionary<string, string> { ["exception"] = ex.GetType().Name, ["detail"] = ex.Message };
        Write(log, LogLevel.Error, operation, message, data);
    }

    private static void Write(IOperationLog log, LogLevel level, string operation, string message, IReadOnlyDictionary<string, string>? data)
    {
        ArgumentNullException.ThrowIfNull(log);
        log.Write(new OperationLogEntry(DateTimeOffset.Now, level, operation, message, data));
    }
}

/// <summary>Appends one JSON object per line to logs/modloader-YYYYMMDD.jsonl.</summary>
public sealed class JsonlOperationLog : IOperationLog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _directory;
    private readonly Lock _gate = new();

    public JsonlOperationLog(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
    }

    public string CurrentFile => Path.Combine(_directory, $"modloader-{DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.jsonl");

    public void Write(OperationLogEntry entry)
    {
        var line = JsonSerializer.Serialize(entry, Options) + Environment.NewLine;
        lock (_gate)
        {
            File.AppendAllText(CurrentFile, line);
        }
    }
}

/// <summary>In-memory log used by tests and by the UI's live activity panel.</summary>
public sealed class MemoryOperationLog : IOperationLog
{
    private readonly ConcurrentQueue<OperationLogEntry> _entries = new();

    public IReadOnlyCollection<OperationLogEntry> Entries => _entries.ToArray();

    public event Action<OperationLogEntry>? EntryWritten;

    public void Write(OperationLogEntry entry)
    {
        _entries.Enqueue(entry);
        EntryWritten?.Invoke(entry);
    }
}

/// <summary>Fans out to several sinks (e.g. file + UI).</summary>
public sealed class CompositeOperationLog(params IOperationLog[] sinks) : IOperationLog
{
    public void Write(OperationLogEntry entry)
    {
        foreach (var sink in sinks)
        {
            sink.Write(entry);
        }
    }
}
