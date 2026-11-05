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

    /// <summary>Windows device names: reserved as a file name with any extension (NUL.txt is NUL), in any case (H-12).</summary>
    private static readonly HashSet<string> ReservedNames = new(
        ["CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", "COM¹", "COM²", "COM³", "LPT¹", "LPT²", "LPT³",
         .. Enumerable.Range(0, 10).SelectMany(i => new[] { $"COM{i}", $"LPT{i}" })],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Turns a user supplied display name into a safe file name: at most 80 chars, no trailing dot or space (Windows drops
    /// them, so the name would not map back to the same file) and never a device name (CON → CON_, nul.txt → nul_.txt).
    /// </summary>
    public static string ToSafeFileName(string name, string fallback = "sin_nombre")
    {
        var chars = (name ?? string.Empty).Trim().Select(c => Array.IndexOf(InvalidNameChars, c) >= 0 ? '_' : c).ToArray();
        var result = new string(chars).Trim('.', ' ');
        result = (result.Length > 80 ? result[..80] : result).TrimEnd('.', ' ');
        if (result.Length == 0)
        {
            return fallback;
        }

        var stem = result.Split('.')[0].TrimEnd(' ');
        if (ReservedNames.Contains(stem))
        {
            result = result.Insert(stem.Length, "_");
            result = (result.Length > 80 ? result[..80] : result).TrimEnd('.', ' ');
        }

        return result;
    }
}
