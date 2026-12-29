using System.Text;
using ModLoader.Backup;
using ModLoader.Config;
using ModLoader.Config.Autoexec;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Config;

/// <summary>
/// A trimmed copy of a real, hand-written autoexec: comments, aligned notes, unquoted values, scripts, a spray block.
/// The line endings are normalised to LF whatever git checked this file out with (.gitattributes forces CRLF on *.cs),
/// so the assertions below, which expect "\n", hold on every clone.
/// </summary>
internal static class SampleAutoexec
{
    public static readonly string Text = Raw.ReplaceLineEndings("\n");

    private const string Raw = """
        //=============================================
        // Competitive Pack v2
        //=============================================

        //----------- CROSSHAIR -----------
        crosshair 0
        cl_crosshair_alpha 255
        cl_crosshair_dynamic 0
        cl_crosshair_red 255
        cl_crosshair_green 255
        cl_crosshair_blue 255

        fov_desired 120
        bind "." "toggle cl_viewmodelfovsurvivor 45 65 80 90 120 180"
        mat_hdr_level 0                 // [NOTA] no es dañino.

        bind "w" "+mfwd"
        bind "s" "+mback"
        bind "a" "+mleft"
        bind "d" "+mright"
        alias "+mfwd" "-back; +forward; alias checkfwd +forward"
        alias "+mback" "-forward; +back; alias checkback +back"
        alias "+mleft" "-moveright; +moveleft; alias checkleft +moveleft"
        alias "+mright" "-moveleft; +moveright; alias checkright +moveright"
        alias "-mfwd" "-forward; checkback; alias checkfwd none"
        alias "-mback" "-back; checkfwd; alias checkback none"
        alias "-mleft" "-moveleft; checkright; alias checkleft none"
        alias "-mright" "-moveright; checkleft; alias checkright none"
        alias "checkfwd" "none"
        alias "checkback" "none"
        alias "checkleft" "none"
        alias "checkright" "none"
        alias "none" ""

        fps_max 0
        rate 100000
        cl_cmdrate 100
        cl_updaterate 100
        cl_interp 0.0
        cl_interp_ratio 1
        m_rawinput 1
        mi_comando_personalizado 1

        bind "j" "say_team HELP, AYUDA"
        bind "g" "say_team GO GO GO"
        bind "f10" "disconnect"
        alias haymaker_on "bind MOUSE1 +haymaker; alias haymaker_toggle haymaker_off"

        cl_glow_survivor_r "0.0"
        cl_glow_survivor_g "1.0"
        cl_glow_survivor_b "0.0"
        cl_glow_survivor_health_crit_r "1.0"
        cl_glow_survivor_health_crit_g "0.0"
        cl_glow_survivor_health_crit_b "0.0"
        cl_glow_survivor_health_bleed_pulse_speed "30"

        echo "Competitive Pack cargado."

        // >>> ModLoader:spray (gestionado por ModLoader)
        cl_logofile "materials/vgui/logos/custom/mio.vtf"
        // <<< ModLoader:spray
        """;
}

public class CfgSyntaxTests
{
    [Fact]
    public void SplitsStatementsAndCommentsOutsideQuotesOnly()
    {
        var (statements, comment) = CfgSyntax.ParseLine("alias \"x\" \"a 1; b // no\"; echo hi // nota");
        Assert.Equal(2, statements.Count);
        Assert.Equal("alias", statements[0].Name);
        Assert.Equal("a 1; b // no", statements[0].Tokens[2].Value);
        Assert.Equal("echo", statements[1].Name);
        Assert.True(comment > 0);
    }

    [Fact]
    public void ReplaceValueKeepsStyleAndAlignedComment()
    {
        var line = "mat_hdr_level 0                 // nota";
        var (st, c) = CfgSyntax.ParseLine(line);
        Assert.Equal("mat_hdr_level 1                 // nota", CfgSyntax.ReplaceValue(line, st[0], c, "1"));
        var quoted = "  cl_glow_item_r \"1.0\"";
        var (st2, c2) = CfgSyntax.ParseLine(quoted);
        Assert.Equal("  cl_glow_item_r \"0.5\"", CfgSyntax.ReplaceValue(quoted, st2[0], c2, "0.5"));
    }

    [Theory]
    [InlineData(0.0, 3, "0.0")]
    [InlineData(1, 3, "1.0")]
    [InlineData(0.0394, 3, "0.039")]
    [InlineData(255, 0, "255")]
    public void FormatsNumbersInvariant(double v, int d, string expected) => Assert.Equal(expected, CfgSyntax.FormatNumber(v, d));
}

