using System.Net;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Install;

public class GameInfoEditorTests
{
    private const string RealDirty = "\"GameInfo\"\n{\n\tFileSystem\n\t{\n\t\tSearchPaths\n\t\t{\nGame\t\t\tmods\n\t\t\tGame\t\t\t\tpreset-a867a4\n\t\t\tGame\t\t\t\tupdate\n\t\t\tGame\t\t\t\t|gameinfo_path|.\n\t\t\tGame\t\t\t\thl2\n\t\t}\n\t}\n}";

    [Fact]
    public void ClassifiesValveForeignAndOwnedLines()
    {
        var e = GameInfoEditor.Parse(RealDirty);
        Assert.Equal(["mods", "preset-a867a4", "update", "|gameinfo_path|.", "hl2"], e.Entries.Select(x => x.Value));
        Assert.Equal(2, e.Entries.Count(x => x.Owner == SearchPathOwner.Foreign));
        Assert.Equal(3, e.Entries.Count(x => x.Owner == SearchPathOwner.Valve));
    }

    [Fact]
    public void AddThenRemoveRestoresExactBytes()
    {
        var original = FakeSteam.StockGameInfo;
        var e = GameInfoEditor.Parse(original);
        e.AddModLoaderPath("modloader_mount");
        e.AddModLoaderPath("modloader_mount");
        var withLine = e.Serialize();
        Assert.Single(GameInfoEditor.Parse(withLine).Entries, x => x.Owner == SearchPathOwner.ModLoader);
        Assert.Equal("modloader_mount", GameInfoEditor.Parse(withLine).Entries[0].Value);

        var back = GameInfoEditor.Parse(withLine);
        Assert.Equal(1, back.RemoveModLoaderPaths());
        Assert.Equal(original, back.Serialize());
    }

    [Fact]
    public void KeyValuesParserStillReadsTheEditedFile()
    {
        var e = GameInfoEditor.Parse(FakeSteam.StockGameInfo);
        e.AddModLoaderPath("modloader_mount");
        var kv = KeyValuesParser.Parse(e.Serialize(), KvParseOptions.GameFile);
        var sp = kv["GameInfo"]!["FileSystem"]!["SearchPaths"]!;
        Assert.Equal("modloader_mount", sp.Children[0].Value);
        Assert.Equal(7, sp.Children.Count);
    }

    [Fact]
    public void ForeignLineRemovalIsExplicit()
    {
        var e = GameInfoEditor.Parse(RealDirty);
        Assert.Equal(0, e.RemoveModLoaderPaths());
        Assert.True(e.RemoveForeignPath("mods"));
        Assert.False(e.RemoveForeignPath("update"));
        Assert.DoesNotContain(e.Entries, x => x.Value == "mods");
    }

    [Theory]
    [InlineData("../evil")]
    [InlineData("a b")]
    [InlineData("x//y")]
    public void RejectsUnsafeValues(string value) =>
        Assert.Throws<ModLoaderException>(() => GameInfoEditor.Parse(FakeSteam.StockGameInfo).AddModLoaderPath(value));

    [Fact]
    public void PreservesCrLf()
    {
        var e = GameInfoEditor.Parse(FakeSteam.StockGameInfo.Replace("\n", "\r\n", StringComparison.Ordinal));
        e.AddModLoaderPath("m");
        Assert.DoesNotContain("\n\t\t\tGame\t\t\t\tm", e.Serialize().Replace("\r\n", "\r", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void MissingSearchPathsIsInvalid() =>
        Assert.Throws<ModLoaderException>(() => GameInfoEditor.Parse("\"GameInfo\" { }"));
}

public class GameRaceTests
{
    /// <summary>Closed at the first check, open by the time the operation lock is held (the H-10 window).</summary>
    private sealed class StartsDuringOperation : IGameProcessMonitor
    {
        private int _calls;

        public bool IsGameRunning() => _calls++ > 0;
    }

    [Fact]
    public void GameStartedBetweenCheckAndLockIsCaughtBeforeWriting()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "a"));
        var mods = f.Scan();
        var engine = new InstallEngine(f.Game, f.Journal, f.Backups, f.Trash, f.Ownership, new StartsDuringOperation(), f.Log);
        var before = File.ReadAllText(f.Game.GameInfoPath);

        var ex = Assert.Throws<ModLoaderException>(() => engine.ApplyVersusSet(mods, [], mods));
        Assert.Equal(ErrorCode.GameRunning, ex.Code);
        Assert.Equal(before, File.ReadAllText(f.Game.GameInfoPath));
        Assert.False(File.Exists(Path.Combine(engine.MountDir, InstallEngine.PakName)));
        Assert.Empty(f.Journal.FindInterrupted());
    }
}

