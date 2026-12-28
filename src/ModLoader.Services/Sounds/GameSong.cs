using ModLoader.Vpk;

namespace ModLoader.Services.Sounds;

/// <summary>A piece of music of the player's own game: a loose file of the game, or a file inside a mod (<see cref="Entry"/>).</summary>
/// <param name="Name">What to call it in «Suena …».</param>
/// <param name="Number">The campaign of a song of the menu, 1–5.</param>
public sealed record GameSong(string FilePath, string Name, int Number = 0, VpkEntry? Entry = null)
{
    public bool FromMod => Entry is not null;

    /// <summary>The music itself: it stays the same when the package is made again or the title arrives from the Workshop.</summary>
    public string Id => Entry is { } entry ? $"{entry.Crc:x8}-{entry.TotalLength}" : FilePath;
}