public class AutoexecDocumentTests
{
    private static readonly AutoexecCatalog Catalog = new();

    [Theory]
    [InlineData("a 1\r\nb 2\r\n")]
    [InlineData("a 1\nb 2")]
    [InlineData("")]
    [InlineData("\n\n")]
    public void RoundTripsByteIdentical(string text) => Assert.Equal(text, AutoexecDocument.Parse(text).Serialize());

    [Fact]
    public void KeepsLatin1AndBomFilesAsTheyWere()
    {
        var latin = Encoding.Latin1.GetBytes("// VIDA CRÍTICA\nfps_max 300\n");
        var doc = AutoexecDocument.FromBytes(latin);
        Assert.Contains("CRÍTICA", doc.Serialize(), StringComparison.Ordinal);
        doc.SetCvar("fps", "fps_max", "144");
        Assert.Equal(Encoding.Latin1.GetBytes("// VIDA CRÍTICA\nfps_max 144\n"), doc.ToBytes());

        byte[] bom = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("fps_max 300\n")];
        Assert.Equal(bom, AutoexecDocument.FromBytes(bom).ToBytes());
    }

    [Fact]
    public void UpdatesExistingValueInPlaceWithoutDuplicates()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        doc.SetCvar("crosshair", "cl_crosshair_red", "0");
        doc.SetCvar("crosshair", "cl_crosshair_red", "10");
        var text = doc.Serialize().ReplaceLineEndings("\n"); // the sample is CRLF or LF depending on the checkout
        Assert.Single(doc.FindCvar("cl_crosshair_red"));
        Assert.Contains("\ncl_crosshair_red 10\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("EITOX:crosshair", text, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyTheManagedLineChanges()
    {
        // The sample is CRLF or LF depending on the checkout: compare lines, not line endings.
        var before = AutoexecDocument.Parse(SampleAutoexec.Text).Serialize().ReplaceLineEndings("\n").Split('\n');
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        doc.SetCvar("crosshair", "cl_crosshair_green", "0");
        var after = doc.Serialize().ReplaceLineEndings("\n").Split('\n');
        Assert.Equal(before.Length, after.Length);
        var changed = before.Zip(after).Where(p => p.First != p.Second).ToList();
        Assert.Single(changed);
        Assert.Equal("cl_crosshair_green 0", changed[0].Second);
    }

    [Fact]
    public void MissingValueGoesToTheModuleBlockOnce()
    {
        var doc = AutoexecDocument.Parse("mi_comando 1\n");
        doc.SetCvar("glows", "cl_glow_item_r", "1.0");
        doc.SetCvar("glows", "cl_glow_item_r", "0.5");
        doc.SetCvar("glows", "cl_glow_item_g", "0.5");
        Assert.Equal(
            "mi_comando 1\n\n// >>> EITOX:glows (gestionado por EITOX)\ncl_glow_item_r \"0.5\"\ncl_glow_item_g \"0.5\"\n// <<< EITOX:glows\n",
            doc.Serialize());
    }

    [Fact]
    public void LaterOverrideIsBeatenByTheBlock()
    {
        var doc = AutoexecDocument.Parse("fps_max 300\necho x; fps_max 60\n");
        doc.SetCvar("fps", "fps_max", "144");
        Assert.Equal("144", doc.GetEffective("fps_max"));
        Assert.Contains("echo x; fps_max 60", doc.Serialize(), StringComparison.Ordinal);
    }

    [Fact]
    public void ProtectedBlocksAreNeverEdited()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        doc.SetCvar("x", "cl_logofile", "otro.vtf");
        Assert.Contains("cl_logofile \"materials/vgui/logos/custom/mio.vtf\"", doc.Serialize(), StringComparison.Ordinal);
        Assert.Equal("otro.vtf", doc.GetEffective("cl_logofile"));
    }

    [Fact]
    public void DisableThenEnableRestoresTheExactText()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        var crosshair = Catalog.Crosshair;
        Assert.Equal(6, doc.DisableLines(c => Catalog.OwnerOf(c) == crosshair));
        Assert.Empty(crosshair.Read(doc).Values);
        Assert.Contains("//EITOX-OFF crosshair 0", doc.Serialize(), StringComparison.Ordinal);
        doc.EnableLines(c => Catalog.OwnerOf(c) == crosshair);
        Assert.Equal(SampleAutoexec.Text, doc.Serialize());
    }

    [Fact]
    public void RemovingABindKeepsTheUsersLineAsAComment()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        doc.RemoveBind("j");
        Assert.Null(doc.GetEffectiveBind("j"));
        Assert.Contains("//EITOX-QUITADO bind \"j\"", doc.Serialize(), StringComparison.Ordinal);
    }
}

