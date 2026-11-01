using System.Diagnostics;
using ModLoader.Core;

namespace ModLoader.Backup;

/// <summary>
/// Exclusive lock shared by every ModLoader process that uses the same data folder (the app, the CLI and
/// desktop-shortcut activations). Backed by a file opened with FileShare.None, so it is not tied to a thread
/// and Windows releases it automatically if the owning process dies.
/// </summary>
public sealed class OperationLock : IDisposable
{
    private FileStream? _stream;

    private OperationLock(FileStream stream) => _stream = stream;

    public static OperationLock Acquire(string lockFile, TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                var stream = new FileStream(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return new OperationLock(stream);
            }
            catch (IOException) when (watch.Elapsed < timeout)
            {
                Thread.Sleep(50);
            }
            catch (IOException ex)
            {
                throw new ModLoaderException(ErrorCode.Conflict,
                    "Otra operación de ModLoader sigue en curso (en esta ventana, en otra o desde un acceso directo). Espera a que termine e inténtalo de nuevo.", ex);
            }
        }
    }

    public void Dispose()
    {
        _stream?.Dispose();
        _stream = null;
    }
}
