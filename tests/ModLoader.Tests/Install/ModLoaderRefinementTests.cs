using System.Text;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Services;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Install;

/// <summary>v0.3 refinement: technical (not policy) classification, content-aware conflicts, local mods and the package summary.</summary>
public class ModLoaderRefinementTests
{
    private static readonly string[] MixedMods = ["local/full.vpk", "local/part.vpk"];
    private static readonly string[] OnlyOther = ["local/other.vpk"];

    private static byte[] Wav(bool silent)
    {
        var samples = new byte[4000];
        if (!silent)
        {
            for (var i = 0; i < samples.Length; i += 2)
            {
                BitConverter.GetBytes((short)(i % 400 * 40)).CopyTo(samples, i);
            }
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + samples.Length);
        w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(22050);
        w.Write(44100);
        w.Write((short)2);
        w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(samples.Length);
        w.Write(samples);
        return ms.ToArray();
    }

    private static void Enable(EngineFixture f, string key)
    {
        var list = AddonListFile.Load(f.Game.AddonListPath);
        list.Set(key, true);
        list.Save(f.Game.AddonListPath);
    }

    // ---------- classification ----------

    [Theory]
    [InlineData("Convars.SetValue(\"director_no_survivor_bots\", \"1\");", "bots")]
    [InlineData("Convars.SetValue(\"z_common_limit\", \"0\");", "infectados comunes")]
    [InlineData("DirectorOptions.TotalSpecials <- 0", "infectados especiales")]
    public void VScriptsThatDriveCampaignSystemsAreCampaignOnly(string script, string what)
    {
        using var f = new EngineFixture();
        f.AddInstalled("s.vpk", b => b.AddText("scripts/vscripts/director_base_addon.nut", script));
        var m = Assert.Single(f.Scan());
        Assert.Equal(VersusVerdict.CampaignOnly, m.Versus!.Verdict);
        Assert.Contains(what, m.VersusBlockReason, StringComparison.Ordinal);
        Assert.False(m.VersusCompatible);
    }

    [Fact]
    public void OtherVScriptsAreUsableWithAWarningAndModeScriptsFollowTheirMode()
    {
        using var f = new EngineFixture();
        f.AddInstalled("intro.vpk", b => b.AddText("scripts/vscripts/director_base_addon.nut", "DoEntFire(\"!self\", \"FinishIntro\", \"\", 0, null, d);"));
        f.AddInstalled("vs.vpk", b => b.AddText("scripts/vscripts/versus.nut", "printl(\"hola\")"));
        f.AddInstalled("coop.vpk", b => b.AddText("scripts/vscripts/coop.nut", "printl(\"hola\")"));
        var mods = f.Scan().ToDictionary(m => m.FileName);

        Assert.Equal(VersusVerdict.Compatible, mods["intro.vpk"].Versus!.Verdict);
        Assert.True(mods["intro.vpk"].Versus!.Has(VersusTag.Warning));
        Assert.True(mods["vs.vpk"].VersusCompatible);
        Assert.Equal(VersusVerdict.CampaignOnly, mods["coop.vpk"].Versus!.Verdict);
        Assert.Contains("coop", mods["coop.vpk"].VersusBlockReason, StringComparison.Ordinal);
    }

    [Fact]
    public void SilencedSoundsAreDetectedFromTheAudioItself()
    {
        using var f = new EngineFixture();
        f.AddInstalled("mute.vpk", b => b.Add("wav", "sound/player/survivor/voice/coach", "reloading01", Wav(silent: true)));
        f.AddInstalled("loud.vpk", b => b.Add("wav", "sound/weapons/rifle", "gunfire", Wav(silent: false)));
        var mods = f.Scan().ToDictionary(m => m.FileName);

        Assert.True(mods["mute.vpk"].Versus!.Has(VersusTag.Silence));
        Assert.True(mods["mute.vpk"].VersusCompatible);
        // Detected and explained in the details, but muting sounds no longer earns the «Con advertencias» label.
        Assert.Contains(ModPresentation.Warnings(mods["mute.vpk"]), w => w.Contains("oír", StringComparison.Ordinal));
        Assert.Equal(CompatStatus.Compatible, ModPresentation.Status(mods["mute.vpk"], false));
        Assert.Equal(CompatStatus.Compatible, ModPresentation.Status(mods["loud.vpk"], false));
    }

    [Fact]
    public void VisualReductionsAreNotTreatedAsGameplay()
    {
        using var f = new EngineFixture();
        f.AddInstalled("nofx.vpk", b => b.AddText("particles/blood_fx.pcf", "x").AddText("materials/particle/smoke1.vmt", "x"));
        var m = Assert.Single(f.Scan());
        Assert.Equal(CompatStatus.Compatible, ModPresentation.Status(m, false));
    }

    // ---------- conflicts ----------

    [Fact]
    public void IdenticalSharedFilesAreNotConflictsButDifferentOnesAre()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("materials/models/a.vtf", "same").AddText("sound/x.wav", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("materials/models/a.vtf", "same").AddText("sound/x.wav", "B"));
        var shared = ConflictDetector.Analyze(f.Scan());