public class AutoexecModuleTests
{
    private static readonly AutoexecCatalog Catalog = new();

    [Fact]
    public void RecognisesTheUsersExistingConfiguration()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        var crosshair = Catalog.Crosshair.Read(doc).Values;
        Assert.Equal("0", crosshair["crosshair"]);
        Assert.Equal("255", crosshair["cl_crosshair_green"]);
        Assert.Equal("1", Catalog.Controls.Read(doc).Values[ControlsModule.NullMovement]);
        Assert.Equal("0.0", Catalog.Glows.Read(doc).Values["cl_glow_survivor_r"]);
        Assert.Equal("Respuesta rápida", LerpModule.Match(Catalog.Lerp.Read(doc).Values)?.Name);
        var binds = Catalog.Binds.Read(doc).Values;
        Assert.Equal("say_team GO GO GO", binds["bind:g"]);
        Assert.False(binds.ContainsKey("bind:w"));
        Assert.Equal("120", Catalog.Image.Read(doc).Values["fov_desired"]);
    }

    [Fact]
    public void ForeignCommandsAreKeptAndUnknownOnesFlagged()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        var game = GameCommandCatalog.FromNames(["mat_hdr_level", "echo", "bind"]);
        var analysis = Catalog.Analyze(doc, _ => null, game);
        Assert.Contains(analysis.Foreign, f => f.Name == "mat_hdr_level" && f.ExistsInGame);
        Assert.Contains(analysis.NotInGame, f => f.Name == "mi_comando_personalizado");
        Assert.DoesNotContain(analysis.Foreign, f => f.Name == "cl_logofile");
        Assert.Equal(ModuleState.Configured, analysis["crosshair"].State);
        Assert.Equal(ModuleState.NotConfigured, analysis["audio"].State);
    }

    [Fact]
    public void ApplyWritesOnlyWhatChanged()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        var desired = new Dictionary<string, string>(Catalog.Glows.Read(doc).Values) { ["cl_glow_item_r"] = "1.0", ["cl_glow_survivor_g"] = "0.5" };
        Catalog.Glows.Apply(doc, desired);
        var text = doc.Serialize();
        Assert.Contains("cl_glow_survivor_g \"0.5\"", text, StringComparison.Ordinal);
        Assert.Contains("// >>> EITOX:glows", text, StringComparison.Ordinal);
        Assert.Single(doc.FindCvar("cl_glow_item_r"));
        Assert.Single(doc.FindCvar("cl_glow_survivor_g"));
    }

    [Fact]
    public void InvalidValuesInTheFileAreReported()
    {
        var doc = AutoexecDocument.Parse("cl_crosshair_red abc\ncl_crosshair_green 400\n");
        var reading = Catalog.Crosshair.Read(doc);
        Assert.Equal(2, reading.Issues.Count);
        Assert.Equal("255", reading.Values["cl_crosshair_green"]);
        Assert.False(reading.Values.ContainsKey("cl_crosshair_red"));
        Assert.NotEmpty(Catalog.Crosshair.Validate(new Dictionary<string, string> { ["cl_crosshair_red"] = "300" }));
        Assert.NotEmpty(Catalog.Crosshair.Validate(new Dictionary<string, string> { ["cl_crosshair_size"] = "3" }));
    }

    [Fact]
    public void NullMovementOffRestoresNormalMovementKeys()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        Catalog.Controls.Apply(doc, new Dictionary<string, string> { [ControlsModule.NullMovement] = "0" });
        Assert.Equal("+forward", doc.GetEffectiveBind("w"));
        Assert.Equal("+moveright", doc.GetEffectiveBind("d"));
        Catalog.Controls.Apply(doc, new Dictionary<string, string> { [ControlsModule.NullMovement] = "1" });
        Assert.Equal("1", Catalog.Controls.Read(doc).Values[ControlsModule.NullMovement]);
        Assert.Equal(SampleAutoexec.Text.Replace("bind \"w\" \"+mfwd\"", "bind \"w\" \"+mfwd\"", StringComparison.Ordinal), doc.Serialize());
    }

    [Fact]
    public void NullMovementScriptIsWrittenIntoAnEmptyFile()
    {
        var doc = AutoexecDocument.Parse(null);
        Catalog.Controls.Apply(doc, new Dictionary<string, string> { [ControlsModule.NullMovement] = "1" });
        Assert.True(ControlsModule.IsNullMovementActive(doc));
        Assert.Equal("+mfwd", doc.GetEffectiveBind("w"));
    }

    [Fact]
    public void DisablingControlsKeepsMovementWorking()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        var before = AutoexecDocument.Parse(doc.Serialize());
        doc.DisableLines(c => Catalog.OwnerOf(c) == Catalog.Controls);
        Catalog.Controls.OnDisabled(doc, before);
        Assert.Equal("+forward", doc.GetEffectiveBind("w"));
        Assert.Equal("+back", doc.GetEffectiveBind("s"));

        Catalog.Controls.OnEnabled(doc);
        doc.EnableLines(c => Catalog.OwnerOf(c) == Catalog.Controls);
        Assert.Equal(SampleAutoexec.Text, doc.Serialize());
    }

    [Fact]
    public void BindsBuilderAddsEditsRemovesAndValidates()
    {
        var doc = AutoexecDocument.Parse(SampleAutoexec.Text);
        var desired = new Dictionary<string, string>(Catalog.Binds.Read(doc).Values);
        desired.Remove("bind:j");
        desired["bind:g"] = new BindEntry("g", BindAction.TeamMessage, "Go, go, go!").Command;
        desired["bind:b"] = new BindEntry("b", BindAction.TeamMessage, "Mis back").Command;
        Catalog.Binds.Apply(doc, desired);
        Assert.Equal("say_team Go, go, go!", doc.GetEffectiveBind("g"));
        Assert.Equal("say_team Mis back", doc.GetEffectiveBind("b"));
        Assert.Null(doc.GetEffectiveBind("j"));
        Assert.Equal("+mfwd", doc.GetEffectiveBind("w"));
        Assert.Single(doc.FindBind("g"));

        Assert.NotEmpty(Catalog.Binds.Validate(new Dictionary<string, string> { ["bind:b"] = "say_team hola; quit" }));
        Assert.NotEmpty(Catalog.Binds.Validate(new Dictionary<string, string> { ["bind:tecla"] = "say hola" }));
        Assert.Empty(Catalog.Binds.Validate(new Dictionary<string, string> { ["bind:mouse4"] = "thirdpersonshoulder" }));
    }

    [Theory]
    [InlineData(0, 1, 100, 100, 10)]
    [InlineData(0, 2, 100, 30, 66.667)]
    [InlineData(0.1, 2, 100, 100, 100)]
    public void EffectiveLerp(double interp, double ratio, double rate, double tick, double expectedMs) =>
        Assert.Equal(expectedMs, LerpModule.EffectiveLerpMs(interp, ratio, rate, tick), 2);

    [Fact]
    public void GameCatalogFindsRegisteredNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        GameCommandCatalog.Scan("\0cl_glow_item_r\0Color of glow\0+forward\0x\0"u8, names);
        Assert.Contains("cl_glow_item_r", names);
        Assert.Contains("+forward", names);
        Assert.DoesNotContain("x", names);
    }
}

