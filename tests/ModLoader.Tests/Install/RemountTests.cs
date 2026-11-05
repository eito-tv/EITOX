using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Install;

/// <summary>H-1: a mount that fails anywhere leaves the pak, its marker, addonlist.txt and gameinfo.txt telling the same story.</summary>
public class RemountTests
{
    private sealed record Snapshot(string AddonList, string GameInfo, string? Marker, string? Contents, string? Pak);

    private static string? ReadIfExists(string path) => File.Exists(path) ? File.ReadAllText(path) : null;

    private static Snapshot Take(EngineFixture f)
    {
        var pak = Path.Combine(f.Engine.MountDir, InstallEngine.PakName);
        return new(
            File.ReadAllText(f.Game.AddonListPath),
            File.ReadAllText(f.Game.GameInfoPath),
            ReadIfExists(Path.Combine(f.Engine.MountDir, InstallEngine.MountMarkerName)),
            ReadIfExists(Path.Combine(f.Engine.MountDir, InstallEngine.ContentsFileName)),
            File.Exists(pak) ? AtomicFile.Sha256(pak) : null);
    }

    /// <summary>A mod whose addonlist key cannot be written: makes the "addonlist.txt" step throw.</summary>
    private static ModRecord Broken() => new() { Id = "roto", FileName = null!, FullPath = "roto", Source = ModSource.Local, SizeBytes = 0, ModifiedUtc = DateTime.UtcNow };

    private static (ModRecord A, ModRecord B) TwoMods(EngineFixture f)
    {
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", "B"));
        var mods = f.Scan();
        return (mods.Single(m => m.FileName == "a.vpk"), mods.Single(m => m.FileName == "b.vpk"));
    }

    [Fact]
    public void FailedRemountNeverLeavesTheNewPakUnderTheOldMarker()
    {
        using var f = new EngineFixture();
        var (a, b) = TwoMods(f);
        f.Engine.Mount([a]);
        var before = Take(f);

        Assert.ThrowsAny<Exception>(() => f.Engine.Mount([b], addonListOn: [Broken()])); // fails at «addonlist.txt»

        Assert.Equal([a.Id], f.Engine.GetMountState().ModIds);
        Assert.Equal(before, Take(f));
    }

    [Fact]
    public void RemountFailingAtGameInfoLeavesEverythingAsBefore()
    {
        using var f = new EngineFixture();
        var (a, b) = TwoMods(f);
        f.Engine.Mount([a]);
        File.WriteAllText(f.Game.GameInfoPath, "{ roto"); // the gameinfo.txt step cannot parse it
        var before = Take(f);

        Assert.ThrowsAny<Exception>(() => f.Engine.Mount([b]));

        Assert.Equal(before, Take(f)); // no new pak, no double load: addonlist, gameinfo, marker and pak as they were
    }

    [Fact]
    public void RemountFailingOnTheFinalMoveLeavesThePreviousPackageMounted()
    {
        using var f = new EngineFixture();
        var (a, b) = TwoMods(f);
        f.Engine.Mount([a]);
        var before = Take(f);

        using (new FileStream(Path.Combine(f.Engine.MountDir, InstallEngine.PakName), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<Exception>(() => f.Engine.Mount([b])); // the old pak is open: it cannot be replaced
        }

        Assert.Equal(before, Take(f));
        Assert.True(f.Engine.GetMountState().IsMounted);
        Assert.Equal([a.Id], f.Engine.GetMountState().ModIds);
        Assert.Empty(Directory.EnumerateFiles(f.Engine.MountDir, "*" + ".modloader-building"));
    }

    [Fact]
    public void FailedMountOverAForeignFolderSendsNothingToTheTrash()
    {
        using var f = new EngineFixture();
        var (a, _) = TwoMods(f);
        Directory.CreateDirectory(f.Engine.MountDir);
        File.WriteAllText(Path.Combine(f.Engine.MountDir, InstallEngine.PakName), "paquete de otra herramienta");
        File.WriteAllText(Path.Combine(f.Engine.MountDir, "active_mods.json"), "[]");

        Assert.ThrowsAny<Exception>(() => f.Engine.Mount([a], addonListOn: [Broken()]));

        Assert.Equal("paquete de otra herramienta", File.ReadAllText(Path.Combine(f.Engine.MountDir, InstallEngine.PakName)));
        Assert.True(File.Exists(Path.Combine(f.Engine.MountDir, "active_mods.json")));
        Assert.Empty(f.Trash.List());
    }

    [Fact]
    public void FailedFirstMountLeavesNothingMounted()
    {
        using var f = new EngineFixture();
        var (a, _) = TwoMods(f);
        var before = Take(f);

        Assert.ThrowsAny<Exception>(() => f.Engine.Mount([a], addonListOn: [Broken()]));

        Assert.Equal(before, Take(f));
        Assert.False(f.Engine.GetMountState().IsMounted);
    }
}
