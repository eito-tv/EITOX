using System.IO;

namespace ModLoader.App.Infrastructure;

/// <summary>Paths as the user sees them in the Explorer: with the real capitalisation of each folder, not the lower-case form Steam stores.</summary>
public static class PathDisplay
{
    /// <summary>
    /// Returns <paramref name="path"/> with each existing segment spelled as it is on disk («C:\Program Files (x86)\Steam…»).
    /// Segments that do not exist (or any I/O failure) keep the text given, so this never throws.
    /// </summary>
    public static string Exact(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        try
        {
            var full = Path.GetFullPath(path);
            var root = Path.GetPathRoot(full);
            if (string.IsNullOrEmpty(root))
            {
                return path;
            }

            var current = root.ToUpperInvariant();
            foreach (var segment in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                var exact = segment;
                if (Directory.Exists(current))
                {
                    var match = new DirectoryInfo(current).EnumerateFileSystemInfos(segment, new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive }).FirstOrDefault();
                    if (match is not null)
                    {
                        exact = match.Name;
                    }
                }

                current = Path.Combine(current, exact);
            }

            return current;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return path;
        }
    }
}