public sealed class EngineFixture : IDisposable
{
    public EngineFixture()
    {
        var root = FakeSteam.CreateGame(Dir.Combine("lib"));
        Game = new GameInstallation(root, GameSource.Custom, true);
        Paths = new AppDataPaths(Dir.Combine("appdata"));
        Trash = new TrashBin(Paths, Log);
        Backups = new BackupStore(Paths, Log, Trash);
        Journal = new TransactionJournal(Paths, Backups, Trash, Log);
        Ownership = new OwnershipRegistry(Paths);
        Engine = new InstallEngine(Game, Journal, Backups, Trash, Ownership, Monitor, Log);
        File.WriteAllText(Game.AddonListPath, "\"AddonList\"\n{\n}\n");
    }

    public TempDir Dir { get; } = new();
    public GameInstallation Game { get; }
    public AppDataPaths Paths { get; }
    public MemoryOperationLog Log { get; } = new();
    public TrashBin Trash { get; }
    public BackupStore Backups { get; }
    public TransactionJournal Journal { get; }
    public OwnershipRegistry Ownership { get; }
    public FakeMonitor Monitor { get; } = new();
    public InstallEngine Engine { get; }

    public string Source(string name, Action<RawVpkBuilder> build)
    {
        var b = new RawVpkBuilder();
        build(b);
        Directory.CreateDirectory(Dir.Combine("downloads"));
        return b.Build(Dir.Combine("downloads", name));
    }

    public string AddInstalled(string relative, Action<RawVpkBuilder> build)
    {
        var b = new RawVpkBuilder();
        build(b);
        var path = Path.Combine(Game.AddonsDir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return b.Build(path);
    }

    public IReadOnlyList<ModRecord> Scan() => new LibraryScanner(Paths, Log).Scan(Game);

    public void Dispose() => Dir.Dispose();

    public sealed class FakeMonitor : IGameProcessMonitor
    {
        public bool Running { get; set; }

        public bool IsGameRunning() => Running;
    }
}

public class InstallEngineTests
{
    [Fact]
    public void InstallCopiesVerifiesEnablesAndRegistersOwnership()
    {
        using var f = new EngineFixture();
        var src = f.Source("skin.vpk", b => b.AddText("models/survivors/coach.mdl", "skin"));
        var plan = f.Engine.PlanInstall(src, null, []);
        Assert.True(plan.CanApply);

        f.Engine.Install(plan);

        var target = Path.Combine(f.Game.AddonsDir, "skin.vpk");
        Assert.Equal(AtomicFile.Sha256(src), AtomicFile.Sha256(target));
        Assert.True(AddonListFile.Load(f.Game.AddonListPath).Get("skin.vpk"));
        Assert.True(f.Ownership.IsOwnedUnchanged(target));
        Assert.Single(f.Backups.List(), s => s.IsBaseline);
    }

    [Fact]
    public void PlanReportsConflictsWithEnabledMods()
    {
        using var f = new EngineFixture();
        f.AddInstalled("existing.vpk", b => b.AddText("models/survivors/coach.mdl", "old"));
        var src = f.Source("new.vpk", b => b.AddText("models/survivors/coach.mdl", "new"));
        var plan = f.Engine.PlanInstall(src, null, f.Scan());
        var c = Assert.Single(plan.Conflicts);
        Assert.Equal("models/survivors/coach.mdl", c.InternalPath);
        Assert.True(plan.CanApply);
    }

