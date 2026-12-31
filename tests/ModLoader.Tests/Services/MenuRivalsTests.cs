using ModLoader.Backgrounds;
using ModLoader.Services;
using ModLoader.Services.Opening;
using ModLoader.Tests.Install;

namespace ModLoader.Tests.Services;

/// <summary>A mod that is on and changes the same thing of the menu: the player has to know which one.</summary>
public sealed class MenuRivalsTests : IDisposable
{
    private readonly EngineFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void OnlyTheModsThatAreOnAndChangeTheSamePartCount()
    {
        _f.AddInstalled("rola.vpk", b => b.AddText(MenuLookService.Song.Files[2], "x"));
        _f.AddInstalled("apagado.vpk", b => b.AddText(MenuLookService.Song.Files[2], "x"));
        _f.AddInstalled("arma.vpk", b => b.AddText("models/a.mdl", "x"));
        var mods = _f.Scan().Select(m => m with { EnabledInAddonList = m.FileName != "apagado.vpk" }).ToList();

        Assert.Equal(["rola.vpk"], MenuRivals.Find(mods, MenuLookService.Song).Select(m => m.FileName));
        Assert.Empty(MenuRivals.Find(mods, OpeningService.Part));
    }
}
