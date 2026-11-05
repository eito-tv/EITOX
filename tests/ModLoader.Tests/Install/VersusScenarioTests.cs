using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Install;

/// <summary>Classification rules, each checked against real file contents (never titles).</summary>
public class VersusClassifierTests
{
    private const string StockRifle = "WeaponData\n{\n\t\"Damage\"\t\"33\"\n\t\"clip_size\"\t\"50\"\n\t\"CycleTime\"\t\"0.0875\"\n\t\"viewmodel\"\t\"models/v_models/v_rifle.mdl\"\n\t\"SoundData\"\n\t{\n\t\t\"single_shot\"\t\"Weapon_Rifle.Single\"\n\t}\n}\n";

    /// <summary>A fake game whose base pak ships the stock rifle script and an official map.</summary>
    private static EngineFixture WithStock()
    {
        var f = new EngineFixture();
        new RawVpkBuilder().AddText("scripts/weapon_rifle.txt", StockRifle).AddText("maps/c1m1_hotel.bsp", "stock")
            .Build(Path.Combine(f.Game.GameDir, "pak01_dir.vpk"));
        return f;
    }

    private static ModRecord Only(EngineFixture f) => Assert.Single(f.Scan());

    [Fact]
    public void DamageEditOfAStockWeaponScriptIsAllowedWithAWarning()
    {
        using var f = WithStock();
        f.AddInstalled("dmg.vpk", b => b.AddText("scripts/weapon_rifle.txt", StockRifle.Replace("\"33\"", "\"99\"", StringComparison.Ordinal)));
        var m = Only(f);
        Assert.Equal(VersusVerdict.Compatible, m.Versus!.Verdict);
        Assert.Contains(m.Versus.Findings, x => x.Tag == VersusTag.Gameplay && x.Reason.Contains("Damage 33→99", StringComparison.Ordinal));
        Assert.Contains(m.Versus.Findings, x => x.Tag == VersusTag.Warning && x.Reason.Contains("quien aloja", StringComparison.Ordinal));
        Assert.True(m.VersusCompatible);
        Assert.Equal("Compatible con advertencias", m.Versus.Label);
    }

    [Fact]
    public void CosmeticEditOfAWeaponScriptStaysCompatible()
    {
        using var f = WithStock();
        f.AddInstalled("skin.vpk", b => b
            .AddText("scripts/weapon_rifle.txt", StockRifle.Replace("v_rifle.mdl", "v_custom.mdl", StringComparison.Ordinal).Replace("Weapon_Rifle.Single", "Custom.Shot", StringComparison.Ordinal))
            .AddText("models/v_models/v_custom.mdl", "m"));
        Assert.Equal(VersusVerdict.Compatible, Only(f).Versus!.Verdict);
    }

    [Theory]
    [InlineData("\"modes\" { \"coop\" { \"1\" { \"Map\" \"x1\" } } \"versus\" { \"1\" { \"Map\" \"x1\" } } }", VersusVerdict.Compatible)]
    [InlineData("\"modes\" { \"coop\" { \"1\" { \"Map\" \"x1\" } } }", VersusVerdict.CampaignOnly)]
    public void CustomCampaignDependsOnItsDeclaredModes(string modes, VersusVerdict expected)
    {
        using var f = WithStock();
        f.AddInstalled("camp.vpk", b => b.AddText("maps/x1.bsp", "bsp").AddText("missions/x.txt", $"\"mission\" {{ \"Name\" \"x\" {modes} }}"));
        var m = Only(f);
        Assert.Equal(expected, m.Versus!.Verdict);
        Assert.True(m.Versus.Has(VersusTag.Map));
    }

    [Fact]
    public void ReplacedOfficialMapIsIncompatible()
    {
        using var f = WithStock();
        f.AddInstalled("map.vpk", b => b.AddText("maps/c1m1_hotel.bsp", "edited"));
        Assert.Equal(VersusVerdict.Incompatible, Only(f).Versus!.Verdict);
    }

    [Fact]
    public void EmptiedInfectedColorCorrectionIsAVisualChangeWithAWarningNeverABlock()
    {
        using var f = new EngineFixture();
        f.AddInstalled("clean.vpk", b => b.Add("raw", "materials/correction", "infected", []));
        f.AddInstalled("tint.vpk", b => b.Add("raw", "materials/correction", "ghost", new byte[VersusClassifier.ColorCorrectionBytes]));
        var mods = f.Scan().ToDictionary(m => m.FileName);
        Assert.Equal(VersusVerdict.Compatible, mods["clean.vpk"].Versus!.Verdict);
        Assert.True(mods["clean.vpk"].Versus!.Has(VersusTag.Warning));
        Assert.True(mods["clean.vpk"].VersusCompatible);
        Assert.Equal(VersusVerdict.Compatible, mods["tint.vpk"].Versus!.Verdict);
        Assert.False(mods["tint.vpk"].Versus!.Has(VersusTag.Warning));
    }

