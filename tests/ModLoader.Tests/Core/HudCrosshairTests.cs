using System.Text;
using ModLoader.Core;

namespace ModLoader.Tests.Core;

/// <summary>The crosshair goes in a file that other mods also change: nothing of theirs can be lost.</summary>
public sealed class HudCrosshairTests
{
    private const string Icon = "\t\"image1\"\r\n\t{\r\n\t\t\"ControlName\"\t\"IconPanel\"\r\n\t\t\"xpos\"\t\"0\"\r\n\t\t\"ypos\"\t\"0\"\r\n\t\t\"wide\"\t\"24\"\r\n\t\t\"tall\"\t\"24\"\r\n\t\t\"visible\"\t\"0\"\r\n\t}\r\n";
    private const string Speed = "\t\"Velocidad\"\r\n\t{\r\n\t\t\"ControlName\"\t\"ImagePanel\"\r\n\t\t\"xpos\"\t\"r84\" // a la derecha\r\n\t\t\"ypos\"\t\"r60\"\r\n\t\t\"wide\"\t\"80\"\r\n\t\t\"tall\"\t\"20\"\r\n\t\t\"visible\"\t\"1\"\r\n\t}\r\n";

    /// <summary>As the mods of the Workshop write it: comments in the lines and «\».</summary>
    private const string Dot = "\t\"CustomCrosshair\" // mira\r\n\t{\r\n\t\t\"ControlName\" \"ImagePanel\"\r\n\t\t\"xpos\" \"c-25\" // 25 a la izquierda\r\n\t\t\"ypos\" \"c-25\"\r\n\t\t\"wide\" \"50\"\r\n\t\t\"tall\" \"50\"\r\n\t\t\"visible\" \"1\"\r\n\t\t\"image\" \"gfx\\vgui\\defaultweapon\"\r\n\t}\r\n";

    private static byte[] File(params string[] parts) => Encoding.Latin1.GetBytes($"\"Resource/UI/HUD/ItemPickup.res\"\r\n{{\r\n{string.Concat(parts)}}}\r\n");

    private static string Text(byte[]? bytes) => Encoding.Latin1.GetString(bytes!);

    [Fact]
    public void TheGamesHasNone() => Assert.Empty(HudCrosshair.Read(File(Icon))!);

    [Fact]
    public void TheOneOfAModIsFoundAndWhatIsNotInTheMiddleIsNot()
    {
        var panel = Assert.Single(HudCrosshair.Read(File(Icon, Dot, Speed))!);

        Assert.Equal(("gfx/vgui/defaultweapon", 50, 50), (panel.Image, panel.Wide, panel.Tall));
    }

    [Theory]
    [InlineData("\"visible\" \"1\"", "\"visible\" \"0\"")] // switched off
    [InlineData("\"wide\" \"50\"", "\"wide\" \"640\"")] // the whole screen
    [InlineData("\"ypos\" \"c-25\"", "\"ypos\" \"c100\"")] // under the middle
    [InlineData("\"ypos\" \"c-25\"", "\"ypos\" \"215\"")]
    public void ItIsNotACrosshair(string from, string to) => Assert.Empty(HudCrosshair.Read(File(Dot.Replace(from, to, StringComparison.Ordinal)))!);

    [Fact]
    public void PuttingOursKeepsTheRestLetterByLetter()
    {
        var with = HudCrosshair.With(File(Icon, Speed), HudCrosshair.Block("eitox/mira", 32));

        Assert.Equal("eitox/mira", Assert.Single(HudCrosshair.Read(with!)!).Image);
        Assert.StartsWith(Text(File(Icon, Speed))[..^3], Text(with), StringComparison.Ordinal);
        Assert.Equal(Text(File(Icon, Speed)), Text(HudCrosshair.With(with!))); // and taking it away leaves it as it was
    }

    [Fact]
    public void ItTakesThePlaceOfTheOneThereWas()
    {
        var with = HudCrosshair.With(File(Icon, Dot, Speed), HudCrosshair.Block("eitox/mira", 16));

        Assert.Equal(("eitox/mira", "c-8", 16), HudCrosshair.Read(with!)!.Single() is var p ? (p.Image, p.X, p.Wide) : default);
        Assert.Contains(Speed, Text(with), StringComparison.Ordinal);
        Assert.DoesNotContain("defaultweapon", Text(with), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("\"a\" { \"b\" { \"xpos\" \"c-1")]
    [InlineData("\"a\"\n{\n\t\"b\"\n\t{\n")]
    public void ABrokenFileIsNotTouched(string text)
    {
        var bytes = Encoding.Latin1.GetBytes(text);

        Assert.Null(HudCrosshair.Read(bytes));
        Assert.Null(HudCrosshair.With(bytes, HudCrosshair.Block("eitox/mira", 16)));
    }

    [Fact]
    public void WithoutItsLastBraceItIsReadAsTheGameDoes()
    {
        var open = Encoding.Latin1.GetBytes(Text(File(Speed, Dot))[..^"}\r\n".Length]);

        Assert.Single(HudCrosshair.Read(open)!);
        var ours = Text(HudCrosshair.With(open, HudCrosshair.Block("eitox/mira", 32)));
        Assert.Contains(Speed, ours, StringComparison.Ordinal);
        Assert.Equal("eitox/mira", Assert.Single(HudCrosshair.Read(Encoding.Latin1.GetBytes(ours))!).Image);
    }

    [Fact]
    public void AFileUnderOursOnlyLosesItsCrosshair()
    {
        Assert.Equal(Text(File(Icon, Speed)), Text(HudCrosshair.Combine(null, File(Icon, Dot, Speed))));
        byte[] without = File(Icon, Speed), broken = Encoding.Latin1.GetBytes("{");
        Assert.Same(without, HudCrosshair.Combine(null, without));
        Assert.Same(broken, HudCrosshair.Combine(null, broken));
    }

    [Fact]
    public void OverAnotherModBothAreKept()
    {
        var ours = HudCrosshair.With(File(Icon), HudCrosshair.Block("eitox/mira", 32))!;

        var both = HudCrosshair.Combine(ours, File(Icon, Dot, Speed));

        Assert.Equal("eitox/mira", Assert.Single(HudCrosshair.Read(both)!).Image);
        Assert.Contains(Speed, Text(both), StringComparison.Ordinal);
        Assert.Equal(ours, HudCrosshair.Combine(ours, [1, 2, 3])); // not understood: ours alone
        Assert.Empty(HudCrosshair.Read(HudCrosshair.Combine(File(Icon), File(Icon, Dot)))!); // «La del juego» takes away the one of the mod
    }

    [Fact]
    public void AccentsOfAnotherModAreNotBroken()
    {
        byte[] accented = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes($"\"x\"\n{{\n{Speed.Replace("Velocidad", "Velocímetro", StringComparison.Ordinal)}}}")];

        Assert.Equal(accented, HudCrosshair.With(HudCrosshair.With(accented, HudCrosshair.Block("eitox/mira", 32))!));
    }
}
