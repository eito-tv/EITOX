using System.IO.Compression;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Modpacks;
using ModLoader.Services;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Install;

public class LocalResourceClassifierTests
{
    [Fact]
    public void LoadingScreensFromARealModAreLocal()
    {
        // File list of «Scenic Loading Screens» (Workshop 1183980067) in the user's library.
        var r = LocalResourceClassifier.Classify(["materials/vgui/loadingscreen_the_sacrifice.vtf", "materials/vgui/loadingscreen_the_sacrifice_widescreen.vmt", "addoninfo.txt"]);
        Assert.True(r.Eligible);
        Assert.Equal([LocalResourceKind.LoadingScreen], r.Kinds);
    }

    [Fact]
    public void MenuMusicIsOnlyTheFilesTheEngineNames()
    {
        // engine.dll asks for music/l4d2/l4d2_c%d_pc.mp3; tank music plays during a match.
        Assert.True(LocalResourceClassifier.Classify(["sound/music/l4d2/l4d2_c1_pc.mp3", "sound/music/l4d2/l4d2_c5_pc.mp3"]).Eligible);
        var tank = LocalResourceClassifier.Classify(["sound/music/tank/tank.wav", "addoninfo.txt"]);
        Assert.False(tank.Eligible);
        Assert.Equal("sound/music/tank/tank.wav", tank.Blocker);
    }

    [Fact]
    public void MenuSoundsAreLocalButInGameUiSoundsAreNot()
    {
        var menu = LocalResourceClassifier.Classify(["sound/ui/menu_accept.wav", "sound/ui/menu_back.wav", "sound/ui/buttonclick.wav", "addonimage.jpg"]);
        Assert.True(menu.Eligible);
        Assert.Equal([LocalResourceKind.MenuSound], menu.Kinds);

        // «Ghost Spawn Sound» replaces a sound the game plays during a match.
        Assert.False(LocalResourceClassifier.Classify(["sound/ui/pickup_scifi37.wav"], _ => true).Eligible);
    }

    [Fact]
    public void ANewUnplayedUiSoundDoesNotKeepAMenuModOut()
    {
        string[] files = ["sound/ui/menu_focus.wav", "sound/ui/unused.wav"];
        Assert.True(LocalResourceClassifier.Classify(files, p => p != "sound/ui/unused.wav").Eligible);
        Assert.False(LocalResourceClassifier.Classify(files).Eligible); // without knowing the game files, strict
    }

    [Fact]
    public void AnythingElseKeepsTheModOut()
    {
        var mixed = LocalResourceClassifier.Classify(["materials/vgui/loadingscreen_c1.vtf", "models/survivors/coach.mdl"]);
        Assert.False(mixed.Eligible);
        Assert.Equal("models/survivors/coach.mdl", mixed.Blocker);
        Assert.False(LocalResourceClassifier.Classify(["materials/vgui/hud/scope_sniper_ul.vmt"]).Eligible);
        Assert.False(LocalResourceClassifier.Classify(["resource/ui/hudlayout.res"]).Eligible);
        Assert.False(LocalResourceClassifier.Classify(["addoninfo.txt"]).Eligible);
    }

    [Fact]
    public void TheLoadingBarWorksLooseAndThePictureOfWhenTheGameOpensDoesNot()
    {
        var bar = LocalResourceClassifier.Classify(["materials/vgui/loadingbar_bg.vtf"]);
        Assert.True(bar.Eligible);
        Assert.Equal([LocalResourceKind.LoadingBar], bar.Kinds);

        var opening = LocalResourceClassifier.Classify(["materials/vgui/loadingbar_bg.vtf", "materials/console/background01_widescreen.vtf"]);
        Assert.False(opening.Eligible);
        Assert.Equal("materials/console/background01_widescreen.vtf", opening.Blocker);
    }
}

public class LocalInstallTests
{
    private static IReadOnlyList<ModRecord> Library(EngineFixture f) => InstallEngine.LinkLocalCopies(f.Scan(), f.Ownership.LocalCopies);

    [Fact]
    public void ScannerFlagsMenuModsAsInstallableLocally()
    {
        using var f = new EngineFixture();
        f.AddInstalled("workshop/1183980067.vpk", b => b.AddText("materials/vgui/loadingscreen_c1.vtf", "img"));
        f.AddInstalled("skin.vpk", b => b.AddText("models/survivors/coach.mdl", "x"));
        var mods = f.Scan();
        Assert.True(mods.Single(m => m.WorkshopId == 1183980067).CanInstallLocally);
        Assert.False(mods.Single(m => m.FileName == "skin.vpk").CanInstallLocally);
    }

