using ModLoader.Services;

namespace ModLoader.Tests.Services;

public class PublicLinkTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://example.com")]
    [InlineData("example.com/eito")]
    [InlineData("javascript:alert(1)")]
    public void EmptyOrUnsafeLinkHidesItsButton(string? url) => Assert.False(PublicLink.IsUsable(url));

    [Fact]
    public void HttpsLinkShowsItsButton() => Assert.True(PublicLink.IsUsable("https://www.youtube.com/@eito"));

    [Fact]
    public void OnlyFilledLinksAppearInTheirOrder()
    {
        var links = PublicLink.Usable([("YouTube", null), ("Twitch", "https://twitch.tv/eito"), ("TikTok", ""), ("X", "https://x.com/eito")]);

        Assert.Equal([("Twitch", "https://twitch.tv/eito"), ("X", "https://x.com/eito")], links);
    }

    [Theory]
    [InlineData("https://www.youtube.com/@eito_ttv", "@eito_ttv")]
    [InlineData("https://www.twitch.tv/eito_ttv/", "@eito_ttv")]
    [InlineData("https://x.com/Lixy_TTV", "@Lixy_TTV")]
    [InlineData("https://discord.gg/ReUtMYvgrx", "Entra a mi servidor")] // an invitation is not a name
    [InlineData("https://open.spotify.com/user/mwsxfj27v8s7nly1zycgg9m4a", "Mi música")] // nor is a code
    [InlineData("https://www.xbox.com/play/user/Eito%20TTV", "Eito TTV")] // its own name there has no @
    [InlineData("https://eito.example", "eito.example")]
    [InlineData("https://steamcommunity.com/id/JuanVelasco-tsx", "JuanVelasco-tsx")]
    public void AProfileIsShownByItsName(string url, string expected) => Assert.Equal(expected, PublicLink.Handle(url));

    [Fact]
    public void NoLinksMeansNoButtons() => Assert.Empty(PublicLink.Usable([("YouTube", null), ("Discord", null)]));
}
