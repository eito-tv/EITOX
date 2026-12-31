using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;

namespace ModLoader.Services;

/// <summary>What «Volver al juego original» left done, and what it could not do, in the words of the player.</summary>
/// <param name="ForSteam">Something only Steam can bring back, looking at the files of the game.</param>
public sealed record FreshStartResult(IReadOnlyList<string> Left, bool ForSteam)
{
    public bool Whole => Left.Count == 0;
}

/// <summary>
/// «Volver al juego original»: takes out of the game everything EITOX puts in it and switches every mod off, for the player whose
/// game broke and does not know why. Nothing is deleted: mods, sprays and designs stay, and each part keeps its own copy.
/// One part that fails does not stop the others.
/// </summary>
public sealed class FreshStart(GameServices game, IOperationLog log)
{
    /// <param name="scan">Reads the mods of the game as they are now.</param>
    public FreshStartResult Run(Func<IReadOnlyList<ModRecord>> scan)
    {
        ArgumentNullException.ThrowIfNull(scan);
        game.Engine.EnsureGameClosed();
        var left = new List<string>();
        var forSteam = false;

        void Part(string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException or InvalidDataException)
            {
                left.Add(name);
                log.Error("restore", $"Volver al juego original: {name}", ex);
            }
        }

        Part("Tus mods", () =>
        {
            game.Engine.RestoreOriginals(userConfirmed: true);
            game.Packages.ClearActive();
        });
        Part("El fondo del menú", () =>
        {
            if (game.Backgrounds.GetStatus().State is MenuBackgroundState.Applied or MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted
                && game.Backgrounds.Restore() is MenuBackgroundRestore.NoBackup)
            {
                left.Add("El fondo del menú");
                forSteam = true;
            }
        });
        Part("Los íconos del menú", game.MenuIcons.RevertAll);
        Part("La música y los sonidos del menú", () =>
        {
            foreach (var part in MenuLookService.Sounds.Append(MenuLookService.Song).Where(p => game.MenuLook.NameOf(p) is not null))
            {
                game.MenuLook.Revert(part);
            }
        });
        Part("La visión de infectado", game.InfectedVision.Restore);
        Part("Los ajustes de «Autoexec»", () =>
        {
            if (game.Autoexec.Backups().FirstOrDefault(b => b.IsOriginal) is { } before)
            {
                game.Autoexec.RestoreBackup(before.Id);
            }
        });

        // Last: the menu is made of addons too, and those are gone by now.
        Part("Apagar tus mods", () => game.Engine.ApplyEnabledSet([], scan(), "Apagar todos los mods"));
        log.Info("restore", left.Count == 0 ? "El juego volvió a ser el original." : $"El juego volvió a ser el original, menos: {string.Join(", ", left)}.");
        return new FreshStartResult(left, forSteam);
    }
}
