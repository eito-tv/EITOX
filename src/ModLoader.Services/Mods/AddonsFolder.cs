using System.Globalization;
using ModLoader.Core;
using ModLoader.Steam;

namespace ModLoader.Services.Mods;

/// <summary>
/// The folders where Steam and the player leave the mods, seen from outside: whether something changed since the last time, and
/// what is still to come. Cheap enough to ask each time the player comes back to EITOX.
/// </summary>
public static class AddonsFolder
{
    /// <summary>After this, a mod that has not arrived is not «on its way»: its author took it down, or the player left it.</summary>
    private static readonly TimeSpan Recent = TimeSpan.FromDays(14);

    /// <summary>It is another text when a VPK comes, goes or changes. Empty: there are no mods.</summary>
    public static string Mark(GameInstallation game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return string.Join('|', new[] { game.AddonsDir, game.WorkshopDir }.Where(Directory.Exists)
            .SelectMany(d => new DirectoryInfo(d).EnumerateFiles("*.vpk", new EnumerationOptions { IgnoreInaccessible = true }))
            .Select(f => string.Create(CultureInfo.InvariantCulture, $"{f.FullName}:{f.Length}:{f.LastWriteTimeUtc.Ticks}"))
            .Order(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Mods the player has just subscribed to that are not on the disk: Steam notes them at once, but it is the game that downloads
    /// them, the next time it opens. Only the account used last: a computer can have several. Nothing for a copy of the game outside Steam.
    /// </summary>
    public static IReadOnlyList<ulong> Waiting(string? steamRoot, GameInstallation game, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(game);
        return steamRoot is null || !game.IsSteam ? []
            : [.. WorkshopSubscriptions.LoadLatest(steamRoot).Where(s => s.Subscribed is { } at && now - at < Recent)
                .Select(s => s.PublishedFileId).Where(id => !File.Exists(Path.Combine(game.WorkshopDir, string.Create(CultureInfo.InvariantCulture, $"{id}.vpk"))))];
    }
}
