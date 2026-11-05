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

    /// <summary>Depends on campaign systems (bots, common or special infected spawning, coop-only mode scripts).</summary>
    CampaignOnly,

    /// <summary>Technically cannot work in Versus (for example a replaced official map the server rejects).</summary>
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

    /// <summary>Usable in the package, with a limitation the user should know about (never a blocker).</summary>
    Warning,

    /// <summary>Replaces game sounds with silence.</summary>
    Silence,
}

/// <summary>One reason behind a verdict, with the file that proves it.</summary>
public sealed record VersusFinding(VersusTag Tag, string Reason, string? Evidence = null);

public sealed record VersusAssessment(VersusVerdict Verdict, IReadOnlyList<VersusFinding> Findings)
{
    /// <summary>Format of the cached analysis; bump when the rules change so caches are recomputed.</summary>
    public const int RulesVersion = 2;

    public int Rules { get; init; } = RulesVersion;

    /// <summary>Only compatible and unknown mods may be put into the Versus package.</summary>
    public bool Selectable => Verdict is VersusVerdict.Compatible or VersusVerdict.Unknown;

    public bool Has(VersusTag tag) => Findings.Any(f => f.Tag == tag);

    public string Label => Verdict switch
    {
        VersusVerdict.Compatible when Has(VersusTag.Warning) => "Compatible con advertencias",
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
    /// <summary>The game's own scripts, compared with a mod's; larger than a mod's text cap because they are the game's files.</summary>
    private const int MaxStockTextBytes = 4 * 1024 * 1024;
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
                return e.TotalLength > MaxStockTextBytes ? null : Encoding.UTF8.GetString(a.ReadEntry(e, MaxStockTextBytes));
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
    /// <summary>Only short sounds are checked for silence: a replaced menu or warning sound fits well within it.</summary>
    private const int MaxWavBytes = 512 * 1024;

    /// <summary>Size of a valid Source colour-correction table (32×32×32 RGB).</summary>
    public const long ColorCorrectionBytes = 32 * 32 * 32 * 3;

    public static VersusAssessment Classify(VpkArchive archive, StockGameIndex? stock)
    {
        ArgumentNullException.ThrowIfNull(archive);
        var findings = new List<VersusFinding>();
        var paths = archive.Entries.Where(e => !VpkMerger.IsPerAddonMetadata(e.Path)).ToList();

        CheckVScripts(archive, paths, findings);
        CheckMaps(archive, paths, stock, findings);
        CheckGameplayScripts(archive, paths, stock, findings);
        CheckColorCorrection(paths, findings);
        CheckSilencedSounds(archive, paths, findings);

        if (paths.Any(e => e.Path.StartsWith("cfg/", StringComparison.Ordinal)))
        {
            findings.Add(new(VersusTag.Unknown, "Trae archivos de configuración (cfg/); el juego puede ignorarlos o cambiar tus ajustes.",
                paths.First(e => e.Path.StartsWith("cfg/", StringComparison.Ordinal)).Path));
        }

        // Only real technical limits block a mod: a warning never does, and nothing is judged as fair or unfair.
        var verdict = findings.Any(f => f.Tag == VersusTag.Incompatible) ? VersusVerdict.Incompatible
            : findings.Any(f => f.Tag == VersusTag.CampaignOnly) ? VersusVerdict.CampaignOnly
            : findings.Any(f => f.Tag == VersusTag.Unknown) ? VersusVerdict.Unknown
            : VersusVerdict.Compatible;

        if (verdict == VersusVerdict.Compatible)
        {
            var kinds = DescribeContent(AddonContentExtensions.FromEntries(paths));
            if (kinds.Length == 0 && !findings.Any(f => f.Tag == VersusTag.Warning))
            {
                findings.Add(new(VersusTag.Unknown, "No contiene tipos de archivo que EITOX sepa analizar."));
                verdict = VersusVerdict.Unknown;
            }
            else
            {
                findings.Insert(0, new(VersusTag.Compatible, kinds.Length == 0
                    ? "Se puede incluir en el paquete Versus."
                    : $"Contenido que el juego carga en tu equipo ({kinds}): funciona también en Versus."));
            }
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
            findings.Add(new(VersusTag.Map, "Modifica un mapa oficial del juego.", replaced.Path));
            findings.Add(new(VersusTag.Incompatible,
                "Contiene una versión modificada de un mapa oficial: si tu mapa no es igual al del servidor, el juego no te deja conectarte.", replaced.Path));
            return;
        }

        var modes = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in missions.Where(m => m.TotalLength < VpkArchive.MaxTextBytes))
        {
            var root = KeyValuesParser.Parse(Encoding.UTF8.GetString(archive.ReadEntry(m, VpkArchive.MaxTextBytes)), KvParseOptions.GameFile);
            var mission = root.Children.FirstOrDefault(c => c.IsBlock) ?? root;
            foreach (var mode in mission["modes"]?.Children.Where(c => c.IsBlock) ?? [])
            {
                modes.Add(mode.Key);
            }
        }

        if (modes.Contains("versus"))
        {
            findings.Add(new(VersusTag.Map, "Mapa nuevo con modo Versus.", missions[0].Path));
            findings.Add(new(VersusTag.Warning, "Es un mapa: para jugarlo, el servidor y todos los jugadores deben tenerlo instalado.", missions[0].Path));
        }
        else if (modes.Count > 0)
        {
            findings.Add(new(VersusTag.Map, $"Su archivo de misión solo declara los modos: {string.Join(", ", modes)}.", missions[0].Path));
            findings.Add(new(VersusTag.CampaignOnly, "Es un mapa de campaña: no tiene modo Versus.", missions[0].Path));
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

        foreach (var entry in candidates.Where(e => e.TotalLength < VpkArchive.MaxTextBytes))
        {
            var original = stock.ReadText(entry.Path);
            if (original is null)
            {
                continue; // a script for a weapon the game does not have is never read
            }

            var changes = GameplayDifferences(original, Encoding.UTF8.GetString(archive.ReadEntry(entry, VpkArchive.MaxTextBytes)));
            if (changes.Count > 0)
            {
                findings.Add(new(VersusTag.Gameplay,
                    $"Cambia valores de juego en {Path.GetFileName(entry.Path)}: {string.Join(", ", changes.Take(4))}{(changes.Count > 4 ? "…" : string.Empty)}.",
                    entry.Path));
                findings.Add(new(VersusTag.Warning,
                    "Estos valores los decide quien aloja la partida: en servidores de otros no cambian nada y lo que ves (por ejemplo, la munición) puede no coincidir; si alojas tú, se aplican a todos.",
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

    /// <summary>A replaced infected/ghost colour correction only changes what this player sees: reported, never blocked.</summary>
    private static void CheckColorCorrection(List<VpkEntry> paths, List<VersusFinding> findings)
    {
        var broken = paths.FirstOrDefault(e =>
            e.Path.StartsWith("materials/correction/", StringComparison.Ordinal)
            && (Path.GetFileName(e.Path).StartsWith("infected", StringComparison.Ordinal) || Path.GetFileName(e.Path).StartsWith("ghost", StringComparison.Ordinal))
            && e.Path.EndsWith(".raw", StringComparison.Ordinal)
            && e.TotalLength != ColorCorrectionBytes);
        if (broken is not null)
        {
            findings.Add(new(VersusTag.Warning,
                $"Cambia el filtro de color de la vista de infectado o fantasma ({broken.TotalLength} bytes en lugar de {ColorCorrectionBytes}). Solo cambia lo que ves tú.",
                broken.Path));
        }
    }

    /// <summary>Script file names the game runs only in one mode (scripts/vscripts/&lt;mode&gt;.nut).</summary>
    private static readonly string[] ModeScripts = ["coop", "realism", "survival", "scavenge", "versus", "teamversus", "teamscavenge"];

    [GeneratedRegex(@"director_no_survivor_bots|sb_all_bot_game|\bsb_[a-z_]+|SurvivorBot", RegexOptions.IgnoreCase)]
    private static partial Regex BotControlRegex();

    [GeneratedRegex(@"z_common_limit|director_no_mobs|CommonLimit|MobMaxSize|MobSpawn|z_mob_", RegexOptions.IgnoreCase)]
    private static partial Regex CommonControlRegex();

    [GeneratedRegex(@"director_no_specials|z_(boomer|charger|hunter|jockey|smoker|spitter)_limit|TotalSpecials|MaxSpecials|SpecialRespawnInterval|DominatorLimit|Total(Smokers|Jockeys|Hunters|Chargers|Boomers|Spitters)", RegexOptions.IgnoreCase)]
    private static partial Regex SpecialControlRegex();

    /// <summary>
    /// VScripts only run on the machine that hosts the game. What they do decides the outcome: scripts that drive bots,
    /// common or special infected or a coop-only mode are campaign features; other scripts only act when the player hosts.
    /// </summary>
    private static void CheckVScripts(VpkArchive archive, List<VpkEntry> paths, List<VersusFinding> findings)
    {
        var scripts = paths.Where(e => IsVScript(e.Path)).ToList();
        if (scripts.Count == 0)
        {
            return;
        }

        findings.Add(new(VersusTag.VScript, $"Trae {scripts.Count} VScript: se ejecutan solo en el equipo que aloja la partida.", scripts[0].Path));

        var modes = scripts.Select(e => Path.GetFileNameWithoutExtension(e.Path).ToLowerInvariant())
            .Where(n => ModeScripts.Contains(n) || n.StartsWith("mutation", StringComparison.Ordinal) || n.StartsWith("community", StringComparison.Ordinal))
            .Distinct().ToList();
        var readable = scripts.Where(e => e.Path.EndsWith(".nut", StringComparison.Ordinal) && e.TotalLength < VpkArchive.MaxTextBytes).ToList();
        var campaign = new List<(string What, VpkEntry File)>();
        foreach (var e in readable)
        {
            var text = Encoding.UTF8.GetString(archive.ReadEntry(e, VpkArchive.MaxTextBytes));
            if (BotControlRegex().Match(text) is { Success: true } bot)
            {
                campaign.Add(($"controla los bots ({bot.Value})", e));
            }

            if (CommonControlRegex().Match(text) is { Success: true } common)
            {
                campaign.Add(($"controla los infectados comunes ({common.Value})", e));
            }

            if (SpecialControlRegex().Match(text) is { Success: true } special)
            {
                campaign.Add(($"controla la aparición de infectados especiales, que en Versus son jugadores ({special.Value})", e));
            }
        }

        if (campaign.Count > 0)
        {
            findings.Add(new(VersusTag.CampaignOnly, $"Su script {string.Join("; ", campaign.Select(c => c.What).Distinct())}: es una función de campaña.", campaign[0].File.Path));
        }
        else if (modes.Count > 0 && !modes.Any(m => m.Contains("versus", StringComparison.Ordinal)))
        {
            findings.Add(new(VersusTag.CampaignOnly, $"Su script solo se ejecuta en el modo {string.Join(", ", modes)}, no en Versus.", scripts[0].Path));
        }
        else if (readable.Count == 0)
        {
            findings.Add(new(VersusTag.Unknown, "Su script está cifrado (.nuc): no podemos saber qué hace.", scripts[0].Path));
        }
        else
        {
            findings.Add(new(VersusTag.Warning,
                "Su script no controla bots ni infectados: solo actúa cuando tú alojas la partida; en servidores de otros no hace nada.", readable[0].Path));
        }
    }

    /// <summary>Sounds replaced by real silence (every sample at zero): the player stops hearing those actions.</summary>
    private static void CheckSilencedSounds(VpkArchive archive, List<VpkEntry> paths, List<VersusFinding> findings)
    {
        var silent = paths.Where(e => e.Path.StartsWith("sound/", StringComparison.Ordinal) && e.Path.EndsWith(".wav", StringComparison.Ordinal) && e.TotalLength < MaxWavBytes)
            .Where(e => IsSilentWav(archive.ReadEntry(e, MaxWavBytes)))
            .ToList();
        if (silent.Count > 0)
        {
            findings.Add(new(VersusTag.Silence, $"Silencia {silent.Count} sonido(s) del juego, por ejemplo {Path.GetFileName(silent[0].Path)}.", silent[0].Path));
            findings.Add(new(VersusTag.Warning, "Dejarás de oír esas acciones o avisos durante la partida.", silent[0].Path));
        }
    }

    /// <summary>True for a PCM WAV whose data chunk is empty or all silence.</summary>
    public static bool IsSilentWav(byte[] wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (wav.Length < 12 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE")
        {
            return false;
        }

        var bits = 16;
        var pos = 12;
        while (pos + 8 <= wav.Length)
        {
            var id = Encoding.ASCII.GetString(wav, pos, 4);
            var size = BitConverter.ToInt32(wav, pos + 4);
            var start = pos + 8;
            if (size < 0 || start + size > wav.Length)
            {
                size = wav.Length - start;
            }

            if (id == "fmt " && size >= 16)
            {
                if (BitConverter.ToInt16(wav, start) != 1)
                {
                    return false; // compressed audio: cannot tell
                }

                bits = BitConverter.ToInt16(wav, start + 14);
            }
            else if (id == "data")
            {
                var step = bits == 8 ? 1 : 2;
                for (var i = start; i + step <= start + size; i += step)
                {
                    var amplitude = bits == 8 ? Math.Abs(wav[i] - 128) : Math.Abs((int)BitConverter.ToInt16(wav, i));
                    if (amplitude > (bits == 8 ? 1 : 8))
                    {
                        return false;
                    }
                }

                return true;
            }

            pos = start + size + (size & 1);
        }

        return false;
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
