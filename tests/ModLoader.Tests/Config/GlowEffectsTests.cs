using System.Text.RegularExpressions;
using ModLoader.Config.Autoexec;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Config;

/// <summary>Contours that blink or go through the rainbow, played on a small copy of the game's console.</summary>
public class GlowEffectsTests
{
    private const string Rainbow = "arcoiris normal FF0000 00FF00 0000FF";
    private static readonly GlowsModule Glows = new();
    private static readonly int[] SaidFps = [30, 60, 120, 300];

    private static AutoexecDocument Apply(string text, params (string Key, string Value)[] desired)
    {
        var doc = AutoexecDocument.Parse(text);
        Apply(doc, desired);
        return doc;
    }

    private static void Apply(AutoexecDocument doc, params (string Key, string Value)[] desired)
    {
        var all = desired.ToDictionary(d => d.Key, d => d.Value, StringComparer.OrdinalIgnoreCase);
        Assert.Empty(Glows.Validate(all));
        Glows.Apply(doc, all);
    }

    private static string Colour(GameConsole console, string name = "cl_glow_survivor") =>
        $"{console.Cvars.GetValueOrDefault(name + "_r", "?")} {console.Cvars.GetValueOrDefault(name + "_g", "?")} {console.Cvars.GetValueOrDefault(name + "_b", "?")}";

    /// <summary>The colours seen, in order, and how many frames each one stays.</summary>
    private static List<(string Colour, int Frames)> Watch(GameConsole console, int frames, string name = "cl_glow_survivor")
    {
        var seen = new List<(string Colour, int Frames)>();
        for (var i = 0; i < frames; i++)
        {
            var now = Colour(console, name);
            if (seen.Count > 0 && seen[^1].Colour == now)
            {
                seen[^1] = (now, seen[^1].Frames + 1);
            }
            else
            {
                seen.Add((now, 1));
            }

            console.Advance();
        }

        return seen;
    }

    [Fact]
    public void RainbowGoesThroughItsColoursAndStartsAgain()
    {
        var console = new GameConsole();
        console.Run(Apply(string.Empty, ("@luz:survivor", Rainbow), ("@luz_fps", "160")).Serialize());
        console.Advance(200);
        var seen = Watch(console, 700);
        Assert.All(seen.Skip(1).SkipLast(1), s => Assert.Equal(60, s.Frames)); // 0.375 s at 160 FPS
        var order = seen.SkipWhile(s => s.Colour != "1.0 0.0 0.0").Select(s => s.Colour).Take(7).ToList();
        Assert.Equal(["1.0 0.0 0.0", "0.0 1.0 0.0", "0.0 0.0 1.0", "1.0 0.0 0.0", "0.0 1.0 0.0", "0.0 0.0 1.0", "1.0 0.0 0.0"], order);
    }

    [Fact]
    public void BlinkGoesFromItsOwnColourToDarkAndBack()
    {
        var console = new GameConsole();
        console.Run(Apply(string.Empty, ("cl_glow_survivor_health_low_r", "1.0"), ("cl_glow_survivor_health_low_g", "1.0"), ("@luz:health_low", "parpadeo rapido 000000")).Serialize());
        console.Advance(200);
        Assert.Equal(["0.0 0.0 0.0", "1.0 1.0 0.0"], Watch(console, 400, "cl_glow_survivor_health_low").Select(s => s.Colour).Distinct().Order());
    }

    [Fact]
    public void WhereTheServerForbidsWaitItKeepsItsOwnColourAndEnds()
    {
        var console = new GameConsole { AllowsWait = false };
        console.Run(Apply(string.Empty, ("cl_glow_survivor_r", "0.2"), ("@luz:survivor", Rainbow)).Serialize());
        Assert.Equal("0.2 0.4 1.0", Colour(console));
        Assert.Equal(0, console.Waiting);
    }

    [Fact]
    public void AServerThatForbidsItHalfwayLeavesTheOwnColour()
    {
        var console = new GameConsole();
        console.Run(Apply(string.Empty, ("@luz:survivor", Rainbow)).Serialize());
        console.Advance(330);
        console.AllowsWait = false;
        console.Advance(330);
        Assert.Equal("0.3 0.4 1.0", Colour(console));
        Assert.Equal(0, console.Waiting);
    }

    [Fact]
    public void RunningTheAutoexecAgainDoesNotDoubleThePace()
    {
        var text = Apply(string.Empty, ("@luz:survivor", Rainbow), ("@luz_fps", "160")).Serialize();
        var console = new GameConsole();
        console.Run(text);
        console.Advance(217);
        console.Run(text);
        console.Advance(300);
        Assert.Equal(1, console.Waiting);
        Assert.All(Watch(console, 500).Skip(1).SkipLast(1), s => Assert.Equal(60, s.Frames));
    }

