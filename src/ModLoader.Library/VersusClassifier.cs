using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ModLoader.Core;
using ModLoader.Vpk;

namespace ModLoader.Library;

/// <summary>Overall answer to "can this mod go into the Versus package?".</summary>
public enum VersusVerdict
{
    /// <summary>Client-side content the Versus load path can serve.</summary>
    Compatible,

    /// <summary>Only works where the player hosts the game (local campaign): server-side content.</summary>
    CampaignOnly,

    /// <summary>Must not be loaded for Versus: no effect online, server rejection, or unfair advantage.</summary>
    Incompatible,

    /// <summary>Nothing recognisable could be checked; allowed, with a warning.</summary>
    Unknown,
}

public enum VersusTag
{
    Compatible,
    Incompatible,
    CampaignOnly,
    VScript,
    Map,
    Gameplay,
    Conflict,
    Unknown,
}

/// <summary>One reason behind a verdict, with the file that proves it.</summary>
public sealed record VersusFinding(VersusTag Tag, string Reason, string? Evidence = null);

public sealed record VersusAssessment(VersusVerdict Verdict, IReadOnlyList<VersusFinding> Findings)
{
    /// <summary>Format of the cached analysis; bump when the rules change so caches are recomputed.</summary>
    public const int RulesVersion = 1;

    public int Rules { get; init; } = RulesVersion;

    /// <summary>Only compatible and unknown mods may be put into the Versus package.</summary>
    public bool Selectable => Verdict is VersusVerdict.Compatible or VersusVerdict.Unknown;

    public bool Has(VersusTag tag) => Findings.Any(f => f.Tag == tag);

    public string Label => Verdict switch
    {
        VersusVerdict.Compatible => "Compatible con Versus",
        VersusVerdict.CampaignOnly => "Exclusivo de campaña",
        VersusVerdict.Incompatible => "Incompatible con Versus",
        _ => "Compatibilidad desconocida",
    };
}

/// <summary>
/// Read access to the files the stock game ships (update, DLC and base pak01_dir.vpk, in search-path order), used to tell
/// a cosmetic edit of a weapon script from a gameplay one and a new map from a replaced official map.
/// </summary>
public sealed class StockGameIndex
{
    private static readonly string[] Folders = ["update", "left4dead2_dlc3", "left4dead2_dlc2", "left4dead2_dlc1", GameInstallation.GameFolderName];
    private readonly List<VpkArchive> _archives;

    private StockGameIndex(List<VpkArchive> archives) => _archives = archives;

    public static StockGameIndex? TryOpen(GameInstallation game)
    {
        ArgumentNullException.ThrowIfNull(game);
        var archives = new List<VpkArchive>();
        foreach (var folder in Folders)
        {
            var pak = Path.Combine(game.Root, folder, "pak01_dir.vpk");
            try
            {
                if (File.Exists(pak))
                {
                    archives.Add(VpkArchive.Open(pak));
                }
            }
            catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException)
            {
                // A damaged stock pak only limits the analysis; the mods themselves are still classified.
            }
        }

        return archives.Count == 0 ? null : new StockGameIndex(archives);
    }

    public bool Contains(string path) => _archives.Any(a => a.Find(path) is not null);

    public string? ReadText(string path)
    {
        foreach (var a in _archives)
        {
            if (a.Find(path) is { } e)
            {
                return e.TotalLength > 4 * 1024 * 1024 ? null : Encoding.UTF8.GetString(a.ReadEntry(e));
            }
        }

        return null;
    }
}

/// <summary>
/// Classifies an addon for Versus from the files it actually contains. Every rule rests on how the engine works:
/// VScripts and gameplay scripts run on the server, the server checks map files, and the infected/ghost colour
/// correction tables are what make infected see survivors. Nothing is guessed from titles or descriptions.
/// </summary>
public static partial class VersusClassifier
{
    /// <summary>Size of a valid Source colour-correction table (32×32×32 RGB).</summary>
    public const long ColorCorrectionBytes = 32 * 32 * 32 * 3;

