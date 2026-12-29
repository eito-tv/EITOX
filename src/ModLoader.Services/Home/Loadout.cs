using System.Globalization;
using ModLoader.Backgrounds;
using ModLoader.Backup;
using ModLoader.Config.Autoexec;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Modpacks;
using ModLoader.Sprays;

namespace ModLoader.Services;

/// <summary>What the crosshair looks like, for a small drawing of it.</summary>
public sealed record CrosshairLook(byte Red, byte Green, byte Blue, byte Alpha, double Thickness, bool Visible);

/// <summary>Things worth fixing before opening the game. Each one has a page that solves it.</summary>
public enum LoadoutWarning
{
    /// <summary>gameinfo.txt is damaged: the game may not even open.</summary>
    GameDamaged,

    /// <summary>EITOX's own notes are damaged: until they are made again it does not know its package nor lets anything change.</summary>
    NotesDamaged,

    /// <summary>The package is there but gameinfo.txt no longer names it: Steam updated or verified the game. One press puts it right.</summary>
    ModsNotUsed,

    /// <summary>The game looks for a package that is not there, or something took its marks off.</summary>
    PackageBroken,

    /// <summary>Steam put its own menu background back over the player's one.</summary>
    BackgroundReplaced,

    /// <summary>Changing the menu background was cut off halfway.</summary>
    BackgroundInterrupted,
}

/// <summary>
/// What the player takes to the next match, as it is in the game now: the five slots of the home page. Nulls and zeros are
/// empty slots. <see cref="LastChange"/> is the newest safety copy, made just before the last change.
/// </summary>
public sealed record Loadout(
    string? PackageName,
    int ModCount,
    long ModBytes,
    string? SprayName,
    SprayFile? Spray,
    CrosshairLook? Crosshair,
    int Commands,
    string? BackgroundName,
    BackupSet? LastChange,
    IReadOnlyList<LoadoutWarning> Warnings)
{
    public static Loadout Empty { get; } = new(null, 0, 0, null, null, null, 0, null, null, []);
}

/// <summary>Reads the <see cref="Loadout"/> from disk. Nothing is written, and a file that cannot be read leaves its slot empty.</summary>
public static class LoadoutReader
{
    /// <summary>How the sprays that come with the game are called: the player has not made one yet.</summary>
    private const string SprayOfTheGame = "spray_stencil_";

    public static Loadout Read(ModLoaderContext context, IReadOnlyList<ModRecord> mods)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(mods);
        if (context.GameServices is not { } game)
        {
            return Loadout.Empty;
        }

        T? Try<T>(Func<T?> read)
        {
            try
            {
                return read();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
            {
                context.Log.Warn("inicio", $"No se pudo leer una parte del equipo: {ex.Message}");
                return default;
            }
        }

        var warnings = new List<LoadoutWarning>();
        var mount = Try(game.Engine.GetMountState);
        if (mount is null)
        {
            warnings.Add(LoadoutWarning.GameDamaged);
        }

        if (game.Engine.DamagedRecords.Count > 0)
        {
            warnings.Add(LoadoutWarning.NotesDamaged);
        }
        else if (mount is { FolderPresent: true, LinePresent: false })
        {
            warnings.Add(LoadoutWarning.ModsNotUsed);
        }
        else if (mount is not null && (mount.IsInconsistent || mount.MarksLost))
        {
            warnings.Add(LoadoutWarning.PackageBroken);
        }

        var background = Try(game.Backgrounds.GetStatus);
        switch (background?.State)
        {
            case MenuBackgroundState.Replaced:
                warnings.Add(LoadoutWarning.BackgroundReplaced);
                break;
            case MenuBackgroundState.Interrupted:
                warnings.Add(LoadoutWarning.BackgroundInterrupted);
                break;
        }

        var packaged = mods.Where(m => m.Mounted).ToList();
        var sprayName = game.SpraySelection.Current() is { } inUse && !inUse.StartsWith(SprayOfTheGame, StringComparison.OrdinalIgnoreCase) ? inUse : null;
        var spray = sprayName is null ? null : Try(game.Sprays.ListLibrary)?.FirstOrDefault(s => string.Equals(s.Name, sprayName, StringComparison.OrdinalIgnoreCase));
        var autoexec = Try(game.Autoexec.Read);
        return new Loadout(
            packaged.Count == 0 ? null : Try(() => ActivePackage(context, game, mods)),
            packaged.Count,
            packaged.Sum(m => m.SizeBytes),
            sprayName,
            spray,
            autoexec is { Exists: true } ? Crosshair(autoexec) : null,
            autoexec is { Exists: true } ? autoexec.Document.Commands().Count() : 0,
            background?.State == MenuBackgroundState.Applied ? background.SourceName : null,
            Try(context.Backups.List)?.Where(b => !b.IsBaseline).MaxBy(b => b.CreatedAt),
            warnings);
    }

    /// <summary>The first one that «Paquetes» shows in use: same question, same order.</summary>
    private static string? ActivePackage(ModLoaderContext context, GameServices game, IReadOnlyList<ModRecord> mods)
    {
        var mounted = game.Packages.MountedIds();
        return context.Profiles.List().OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
            .FirstOrDefault(p => game.Packages.StatusOf(p, mods, mounted).State == PackageState.Active)?.Name;
    }

    /// <summary>Null while the player keeps the game's own crosshair. The rest are the game's defaults.</summary>
    private static CrosshairLook? Crosshair(AutoexecSnapshot autoexec)
    {
        var values = autoexec.Analysis["crosshair"].Reading.Values;
        if (values.Count == 0)
        {
            return null;
        }

        double Get(string name, double game) =>
            values.TryGetValue(name, out var raw) && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : game;
        byte Channel(string name, double game) => (byte)Math.Clamp(Math.Round(Get(name, game)), 0, 255);
        return new CrosshairLook(Channel("cl_crosshair_red", 138), Channel("cl_crosshair_green", 182), Channel("cl_crosshair_blue", 220),
            Channel("cl_crosshair_alpha", 255), Get("cl_crosshair_thickness", 2), Get("crosshair", 1) != 0);
    }
}
