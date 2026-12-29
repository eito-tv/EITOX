using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Services;
using ModLoader.Vpk;

namespace ModLoader.Tests.Install;

/// <summary>v0.5 strict package: clean installs, no leftovers in the mods folder, size limits and the lock reasons.</summary>
public class CleanPackageTests
{
    private static readonly string[] OnlyB = ["local/b.vpk"];
    private static readonly string[] OnlyC = ["local/c.vpk"];
    private static readonly string[] AllThree = ["local/a.vpk", "local/b.vpk", "local/c.vpk"];

    private static IReadOnlyList<ModRecord> ThreeMods(EngineFixture f)
    {
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", "B"));
        f.AddInstalled("c.vpk", b => b.AddText("models/c.mdl", "C"));
        return f.Scan();
    }

    [Fact]
    public void CleanInstallIgnoresThePreviousPackageAndReportsWhatLeavesIt()
    {
        using var f = new EngineFixture();
        var mods = ThreeMods(f);
        var byId = mods.ToDictionary(m => m.Id);
        string[] mounted = ["local/a.vpk", "local/b.vpk"];

        var incremental = VersusPlanner.Plan(mounted, [byId["local/c.vpk"]], [], mods);
        Assert.Equal(AllThree, incremental.Included.Select(m => m.Id));

        var clean = VersusPlanner.Plan(mounted, [byId["local/b.vpk"]], [], mods, cleanInstall: true);
        Assert.Equal(OnlyB, clean.Included.Select(m => m.Id));
        Assert.Equal("local/a.vpk", Assert.Single(clean.Released).Id);
        Assert.Equal("a", Assert.Single(PackageGuide.Summarize(clean, mounted).Removed).Title);
    }

    [Fact]
    public void CleanInstallReplacesTheInstalledPackage()
    {
        using var f = new EngineFixture();
        var mods = ThreeMods(f);
        f.Engine.ApplyVersusPlan(f.Engine.PlanVersus([.. mods.Where(m => m.Id != "local/c.vpk")], [], mods));

        var after = f.Scan();
        f.Engine.ApplyVersusPlan(f.Engine.PlanVersus([after.Single(m => m.Id == "local/c.vpk")], [], after, cleanInstall: true));

        Assert.Equal(OnlyC, f.Engine.GetMountState().ModIds);
        var pak = ModLoader.Vpk.VpkArchive.Open(Path.Combine(f.Engine.MountDir, InstallEngine.PakName));
        Assert.Null(pak.Find("models/a.mdl"));
        Assert.NotNull(pak.Find("models/c.mdl"));
    }

    [Fact]
    public void MountingRemovesOrphanTemporariesAndKeepsNoCopyOfThePreviousPackage()
    {
        using var f = new EngineFixture();
        var mods = ThreeMods(f);
        f.Engine.ApplyVersusPlan(f.Engine.PlanVersus(mods, [], mods));
        var ownTemp = Path.Combine(f.Engine.MountDir, $".pak01_dir.vpk.modloader-building.{Guid.NewGuid():N}.tmp");
        var building = Path.Combine(f.Engine.MountDir, "pak01_dir.vpk.modloader-building");
        var unknownBak = Path.Combine(f.Engine.MountDir, "pak01_dir.vpk.bak");
        foreach (var file in new[] { ownTemp, building, unknownBak })
        {
            File.WriteAllText(file, "x");
        }

        var after = f.Scan();
        f.Engine.ApplyVersusPlan(f.Engine.PlanVersus([after[0]], [], after, cleanInstall: true));

        Assert.False(File.Exists(ownTemp));
        Assert.False(File.Exists(building));
        Assert.Equal("x", File.ReadAllText(unknownBak)); // ModLoader never writes .bak files: not its to clean
        Assert.DoesNotContain(f.Trash.List(), t => Path.GetFileName(t.OriginalPath) == "pak01_dir.vpk.bak");
        Assert.Empty(Directory.EnumerateFiles(f.Paths.Backups, "*.vpk", SearchOption.AllDirectories));
        Assert.DoesNotContain(f.Trash.List(), t => Path.GetFileName(t.OriginalPath) == InstallEngine.PakName);
    }

    /// <summary>N-1 (#11): one pair of thresholds. Up to 2 GB nothing is said, up to 4 GB a warning, above 4 GB a block.</summary>
    [Theory]
    [InlineData(1L * 1024 * 1024 * 1024, CapacityLevel.Ok)]
    [InlineData(VersusPlan.WarnPackageBytes, CapacityLevel.Ok)]
    [InlineData(VersusPlan.WarnPackageBytes + 1, CapacityLevel.Large)]
    [InlineData(5L * 512 * 1024 * 1024, CapacityLevel.Large)] // 2,5 GB: the old «recommended» limit, now only a warning
    [InlineData(3L * 1024 * 1024 * 1024, CapacityLevel.Large)]
    [InlineData(VersusPlan.MaxPackageBytes, CapacityLevel.Large)]
    [InlineData(VersusPlan.MaxPackageBytes + 1, CapacityLevel.TooLarge)]
    [InlineData(5L * 1024 * 1024 * 1024, CapacityLevel.TooLarge)]
    public void PackageSizeIsWarnedFrom2GbAndBlockedOnlyAbove4Gb(long bytes, CapacityLevel expected)
    {
        var plan = new VersusPlan([], [], [], [], bytes);
        var summary = PackageGuide.Summarize(plan, []);

        Assert.Equal(expected, PackageGuide.Capacity(bytes));
        Assert.Equal(expected == CapacityLevel.Ok, PackageGuide.CapacityWarning(bytes) is null);
        Assert.Equal(expected == CapacityLevel.Large, plan.IsLarge);
        Assert.Equal(expected == CapacityLevel.TooLarge, plan.TooLarge);
        Assert.Equal(expected != CapacityLevel.TooLarge, summary.CanCreate);
        Assert.Equal(expected == CapacityLevel.Large, summary.Warnings.Any(w => w.Detail == VersusPlan.SizeWarning(bytes)));
        Assert.Equal(expected == CapacityLevel.TooLarge, summary.Blocker?.Contains("Más de 4 GB", StringComparison.Ordinal) == true);
    }

