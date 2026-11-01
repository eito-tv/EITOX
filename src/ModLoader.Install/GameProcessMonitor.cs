using System.Diagnostics;

namespace ModLoader.Install;

public interface IGameProcessMonitor
{
    bool IsGameRunning();
}

/// <summary>L4D2 runs as left4dead2.exe (older builds used hl2.exe with -game left4dead2).</summary>
public sealed class GameProcessMonitor : IGameProcessMonitor
{
    public bool IsGameRunning() => Running("left4dead2");

    private static bool Running(string name)
    {
        var procs = Process.GetProcessesByName(name);
        try
        {
            return procs.Length > 0;
        }
        finally
        {
            foreach (var p in procs)
            {
                p.Dispose();
            }
        }
    }
}