    public static VersusAssessment Classify(VpkArchive archive, StockGameIndex? stock)
    {
        ArgumentNullException.ThrowIfNull(archive);
        var findings = new List<VersusFinding>();
        var paths = archive.Entries.Where(e => !VpkMerger.IsPerAddonMetadata(e.Path)).ToList();

        var scripts = paths.Where(e => IsVScript(e.Path)).ToList();
        if (scripts.Count > 0)
        {
            findings.Add(new(VersusTag.VScript,
                $"Trae {scripts.Count} VScript. Solo se ejecutan en el servidor que aloja la partida: en Versus online no hacen nada.",
                scripts[0].Path));
        }

        CheckMaps(archive, paths, stock, findings);
        CheckGameplayScripts(archive, paths, stock, findings);
        CheckColorCorrection(paths, findings);

        if (paths.Any(e => e.Path.StartsWith("cfg/", StringComparison.Ordinal)))
        {
            findings.Add(new(VersusTag.Unknown, "Trae archivos de configuración (cfg/); el juego puede ignorarlos o cambiar tus ajustes.",
                paths.First(e => e.Path.StartsWith("cfg/", StringComparison.Ordinal)).Path));
        }

        var verdict = findings.Any(f => f.Tag == VersusTag.Incompatible || (f.Tag == VersusTag.Gameplay))
            ? VersusVerdict.Incompatible
            : findings.Any(f => f.Tag is VersusTag.VScript or VersusTag.CampaignOnly) ? VersusVerdict.CampaignOnly
            : findings.Any(f => f.Tag == VersusTag.Unknown) ? VersusVerdict.Unknown
            : VersusVerdict.Compatible;

        if (verdict == VersusVerdict.Compatible)
        {
            var kinds = DescribeContent(AddonContentExtensions.FromEntries(paths));
            if (kinds.Length == 0)
            {
                findings.Add(new(VersusTag.Unknown, "No contiene tipos de archivo que ModLoader sepa analizar."));
                verdict = VersusVerdict.Unknown;
            }
            else
            {
                findings.Insert(0, new(VersusTag.Compatible, $"Solo contenido del jugador ({kinds}): el motor lo carga también en Versus."));
            }
        }
        else if (verdict == VersusVerdict.Incompatible)
        {
            findings.Insert(0, new(VersusTag.Incompatible, "No se incluirá en el paquete Versus."));
        }
        else if (verdict == VersusVerdict.CampaignOnly)
        {
            findings.Insert(0, new(VersusTag.CampaignOnly, "Funciona solo cuando tú alojas la partida (campaña local)."));
        }

        return new VersusAssessment(verdict, findings);
    }

    public static bool IsVScript(string path) =>
        path.StartsWith("scripts/vscripts/", StringComparison.Ordinal) || path.EndsWith(".nut", StringComparison.Ordinal) || path.EndsWith(".nuc", StringComparison.Ordinal);

    private static void CheckMaps(VpkArchive archive, List<VpkEntry> paths, StockGameIndex? stock, List<VersusFinding> findings)
    {
        var bsps = paths.Where(e => e.Path.EndsWith(".bsp", StringComparison.Ordinal)).ToList();
        var missions = paths.Where(e => e.Path.StartsWith("missions/", StringComparison.Ordinal) && e.Path.EndsWith(".txt", StringComparison.Ordinal)).ToList();
        if (bsps.Count == 0 && missions.Count == 0)
        {
            return;
        }

        var replaced = stock is null ? null : bsps.FirstOrDefault(b => stock.Contains(b.Path));
        if (replaced is not null)
        {
            findings.Add(new(VersusTag.Map, "Reemplaza un mapa oficial: el servidor rechaza la conexión si tu mapa es distinto al suyo.", replaced.Path));
            findings.Add(new(VersusTag.Incompatible, "Mapa oficial modificado.", replaced.Path));
            return;
        }

        var modes = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in missions.Where(m => m.TotalLength < 1024 * 1024))
        {
            var root = KeyValuesParser.Parse(Encoding.UTF8.GetString(archive.ReadEntry(m)), KvParseOptions.GameFile);
            var mission = root.Children.FirstOrDefault(c => c.IsBlock) ?? root;
            foreach (var mode in mission["modes"]?.Children.Where(c => c.IsBlock) ?? [])
            {
                modes.Add(mode.Key);
            }
        }