    /// <summary>Two knives: both replace the model and its main texture; the second also ships extra pieces and other items.</summary>
    private static IReadOnlyList<ModRecord> TwoKnives(EngineFixture f)
    {
        f.AddInstalled("dark.vpk", b => b
            .AddText("models/weapons/melee/v_knife.mdl", "DARK")
            .AddText("materials/models/weapons/melee/knife.vtf", "DARK"));
        f.AddInstalled("valo.vpk", b => b
            .AddText("models/weapons/melee/v_knife.mdl", "VALO")
            .AddText("models/weapons/melee/v_knife.vvd", "VALO")
            .AddText("models/weapons/melee/v_knife.ani", "VALO")
            .AddText("materials/models/weapons/melee/knife.vtf", "VALO")
            .AddText("materials/models/weapons/melee/knife_normal.vtf", "VALO")
            .AddText("materials/models/weapons/melee/knifeholder.vtf", "VALO")
            .AddText("models/weapons/melee/v_katana.mdl", "VALO"));
        return f.Scan();
    }

    private static readonly string[] ValoLeftovers =
    [
        "materials/models/weapons/melee/knife_normal.vtf",
        "models/weapons/melee/v_knife.ani",
        "models/weapons/melee/v_knife.vvd",
    ];

    [Fact]
    public void TheLoserLosesTheWholeItemButKeepsItsOtherItems()
    {
        using var f = new EngineFixture();
        var mods = TwoKnives(f);

        var plan = VersusPlanner.Plan([], mods, [], mods, ["local/dark.vpk", "local/valo.vpk"]);

        Assert.Equal(ValoLeftovers, plan.Leftovers["local/valo.vpk"].Order(StringComparer.Ordinal));
        Assert.False(plan.Leftovers.ContainsKey("local/dark.vpk"));
        Assert.Contains(PackageGuide.Summarize(plan, []).Conflicts, c => c.Title == "valo" && c.Detail.Contains("3 archivo(s)", StringComparison.Ordinal));
    }

    [Fact]
    public void TheMergedPackageHasNoPieceOfTheLosingItem()
    {
        using var f = new EngineFixture();
        var mods = TwoKnives(f);

        f.Engine.ApplyVersusPlan(f.Engine.PlanVersus(mods, [], mods, ["local/dark.vpk", "local/valo.vpk"], cleanInstall: true));

        var pak = ModLoader.Vpk.VpkArchive.Open(Path.Combine(f.Engine.MountDir, InstallEngine.PakName));
        string Read(string path) => System.Text.Encoding.UTF8.GetString(pak.ReadEntry(pak.Find(path)!, VpkArchive.MaxTextBytes));
        Assert.Equal("DARK", Read("models/weapons/melee/v_knife.mdl"));
        Assert.Equal("DARK", Read("materials/models/weapons/melee/knife.vtf"));
        Assert.All(ValoLeftovers, p => Assert.Null(pak.Find(p)));
        Assert.Equal("VALO", Read("materials/models/weapons/melee/knifeholder.vtf"));
        Assert.Equal("VALO", Read("models/weapons/melee/v_katana.mdl"));
    }

    [Fact]
    public void ChoosingTheOtherKnifeKeepsAllOfItAndTheFirstHasNothingLeftOver()
    {
        using var f = new EngineFixture();
        var mods = TwoKnives(f);

        var plan = VersusPlanner.Plan([], mods, [], mods, ["local/valo.vpk", "local/dark.vpk"]);

        Assert.False(plan.Leftovers.ContainsKey("local/valo.vpk"));
        Assert.False(plan.Leftovers.ContainsKey("local/dark.vpk"));
    }

    [Fact]
    public void AMapNeverGoesIntoThePackageEvenWhenAskedFor()
    {
        using var f = new EngineFixture();
        f.AddInstalled("skin.vpk", b => b.AddText("models/skin.mdl", "S"));
        f.AddInstalled("mapa.vpk", b => b.AddText("maps/mi_mapa.bsp", "BSP"));
        var mods = f.Scan();

        var plan = VersusPlanner.Plan([], mods, [], mods, cleanInstall: true);

        Assert.Equal("local/skin.vpk", Assert.Single(plan.Included).Id);
        Assert.Contains("mapa", Assert.Single(plan.Excluded).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void LockedModsExplainWhyInCasualWords()
    {
        using var f = new EngineFixture();
        f.AddInstalled("ok.vpk", b => b.AddText("models/ok.mdl", "x"));
        f.AddInstalled("bots.vpk", b => b.AddText("scripts/vscripts/director_base_addon.nut", "Convars.SetValue(\"sb_all_bot_game\", \"1\");"));
        var mods = f.Scan().ToDictionary(m => m.FileName);

        Assert.Null(ModPresentation.LockReason(mods["ok.vpk"] with { Source = ModSource.Workshop }));
        Assert.Contains("suelto", ModPresentation.LockReason(mods["ok.vpk"]), StringComparison.Ordinal);
        Assert.Contains("campaña", ModPresentation.LockReason(mods["bots.vpk"]), StringComparison.Ordinal);
        Assert.Contains("dañado", ModPresentation.LockReason(mods["ok.vpk"] with { IsValid = false }), StringComparison.Ordinal);
    }
}
