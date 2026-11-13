using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using ModLoader.Core;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Everything EITOX opens outside itself (Steam, the browser, the Explorer), in one place. Without Steam or with a broken
/// protocol registration, Windows throws instead of opening anything: here that becomes a readable notice, never a crash.
/// </summary>
public static class ExternalApps
{
    public const string GameUri = "steam://rungameid/550";

    public static void LaunchGame() =>
        Open(GameUri, "No se pudo pedir a Steam que inicie Left 4 Dead 2. Comprueba que Steam esté instalado y abierto.");

    public static void OpenWorkshopPage(ulong id) =>
        Open($"steam://url/CommunityFilePage/{id}", "No se pudo abrir la página del Workshop en Steam. Comprueba que Steam esté instalado.");

    public static void OpenUrl(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        Open(url.AbsoluteUri, "No se pudo abrir el navegador.");
    }

    public static void OpenFolder(string directory) => Explorer($"\"{directory}\"", directory);

    public static void ShowInExplorer(string file) => Explorer($"/select,\"{file}\"", file);

    private static void Open(string target, string failure)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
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