public sealed class AutoexecFixture : IDisposable
{
    public AutoexecFixture()
    {
        var root = FakeSteam.CreateGame(Dir.Combine("lib"));
        Game = new GameInstallation(root, GameSource.Custom, true);
        Paths = new AppDataPaths(Dir.Combine("app"));
        var trash = new TrashBin(Paths, Log);
        Backups = new BackupStore(Paths, Log, trash);
        Journal = new TransactionJournal(Paths, Backups, trash, Log);
        Service = new AutoexecService(Game, Paths, Journal, Backups, Log);
    }

    public TempDir Dir { get; } = new();
    public GameInstallation Game { get; }
    public AppDataPaths Paths { get; }
    public MemoryOperationLog Log { get; } = new();
    public BackupStore Backups { get; }
    public TransactionJournal Journal { get; }
    public AutoexecService Service { get; }

    public void Dispose() => Dir.Dispose();
}

public class AutoexecServiceTests
{
    [Fact]
    public void MissingAutoexecIsCreatedOnFirstApply()
    {
        using var f = new AutoexecFixture();
        var snap = f.Service.Read();
        Assert.False(snap.Exists);
        Assert.All(snap.Analysis.Modules, m => Assert.Equal(ModuleState.NotConfigured, m.State));

        snap = f.Service.ApplyModule("crosshair", new Dictionary<string, string> { ["cl_crosshair_red"] = "0", ["cl_crosshair_green"] = "255" });
        Assert.True(snap.Exists);
        Assert.Equal(ModuleState.Applied, snap.Analysis["crosshair"].State);
        Assert.False(Assert.Single(f.Backups.List(), s => s.IsBaseline).Entries.Single().Existed);
    }

    [Fact]
    public void StatesFollowManualEditsAndCanGoBack()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        Assert.Equal(ModuleState.Configured, f.Service.Read().Analysis["crosshair"].State);

