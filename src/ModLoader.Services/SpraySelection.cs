using System.Text.RegularExpressions;
using ModLoader.Config;
using ModLoader.Core;
using ModLoader.Sprays;

namespace ModLoader.Services;

/// <summary>Which spray is the player's: the <c>cl_logofile</c> line in EITOX's block of autoexec.cfg.</summary>
public sealed partial class SpraySelection(GameInstallation game, ConfigManager config)
{
    private const string Section = "spray";

    /// <summary>
    /// Name of the spray the game uses: the last <c>cl_logofile</c> of EITOX's autoexec block (run last), otherwise the one the
    /// game saved in <c>cfg/config.cfg</c>. Only the file name counts. Null when there is none or the files cannot be read.
    /// </summary>
    public string? Current()
    {
        try
        {
            var line = config.LoadAutoexec().GetBlock(Section)?.LastOrDefault(l => LogoFileLine().IsMatch(l));
            if (line is null)
            {
                var saved = Path.Combine(game.CfgDir, "config.cfg");
                line = File.Exists(saved) ? LogoFileLine().Matches(File.ReadAllText(saved)).LastOrDefault()?.Value : null;
            }

            return line is not null && LogoFileLine().Match(line) is { Success: true } m
                ? Path.GetFileNameWithoutExtension(m.Groups[1].Value.Trim().Replace('\\', '/'))
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            return null;
        }
    }

    /// <summary>Makes <paramref name="name"/> the player's spray from the next start of the game.</summary>
    public void Use(string name) => config.ApplyBlock(Section, [SprayInstaller.SelectionLine(name)], "Usar un spray");

    /// <summary>Drops EITOX's choice if it is <paramref name="name"/> (a spray that has just been removed).</summary>
    public void Forget(string name)
    {
        if (config.LoadAutoexec().GetBlock(Section) is { } block && block.Any(l => l.Contains($"/{name}.vtf", StringComparison.OrdinalIgnoreCase)))
        {
            config.RemoveBlock(Section);
        }
    }

    [GeneratedRegex("cl_logofile\\s+\"?([^\"\\r\\n]+?)\"?\\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex LogoFileLine();
}