    [Fact]
    public void EverythingMovingAtOnceFitsInTheConsole()
    {
        string[] effects = ["arcoiris rapido 12F0A7 FF8000 A000FF 0040FF FFB400 00FFFF FF00B4 FFFFFF", "parpadeo lento 123456", Rainbow];
        var desired = GlowsModule.Colors.SelectMany((c, i) => c.CvarNames(true).Select(n => (n, n.EndsWith("_r", StringComparison.Ordinal) ? "0.123" : "0.987"))
            .Append(("@luz:" + c.Id, effects[i % effects.Length]))).ToArray();
        var text = Apply(string.Empty, desired).Serialize();
        Assert.All(text.Split('\n'), line => Assert.True(line.Length <= 500, line));
        var console = new GameConsole();
        console.Run(text); // the console itself throws if a command or a name is too long
        console.Advance(1000);
        Assert.All(GlowsModule.Colors, c => Assert.True(Watch(console, 200, c.BaseName).Count > 1, c.Id));
    }

    [Fact]
    public void ReadsBackWhatItWrote()
    {
        var doc = Apply(string.Empty, ("@luz:survivor", Rainbow), ("@luz:item", "parpadeo lento FF00B4"), ("@luz_fps", "144"));
        var reading = Glows.Read(AutoexecDocument.Parse(doc.Serialize()));
        Assert.Empty(reading.Issues);
        Assert.Equal(new Dictionary<string, string> { ["@luz:survivor"] = Rainbow, ["@luz:item"] = "parpadeo lento FF00B4", ["@luz_fps"] = "144" }, reading.Values);
        var catalog = new AutoexecCatalog();
        Assert.All(doc.Commands(), c => Assert.Equal("glows", catalog.OwnerOf(c)?.Id));
        Assert.Empty(catalog.Analyze(doc, _ => null, null).Foreign);
    }

    [Fact]
    public void TakingItOffLeavesNoTrace()
    {
        var before = SampleAutoexec.Text;
        var doc = Apply(before, ("@luz:survivor", Rainbow));
        Assert.NotEqual(before, doc.Serialize());
        Apply(doc, ("@luz:survivor", string.Empty));
        Assert.Equal(before, doc.Serialize());
    }

    [Fact]
    public void AnotherColourKeepsTheEffectAndReachesTheScript()
    {
        var doc = Apply(string.Empty, ("@luz:survivor", "parpadeo normal 000000"));
        Apply(doc, ("cl_glow_survivor_r", "1.0"));
        Assert.Equal("parpadeo normal 000000", Glows.Read(doc).Values["@luz:survivor"]);
        var console = new GameConsole { AllowsWait = false };
        console.Run(doc.Serialize());
        Assert.Equal("1.0 0.4 1.0", Colour(console));
    }

    [Fact]
    public void TheColourBlindTwinMovesOnlyWhenItWearsTheSameColour()
    {
        var same = Apply(string.Empty, ("cl_glow_ability_colorblind_r", "1.0"), ("cl_glow_ability_colorblind_g", "0.0"), ("cl_glow_ability_colorblind_b", "0.0"), ("@luz:ability", "parpadeo normal 000000"));
        var other = Apply(string.Empty, ("cl_glow_ability_colorblind_r", "0.5"), ("@luz:ability", "parpadeo normal 000000"));
        foreach (var (doc, moves) in new[] { (same, true), (other, false) })
        {
            var console = new GameConsole();
            console.Run(doc.Serialize());
            console.Advance(200);
            Assert.Equal(moves, Watch(console, 200, "cl_glow_ability_colorblind").Count > 1);
        }
    }

    [Fact]
    public void AScriptChangedByHandIsReported()
    {
        var text = Apply(string.Empty, ("@luz:survivor", Rainbow)).Serialize();
        var cut = string.Join('\n', text.Split('\n').Where(l => !l.StartsWith("alias eitox_luz_a2", StringComparison.Ordinal)));
        Assert.Single(Glows.Read(AutoexecDocument.Parse(cut)).Issues);
    }