    [Fact]
    public void WorkshopModIsCopiedVerifiedAndBlockedFromPackagesThenRemoved()
    {
        using var f = new EngineFixture();
        var src = f.AddInstalled("workshop/1183980067.vpk", b => b.AddText("materials/vgui/loadingscreen_c1.vtf", "img"));
        File.WriteAllText(Path.ChangeExtension(src, ".jpg"), "preview");
        File.WriteAllText(f.Game.AddonListPath, "\"AddonList\"\n{\n\t\"workshop\\1183980067.vpk\"\t\t\"1\"\n}\n");
        var mod = Library(f).Single();

        var local = f.Engine.InstallAsLocal(mod, Library(f));

        Assert.Equal(Path.Combine(f.Game.AddonsDir, "1183980067.vpk"), local);
        Assert.Equal(AtomicFile.Sha256(src), AtomicFile.Sha256(local));
        Assert.True(File.Exists(Path.ChangeExtension(local, ".jpg")));
        Assert.True(File.Exists(src)); // the Workshop file and subscription are left alone
        var list = AddonListFile.Load(f.Game.AddonListPath);
        Assert.True(list.Get("1183980067.vpk"));
        Assert.False(list.Get("workshop\\1183980067.vpk"));

        var library = Library(f);
        Assert.All(library, m => Assert.True(m.InstalledAsLocal));
        Assert.All(library, m => Assert.False(m.VersusCompatible));
        Assert.Empty(PackageGuide.DescribeDuplicates(library, ConflictDetector.FindDuplicates(library)));
        var plan = f.Engine.PlanVersus(library, [], library);
        Assert.Empty(plan.Included);
        Assert.Equal(2, plan.Excluded.Count);

        // A second install of the same mod is refused, from either side.
        Assert.Throws<ModLoaderException>(() => f.Engine.InstallAsLocal(library.Single(m => m.Source == ModSource.Workshop), library));

        f.Engine.RemoveLocalInstall(library.Single(m => m.Source == ModSource.Local));
        Assert.False(File.Exists(local));
        Assert.Contains(f.Trash.List(), t => t.OriginalPath.EndsWith("1183980067.vpk", StringComparison.OrdinalIgnoreCase));
        list = AddonListFile.Load(f.Game.AddonListPath);
        Assert.Null(list.Get("1183980067.vpk"));
        Assert.True(list.Get("workshop\\1183980067.vpk")); // back to how it was
        Assert.Empty(f.Ownership.LocalCopies);
        Assert.True(Library(f).Single().VersusCompatible);
    }

    [Fact]
    public void RefusesModsThatAreNotMenuResourcesPackagedOrAlreadyPresent()
    {
        using var f = new EngineFixture();
        f.AddInstalled("workshop/222222.vpk", b => b.AddText("models/survivors/coach.mdl", "x"));
        var menu = f.AddInstalled("workshop/333333.vpk", b => b.AddText("sound/ui/menu_accept.wav", "a"));
        var mods = Library(f);
        var ex = Assert.Throws<ModLoaderException>(() => f.Engine.InstallAsLocal(mods.Single(m => m.WorkshopId == 222222), mods));
        Assert.Contains("models/survivors/coach.mdl", ex.Message, StringComparison.Ordinal);

        var mounted = mods.Single(m => m.WorkshopId == 333333) with { Mounted = true };
        Assert.Equal(ErrorCode.Conflict, Assert.Throws<ModLoaderException>(() => f.Engine.InstallAsLocal(mounted, mods)).Code);

        // A different file with the same name already in addons/ is never overwritten.
        File.WriteAllText(Path.Combine(f.Game.AddonsDir, "333333.vpk"), "otro");
        Assert.Equal(ErrorCode.Conflict, Assert.Throws<ModLoaderException>(() => f.Engine.InstallAsLocal(mods.Single(m => m.WorkshopId == 333333), mods)).Code);
        Assert.Equal("otro", File.ReadAllText(Path.Combine(f.Game.AddonsDir, "333333.vpk")));
        Assert.Empty(f.Ownership.LocalCopies);
    }

