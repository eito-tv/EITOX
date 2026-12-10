namespace ModLoader.Logging;

/// <summary>
/// Plain-text log with a size cap (P-4): once the file reaches <c>maxBytes</c> it is renamed to <c>&lt;name&gt;.old&lt;ext&gt;</c>
/// (replacing the previous one) and a new file is started, so it never grows past about twice the cap.
/// </summary>
public static class CappedTextLog
{
    public static void Append(string path, string text, long maxBytes)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        var file = new FileInfo(path);
        if (file.Exists && file.Length >= maxBytes)
        {
            File.Move(path, PreviousPath(path), overwrite: true);
        }

        File.AppendAllText(path, text);
    }

    /// <summary>Where the rotated file goes: <c>EITOX-errores.log</c> becomes <c>EITOX-errores.old.log</c>.</summary>
    public static string PreviousPath(string path) =>
        Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, $"{Path.GetFileNameWithoutExtension(path)}.old{Path.GetExtension(path)}");
}