    [Fact]
    public void ConfigOnlyAddonIsUnknownButSelectable()
    {
        using var f = new EngineFixture();
        f.AddInstalled("cfg.vpk", b => b.AddText("cfg/autoexec.cfg", "fps_max 300"));
        var m = Only(f);
        Assert.Equal(VersusVerdict.Unknown, m.Versus!.Verdict);
        Assert.True(m.VersusCompatible);
    }
}

/// <summary>End-to-end installs on fake game trees, one per situation a user can be in.</summary>
public class VersusInstallScenarioTests
{
    private static string Pak(EngineFixture f) => Path.Combine(f.Engine.MountDir, InstallEngine.PakName);

    [Fact]
    public void CleanGameGetsOneMarkedLineAndUnmountIsByteExact()
    {
        using var f = new EngineFixture();
        var original = File.ReadAllText(f.Game.GameInfoPath);
        f.AddInstalled("one.vpk", b => b.AddText("models/one.mdl", "1"));
        var mods = f.Scan();

        f.Engine.ApplyVersusSet(mods, [], mods);

        var audit = f.Engine.AuditGameInfo();
        Assert.NotNull(audit.Current);
        Assert.Empty(audit.Obsolete);
        Assert.Equal(0, audit.Current!.LineIndex - GameInfoEditor.Load(f.Game.GameInfoPath).Entries[0].LineIndex);
        Assert.True(File.Exists(Path.Combine(f.Engine.MountDir, InstallEngine.ContentsFileName)));

        f.Engine.ApplyVersusSet([], mods, f.Scan());
        Assert.Equal(original, File.ReadAllText(f.Game.GameInfoPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(f.Engine.MountDir)); // the mods folder stays, without EITOX's files
    }

    [Fact]
    public void CustomGameInfoKeepsTheUsersLinesInPlace()
    {
        using var f = new EngineFixture();
        Directory.CreateDirectory(Path.Combine(f.Game.Root, "mis_mods"));
        var custom = File.ReadAllText(f.Game.GameInfoPath).Replace("\t\t\tGame\t\t\t\tupdate",
            "\t\t\tGame\t\t\t\tmis_mods\t// mío\n\t\t\tGame\t\t\t\tno_existe\n\t\t\tGame\t\t\t\tupdate\n\t\t\tGame\t\t\t\tupdate", StringComparison.Ordinal);
        File.WriteAllText(f.Game.GameInfoPath, custom);
        f.AddInstalled("a.vpk", b => b.AddText("sound/a.wav", "a"));
        var mods = f.Scan();

        f.Engine.ApplyVersusSet(mods, [], mods);

        var audit = f.Engine.AuditGameInfo();
        Assert.Equal(["mis_mods", "no_existe"], audit.Foreign.Select(x => x.Line.Value));
        Assert.Equal([true, false], audit.Foreign.Select(x => x.FolderExists));
        Assert.Single(audit.DuplicatedValues); // the doubled "update" is reported, never removed
        Assert.Contains("mis_mods\t// mío", File.ReadAllText(f.Game.GameInfoPath), StringComparison.Ordinal);

        f.Engine.Unmount();
        Assert.Equal(custom, File.ReadAllText(f.Game.GameInfoPath));
    }

    [Fact]
    public void MixedLineEndingsSurviveMountAndUnmountByteForByte()
    {
        using var f = new EngineFixture();
        // CRLF file with one line saved as LF by another tool.
        var mixed = FakeSteam.StockGameInfo.ReplaceLineEndings("\r\n")
            .Replace("left4dead2_dlc2\r\n", "left4dead2_dlc2\n", StringComparison.Ordinal);
        var original = System.Text.Encoding.UTF8.GetBytes(mixed);
        File.WriteAllBytes(f.Game.GameInfoPath, original);
        f.AddInstalled("a.vpk", b => b.AddText("sound/a.wav", "a"));
        var mods = f.Scan();

        f.Engine.ApplyVersusSet(mods, [], mods);
        Assert.True(f.Engine.GetMountState().LinePresent);
        f.Engine.Unmount();

        Assert.Equal(original, File.ReadAllBytes(f.Game.GameInfoPath));
    }

    [Fact]
    public void PreviousModLoaderInstallsAreCleanedButNothingElse()
    {
        using var f = new EngineFixture();
        // ModLoader 0.1.0 layout plus a duplicated marked line from an interrupted run.
        var legacy = Path.Combine(f.Game.Root, InstallEngine.LegacyMountFolderName);
        Directory.CreateDirectory(legacy);
        new RawVpkBuilder().AddText("old.txt", "x").Build(Path.Combine(legacy, InstallEngine.PakName));
        File.WriteAllText(Path.Combine(legacy, InstallEngine.MountMarkerName), "[\"local/old.vpk\"]");
        File.WriteAllText(Path.Combine(legacy, "nota_del_usuario.txt"), "mío");
        var editor = GameInfoEditor.Load(f.Game.GameInfoPath);
        editor.AddModLoaderPath(InstallEngine.LegacyMountFolderName);
        var gi = editor.Serialize().Replace("\t\t\tGame\t\t\t\tupdate", $"\t\t\tGame\t\t\t\tmods\t{GameInfoEditor.Marker}\n\t\t\tGame\t\t\t\tmods\t{GameInfoEditor.Marker}\n\t\t\tGame\t\t\t\tupdate", StringComparison.Ordinal);
        File.WriteAllText(f.Game.GameInfoPath, gi);
        Assert.True(f.Engine.AuditGameInfo().HasModLoaderLeftovers);

        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "a"));
        var mods = f.Scan();
        f.Engine.ApplyVersusSet(mods, [], mods);