    [Fact]
    public void LocalMenuModIsSwitchedOnAndOffInPlace()
    {
        using var f = new EngineFixture();
        f.AddInstalled("menu.vpk", b => b.AddText("sound/music/l4d2/l4d2_c2_pc.mp3", "m"));
        var mod = Library(f).Single();
        Assert.True(mod.VersusCompatible);

        f.Engine.InstallAsLocal(mod, Library(f));
        var installed = Library(f).Single();
        Assert.True(installed.InstalledAsLocal);
        Assert.False(installed.VersusCompatible);
        Assert.Equal(CompatStatus.InstalledLocal, ModPresentation.Status(installed, false));

        f.Engine.RemoveLocalInstall(installed);
        Assert.False(AddonListFile.Load(f.Game.AddonListPath).Get("menu.vpk"));
        Assert.True(File.Exists(installed.FullPath));
        Assert.True(Library(f).Single().VersusCompatible);
    }

    [Fact]
    public void NothingIsWrittenWhileTheGameRuns()
    {
        using var f = new EngineFixture();
        f.AddInstalled("workshop/444444.vpk", b => b.AddText("materials/vgui/loadingscreen_c1.vtf", "img"));
        var mods = Library(f);
        f.Monitor.Running = true;
        Assert.Equal(ErrorCode.GameRunning, Assert.Throws<ModLoaderException>(() => f.Engine.InstallAsLocal(mods.Single(), mods)).Code);
        Assert.False(File.Exists(Path.Combine(f.Game.AddonsDir, "444444.vpk")));
    }
}

public class ConflictPriorityTests
{
    [Fact]
    public void ReorderingTheConflictingModsKeepsEveryOtherModInPlace()
    {
        // Package a,b,c,d,e; only b and d conflict. The user drags d above b.
        Assert.Equal(["a", "d", "c", "b", "e"], VersusPlanner.MergePriority(["a", "b", "c", "d", "e"], ["d", "b"]));
        Assert.Equal(["a", "b", "c"], VersusPlanner.MergePriority(["a", "b", "c"], []));
    }

    [Fact]
    public void MergedOrderDecidesTheWinnerInTheRealPackage()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/survivors/coach.mdl", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("materials/x.vmt", "B"));
        f.AddInstalled("c.vpk", b => b.AddText("models/survivors/coach.mdl", "C"));
        var mods = f.Scan().OrderBy(m => m.FileName).ToList();
        var plan = f.Engine.PlanVersus(mods, [], mods);
        Assert.Equal("local/a.vpk", plan.Conflicts.Single().Winner.Id);

        var priority = VersusPlanner.MergePriority([.. plan.Included.Select(m => m.Id)], ["local/c.vpk", "local/a.vpk"]);
        var chosen = f.Engine.PlanVersus(mods, [], mods, priority);
        Assert.Equal(["local/c.vpk", "local/b.vpk", "local/a.vpk"], chosen.Included.Select(m => m.Id));
        Assert.Equal("local/c.vpk", chosen.Conflicts.Single().Winner.Id);
    }
}

public class ModPackageTests
{
    private static ModPackageService Service(EngineFixture f, ProfileStore store) => new(store, f.Engine, f.Paths, f.Log);

    [Fact]
    public void DamagedActiveRecordMeansNoActivePackageAndIsKeptAside()
    {
        using var f = new EngineFixture();
        var store = new ProfileStore(f.Paths);
        var profile = new Profile { Name = "Roto", Mode = LoadMode.SearchPath };
        store.Create(profile);
        File.WriteAllText(Path.Combine(f.Paths.Config, "active-package.json"), "{ esto no es json");

        var service = Service(f, store);
        var status = service.StatusOf(profile, [], ["workshop/1.vpk"]);
        service.StatusOf(profile, [], ["workshop/1.vpk"]);

        Assert.NotEqual(PackageState.Active, status.State);
        Assert.Single(Directory.GetFiles(f.Paths.Config, "active-package.json.corrupt-*"));
        Assert.Single(f.Log.Entries, e => e.Operation == "package" && e.Level == ModLoader.Logging.LogLevel.Warning);
    }

    [Fact]
    public void CreateAndRenameNeverOverwriteAnotherPackage()
    {
        using var t = new TempDir();
        var store = new ProfileStore(new AppDataPaths(t.Path));
        store.Create(new Profile { Name = "Competitivo", Description = "uno" });
        store.Create(new Profile { Name = "Casual" });
        Assert.Equal(ErrorCode.Conflict, Assert.Throws<ModLoaderException>(() => store.Create(new Profile { Name = "Competitivo" })).Code);
        Assert.Equal(ErrorCode.Conflict, Assert.Throws<ModLoaderException>(() => store.Rename("Casual", "Competitivo")).Code);
        Assert.Equal("uno", store.Find("Competitivo")!.Description);

        var renamed = store.Rename("Casual", "Torneo");
        Assert.NotNull(renamed.UpdatedAt);
        Assert.False(store.Exists("Casual"));
        Assert.Equal(["Competitivo", "Torneo"], store.List().Select(p => p.Name));
        store.Rename("Torneo", "TORNEO"); // same file, other spelling
        Assert.Equal("TORNEO", Assert.Single(store.List(), p => p.Name.StartsWith('T')).Name);
    }