    // #27: a VPK installed before the H-12 names (a device name, or cut at 80 on a dot) is found again by its old name:
    // installing the same file again is "already installed", not a second copy; uninstalling it leaves nothing behind.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VpkInstalledUnderItsOldNameIsNotCopiedTwiceAndUninstallsCleanly(bool longName)
    {
        using var f = new EngineFixture();
        var source = longName ? new string('a', 79) + ".mod de prueba.vpk" : "con.vpk";
        var oldName = longName ? new string('a', 79) + "..vpk" : "con.vpk"; // what ToSafeFileName gave before H-12
        var src = f.Source(source, b => b.AddText("a.txt", "x"));
        var installed = Path.Combine(f.Game.AddonsDir, oldName);
        File.Copy(src, installed);
        f.Ownership.Register(installed, "addon");
        var list = AddonListFile.Load(f.Game.AddonListPath);
        list.Set(oldName, true);
        list.Save(f.Game.AddonListPath);

        var plan = f.Engine.PlanInstall(src, null, []);
        Assert.False(plan.CanApply);
        Assert.True(plan.IdenticalToExisting);

        f.Engine.Uninstall(Assert.Single(f.Scan()), userConfirmed: true);
        Assert.Empty(Directory.EnumerateFiles(f.Game.AddonsDir));
        Assert.False(f.Ownership.IsOwned(installed));
        Assert.Empty(AddonListFile.Load(f.Game.AddonListPath).Entries);
    }

