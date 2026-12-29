using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using ModLoader.Core;
using ModLoader.Services;
using ModLoader.Steam;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Everything EITOX opens outside itself (Steam, the browser, the Explorer), in one place. Without Steam or with a broken
/// protocol registration, Windows throws instead of opening anything: here that becomes a readable notice, never a crash.
/// </summary>
public static class ExternalApps
{
    public const string GameUri = "steam://rungameid/550";

    private const int GameId = 550;

    /// <summary>Opens the game through Steam, as the player has it there; without the video of the beginning if they asked for that.</summary>
    public static void LaunchGame(ModLoaderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        const string failure = "No se pudo pedir a Steam que inicie Left 4 Dead 2. Comprueba que Steam esté instalado y abierto.";
        if (context.Settings.SkipIntro && context.Steam.FindSteamRoot() is { } root && Path.Combine(root, "steam.exe") is var steam && File.Exists(steam)
            && SteamLaunch.OwnOptions(root, GameId) is var own && !SteamLaunch.SkipsIntro(own))
        {
            Open(steam, failure, SteamLaunch.WithoutIntro(GameId, own));
        }
        else
        {
            Open(GameUri, failure);
        }
    }

    /// <summary>The player has already told Steam itself to skip the video: it is skipped whatever EITOX says.</summary>
    public static bool SteamSkipsIntro(ModLoaderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return SteamLaunch.SkipsIntro(SteamLaunch.OwnOptions(context.Steam.FindSteamRoot(), GameId));
    }

    /// <summary>Steam compares the game with its own copy and downloads again what is missing or broken.</summary>
    public static void VerifyGame() =>
        Open("steam://validate/550", "No se pudo pedir a Steam que revise Left 4 Dead 2. Comprueba que Steam esté instalado y abierto.");

    public static void OpenWorkshopPage(ulong id) =>
        Open($"steam://url/CommunityFilePage/{id}", "No se pudo abrir la página del Workshop en Steam. Comprueba que Steam esté instalado.");

    /// <summary>The mods of the game in the Steam program, where the player already has their session.</summary>
    public static void OpenWorkshop() =>
        Open($"steam://url/SteamWorkshopPage/{GameId}", "No se pudo abrir el Workshop en Steam. Comprueba que Steam esté instalado.");

    public static void OpenUrl(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        Open(url.AbsoluteUri, "No se pudo abrir el navegador.");
    }

    public static void OpenFolder(string directory) => Explorer($"\"{directory}\"", directory);

    public static void ShowInExplorer(string file) => Explorer($"/select,\"{file}\"", file);

    private static void Open(string target, string failure, string arguments = "")
    {
        try
        {
            Process.Start(new ProcessStartInfo(target, arguments) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException or PlatformNotSupportedException)
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"{failure} ({ex.Message})", ex);
        }
    }

    private static void Explorer(string arguments, string path)
    {
        try
        {
            Process.Start("explorer.exe", arguments)?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException or PlatformNotSupportedException)
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"No se pudo abrir el Explorador en «{path}». ({ex.Message})", ex);
        }
    }
}