    [Fact]
    public void CoverIsCopiedReplacedAndDeletedWithThePackage()
    {
        using var t = new TempDir();
        var store = new ProfileStore(new AppDataPaths(t.Combine("data")));
        var p = new Profile { Name = "Con portada" };
        store.Create(p);
        store.SetCover(p, t.WriteFile("a.png", "png-a"));
        var first = store.CoverPath(store.Find(p.Name)!)!;
        Assert.Equal("png-a", File.ReadAllText(first));

        store.SetCover(p, t.WriteFile("b.jpg", "jpg-b"));
        var second = store.CoverPath(store.Find(p.Name)!)!;
        Assert.False(File.Exists(first));
        Assert.EndsWith(".jpg", second, StringComparison.Ordinal);
        Assert.Throws<ModLoaderException>(() => store.SetCover(p, t.WriteFile("c.gif", "x")));

        store.Delete(p.Name, userConfirmed: true);
        Assert.False(File.Exists(second));
    }

    [Fact]
    public void GeneratedPackagesAreSavedOnceAndNeverOverwritten()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", "B"));
        var mods = f.Scan().OrderBy(m => m.FileName).ToList();
        var store = new ProfileStore(f.Paths);
        var service = Service(f, store);
        var when = new DateTimeOffset(2026, 11, 1, 14, 32, 0, TimeSpan.Zero);

        var (first, created) = service.RecordGenerated(mods, mods, when);
        Assert.True(created);
        Assert.StartsWith("Paquete Versus", first.Name, StringComparison.Ordinal);
        Assert.Equal(LoadMode.SearchPath, first.Mode);

        var (again, createdAgain) = service.RecordGenerated(mods, mods, when);
        Assert.False(createdAgain);
        Assert.Equal(first.Name, again.Name);