    [Theory]
    [InlineData("@luz:survivor", "arcoiris normal FF0000")]
    [InlineData("@luz:survivor", "arcoiris normal FF0000 GG0000")]
    [InlineData("@luz:survivor", "arcoiris normal 1 2 3 4 5 6 7 8 9")]
    [InlineData("@luz:survivor", "parpadeo veloz 000000")]
    [InlineData("@luz:survivor", "parpadeo rapido 000000\"; quit")]
    [InlineData("@luz:nobody", "parpadeo rapido 000000")]
    [InlineData("@luz_fps", "5")]
    public void WrongEffectsAreRejected(string key, string value) =>
        Assert.NotEmpty(Glows.Validate(new Dictionary<string, string> { [key] = value }));

    [Fact]
    public void ThePreviewUsesTheSameColoursAndPace()
    {
        var blink = GlowEffect.Blink(GlowPace.Fast);
        Assert.Equal((0xFFFF00, 0, 0xFFFF00), (blink.ColorAt(0xFFFF00, 0, 300), blink.ColorAt(0xFFFF00, 0.2, 300), blink.ColorAt(0xFFFF00, 0.4, 300)));
        var rainbow = GlowEffect.Rainbow(GlowPace.Slow, [0xFF0000, 0x00FF00]);
        Assert.Equal((0xFF0000, 0x00FF00, 0xFF0000), (rainbow.ColorAt(0x123456, 0, 120), rainbow.ColorAt(0x123456, 0.8, 120), rainbow.ColorAt(0x123456, 1.6, 120)));
        Assert.Equal(rainbow, GlowEffect.Parse(rainbow.Text));
    }

    [Fact]
    public void NoContourFlashesMoreThanThreeTimesASecond()
    {
        // Photosensitive epilepsy: at most three flashes in any second (WCAG 2.3.1). The game may run at its limit, 300 FPS,
        // whatever the player said: the script is what counts, not only the preview.
        const int limit = 300;
        foreach (var (pace, said) in Enum.GetValues<GlowPace>().SelectMany(p => SaidFps.Select(fps => (p, fps))))
        {
            var effect = GlowEffect.Blink(pace);
            var changes = Enumerable.Range(1, 1000).Count(i => effect.ColorAt(1, i / 1000.0, said) != effect.ColorAt(1, (i - 1) / 1000.0, said));
            Assert.True(changes <= 6, $"{pace}, {said}: {changes}");

            var console = new GameConsole();
            console.Run(Apply(string.Empty, ("@luz:survivor", effect.Text), ("@luz_fps", $"{said}")).Serialize());
            console.Advance(1000);
            var seen = Watch(console, limit * 10).Count - 1;
            Assert.True(seen <= 60, $"{pace}, {said}: {seen / 20.0} a second in the game");
        }
    }

    [Fact]
    public void ReadyMadeLooksAreValidAndCoverEverySituation()
    {
        Assert.NotEmpty(GlowsModule.Looks);
        foreach (var look in GlowsModule.Looks)
        {
            Assert.Equal(GlowsModule.Colors.Select(c => c.Id).Order(), look.Colors.Keys.Order());
            Assert.All(look.Effects, e => Assert.Contains(e.Key, look.Colors.Keys));
        }
    }

    [Fact]
    public void TheScriptIsReadableForWhoeverOpensTheFile()
    {
        var text = Apply(string.Empty, ("@luz:survivor", "parpadeo normal 000000"), ("@luz_fps", "120")).Serialize();
        Assert.Equal("""
            // >>> EITOX:glows (gestionado por EITOX)
            alias eitox_luz_datos "fps 120"
            alias eitox_luz_datos_survivor "parpadeo normal 000000"
            alias eitox_luz_a_ir ""
            alias eitox_luz_a_pausa "wait 56; eitox_luz_a_ir"
            alias eitox_luz_a_fijo "cl_glow_survivor_r 0.3; cl_glow_survivor_g 0.4; cl_glow_survivor_b 1.0"
            alias eitox_luz_a1 "cl_glow_survivor_r 0.3; cl_glow_survivor_g 0.4; cl_glow_survivor_b 1.0; alias eitox_luz_a_ir eitox_luz_a_fijo; eitox_luz_a_pausa; alias eitox_luz_a_ir eitox_luz_a2"
            alias eitox_luz_a2 "cl_glow_survivor_r 0.0; cl_glow_survivor_g 0.0; cl_glow_survivor_b 0.0; alias eitox_luz_a_ir eitox_luz_a_fijo; eitox_luz_a_pausa; alias eitox_luz_a_ir eitox_luz_a1"
            alias eitox_luz_a_inicio "wait 112; eitox_luz_a1"
            eitox_luz_a_inicio
            // <<< EITOX:glows

            """.ReplaceLineEndings("\n"), Regex.Replace(text, "\r", string.Empty));
    }
}