        if (modes.Contains("versus"))
        {
            findings.Add(new(VersusTag.Map, "Mapa con modo Versus: el servidor y todos los jugadores deben tenerlo instalado.", missions[0].Path));
        }
        else if (modes.Count > 0)
        {
            findings.Add(new(VersusTag.Map, $"Su archivo de misión solo declara: {string.Join(", ", modes)}.", missions[0].Path));
            findings.Add(new(VersusTag.CampaignOnly, "El mapa no tiene modo Versus.", missions[0].Path));
        }
        else
        {
            findings.Add(new(VersusTag.Map, "Trae mapas sin modos de juego declarados.", (missions.FirstOrDefault() ?? bsps[0]).Path));
            findings.Add(new(VersusTag.Unknown, "No se puede saber si el mapa admite Versus."));
        }
    }

    private static void CheckGameplayScripts(VpkArchive archive, List<VpkEntry> paths, StockGameIndex? stock, List<VersusFinding> findings)
    {
        var candidates = paths.Where(e => IsGameplayScript(e.Path)).ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        if (stock is null)
        {
            findings.Add(new(VersusTag.Unknown, "Trae scripts de armas, pero no se pudieron comparar con los originales del juego.", candidates[0].Path));
            return;
        }

        foreach (var entry in candidates.Where(e => e.TotalLength < 1024 * 1024))
        {
            var original = stock.ReadText(entry.Path);
            if (original is null)
            {
                continue; // a script for a weapon the game does not have is never read
            }

            var changes = GameplayDifferences(original, Encoding.UTF8.GetString(archive.ReadEntry(entry)));
            if (changes.Count > 0)
            {
                findings.Add(new(VersusTag.Gameplay,
                    $"Cambia valores de juego en {Path.GetFileName(entry.Path)}: {string.Join(", ", changes.Take(4))}{(changes.Count > 4 ? "…" : string.Empty)}. " +
                    "En Versus los decide el servidor: no tienen efecto o dan ventaja si alojas tú.",
                    entry.Path));
            }
        }
    }

    public static bool IsGameplayScript(string path) =>
        (path.StartsWith("scripts/weapon_", StringComparison.Ordinal) || path.StartsWith("scripts/melee/", StringComparison.Ordinal))
        && path.EndsWith(".txt", StringComparison.Ordinal);

    /// <summary>Keys and values that only change how a weapon looks or sounds; everything else is gameplay data.</summary>
    [GeneratedRegex(@"(model|sound|effect|display|printname|texture|icon|anim|addon|bucket|viewmodel|worldmodel|playermodel|responserules|crosshair|rumble|music|autoaim|light|hud|team|price|tier|attachment)", RegexOptions.IgnoreCase)]
    private static partial Regex CosmeticKeyRegex();

    [GeneratedRegex(@"[\\/]|\.(mdl|vmt|vtf|wav|mp3|pcf)$|^#", RegexOptions.IgnoreCase)]
    private static partial Regex CosmeticValueRegex();

    private static readonly HashSet<string> CosmeticBlocks = new(StringComparer.OrdinalIgnoreCase) { "SoundData", "TextureData", "CharacterViewmodelAddon" };

    /// <summary>"key old→new" for every gameplay value that differs from the stock script (missing keys included).</summary>
    public static IReadOnlyList<string> GameplayDifferences(string stockText, string modText)
    {
        var before = Flatten(KeyValuesParser.Parse(stockText, KvParseOptions.GameFile));
        var after = Flatten(KeyValuesParser.Parse(modText, KvParseOptions.GameFile));
        var changes = new List<string>();
        foreach (var key in before.Keys.Union(after.Keys, StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase))
        {
            before.TryGetValue(key, out var a);
            after.TryGetValue(key, out var b);
            if (IsCosmetic(key, a) || IsCosmetic(key, b) || SameValue(a, b))
            {
                continue;
            }

            changes.Add($"{key.Split('/')[^1]} {a ?? "—"}→{b ?? "—"}");
        }

        return changes;
    }

    private static bool IsCosmetic(string key, string? value) =>
        key.Split('/').Any(CosmeticBlocks.Contains) || CosmeticKeyRegex().IsMatch(key.Split('/')[^1]) || (value is not null && CosmeticValueRegex().IsMatch(value));

    private static bool SameValue(string? a, string? b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase)
        || (double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && Math.Abs(x - y) < 1e-6);

    private static Dictionary<string, string> Flatten(KvNode root)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var top = root.Children.FirstOrDefault(c => c.IsBlock) ?? root;
        void Walk(KvNode node, string prefix)
        {
            foreach (var c in node.Children)
            {
                var key = prefix.Length == 0 ? c.Key : $"{prefix}/{c.Key}";
                if (c.IsBlock)
                {
                    Walk(c, key);
                }
                else
                {
                    result.TryAdd(key, c.Value!);
                }
            }
        }

        Walk(top, string.Empty);
        return result;
    }

    /// <summary>The infected and ghost colour corrections are what let infected tell survivors apart; emptying them is an advantage.</summary>
    private static void CheckColorCorrection(List<VpkEntry> paths, List<VersusFinding> findings)
    {
        var broken = paths.FirstOrDefault(e =>
            e.Path.StartsWith("materials/correction/", StringComparison.Ordinal)
            && (Path.GetFileName(e.Path).StartsWith("infected", StringComparison.Ordinal) || Path.GetFileName(e.Path).StartsWith("ghost", StringComparison.Ordinal))
            && e.Path.EndsWith(".raw", StringComparison.Ordinal)
            && e.TotalLength != ColorCorrectionBytes);
        if (broken is not null)
        {
            findings.Add(new(VersusTag.Incompatible,
                $"Anula la corrección de color de infectado/fantasma ({broken.TotalLength} bytes en lugar de {ColorCorrectionBytes}): ventaja visual injusta.",
                broken.Path));
        }
    }

    private static string DescribeContent(AddonContent c)
    {
        var parts = new List<string>();
        if (c.HasFlag(AddonContent.Model))
        {
            parts.Add("modelos");
        }

        if (c.HasFlag(AddonContent.Material))
        {
            parts.Add("texturas");
        }

        if (c.HasFlag(AddonContent.Sound))
        {
            parts.Add("sonidos");
        }

        if (c.HasFlag(AddonContent.Particle))
        {
            parts.Add("partículas");
        }

        if (c.HasFlag(AddonContent.Interface))
        {
            parts.Add("interfaz");
        }

        if (c.HasFlag(AddonContent.Weapon) && !c.HasFlag(AddonContent.Model))
        {
            parts.Add("armas");
        }

        if (c.HasFlag(AddonContent.Map))
        {
            parts.Add("mapas");
        }

        return string.Join(", ", parts);
    }
}
