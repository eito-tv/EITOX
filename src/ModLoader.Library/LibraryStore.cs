using System.Globalization;
using System.Text;
using System.Text.Json;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Library;

public enum LibrarySort
{
    Title,
    Recent,
    Size,
    Category,
}

public sealed record LibraryQuery(
    string? Text = null,
    ModCategory? Category = null,
    bool FavoritesOnly = false,
    bool? Enabled = null,
    LibrarySort Sort = LibrarySort.Title);

/// <summary>User-owned library data (favorites, manual categories) and in-memory querying.</summary>
public sealed class LibraryStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _file;
    private Data _data;

    private readonly IOperationLog? _log;

    public LibraryStore(AppDataPaths paths, IOperationLog? log = null)
    {
        _log = log;
        ArgumentNullException.ThrowIfNull(paths);
        _file = Path.Combine(paths.Library, "library.json");
        try
        {
            _data = File.Exists(_file) ? JsonSerializer.Deserialize<Data>(File.ReadAllText(_file), Json) ?? new Data() : new Data();
        }
        catch (JsonException)
        {
            // Favourites and manual categories only: start without them, but keep the damaged file aside before any save replaces it (#26).
            _data = new Data();
            DamagedCopy = AtomicFile.KeepDamagedCopy(_file);
            _log?.Warn("library", $"No se pudieron leer los favoritos y categorías: se empieza sin ellos. Copia del archivo dañado en {DamagedCopy}.");
        }
    }

    /// <summary>Copy kept aside when library.json was damaged (favourites and categories start empty), or null.</summary>
    public string? DamagedCopy { get; }

    private sealed class Data
    {
        public HashSet<string> Favorites { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, ModCategory> CategoryOverrides { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public bool IsFavorite(string modId) => _data.Favorites.Contains(modId);

    public void SetFavorite(string modId, bool favorite)
    {
        if (favorite ? _data.Favorites.Add(modId) : _data.Favorites.Remove(modId))
        {
            Save();
        }
    }

    public ModCategory CategoryOf(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return _data.CategoryOverrides.TryGetValue(mod.Id, out var c) ? c : mod.Category;
    }

    public void SetCategory(string modId, ModCategory? category)
    {
        if (category is { } c)
        {
            _data.CategoryOverrides[modId] = c;
        }
        else
        {
            _data.CategoryOverrides.Remove(modId);
        }

        Save();
    }

    public IReadOnlyList<ModRecord> Query(IEnumerable<ModRecord> mods, LibraryQuery query)
    {
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(query);
        var needle = Fold(query.Text);
        var filtered = mods.Where(m =>
            (query.Category is null || CategoryOf(m) == query.Category)
            && (!query.FavoritesOnly || IsFavorite(m.Id))
            && (query.Enabled is null || m.IsActive == query.Enabled)
            && (needle.Length == 0 || Haystack(m).Contains(needle, StringComparison.Ordinal)));

        return query.Sort switch
        {
            LibrarySort.Recent => [.. filtered.OrderByDescending(m => m.ModifiedUtc)],
            LibrarySort.Size => [.. filtered.OrderByDescending(m => m.SizeBytes)],
            LibrarySort.Category => [.. filtered.OrderBy(CategoryOf).ThenBy(m => m.DisplayTitle, StringComparer.CurrentCultureIgnoreCase)],
            _ => [.. filtered.OrderBy(m => m.DisplayTitle, StringComparer.CurrentCultureIgnoreCase)],
        };
    }

    private static string Haystack(ModRecord m) =>
        Fold(string.Join(' ', m.DisplayTitle, m.FileName, m.Info?.Author, m.Info?.Description, m.WorkshopId?.ToString(CultureInfo.InvariantCulture)));

    /// <summary>Lower-case and strip diacritics so "camion" finds "Camión".</summary>
    public static string Fold(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        return sb.ToString().Trim();
    }

    private void Save() => AtomicFile.WriteAllText(_file, JsonSerializer.Serialize(_data, Json));
}