        var applied = f.Service.ApplyModule("crosshair", new Dictionary<string, string> { ["cl_crosshair_red"] = "0" });
        Assert.Equal(ModuleState.Applied, applied.Analysis["crosshair"].State);
        Assert.False(applied.ChangedOutsideEitox);

        File.WriteAllText(f.Game.AutoexecPath, applied.Text.Replace("cl_crosshair_red 0", "cl_crosshair_red 99", StringComparison.Ordinal));
        var edited = f.Service.Read();
        Assert.True(edited.ChangedOutsideEitox);
        Assert.Equal(ModuleState.ModifiedManually, edited.Analysis["crosshair"].State);
        Assert.Equal(ModuleState.Configured, edited.Analysis["glows"].State);

        var back = f.Service.RestoreManaged();
        Assert.Equal(applied.Text, back.Text);
        Assert.Equal(ModuleState.Applied, back.Analysis["crosshair"].State);
    }

    [Fact]
    public void CrlfAutoexecKeepsCrlfAndOnlyTheManagedLineChanges()
    {
        // CRLF on purpose, whatever line endings the checkout gave this file (autoexecs written on Windows usually have them).
        using var f = new AutoexecFixture();
        var before = SampleAutoexec.Text.ReplaceLineEndings("\r\n") + "\r\n";
        File.WriteAllText(f.Game.AutoexecPath, before);
        Assert.Equal("255", f.Service.Read().Document.GetEffective("cl_crosshair_red"));

        var applied = f.Service.ApplyModule("crosshair", new Dictionary<string, string> { ["cl_crosshair_red"] = "0" });
        Assert.Equal(ModuleState.Applied, applied.Analysis["crosshair"].State);
        Assert.False(applied.ChangedOutsideEitox);

        var after = File.ReadAllText(f.Game.AutoexecPath);
        Assert.DoesNotContain('\n', after.Replace("\r\n", string.Empty, StringComparison.Ordinal)); // no bare LF slipped in
        var oldLines = before.Split("\r\n");
        var newLines = after.Split("\r\n");
        Assert.Equal(oldLines.Length, newLines.Length);
        var changed = Assert.Single(oldLines.Zip(newLines), p => p.First != p.Second);
        Assert.Equal(("cl_crosshair_red 255", "cl_crosshair_red 0"), changed);
        Assert.Equal("0", f.Service.Read().Document.GetEffective("cl_crosshair_red"));

        // Switching the module off and on again gives back exactly the same CRLF file.
        f.Service.SetModuleEnabled("crosshair", false);
        f.Service.SetModuleEnabled("crosshair", true);
        Assert.Equal(after, File.ReadAllText(f.Game.AutoexecPath));
    }

    [Fact]
    public void ToggleOffAndOnIsLossless()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        var off = f.Service.SetModuleEnabled("glows", false);
        Assert.Equal(ModuleState.Disabled, off.Analysis["glows"].State);
        var on = f.Service.SetModuleEnabled("glows", true);
        Assert.Equal(SampleAutoexec.Text, on.Text);
    }

    [Fact]
    public void ManualSaveKeepsRecordsAndBackupsCanBeRestored()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        f.Service.ApplyModule("fps", new Dictionary<string, string> { ["fps_max"] = "240" });
        var manual = f.Service.SaveManual(File.ReadAllText(f.Game.AutoexecPath).Replace("fps_max 240", "fps_max 60", StringComparison.Ordinal));
        Assert.Equal(ModuleState.ModifiedManually, manual.Analysis["fps"].State);
        Assert.False(manual.ChangedOutsideEitox);

        var first = f.Service.Backups().Last(b => !b.IsOriginal);
        var restored = f.Service.RestoreBackup(first.Id);
        Assert.Equal(SampleAutoexec.Text, restored.Text);
    }

    [Fact]
    public void SeveralModulesAreSavedAsOneChange()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        var snap = f.Service.ApplyModules(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["fps"] = new Dictionary<string, string> { ["fps_max"] = "60" },
            ["crosshair"] = new Dictionary<string, string> { ["cl_crosshair_red"] = "0" },
        });
        Assert.Equal(ModuleState.Applied, snap.Analysis["fps"].State);
        Assert.Equal(ModuleState.Applied, snap.Analysis["crosshair"].State);
        var backup = Assert.Single(f.Service.Backups(), b => !b.IsOriginal);
        Assert.Equal(SampleAutoexec.Text, f.Service.RestoreBackup(backup.Id).Text);
    }

    [Fact]
    public void NothingIsSavedWhenOneOfTheModulesIsWrong()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        Assert.Throws<ModLoaderException>(() => f.Service.ApplyModules(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["fps"] = new Dictionary<string, string> { ["fps_max"] = "60" },
            ["crosshair"] = new Dictionary<string, string> { ["cl_crosshair_red"] = "999" },
        }));
        Assert.Equal(SampleAutoexec.Text, f.Service.Read().Text);
    }

    [Fact]
    public void DeletingTheAutoexecKeepsACopyToComeBackTo()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, "fps_max 60\n");
        var gone = f.Service.Delete();
        Assert.False(File.Exists(f.Game.AutoexecPath));
        Assert.False(gone.Exists);
        Assert.False(gone.ChangedOutsideEitox);
        var backup = f.Service.Backups().First(b => !b.IsOriginal);
        Assert.Equal("fps_max 60\n", f.Service.RestoreBackup(backup.Id).Text);
    }

    [Fact]
    public void DeletingTheAutoexecKeepsTheSpray()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        var left = f.Service.Delete();
        Assert.Equal("""
            // >>> ModLoader:spray (gestionado por ModLoader)
            cl_logofile "materials/vgui/logos/custom/mio.vtf"
            // <<< ModLoader:spray

            """.ReplaceLineEndings("\n"), left.Text);
        Assert.All(left.Analysis.Modules, m => Assert.Equal(ModuleState.NotConfigured, m.State));
    }

    [Fact]
    public void KnowsWhatTheGameRemembersFromItsOwnMenu()
    {
        using var f = new AutoexecFixture();
        Assert.Empty(f.Service.Read().Remembered);
        File.WriteAllText(Path.Combine(f.Game.CfgDir, "config.cfg"), "unbindall\nsensitivity \"1.5\"\ncl_crosshair_red \"12\"\nname \"Eito\"\nfps_max \"\"\n");
        Assert.Equal(new Dictionary<string, string> { ["sensitivity"] = "1.5", ["cl_crosshair_red"] = "12" }, f.Service.Read().Remembered);
    }

    [Fact]
    public void KnowsWhichKeysTheGameUses()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(Path.Combine(f.Game.CfgDir, "config.cfg"), "unbindall\nbind \"SPACE\" \"+jump\"\nbind \"F1\" \"Vote Yes\"\n");
        var keys = f.Service.Read().GameKeys;
        Assert.Equal("+jump", keys["space"]);
        Assert.Equal("Vote Yes", keys["f1"]);
        Assert.Equal("f3", SourceKeys.FirstFree(keys.Keys));
        Assert.Equal("f4", SourceKeys.FirstFree(["F3", "f1"]));
    }

    [Fact]
    public void APhraseTakenOffStopsWorkingInTheGameToo()
    {
        // The game writes every key in config.cfg when it closes: without its line in the autoexec, the phrase would still be there.
        const string phrase = "say_team ¡Gracias!";
        using var f = new AutoexecFixture();
        var config = Path.Combine(f.Game.CfgDir, "config.cfg");
        AutoexecSnapshot Save(params (string Key, string Command)[] keys) =>
            f.Service.ApplyModule("binds", keys.ToDictionary(k => "bind:" + k.Key, k => k.Command));

        Save(("n", phrase), ("k", "say_team Tank"));
        File.WriteAllText(config, $"bind \"n\" \"{phrase}\"\nbind \"k\" \"say_team Tank\"\n");
        var off = Save(("k", "say_team Tank"));
        Assert.Contains($"unbind \"n\" // {phrase}", off.Text, StringComparison.Ordinal);
        Assert.False(off.Analysis["binds"].Reading.Values.ContainsKey("bind:n"));
        Assert.Contains("unbind", Save(("k", "say_team Tank"), ("j", "say hola")).Text, StringComparison.Ordinal); // it stays until the game forgets

        // The player gives the key another use in the game's menu: it is theirs again.
        File.WriteAllText(config, "bind \"n\" \"+zoom\"\nbind \"k\" \"say_team Tank\"\n");
        Assert.DoesNotContain("unbind", Save(("k", "say_team Tank")).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AKeyTheGameHasForgottenIsThePlayersAgainWithoutSavingAnything()
    {
        using var f = new AutoexecFixture();
        var config = Path.Combine(f.Game.CfgDir, "config.cfg");
        f.Service.ApplyModule("binds", new Dictionary<string, string> { ["bind:n"] = "say hola", ["bind:k"] = "say adios" });
        File.WriteAllText(config, "bind \"n\" \"say hola\"\nbind \"k\" \"say adios\"\n");
        f.Service.ApplyModule("binds", new Dictionary<string, string> { ["bind:k"] = "say adios" });
        Assert.False(f.Service.ForgetFreedKeys()); // the game still has it: it must go on being freed
        Assert.Contains("unbind \"n\"", File.ReadAllText(f.Game.AutoexecPath), StringComparison.Ordinal);

        File.WriteAllText(config, "bind \"n\" \"+zoom\"\nbind \"k\" \"say adios\"\n");
        Assert.True(f.Service.ForgetFreedKeys());
        var after = f.Service.Read();
        Assert.DoesNotContain("unbind", after.Text, StringComparison.Ordinal);
        Assert.Equal("say adios", after.Document.GetEffectiveBind("k"));
        Assert.False(after.ChangedOutsideEitox);
        Assert.False(f.Service.ForgetFreedKeys());
    }

    [Fact]
    public void ForgettingKeysKeepsTheNoticeOfAChangeMadeOutside()
    {
        using var f = new AutoexecFixture();
        var config = Path.Combine(f.Game.CfgDir, "config.cfg");
        f.Service.ApplyModule("binds", new Dictionary<string, string> { ["bind:n"] = "say hola" });
        File.WriteAllText(config, "bind \"n\" \"say hola\"\n");
        f.Service.ApplyModule("binds", new Dictionary<string, string>());
        File.AppendAllText(f.Game.AutoexecPath, "mi_comando 1\n");
        File.WriteAllText(config, string.Empty);
        Assert.True(f.Service.ForgetFreedKeys());
        var after = f.Service.Read();
        Assert.Contains("mi_comando 1", after.Text, StringComparison.Ordinal);
        Assert.True(after.ChangedOutsideEitox);
    }

    [Fact]
    public void APhraseBackOnItsKeyNoLongerFreesIt()
    {
        using var f = new AutoexecFixture();
        f.Service.ApplyModule("binds", new Dictionary<string, string> { ["bind:n"] = "say hola" });
        File.WriteAllText(Path.Combine(f.Game.CfgDir, "config.cfg"), "bind \"n\" \"say hola\"\n");
        f.Service.ApplyModule("binds", new Dictionary<string, string>());
        var back = f.Service.ApplyModule("binds", new Dictionary<string, string> { ["bind:n"] = "say hola" });
        Assert.DoesNotContain("unbind", back.Text, StringComparison.Ordinal);
        Assert.Equal("say hola", back.Document.GetEffectiveBind("n"));
    }

    [Theory]
    [InlineData("+jump", "saltar")]
    [InlineData("Vote Yes", "votar que sí")]
    [InlineData("say_team GO GO", "decir «GO GO»")]
    [InlineData("haymaker_toggle", null)]
    public void SaysWhatAKeyDoesInPlainWords(string command, string? use) => Assert.Equal(use, SourceKeys.DescribeUse(command));

    [Fact]
    public void ImportAnalysesBeforeAndMergeNeverDuplicates()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        var src = f.Dir.WriteFile("amigo.cfg", "cl_crosshair_red 10\nbind \"g\" \"say_team vamos\"\nmi_otro_comando 5\nmi_comando_personalizado 1\n");
        var import = f.Service.AnalyzeImport(src);
        Assert.Contains(import.Conflicts, c => c.Setting == "cl_crosshair_red" && c.Current == "255" && c.Imported == "10");
        Assert.Contains(import.Conflicts, c => c.Setting == "Tecla G");
        Assert.Equal(["mi_otro_comando 5"], import.ForeignLines);
        Assert.Equal(SampleAutoexec.Text, File.ReadAllText(f.Game.AutoexecPath));

        var merged = f.Service.ImportMerge(import);
        Assert.Equal("10", merged.Document.GetEffective("cl_crosshair_red"));
        Assert.Single(merged.Document.FindCvar("cl_crosshair_red"));
        Assert.Single(merged.Document.FindCvar("mi_comando_personalizado"));
        Assert.Contains("mi_otro_comando 5", merged.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ImportReplaceKeepsTheSprayBlock()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        var import = f.Service.AnalyzeImport(f.Dir.WriteFile("nuevo.cfg", "fps_max 200\n"));
        var replaced = f.Service.ImportReplace(import);
        // The result follows the line endings of the current autoexec (the sample, CRLF or LF depending on the checkout).
        Assert.StartsWith("fps_max 200\n", replaced.Text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("cl_logofile", replaced.Text, StringComparison.Ordinal);
        Assert.Throws<ModLoaderException>(() => f.Service.AnalyzeImport(f.Dir.WriteFile("x.exe", "MZ")));
    }

    [Theory]
    [InlineData("\r\n", "\n")]
    [InlineData("\n", "\r\n")]
    public void ImportReplaceUsesTheLineEndingsTheAutoexecAlreadyHas(string current, string imported)
    {
        // E-12: the imported text and the kept spray block are joined, and the file keeps a single kind of line ending: the one it had.
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text.ReplaceLineEndings(current) + current);
        var import = f.Service.AnalyzeImport(f.Dir.WriteFile("nuevo.cfg", string.Join(imported, "fps_max 200", "cl_showfps 1", string.Empty)));

        f.Service.ImportReplace(import);

        var after = File.ReadAllText(f.Game.AutoexecPath);
        Assert.Contains("cl_logofile", after, StringComparison.Ordinal);
        Assert.Equal(after.ReplaceLineEndings(current), after);
    }

    [Fact]
    public void RejectsInvalidSettings()
    {
        using var f = new AutoexecFixture();
        Assert.Throws<ModLoaderException>(() => f.Service.ApplyModule("crosshair", new Dictionary<string, string> { ["cl_crosshair_red"] = "999" }));
        Assert.False(File.Exists(f.Game.AutoexecPath));
    }
}

public class AutoexecStateFileTests
{
    private static string StateFile(AutoexecFixture f)
    {
        var dir = Path.Combine(f.Paths.Config, "autoexec");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "eitox-estado.json");
    }

    [Fact]
    public void NullAppliedIsTreatedAsEmpty()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        File.WriteAllText(StateFile(f), """{ "LastWrittenSha": null, "Applied": null }""");

        Assert.Equal(ModuleState.Configured, f.Service.Read().Analysis["crosshair"].State);
        var applied = f.Service.ApplyModule("crosshair", new Dictionary<string, string> { ["cl_crosshair_red"] = "0" });
        Assert.Equal(ModuleState.Applied, applied.Analysis["crosshair"].State);
    }

    [Fact]
    public void DamagedStateKeepsACopyAndStartsOver()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        var state = StateFile(f);
        File.WriteAllText(state, "{ esto no es json");

        Assert.False(f.Service.Read().ChangedOutsideEitox);
        var copy = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(state)!, "eitox-estado.json.corrupt-*"));
        Assert.Equal("{ esto no es json", File.ReadAllText(copy));
        Assert.Contains(f.Log.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("Estado de Herramientas", StringComparison.Ordinal));

        f.Service.ApplyModule("fps", new Dictionary<string, string> { ["fps_max"] = "240" });
        Assert.Equal(ModuleState.Applied, f.Service.Read().Analysis["fps"].State);
    }

    [Fact]
    public void UnreadableStateDoesNotBreakReading()
    {
        using var f = new AutoexecFixture();
        File.WriteAllText(f.Game.AutoexecPath, SampleAutoexec.Text);
        var state = StateFile(f);
        File.WriteAllText(state, "{}");
        using (new FileStream(state, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(ModuleState.Configured, f.Service.Read().Analysis["crosshair"].State);
        }

        Assert.Contains(f.Log.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("Estado de Herramientas", StringComparison.Ordinal));
    }
}