    [Fact]
    public void NeverOverwritesExistingFile()
    {
        using var f = new EngineFixture();
        f.AddInstalled("same.vpk", b => b.AddText("a.txt", "user file"));
        var src = f.Source("same.vpk", b => b.AddText("a.txt", "other"));
        var plan = f.Engine.PlanInstall(src, null, []);
        Assert.False(plan.CanApply);
        Assert.Throws<ModLoaderException>(() => f.Engine.Install(plan));
        Assert.Contains("user file", File.ReadAllText(Path.Combine(f.Game.AddonsDir, "same.vpk")), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsCorruptSource()
    {
        using var f = new EngineFixture();
        var src = f.Source("bad.vpk", b => b.AddText("a.txt", "data"));
        var bytes = File.ReadAllBytes(src);
        bytes[^1] ^= 0xFF;
        File.WriteAllBytes(src, bytes);
        var plan = f.Engine.PlanInstall(src, null, []);
        Assert.False(plan.CanApply);
        Assert.Contains(plan.BlockingReasons(), r => r.Contains("CRC", StringComparison.Ordinal));
    }

    [Fact]
    public void RefusesWhileGameRunning()
    {
        using var f = new EngineFixture();
        var plan = f.Engine.PlanInstall(f.Source("x.vpk", b => b.AddText("a.txt", "x")), null, []);
        f.Monitor.Running = true;
        var ex = Assert.Throws<ModLoaderException>(() => f.Engine.Install(plan));
        Assert.Equal(ErrorCode.GameRunning, ex.Code);
        Assert.False(File.Exists(plan.TargetPath));
    }

    [Fact]
    public void SetEnabledTogglesAddonList()
    {
        using var f = new EngineFixture();
        f.AddInstalled("workshop/123456.vpk", b => b.AddText("a.txt", "x"));
        var mods = f.Scan();
        f.Engine.SetEnabled(mods, true);
        Assert.True(AddonListFile.Load(f.Game.AddonListPath).Get("workshop\\123456.vpk"));
        f.Engine.SetEnabled(mods, false);
        Assert.False(AddonListFile.Load(f.Game.AddonListPath).Get("workshop\\123456.vpk"));
    }

    [Fact]
    public void UninstallRequiresConfirmationRefusesWorkshopAndUsesTrash()
    {
        using var f = new EngineFixture();
        f.AddInstalled("local.vpk", b => b.AddText("a.txt", "x"));
        f.AddInstalled("workshop/999999.vpk", b => b.AddText("b.txt", "y"));
        var mods = f.Scan();
        var local = mods.Single(m => m.Source == ModSource.Local);
        var ws = mods.Single(m => m.Source == ModSource.Workshop);

        Assert.Equal(ErrorCode.Cancelled, Assert.Throws<ModLoaderException>(() => f.Engine.Uninstall(local, false)).Code);
        Assert.Equal(ErrorCode.NotOwned, Assert.Throws<ModLoaderException>(() => f.Engine.Uninstall(ws, true)).Code);

        f.Engine.Uninstall(local, true);
        Assert.False(File.Exists(local.FullPath));
        f.Trash.RestoreItem(Assert.Single(f.Trash.List()));
        Assert.True(File.Exists(local.FullPath));
    }
}

public class MountTests
{
    [Fact]
    public void MountMergesEditsGameInfoAndUnmountRestoresExactly()
    {
        using var f = new EngineFixture();
        var originalGameInfo = File.ReadAllText(f.Game.GameInfoPath);
        f.AddInstalled("a.vpk", b => b.AddText("models/x.mdl", "A").AddText("models/a.mdl", "a"));
        f.AddInstalled("b.vpk", b => b.AddText("models/x.mdl", "B"));
        var mods = f.Scan().OrderBy(m => m.FileName).ToList();

        var result = f.Engine.Mount(mods);

        Assert.Single(result.Merge.Collisions);
        var state = f.Engine.GetMountState();
        Assert.True(state.IsMounted);
        Assert.Equal(["local/a.vpk", "local/b.vpk"], state.ModIds);
        Assert.True(VpkValidator.Validate(result.PakPath, verifyCrc: true).IsValid);
        Assert.Contains(GameInfoEditor.Marker, File.ReadAllText(f.Game.GameInfoPath), StringComparison.Ordinal);

        f.Engine.Unmount();

        Assert.Equal(originalGameInfo, File.ReadAllText(f.Game.GameInfoPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(f.Engine.MountDir)); // the mods folder stays, without EITOX's files
        Assert.False(f.Engine.GetMountState().LinePresent);
    }

    [Fact]
    public void RemountReplacesPackage()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.AddInstalled("b.vpk", b => b.AddText("b.txt", "2"));
        var mods = f.Scan();
        f.Engine.Mount([mods[0]]);
        f.Engine.Mount(mods);
        Assert.Equal(2, VpkArchive.Open(Path.Combine(f.Engine.MountDir, "pak01_dir.vpk")).Entries.Count);
        Assert.Single(GameInfoEditor.Load(f.Game.GameInfoPath).Entries, e => e.Owner == SearchPathOwner.ModLoader);
    }

    [Fact]
    public void AdoptsModsFolderAndLineLeftByAnotherTool()
    {
        using var f = new EngineFixture();
        // State left by the reference loader: unmarked "Game mods" first, its own pak and marker in <root>\mods.
        var gi = File.ReadAllText(f.Game.GameInfoPath).Replace("\t\t\tGame\t\t\t\tupdate", "Game\t\t\tmods\n\t\t\tGame\t\t\t\tupdate", StringComparison.Ordinal);
        File.WriteAllText(f.Game.GameInfoPath, gi);
        Directory.CreateDirectory(f.Engine.MountDir);
        new RawVpkBuilder().AddText("old.txt", "dce").Build(Path.Combine(f.Engine.MountDir, InstallEngine.PakName));
        File.WriteAllText(Path.Combine(f.Engine.MountDir, ".l4d2_mod_loader_managed"), "managed");
        File.WriteAllText(Path.Combine(f.Engine.MountDir, "keep.txt"), "not ours");
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "1"));

        f.Engine.Mount(f.Scan());

        var entries = GameInfoEditor.Load(f.Game.GameInfoPath).Entries;
        Assert.Equal("mods", entries[0].Value);
        Assert.Equal(SearchPathOwner.ModLoader, entries[0].Owner);
        Assert.Single(entries, e => e.Value == "mods");
        Assert.Equal(2, f.Trash.List().Count);
        Assert.Equal(["models/a.mdl"], VpkArchive.Open(Path.Combine(f.Engine.MountDir, InstallEngine.PakName)).Entries.Select(e => e.Path));

        f.Engine.Unmount();

        Assert.DoesNotContain(GameInfoEditor.Load(f.Game.GameInfoPath).Entries, e => e.Value == "mods");
        Assert.True(File.Exists(Path.Combine(f.Engine.MountDir, "keep.txt")));
        Assert.False(File.Exists(Path.Combine(f.Engine.MountDir, InstallEngine.PakName)));
    }

