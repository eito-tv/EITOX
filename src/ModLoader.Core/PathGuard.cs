namespace ModLoader.Core;

/// <summary>Path validation helpers. Every write target must pass through here.</summary>
public static class PathGuard
{
    private static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();

    /// <summary>Returns the full path of <paramref name="relativeOrFull"/> and throws if it escapes <paramref name="root"/>.</summary>
    public static string EnsureWithin(string root, string relativeOrFull)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeOrFull);

        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var full = Path.GetFullPath(Path.IsPathRooted(relativeOrFull) ? relativeOrFull : Path.Combine(fullRoot, relativeOrFull));

        if (!string.Equals(full, fullRoot, StringComparison.OrdinalIgnoreCase)
            && !full.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new ModLoaderException(ErrorCode.PathOutsideRoot, $"La ruta '{relativeOrFull}' queda fuera de '{fullRoot}'.");
        }

        return full;
    }

    /// <summary>
    /// Validates a relative entry path taken from an untrusted archive or manifest
    /// (forward or back slashes, no rooting, no drive, no traversal, no empty segments).
    /// </summary>
    public static bool IsSafeRelativeEntry(string entry)
    {
        if (string.IsNullOrWhiteSpace(entry) || entry.Length > 260)
        {
            return false;
        }

        if (entry.Contains(':', StringComparison.Ordinal) || entry.StartsWith('/') || entry.StartsWith('\\'))
        {
            return false;
        }

        foreach (var segment in entry.Split('/', '\\'))
        {
            if (segment.Length == 0 || segment == "." || segment == ".." || segment.IndexOfAny(InvalidNameChars) >= 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Turns a user supplied display name into a safe file name.</summary>
    public static string ToSafeFileName(string name, string fallback = "sin_nombre")
    {
        var chars = (name ?? string.Empty).Trim().Select(c => Array.IndexOf(InvalidNameChars, c) >= 0 ? '_' : c).ToArray();
        var result = new string(chars).Trim('.', ' ');
        return result.Length == 0 ? fallback : result.Length > 80 ? result[..80] : result;
    }
}
