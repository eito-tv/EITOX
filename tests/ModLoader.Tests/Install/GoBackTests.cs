using ModLoader.Backup;
using ModLoader.Library;
using ModLoader.Vpk;

namespace ModLoader.Tests.Install;

/// <summary>
/// «Volver aquí»: the copies keep the files of the game, not the package, that is made from the mods. Going back has to leave both
/// saying the same, or the game looks for mods that are not there.
/// </summary>
public sealed class GoBackTests : IDisposable
{
    private readonly EngineFixture _f = new();
    private readonly IReadOnlyList<ModRecord> _mods;

    public GoBackTests()
    {
        foreach (var name in new[] { "a", "b" })
        {
            _f.AddInstalled($"{name}.vpk", b => b.AddText($"scripts/{name}.txt", name));
        }

        _mods = _f.Scan();
        _f.Engine.SetEnabled(_mods, true);
    }

    public void Dispose() => _f.Dispose();

    [Fact]
    public void GoingBackToWhenThereWereModsPutsThemAgain()
    {
        var loose = File.ReadAllText(_f.Game.AddonListPath);
        _f.Engine.Mount(_mods);
        _f.Engine.Unmount();

        Assert.True(_f.Engine.RestoreBackup(Before("Quitar"), userConfirmed: true, _mods));

        Assert.Equal(["scripts/a.txt", "scripts/b.txt"], InTheGame());
        Assert.Equal(_mods.Select(m => m.Id), _f.Engine.GetMountState().ModIds);

        // And taking them out gives each one back the loading it had at the beginning.
        _f.Engine.Unmount();
        Assert.Equal(loose, File.ReadAllText(_f.Game.AddonListPath));
    }

    [Fact]
    public void GoingBackToAnotherPackageBringsItsModsAndNotOnlyItsName()
    {
        _f.Engine.Mount([_mods[0]]);
        _f.Engine.Mount([_mods[1]]);

        Assert.True(_f.Engine.RestoreBackup(Before("Poner"), userConfirmed: true, _mods));

        Assert.Equal(["scripts/a.txt"], InTheGame());
        Assert.Equal([_mods[0].Id], _f.Engine.GetMountState().ModIds);
    }

    [Fact]
    public void GoingBackToBeforeTheFirstModsLeavesNone()
    {
        var untouched = File.ReadAllText(_f.Game.GameInfoPath);
        var loose = File.ReadAllText(_f.Game.AddonListPath);
        _f.Engine.Mount(_mods);

        Assert.True(_f.Engine.RestoreBackup(Before("Poner"), userConfirmed: true, _mods));

        Assert.Empty(InTheGame());
        Assert.Equal(untouched, File.ReadAllText(_f.Game.GameInfoPath));
        Assert.Equal(loose, File.ReadAllText(_f.Game.AddonListPath));
        Assert.False(_f.Engine.GetMountState().IsInconsistent);
    }

    [Fact]
    public void ItAlsoWorksWithTheFileOfTheGameDamaged()
    {
        _f.Engine.Mount(_mods);
        _f.Engine.Unmount();
        File.WriteAllText(_f.Game.GameInfoPath, string.Empty);

        Assert.True(_f.Engine.RestoreBackup(Before("Quitar"), userConfirmed: true, _mods));

        Assert.Equal(["scripts/a.txt", "scripts/b.txt"], InTheGame());
        Assert.True(_f.Engine.GetMountState().IsMounted);
    }

    [Fact]
    public void AModThatIsGoneStaysOutAndItIsSaid()
    {
        _f.Engine.Mount(_mods);
        _f.Engine.Unmount();

        Assert.False(_f.Engine.RestoreBackup(Before("Quitar"), userConfirmed: true, [_mods[1]]));

        Assert.Equal(["scripts/b.txt"], InTheGame());
        Assert.False(_f.Engine.GetMountState().IsInconsistent);
    }

    [Fact]
    public void ACopyOfAnOlderEitoxLeavesTheGameWholeWithoutMods()
    {
        _f.Engine.Mount(_mods);
        _f.Engine.Unmount();

        Assert.False(_f.Engine.RestoreBackup(Before("Quitar") with { Package = null }, userConfirmed: true, _mods));

        Assert.Empty(InTheGame());
        Assert.False(_f.Engine.GetMountState().IsInconsistent);
        Assert.False(_f.Engine.GetMountState().LinePresent);
    }

    private BackupSet Before(string change) => _f.Backups.List().First(s => s.Change.StartsWith(change, StringComparison.Ordinal));

    private IEnumerable<string> InTheGame() => Path.Combine(_f.Engine.MountDir, ModLoader.Install.InstallEngine.PakName) is var pak && File.Exists(pak)
        ? VpkArchive.Open(pak).Entries.Select(e => e.Path).Order(StringComparer.Ordinal) : [];
}
