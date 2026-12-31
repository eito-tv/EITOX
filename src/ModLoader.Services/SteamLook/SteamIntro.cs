using System.Text;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Steam;

namespace ModLoader.Services.SteamLook;

/// <summary>
/// The video of the beginning when it is Steam who skips it, because the player wrote it in the options of the game. Steam
/// writes that file when it closes, so it can only be changed while it is closed.
/// </summary>
public sealed class SteamIntro(SteamLocator steam, SteamClient client, AppDataPaths paths, IOperationLog log)
{
    /// <summary>One letter, one byte: what is not touched goes back exactly as it was.</summary>
    private static readonly Encoding Raw = Encoding.Latin1;

    public bool IsSkipped => SteamLaunch.SkipsIntro(SteamLaunch.OwnOptions(steam.FindSteamRoot(), GameInstallation.AppId));

    /// <summary>Takes it out of the options of the player and leaves the rest. With Steam open, it closes and opens again.</summary>
    public async Task ShowAgainAsync(CancellationToken cancellationToken = default)
    {
        if (!IsSkipped)
        {
            return;
        }

        if (client.OpenSince is null)
        {
            await Task.Run(Change, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await client.RestartAsync(Change, cancellationToken).ConfigureAwait(false);
        }
    }

    private void Change()
    {
        if (SteamLaunch.OwnFile(steam.FindSteamRoot()) is not { } file || SteamLaunch.WithIntro(File.ReadAllText(file, Raw), GameInstallation.AppId) is not { } changed)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "No se pudo cambiar en Steam. Hazlo tú: en Steam, clic derecho en Left 4 Dead 2 › Propiedades › Opciones de lanzamiento, y borra «-novid».");
        }

        // The last one before each change: enough to put it back by hand.
        var copy = Path.Combine(paths.Storage, "steam-opciones", Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(file)))!, Path.GetFileName(file));
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(file, copy, overwrite: true);
        if (AtomicFile.Sha256(copy) != AtomicFile.Sha256(file))
        {
            throw new ModLoaderException(ErrorCode.Unknown, "No se pudo guardar una copia de las opciones de Steam. No se cambió nada.");
        }

        AtomicFile.WriteAllBytes(file, Raw.GetBytes(changed));
        log.Info("steam", "Las opciones de Left 4 Dead 2 en Steam ya no saltan el video del principio.");
    }
}