    /// <summary>A mods folder left by another tool, with temporaries of its own that ModLoader must not touch.</summary>
    private static (string Tmp, string Bak) ForeignModsFolderWithTemporaries(EngineFixture f)
    {
        Directory.CreateDirectory(f.Engine.MountDir);
        new RawVpkBuilder().AddText("old.txt", "dce").Build(Path.Combine(f.Engine.MountDir, InstallEngine.PakName));
        File.WriteAllText(Path.Combine(f.Engine.MountDir, ".l4d2_mod_loader_managed"), "managed");
        var tmp = Path.Combine(f.Engine.MountDir, ".cache.tmp");
        var bak = Path.Combine(f.Engine.MountDir, "active_mods.json.bak");
        File.WriteAllText(tmp, "dce tmp");
        File.WriteAllText(bak, "dce bak");
        return (tmp, bak);
    }

    [Fact]
    public void MountLeavesAnotherToolsTemporariesAlone()
    {
        using var f = new EngineFixture();
        var (tmp, bak) = ForeignModsFolderWithTemporaries(f);
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "1"));

        f.Engine.Mount(f.Scan());

        Assert.Equal("dce tmp", File.ReadAllText(tmp));
        Assert.Equal("dce bak", File.ReadAllText(bak));
        Assert.Equal(2, f.Trash.List().Count); // only the other tool's pak and marker
    }

    [Fact]
    public void UnmountWithUnmarkedLineDoesNotTouchForeignFolder()
    {
        using var f = new EngineFixture();
        var (tmp, bak) = ForeignModsFolderWithTemporaries(f);
        var gi = File.ReadAllText(f.Game.GameInfoPath).Replace("\t\t\tGame\t\t\t\tupdate", "Game\t\t\tmods\n\t\t\tGame\t\t\t\tupdate", StringComparison.Ordinal);
        File.WriteAllText(f.Game.GameInfoPath, gi);

        // Regression guard: without a marker neither the folder nor the unmarked line is ours, so Unmount returns early.
        f.Engine.Unmount();

        Assert.Equal("dce tmp", File.ReadAllText(tmp));
        Assert.Equal("dce bak", File.ReadAllText(bak));
        Assert.Empty(f.Trash.List());
    }

    [Fact]
    public void UnmountWithMarkedLineLeavesForeignTemporariesAlone()
    {
        using var f = new EngineFixture();
        var (tmp, bak) = ForeignModsFolderWithTemporaries(f);
        var editor = GameInfoEditor.Load(f.Game.GameInfoPath);
        editor.AddModLoaderPath(InstallEngine.MountFolderName);
        File.WriteAllText(f.Game.GameInfoPath, editor.Serialize());

        f.Engine.Unmount();

        Assert.Equal("dce tmp", File.ReadAllText(tmp));
        Assert.Equal("dce bak", File.ReadAllText(bak));
        Assert.Empty(f.Trash.List());
    }

    [Fact]
    public void FailureDuringMountRollsBackEverything()
    {
        using var f = new EngineFixture();
        var originalGameInfo = File.ReadAllText(f.Game.GameInfoPath);
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        var mods = f.Scan();
        // Make gameinfo.txt unparsable after the merge step so the last step fails.
        File.WriteAllText(f.Game.GameInfoPath, originalGameInfo.Replace("SearchPaths", "Broken", StringComparison.Ordinal));
        var brokenGameInfo = File.ReadAllText(f.Game.GameInfoPath);

        Assert.Throws<ModLoaderException>(() => f.Engine.Mount(mods));

        Assert.False(Directory.Exists(f.Engine.MountDir));
        Assert.Equal(brokenGameInfo, File.ReadAllText(f.Game.GameInfoPath));
        Assert.Empty(f.Journal.FindInterrupted());
    }

    [Fact]
    public void ReportsInconsistentAndForeignState()
    {
        using var f = new EngineFixture();
        var gi = File.ReadAllText(f.Game.GameInfoPath).Replace("\t\t\tGame\t\t\t\tupdate", "Game\t\t\tmods\n\t\t\tGame\t\t\t\tupdate", StringComparison.Ordinal);
        var editor = GameInfoEditor.Parse(gi);
        editor.AddModLoaderPath(InstallEngine.MountFolderName);
        File.WriteAllText(f.Game.GameInfoPath, editor.Serialize());

        var state = f.Engine.GetMountState();
        Assert.True(state.IsInconsistent);
        Assert.Equal("mods", Assert.Single(state.ForeignLines).Value);
    }

    [Fact]
    public void ClassifiesVScriptModsByWhatTheirScriptsDo()
    {
        using var f = new EngineFixture();
        f.AddInstalled("skin.vpk", b => b.AddText("models/survivors/x.mdl", "1"));
        f.AddInstalled("script.vpk", b => b.AddText("scripts/vscripts/director_base_addon.nut", "Convars.SetValue(\"director_no_survivor_bots\", \"1\");"));
        f.AddInstalled("compiled.vpk", b => b.AddText("scripts/vscripts/a.nuc", "x"));
        var mods = f.Scan().ToDictionary(m => m.FileName);

        Assert.True(mods["skin.vpk"].VersusCompatible);
        Assert.False(mods["script.vpk"].VersusCompatible);
        Assert.Equal("Exclusivo de campaña", mods["script.vpk"].VersusLabel);
        Assert.Contains("bots", mods["script.vpk"].VersusBlockReason, StringComparison.Ordinal);
        Assert.True(mods["script.vpk"].Versus!.Has(VersusTag.VScript));
        Assert.Equal(VersusVerdict.Unknown, mods["compiled.vpk"].Versus!.Verdict); // encrypted: cannot tell, not blocked
        Assert.True(mods["compiled.vpk"].VersusCompatible);
    }

    [Fact]
    public void VersusActivationMountsCompatibleAndLeavesVScriptOut()
    {
        using var f = new EngineFixture();
        f.AddInstalled("workshop/111111.vpk", b => b.AddText("models/a.mdl", "a"));
        f.AddInstalled("workshop/222222.vpk", b => b.AddText("sound/b.wav", "b"));
        f.AddInstalled("workshop/333333.vpk", b => b.AddText("scripts/vscripts/c.nut", "Convars.SetValue(\"z_common_limit\", \"0\");"));
        var mods = f.Scan();

        var result = f.Engine.ApplyVersusSet(mods, [], mods);

        Assert.Equal(2, result.Mounted.Count);
        Assert.Equal("workshop/333333.vpk", Assert.Single(result.Excluded).Mod.Id);
        var state = f.Engine.GetMountState();
        Assert.True(state.IsMounted);
        Assert.Equal("mods", GameInfoEditor.Load(f.Game.GameInfoPath).Entries[0].Value);
        var pak = VpkArchive.Open(Path.Combine(f.Game.Root, "mods", InstallEngine.PakName));
        Assert.Equal(["models/a.mdl", "sound/b.wav"], pak.Entries.Select(e => e.Path).Order(StringComparer.Ordinal));
        var list = AddonListFile.Load(f.Game.AddonListPath);
        Assert.Null(list.Get("workshop\\333333.vpk")); // blocked mods are not switched on anywhere
        Assert.NotEqual(true, list.Get("workshop\\111111.vpk")); // served by the pak, not loaded twice
    }

    [Fact]
    public void VersusDeactivationRemergesAndFinallyUnmounts()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "a"));
        f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", "b"));
        var mods = f.Scan();
        f.Engine.SetEnabled(mods, true);
        mods = f.Scan();
        f.Engine.ApplyVersusSet(mods, [], mods);

        var a = mods.Single(m => m.FileName == "a.vpk");
        var b = mods.Single(m => m.FileName == "b.vpk");
        f.Engine.ApplyVersusSet([], [a], f.Scan());
        Assert.Equal(["local/b.vpk"], f.Engine.GetMountState().ModIds);
        Assert.False(AddonListFile.Load(f.Game.AddonListPath).Get("a.vpk")); // deactivated, not handed back to addons

        f.Engine.ApplyVersusSet([], [b], f.Scan());
        Assert.False(f.Engine.GetMountState().LinePresent);
        Assert.Empty(Directory.EnumerateFileSystemEntries(f.Engine.MountDir)); // the mods folder stays, without EITOX's files
        Assert.False(AddonListFile.Load(f.Game.AddonListPath).Get("b.vpk"));
    }

    [Fact]
    public void VersusActivationOfSameSetDoesNotRewritePak()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "a"));
        var mods = f.Scan();
        f.Engine.ApplyVersusSet(mods, [], mods);
        var pak = Path.Combine(f.Engine.MountDir, InstallEngine.PakName);
        var stamp = File.GetLastWriteTimeUtc(pak).AddMinutes(-5);
        File.SetLastWriteTimeUtc(pak, stamp);
        File.SetLastWriteTimeUtc(mods[0].FullPath, stamp.AddMinutes(-1));

        f.Engine.ApplyVersusSet(f.Scan(), [], f.Scan());

        Assert.Equal(stamp, File.GetLastWriteTimeUtc(pak));
    }

    [Fact]
    public void RestoreOriginalsReturnsBaseline()
    {
        using var f = new EngineFixture();
        var gameInfo = File.ReadAllText(f.Game.GameInfoPath);
        var addonList = File.ReadAllText(f.Game.AddonListPath);
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        var mods = f.Scan();
        f.Engine.SetEnabled(mods, true);
        f.Engine.Mount(mods);

        Assert.Throws<ModLoaderException>(() => f.Engine.RestoreOriginals(false));
        f.Engine.RestoreOriginals(true);

        Assert.Equal(gameInfo, File.ReadAllText(f.Game.GameInfoPath));
        Assert.Equal(addonList, File.ReadAllText(f.Game.AddonListPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(f.Engine.MountDir)); // the mods folder stays, without EITOX's files
    }
}