        var audit = f.Engine.AuditGameInfo();
        Assert.False(audit.HasModLoaderLeftovers);
        Assert.Single(GameInfoEditor.Load(f.Game.GameInfoPath).Entries, e => e.Owner == SearchPathOwner.ModLoader);
        Assert.False(File.Exists(Path.Combine(legacy, InstallEngine.PakName)));
        Assert.True(File.Exists(Path.Combine(legacy, "nota_del_usuario.txt"))); // not ours: kept
    }

    [Fact]
    public void LostMarksAreRecognisedRepairedAndStillRemovable()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "a"));
        var mods = f.Scan();
        f.Engine.ApplyVersusSet(mods, [], mods);
        // Something outside ModLoader deletes the marker and strips the comment.
        File.Delete(Path.Combine(f.Engine.MountDir, InstallEngine.MountMarkerName));
        File.WriteAllText(f.Game.GameInfoPath, File.ReadAllText(f.Game.GameInfoPath).Replace("\t" + GameInfoEditor.Marker, string.Empty, StringComparison.Ordinal));

        var state = f.Engine.GetMountState();
        Assert.True(state.IsMounted);
        Assert.True(state.MarksLost);
        Assert.Empty(state.ForeignLines);

        f.Engine.RepairMountMarks();
        Assert.False(f.Engine.GetMountState().MarksLost);

        File.Delete(Path.Combine(f.Engine.MountDir, InstallEngine.MountMarkerName));
        f.Engine.Unmount();
        Assert.DoesNotContain(GameInfoEditor.Load(f.Game.GameInfoPath).Entries, e => e.Value == "mods");
        Assert.False(File.Exists(Pak(f)));
    }

    [Fact]
    public void HiddenModsFolderBecomesVisible()
    {
        using var f = new EngineFixture();
        Directory.CreateDirectory(f.Engine.MountDir);
        File.SetAttributes(f.Engine.MountDir, File.GetAttributes(f.Engine.MountDir) | FileAttributes.Hidden);
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "a"));
        var mods = f.Scan();
        f.Engine.ApplyVersusSet(mods, [], mods);
        Assert.False(File.GetAttributes(f.Engine.MountDir).HasFlag(FileAttributes.Hidden));
    }

    [Fact]
    public void FailedBuildNeverReplacesTheWorkingPackage()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "a"));
        var bad = f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", new string('b', 4000)));
        var mods = f.Scan();
        f.Engine.ApplyVersusSet([mods.Single(m => m.FileName == "a.vpk")], [], mods);
        var before = File.ReadAllBytes(Pak(f));
        var gameInfo = File.ReadAllText(f.Game.GameInfoPath);
        // Truncate b.vpk's data after the scan: the merge must fail while reading it.
        using (var fs = new FileStream(bad, FileMode.Open))
        {
            fs.SetLength(fs.Length - 3000);
        }

        Assert.ThrowsAny<Exception>(() => f.Engine.ApplyVersusSet([mods.Single(m => m.FileName == "b.vpk")], [], mods));

        Assert.Equal(before, File.ReadAllBytes(Pak(f)));
        Assert.Equal(gameInfo, File.ReadAllText(f.Game.GameInfoPath));
        Assert.Empty(Directory.GetFiles(f.Engine.MountDir, "*.modloader-building"));
        Assert.True(f.Engine.GetMountState().IsMounted);
    }

    [Fact]
    public void ConflictsBetweenModelsSoundsAndMaterialsFollowTheChosenPriority()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/survivors/coach.mdl", "A").AddText("sound/x.wav", "A").AddText("materials/m.vmt", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("models/survivors/coach.mdl", "B").AddText("sound/x.wav", "B"));
        f.AddInstalled("c.vpk", b => b.AddText("materials/m.vmt", "C"));
        var mods = f.Scan().OrderBy(m => m.FileName).ToList();

        var plan = f.Engine.PlanVersus(mods, [], mods);
        Assert.Equal(2, plan.Conflicts.Count);
        var ab = plan.Conflicts.Single(g => g.Mods.Count == 2 && g.Files.Count == 2);
        Assert.Equal([ConflictKind.Model, ConflictKind.Sound], ab.Kinds);
        Assert.Equal("local/a.vpk", ab.Winner.Id);
        Assert.Contains("Se usará la versión", ab.Consequence, StringComparison.Ordinal);

        // The user keeps B for the survivor and drops C entirely.
        var chosen = f.Engine.PlanVersus(mods, [], mods, ["local/b.vpk", "local/a.vpk"], new HashSet<string> { "local/c.vpk" });
        Assert.Equal("local/b.vpk", chosen.Conflicts.Single().Winner.Id);
        Assert.Contains(chosen.Excluded, e => e.Mod.Id == "local/c.vpk");
        f.Engine.ApplyVersusPlan(chosen);

        var pak = VpkArchive.Open(Pak(f));
        Assert.Equal("B", System.Text.Encoding.UTF8.GetString(pak.ReadEntry(pak.Find("models/survivors/coach.mdl")!, VpkArchive.MaxTextBytes)));
        Assert.Equal("A", System.Text.Encoding.UTF8.GetString(pak.ReadEntry(pak.Find("materials/m.vmt")!, VpkArchive.MaxTextBytes)));
        Assert.Equal(["local/b.vpk", "local/a.vpk"], f.Engine.GetMountState().ModIds);
    }

    [Fact]
    public void IdenticalCopiesArePackagedOnce()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "same"));
        f.AddInstalled("a_copia.vpk", b => b.AddText("models/a.mdl", "same"));
        var mods = f.Scan();
        var plan = f.Engine.PlanVersus(mods, [], mods);
        Assert.Single(plan.Included);
        Assert.Contains("Copia idéntica", Assert.Single(plan.Excluded).Reason, StringComparison.Ordinal);
        Assert.Empty(plan.Conflicts);
    }

    [Fact]
    public void LargeCollectionIsPackagedCompletely()
    {
        using var f = new EngineFixture();
        const int count = 300;
        for (var i = 0; i < count; i++)
        {
            var n = i;
            f.AddInstalled($"workshop/{100000 + n}.vpk", b => b
                .AddText($"models/pack{n}/m.mdl", $"model {n}")
                .AddText($"sound/pack{n}/s.wav", $"sound {n}")
                .AddText("materials/shared/common.vmt", $"shared {n}")); // every mod collides on one file
        }

        var mods = f.Scan();
        var plan = f.Engine.PlanVersus(mods, [], mods);
        Assert.Equal(count, plan.Included.Count);
        var result = f.Engine.ApplyVersusPlan(plan);

        Assert.Equal(count * 2 + 1, result.Merge!.FileCount);
        Assert.Equal(count - 1, result.Merge.Collisions.Single().Overridden.Count);
        Assert.True(VpkValidator.Validate(Pak(f), verifyCrc: true).IsValid);
        Assert.Equal(count, f.Engine.GetMountState().ModIds.Count);
    }

    [Fact]
    public void OversizedPackageIsRefusedBeforeWritingAnything()
    {
        var huge = new ModRecord { Id = "x", FileName = "x.vpk", FullPath = "x.vpk", Source = ModSource.Local, SizeBytes = 5L * 1024 * 1024 * 1024, ModifiedUtc = DateTime.UtcNow };
        Assert.True(new VersusPlan([huge], [], [], [], huge.SizeBytes).TooLarge);
    }
}