public class InfectedVisionTests
{
    [Fact]
    public void RemovesAndRestoresTheFourTables()
    {
        using var f = new AutoexecFixture();
        var dir = Path.Combine(f.Game.GameDir, "materials", "correction");
        foreach (var t in InfectedVisionManager.TableNames)
        {
            f.Dir.WriteFile(Path.Combine(dir, t), new byte[98304]);
        }

        var vision = new InfectedVisionManager(f.Game, f.Journal, f.Log);
        Assert.Equal(InfectedVisionState.Original, vision.Status().State);
        vision.RemoveFilter();
        var removed = vision.Status();
        Assert.Equal(InfectedVisionState.FilterRemoved, removed.State);
        Assert.All(removed.Tables, t => Assert.EndsWith(".disabled", t.RenamedPath, StringComparison.Ordinal));
        vision.Restore();
        Assert.Equal(InfectedVisionState.Original, vision.Status().State);
        Assert.Empty(Directory.EnumerateFiles(dir, "*.disabled"));
    }

    [Fact]
    public void RestoresFilesRenamedByOtherTools()
    {
        using var f = new AutoexecFixture();
        var dir = Path.Combine(f.Game.GameDir, "materials", "correction");
        f.Dir.WriteFile(Path.Combine(dir, "infected.raw_VISION_OFF"), new byte[16]);
        var vision = new InfectedVisionManager(f.Game, f.Journal, f.Log);
        Assert.Equal(InfectedVisionState.Partial, vision.Status().State);
        vision.Restore();
        Assert.True(File.Exists(Path.Combine(dir, "infected.raw")));
    }
}