public class WorkshopDownloaderTests
{
    private sealed class BytesHandler(byte[] body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
    }

    private static WorkshopDetails Details(long size, string url = "https://cdn.steamusercontent.com/ugc/1/x") =>
        new(42, "t", null, null, url, size, null, []);

    [Fact]
    public async Task DownloadsAndVerifiesValidVpk()
    {
        using var t = new TempDir();
        var vpk = File.ReadAllBytes(new RawVpkBuilder().AddText("a.txt", "contenido").Build(t.Combine("src.vpk")));
        using var http = new HttpClient(new BytesHandler(vpk));
        var d = new WorkshopDownloader(http, new AppDataPaths(t.Combine("app")), new MemoryOperationLog());
        var path = await d.DownloadAsync(Details(vpk.Length));
        Assert.Equal(vpk, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task RejectsSizeMismatch()
    {
        using var t = new TempDir();
        var vpk = File.ReadAllBytes(new RawVpkBuilder().AddText("a.txt", "x").Build(t.Combine("src.vpk")));
        using var http = new HttpClient(new BytesHandler(vpk));
        var d = new WorkshopDownloader(http, new AppDataPaths(t.Combine("app")), new MemoryOperationLog());
        var ex = await Assert.ThrowsAsync<ModLoaderException>(() => d.DownloadAsync(Details(vpk.Length + 10)));
        Assert.Equal(ErrorCode.IntegrityMismatch, ex.Code);
        Assert.Empty(Directory.GetFiles(Path.Combine(t.Combine("app"), "storage", "downloads")));
    }

    [Fact]
    public async Task RejectsNonVpkPayload()
    {
        using var t = new TempDir();
        var junk = new byte[100];
        using var http = new HttpClient(new BytesHandler(junk));
        var d = new WorkshopDownloader(http, new AppDataPaths(t.Combine("app")), new MemoryOperationLog());
        await Assert.ThrowsAsync<ModLoaderException>(() => d.DownloadAsync(Details(junk.Length)));
    }

    [Fact]
    public async Task RejectsNonHttpsUrl()
    {
        using var t = new TempDir();
        using var http = new HttpClient(new BytesHandler([]));
        var d = new WorkshopDownloader(http, new AppDataPaths(t.Combine("app")), new MemoryOperationLog());
        var ex = await Assert.ThrowsAsync<ModLoaderException>(() => d.DownloadAsync(Details(10, "http://steamworkshop.download/x")));
        Assert.Equal(ErrorCode.Unsupported, ex.Code);
    }
}