        Assert.Equal("materials/models/a.vtf", Assert.Single(shared.Identical).InternalPath);
        Assert.Equal("sound/x.wav", Assert.Single(shared.Different).InternalPath);
    }

    [Fact]
    public void PiecesOfOneModelFromDifferentModsAreAPotentialConflict()
    {
        using var f = new EngineFixture();
        f.AddInstalled("full.vpk", b => b.AddText("models/v_models/v_smg.mdl", "m1").AddText("models/v_models/v_smg.vvd", "v1"));
        f.AddInstalled("part.vpk", b => b.AddText("models/v_models/v_smg.vvd", "v2"));
        f.AddInstalled("same.vpk", b => b.AddText("models/weapons/arms/v_arms.mdl", "x").AddText("models/weapons/arms/v_arms.vvd", "y"));
        f.AddInstalled("same2.vpk", b => b.AddText("models/weapons/arms/v_arms.mdl", "x"));
        var mods = f.Scan();

        var plan = VersusPlanner.Plan([], mods, [], mods);

        var mix = Assert.Single(plan.ModelMixes);
        Assert.Equal("models/v_models/v_smg.mdl", mix.Model);
        Assert.Equal(MixedMods, mix.ModIds);
    }

    [Fact]
    public void ChosenPriorityDecidesWhichVersionOfASharedFileIsPackaged()
    {
        using var f = new EngineFixture();
        f.AddInstalled("arms.vpk", b => b.AddText("models/weapons/arms/v_arms_coach.mdl", "ARMS"));
        f.AddInstalled("coach.vpk", b => b.AddText("models/weapons/arms/v_arms_coach.mdl", "FULL").AddText("models/survivors/coach.mdl", "C"));
        var mods = f.Scan();

        var first = f.Engine.PlanVersus(mods, [], mods, priority: ["local/coach.vpk", "local/arms.vpk"]);
        Assert.Equal("local/coach.vpk", Assert.Single(first.Conflicts).Winner.Id);
        f.Engine.ApplyVersusPlan(first);
        var pak = ModLoader.Vpk.VpkArchive.Open(Path.Combine(f.Engine.MountDir, InstallEngine.PakName));
        Assert.Equal("FULL", Encoding.UTF8.GetString(pak.ReadEntry(pak.Find("models/weapons/arms/v_arms_coach.mdl")!, VpkArchive.MaxTextBytes)));
    }

    // ---------- local mods ----------

    // H-7: an addon whose image declares ~4 GB is still listed; only its preview is left out, and the scan does not crash.
    [Fact]
    public void HugeDeclaredPreviewDoesNotCrashTheScan()
    {
        using var f = new EngineFixture();
        new RawVpkBuilder().AddText("addonimage.jpg", "JPEG").AddText("addoninfo.txt", "\"AddonInfo\" { \"addontitle\" \"Enorme\" }")
            .Build(Path.Combine(f.Game.AddonsDir, "enorme.vpk"), corruptTree: tree => RawVpkBuilder.DeclareLength(tree, "addonimage", uint.MaxValue));

        var mod = Assert.Single(f.Scan());
        Assert.Equal("Enorme", mod.DisplayTitle);
        Assert.Null(mod.PreviewPath);
    }

    [Fact]
    public void LocalModsAreFoundWithTheirImageAndWorkshopNumberAndRepeatsAreRecognised()
    {
        using var f = new EngineFixture();
        f.AddInstalled("workshop/1234567.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("1234567.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("7654321.vpk", b => b.AddText("models/b.mdl", "B1"));
        f.AddInstalled("workshop/7654321.vpk", b => b.AddText("models/b.mdl", "B2"));
        f.AddInstalled("mi mod.vpk", b => b.AddText("addonimage.jpg", "JPEG").AddText("addoninfo.txt", "\"AddonInfo\" { \"addontitle\" \"Mi mod\" }").AddText("sound/c.wav", "c"));
        Directory.CreateDirectory(Path.Combine(f.Game.AddonsDir, "carpeta suelta"));
        File.WriteAllText(Path.Combine(f.Game.AddonsDir, "viejo.vpk.disabled"), "x");
        var mods = f.Scan();
        var byId = mods.ToDictionary(m => m.Id);

        var local = byId["local/mi mod.vpk"];
        Assert.Equal(ModSource.Local, local.Source);
        Assert.Equal("Mi mod", local.DisplayTitle);
        Assert.Equal("JPEG", File.ReadAllText(local.PreviewPath!));
        Assert.Equal(1234567UL, byId["local/1234567.vpk"].WorkshopId);

        var notes = PackageGuide.DescribeDuplicates(mods, ConflictDetector.FindDuplicates(mods));
        Assert.Contains("dos veces", notes["local/1234567.vpk"], StringComparison.Ordinal);
        Assert.Contains("mismo número de Workshop", notes["local/7654321.vpk"], StringComparison.Ordinal);
        Assert.False(notes.ContainsKey("local/mi mod.vpk"));

        var odd = LibraryScanner.FindUnsupported(f.Game);
        Assert.Equal(2, odd.Count);

        var plan = VersusPlanner.Plan([], [byId["workshop/1234567.vpk"], byId["local/1234567.vpk"]], [], mods);
        Assert.Single(plan.Included);
        Assert.Contains("Copia idéntica", Assert.Single(plan.Excluded).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void IntegratingALocalModIsReversibleAndNeverTouchesItsFile()
    {
        using var f = new EngineFixture();
        var file = f.AddInstalled("local.vpk", b => b.AddText("models/l.mdl", "L"));
        f.AddInstalled("other.vpk", b => b.AddText("models/o.mdl", "O"));
        Enable(f, "local.vpk");
        var hash = AtomicFile.Sha256(file);
        var mods = f.Scan();
        var local = mods.Single(m => m.Id == "local/local.vpk");

        var plan = f.Engine.PlanVersus(mods, [], mods);
        Assert.Equal("local/local.vpk", Assert.Single(plan.TakenOverFromAddons).Id);
        f.Engine.ApplyVersusPlan(plan);
        Assert.False(AddonListFile.Load(f.Game.AddonListPath).Get("local.vpk"));
        Assert.Equal(hash, AtomicFile.Sha256(file));

        var after = f.Scan();
        var back = f.Engine.PlanVersus([], [], after, release: [after.Single(m => m.Id == local.Id)]);
        Assert.Equal(local.Id, Assert.Single(back.Released).Id);
        f.Engine.ApplyVersusPlan(back);

        Assert.True(AddonListFile.Load(f.Game.AddonListPath).Get("local.vpk"));
        Assert.Equal(OnlyOther, f.Engine.GetMountState().ModIds);
        Assert.Equal(hash, AtomicFile.Sha256(file));

        // Releasing the last packaged mod removes the package and also gives the mod back.
        var last = f.Scan();
        f.Engine.ApplyVersusPlan(f.Engine.PlanVersus([], [last.Single(m => m.Id == "local/other.vpk")], last));
        Assert.True(AddonListFile.Load(f.Game.AddonListPath).Get("local.vpk"));
        Assert.False(File.Exists(Path.Combine(f.Engine.MountDir, InstallEngine.PakName)));
    }

    [Fact]
    public void ReleasingAModThatWasOffBeforeKeepsItOff()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", "B"));
        var mods = f.Scan();
        f.Engine.ApplyVersusPlan(f.Engine.PlanVersus(mods, [], mods));

        var after = f.Scan();
        f.Engine.ApplyVersusPlan(f.Engine.PlanVersus([], [], after, release: [after.Single(m => m.Id == "local/a.vpk")]));

        Assert.NotEqual(true, AddonListFile.Load(f.Game.AddonListPath).Get("a.vpk"));
    }

    // ---------- summary before writing ----------

    [Fact]
    public void SummaryExplainsWarningsConflictsIdenticalFilesLocalModsAndExclusions()
    {
        using var f = new EngineFixture();
        f.AddInstalled("mute.vpk", b => b.Add("wav", "sound/ui", "beep", Wav(silent: true)));
        f.AddInstalled("a.vpk", b => b.AddText("models/x.mdl", "A").AddText("materials/same.vtf", "S"));
        f.AddInstalled("b.vpk", b => b.AddText("models/x.mdl", "B").AddText("materials/same.vtf", "S"));
        f.AddInstalled("bots.vpk", b => b.AddText("scripts/vscripts/director_base_addon.nut", "Convars.SetValue(\"sb_all_bot_game\", \"1\");"));
        Enable(f, "a.vpk");
        var mods = f.Scan();

        var plan = f.Engine.PlanVersus(mods, [], mods);
        var summary = PackageGuide.Summarize(plan, []);

        Assert.True(summary.CanCreate);
        Assert.Equal(3, summary.ModCount);
        Assert.Contains(summary.Warnings, w => w.Title == "mute");
        Assert.Contains(summary.Conflicts, c => c.Tone == Tone.Warn && c.Detail.Contains("1 archivo(s) distintos", StringComparison.Ordinal));
        Assert.Contains(summary.Conflicts, c => c.Tone == Tone.Info && c.Title.StartsWith("1 archivo(s) idénticos", StringComparison.Ordinal));
        Assert.Equal("a", Assert.Single(summary.LocalChanges).Title);
        Assert.Contains(summary.Excluded, e => e.Title == "bots" && e.Tone == Tone.Bad);
    }

    [Fact]
    public void OversizedPackageCannotBeCreated()
    {
        var huge = new ModRecord { Id = "x", FileName = "x.vpk", FullPath = "x.vpk", Source = ModSource.Local, SizeBytes = 5L * 1024 * 1024 * 1024, ModifiedUtc = DateTime.UtcNow };
        var summary = PackageGuide.Summarize(new VersusPlan([huge], [], [], [], huge.SizeBytes), []);
        Assert.False(summary.CanCreate);
        Assert.Contains("4 GB", summary.Blocker, StringComparison.Ordinal);
    }
}
