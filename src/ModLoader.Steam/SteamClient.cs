using System.ComponentModel;
using System.Diagnostics;
using ModLoader.Core;

namespace ModLoader.Steam;

/// <summary>The Steam program itself: whether it is open and closing and opening it again when the player asks.</summary>
public sealed class SteamClient(SteamLocator locator)
{
    private const string ProcessName = "steam";

    public TimeSpan CloseTimeout { get; init; } = TimeSpan.FromSeconds(60);

    public string? Program => locator.FindSteamRoot() is { } root && Path.Combine(root, "steam.exe") is var exe && File.Exists(exe) ? exe : null;

    /// <summary>Since when it is open; null when it is closed.</summary>
    public DateTimeOffset? OpenSince
    {
        get
        {
            using var steam = Find();
            try
            {
                return steam?.StartTime;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                return steam is null || HasEnded(steam) ? null : DateTimeOffset.MinValue;
            }
        }
    }

    /// <summary>Asks Steam to close as its own menu does, waits until it has and opens it again. It is never forced: it could be saving something.</summary>
    /// <param name="whileClosed">What can only be done with Steam closed. Steam opens again even when it fails.</param>
    public async Task RestartAsync(Action? whileClosed = null, CancellationToken cancellationToken = default)
    {
        var exe = Program ?? throw new ModLoaderException(ErrorCode.NotFound, "No encontramos Steam en tu PC.");
        using (var steam = Find())
        {
            if (steam is not null)
            {
                Start(exe, "-shutdown");
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                limit.CancelAfter(CloseTimeout);
                try
                {
                    await steam.WaitForExitAsync(limit.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new ModLoaderException(ErrorCode.Unknown, "Steam no se cerró: puede tener algo abierto. Ciérralo tú desde su menú («Steam › Salir») y vuelve a abrirlo.");
                }
            }
        }

        try
        {
            whileClosed?.Invoke();
        }
        finally
        {
            Start(exe, string.Empty);
        }
    }

    /// <summary>The one of the found folder: another program could have the same name.</summary>
    private Process? Find()
    {
        if (Program is not { } exe)
        {
            return null;
        }

        Process? found = null;
        foreach (var process in Process.GetProcessesByName(ProcessName))
        {
            if (found is null && IsIt(process, exe))
            {
                found = process;
            }
            else
            {
                process.Dispose();
            }
        }

        return found;
    }

    private static bool IsIt(Process process, string exe)
    {
        try
        {
            return process.MainModule?.FileName is { } file && string.Equals(Path.GetFullPath(file), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return !HasEnded(process); // Windows does not let it be seen (Steam as administrator): with that name, it is Steam
        }
    }

    private static bool HasEnded(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    private static void Start(string exe, string arguments)
    {
        try
        {
            Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"No se pudo abrir Steam. ({ex.Message})", ex);
        }
    }
}