        var (other, createdOther) = service.RecordGenerated([mods[0]], mods, when);
        Assert.True(createdOther);
        Assert.NotEqual(first.Name, other.Name);
        Assert.Equal(2, store.Find(first.Name)!.Mods.Count);
        Assert.Equal(2, store.List().Count);
    }

    [Fact]
    public void ActivatingSwitchesBetweenPackagesAndDeactivatingRestores()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", "B"));
        f.AddInstalled("c.vpk", b => b.AddText("models/c.mdl", "C"));
        File.WriteAllText(f.Game.AddonListPath, "\"AddonList\"\n{\n\t\"c.vpk\"\t\t\"1\"\n}\n");
        var mods = f.Scan().OrderBy(m => m.FileName).ToList();
        var store = new ProfileStore(f.Paths);
        var service = Service(f, store);
        var one = new Profile { Name = "Uno", Mode = LoadMode.SearchPath, Mods = [ModRef.From(mods[1]), ModRef.From(mods[0])] };
        var two = new Profile { Name = "Dos", Mode = LoadMode.SearchPath, Mods = [ModRef.From(mods[2])] };
        store.Create(one);
        store.Create(two);

        service.Activate(one, service.PlanActivation(one, mods));
        Assert.Equal(["local/b.vpk", "local/a.vpk"], service.MountedIds()); // the package's own order
        Assert.Equal(PackageState.Active, service.StatusOf(one, mods, service.MountedIds()).State);
        Assert.Equal(PackageState.Inactive, service.StatusOf(two, mods, service.MountedIds()).State);

        var switchPlan = service.PlanActivation(two, mods);
        Assert.Equal(2, switchPlan.Released.Count);
        service.Activate(two, switchPlan);
        Assert.Equal(["local/c.vpk"], service.MountedIds());
        Assert.False(AddonListFile.Load(f.Game.AddonListPath).Get("c.vpk")); // packaged: not loaded twice
        Assert.Equal(PackageState.Active, service.StatusOf(two, mods, service.MountedIds()).State);
        Assert.Equal(PackageState.Inactive, service.StatusOf(one, mods, service.MountedIds()).State);

        service.Deactivate(service.PlanDeactivation(mods));
        Assert.Empty(service.MountedIds());
        Assert.False(f.Engine.GetMountState().LinePresent);
        Assert.True(AddonListFile.Load(f.Game.AddonListPath).Get("c.vpk")); // loads on its own again, as before
        Assert.Equal(PackageState.Inactive, service.StatusOf(two, mods, service.MountedIds()).State);
    }

    /// <summary>A player with six packages going from one to another, back and forth, and to the one already in the game.</summary>
    [Fact]
    public void GoesBetweenSixPackagesInAnyOrderWithoutLeavingAnythingOfTheLastOne()
    {
        using var f = new EngineFixture();
        for (var n = 0; n < 8; n++)
        {
            f.AddInstalled($"m{n}.vpk", b => b.AddText($"models/m{n}.mdl", $"{n}").AddText("models/shared.mdl", $"{n}"));
        }

        var mods = f.Scan().OrderBy(m => m.FileName).ToList();
        var store = new ProfileStore(f.Paths);
        var service = Service(f, store);
        var before = File.ReadAllText(f.Game.GameInfoPath);
        var packages = Enumerable.Range(0, 6).Select(n => new Profile
        {
            Name = $"Paquete {n}", Mode = LoadMode.SearchPath, Mods = [ModRef.From(mods[n]), ModRef.From(mods[n + 1]), ModRef.From(mods[7])],
        }).ToList();
        packages.ForEach(store.Create);

        foreach (var chosen in "012345055241".Select(c => packages[c - '0']))
        {
            service.Activate(chosen, service.PlanActivation(chosen, mods));

            Assert.Equal(chosen.Mods.Select(m => $"local/{m.FileName}"), service.MountedIds());
            Assert.Equal(chosen.Name, Assert.Single(packages, p => service.StatusOf(p, mods, service.MountedIds()).State == PackageState.Active).Name);
            Assert.Single(File.ReadAllLines(f.Game.GameInfoPath), l => l.Contains(InstallEngine.MountFolderName, StringComparison.Ordinal) && l.TrimStart().StartsWith("Game", StringComparison.Ordinal));
        }

        service.Deactivate(service.PlanDeactivation(mods));
        Assert.Empty(service.MountedIds());
        Assert.Equal(before, File.ReadAllText(f.Game.GameInfoPath));
        Assert.Equal(6, store.List().Count);
        Assert.All(mods, m => Assert.True(File.Exists(m.FullPath)));
    }

    [Fact]
    public void MissingAndBlockedModsAreReportedNotForced()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("bots.vpk", b => b.AddText("scripts/vscripts/director_base_addon.nut", "Convars.SetValue(\"director_no_survivor_bots\", 1)"));
        var mods = f.Scan();
        var store = new ProfileStore(f.Paths);
        var service = Service(f, store);
        var p = new Profile
        {
            Name = "Mixto", Mode = LoadMode.SearchPath,
            Mods = [.. mods.Select(m => ModRef.From(m)), new ModRef("gone.vpk", 999999, "Borrado", null, 10)],
        };
        store.Create(p);

        var status = service.StatusOf(p, mods, []);
        Assert.Equal(PackageState.Incomplete, status.State);
        Assert.Single(status.Blocked);
        var plan = service.PlanActivation(p, mods);
        Assert.Equal(["local/a.vpk"], plan.Included.Select(m => m.Id));
        Assert.Contains(plan.Excluded, e => e.Mod.FileName == "bots.vpk");
    }

    [Fact]
    public void ExportAndImportKeepTheCover()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        var mods = f.Scan();
        var store = new ProfileStore(f.Paths);
        var p = new Profile { Name = "Con portada", Description = "desc", Mode = LoadMode.SearchPath, Mods = [ModRef.From(mods[0])] };
        store.Create(p);
        store.SetCover(p, f.Dir.WriteFile("cover.png", "PNGDATA"));
        var pack = f.Dir.Combine("export.mlpack");

        PackArchive.Export(p, mods, pack, includeVpks: false, store.CoverPath(p));
        using (var zip = ZipFile.OpenRead(pack))
        {
            Assert.NotNull(zip.GetEntry("preview.png"));
        }

        var imported = PackArchive.Import(pack, store, f.Paths).Profile;
        Assert.Equal("Con portada (2)", imported.Name);
        Assert.Equal("PNGDATA", File.ReadAllText(store.CoverPath(store.Find(imported.Name)!)!));
        Assert.Equal("PNGDATA", File.ReadAllText(store.CoverPath(store.Find("Con portada")!)!)); // the original is untouched
    }
}
