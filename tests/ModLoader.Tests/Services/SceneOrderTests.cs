using ModLoader.Services;
using ModLoader.Services.Home;

namespace ModLoader.Tests.Services;

/// <summary>Which place EITOX opens with and which one follows, as the player asked in Ajustes.</summary>
public class SceneOrderTests
{
    private static readonly string[] Places = ["parish", "nomercy", "deadcenter", "carnival"];

    [Fact]
    public void ItAlwaysOpensWithTheFirstOneAndGoesInOrder()
    {
        var settings = new AppSettings { LastScene = "deadcenter" };

        var at = SceneOrder.Opening(settings, Places);
        List<string> seen = [at];
        for (var i = 0; i < 4; i++)
        {
            seen.Add(at = SceneOrder.Step(settings, Places, at, 1));
        }

        Assert.Equal(["parish", "nomercy", "deadcenter", "carnival", "parish"], seen);
        Assert.Equal("carnival", SceneOrder.Step(settings, Places, "parish", -1));
    }

    [Fact]
    public void ThePlayerChoosesTheFirstAndTheRestKeepTheirOrder()
    {
        var settings = new AppSettings { FirstScene = "deadcenter" };

        Assert.Equal("deadcenter", SceneOrder.Opening(settings, Places));
        Assert.Equal("parish", SceneOrder.Step(settings, Places, "deadcenter", 1));
        Assert.Equal("carnival", SceneOrder.Step(settings, Places, "nomercy", 1));
        Assert.Equal("deadcenter", SceneOrder.Step(settings, Places, "carnival", 1));
    }

    [Fact]
    public void TheOneThatStaysWinsOverTheFirst() =>
        Assert.Equal("carnival", SceneOrder.Opening(new AppSettings { HomeScene = "carnival", FirstScene = "nomercy" }, Places));

    [Fact]
    public void AnotherEachTimeItOpensIsTheOneAfterTheLast()
    {
        Assert.Equal("carnival", SceneOrder.Opening(new AppSettings { SceneSeconds = 0, LastScene = "deadcenter" }, Places));
        Assert.Equal("parish", SceneOrder.Opening(new AppSettings { SceneSeconds = 0 }, Places));
    }

    [Theory]
    [InlineData("ya-no-existe")]
    [InlineData("")]
    public void APlaceThatIsNotThereIsTheFirst(string unknown)
    {
        Assert.Equal("parish", SceneOrder.Opening(new AppSettings { HomeScene = unknown }, Places));
        Assert.Equal("parish", SceneOrder.Opening(new AppSettings { FirstScene = unknown }, Places));
        Assert.Equal("parish", SceneOrder.Opening(new AppSettings { SceneSeconds = 0, LastScene = unknown }, Places));
    }

    [Fact]
    public void PrayForDeathDoesNotRepeatForeverUnlessThePlayerWantsIt() => Assert.False(new AppSettings().RepeatWelcome);
}
