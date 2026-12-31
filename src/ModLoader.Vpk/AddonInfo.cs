using System.Text;
using System.Text.RegularExpressions;
using ModLoader.Core;

namespace ModLoader.Vpk;

/// <summary>Metadata read from an addon's root addoninfo.txt plus content facts derived from its file list.</summary>
public sealed partial record AddonInfo(
    string? Title,
    string? Version,
    string? Author,
    string? Description,
    string? Url,
    IReadOnlyList<ulong> DeclaredDependencies,
    AddonContent Content,
    string? PreviewEntry)
{
    public static AddonInfo Read(VpkArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        string? title = null, version = null, author = null, description = null, url = null;
        var deps = new List<ulong>();

        if (archive.Find("addoninfo.txt") is { } infoEntry && infoEntry.TotalLength < VpkArchive.MaxTextBytes)
        {
            var text = Encoding.UTF8.GetString(archive.ReadEntry(infoEntry, VpkArchive.MaxTextBytes));
            var root = KeyValuesParser.Parse(text, KvParseOptions.GameFile);
            var node = root.Children.FirstOrDefault(c => c.IsBlock) ?? root;
            title = Clean(node.GetValue("addontitle"));
            version = Clean(node.GetValue("addonversion"));
            author = Clean(node.GetValue("addonauthor"));
            description = Clean(node.GetValue("addondescription"));
            url = Clean(node.GetValue("addonURL0"));
            foreach (var key in DependencyKeys)
            {
                foreach (Match m in DependencyIdRegex().Matches(node.GetValue(key) ?? string.Empty))
                {
                    if (ulong.TryParse(m.Value, out var id) && !deps.Contains(id))
                    {
                        deps.Add(id);
                    }
                }
            }
        }

        var preview = PreviewNames.FirstOrDefault(p => archive.Find(p) is not null);
        return new AddonInfo(title, version, author, description, url, deps, AddonContentExtensions.FromEntries(archive.Entries), preview);
    }

    private static readonly string[] PreviewNames = ["addonimage.jpg", "addonimage.png"];
    private static readonly string[] DependencyKeys = ["addondependencies", "addoncontent_dependencies"];

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"\b\d{6,12}\b")]
    private static partial Regex DependencyIdRegex();
}

/// <summary>What kinds of game content an addon touches, derived only from paths inside the VPK.</summary>
[Flags]
public enum AddonContent
{
    None = 0,
    Map = 1 << 0,
    Campaign = 1 << 1,
    Model = 1 << 2,
    Material = 1 << 3,
    Sound = 1 << 4,
    Script = 1 << 5,
    Particle = 1 << 6,
    Interface = 1 << 7,
    Weapon = 1 << 8,
    Survivor = 1 << 9,
    Infected = 1 << 10,
}

public static class AddonContentExtensions
{
    public static AddonContent FromEntries(IEnumerable<VpkEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var c = AddonContent.None;
        foreach (var path in WeaponLight.WithoutHelpers(entries.Select(e => e.Path)))
        {
            c |= Classify(path);
        }

        return c;
    }

    public static AddonContent Classify(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var c = AddonContent.None;
        if (path.EndsWith(".bsp", StringComparison.Ordinal))
        {
            c |= AddonContent.Map;
        }

        if (path.StartsWith("missions/", StringComparison.Ordinal))
        {
            c |= AddonContent.Campaign;
        }

        if (path.StartsWith("models/", StringComparison.Ordinal))
        {
            c |= AddonContent.Model;
        }

        if (path.StartsWith("materials/", StringComparison.Ordinal) && !path.StartsWith("materials/vgui/", StringComparison.Ordinal))
        {
            c |= AddonContent.Material;
        }

        if (path.StartsWith("sound/", StringComparison.Ordinal))
        {
            c |= AddonContent.Sound;
        }

        if (path.StartsWith("scripts/vscripts/", StringComparison.Ordinal) || path.EndsWith(".nut", StringComparison.Ordinal) || path.EndsWith(".nuc", StringComparison.Ordinal))
        {
            c |= AddonContent.Script;
        }

        if (path.EndsWith(".pcf", StringComparison.Ordinal))
        {
            c |= AddonContent.Particle;
        }

        if (path.StartsWith("resource/", StringComparison.Ordinal) || path.StartsWith("materials/vgui/", StringComparison.Ordinal) || path.StartsWith("scripts/hud", StringComparison.Ordinal))
        {
            c |= AddonContent.Interface;
        }

        if (path.StartsWith("models/weapons/", StringComparison.Ordinal) || path.StartsWith("models/v_models/", StringComparison.Ordinal) || path.StartsWith("models/w_models/", StringComparison.Ordinal) || path.StartsWith("scripts/weapon_", StringComparison.Ordinal))
        {
            c |= AddonContent.Weapon;
        }

        if (path.StartsWith("models/survivors/", StringComparison.Ordinal))
        {
            c |= AddonContent.Survivor;
        }

        if (path.StartsWith("models/infected/", StringComparison.Ordinal))
        {
            c |= AddonContent.Infected;
        }

        return c;
    }
}
