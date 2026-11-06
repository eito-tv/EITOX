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

    [Fact]
    public void NoLinksMeansNoButtons() => Assert.Empty(PublicLink.Usable([("YouTube", null), ("Discord", null)]));
}
