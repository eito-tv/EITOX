using System.Net;
using ModLoader.Core;
using ModLoader.Services;
using ModLoader.Tests.Install;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

public class ContextTests
{
    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("sin red");
    }

    private sealed class NotRunning : ModLoader.Install.IGameProcessMonitor
    {
        public bool IsGameRunning() => false;
    }

    [Fact]
    public async Task ComposesFromSteamAndWorksOfflineEnd2End()
    {
        using var t = new TempDir();
        var steam = FakeSteam.CreateSteam(t);
        var root = FakeSteam.CreateGame(steam);
        new RawVpkBuilder().AddText("models/a.mdl", "a").Build(Path.Combine(root, "left4dead2", "addons", "workshop", "123456.vpk"));
        using var http = new HttpClient(new FailingHandler());
        using var ctx = ModLoaderContext.Create(new AppDataPaths(t.Combine("app")), new FakeSteam.FakeRegistry(steam), new NotRunning(), http);

        Assert.NotNull(ctx.GameServices);
        var mods = await ctx.LoadLibraryAsync();
        Assert.Single(mods);
        Assert.Contains(ctx.Memory.Entries, e => e.Operation == "workshop");
        Assert.True(File.Exists(Directory.GetFiles(ctx.Paths.Logs).Single()));
    }

    [Fact]
    public void CustomPathIsValidatedAndPersisted()
    {
        using var t = new TempDir();
        var custom = FakeSteam.CreateGame(t.Combine("portable"), withManifest: false);
        var paths = new AppDataPaths(t.Combine("app"));
        using (var ctx = ModLoaderContext.Create(paths, new FakeSteam.FakeRegistry(null), new NotRunning()))
        {
            Assert.Null(ctx.GameServices);
            Assert.Throws<ModLoaderException>(() => ctx.RequireGame());
            Assert.Throws<ModLoaderException>(() => ctx.SetCustomGamePath(t.Combine("nada")));
            ctx.SetCustomGamePath(custom);
            Assert.Equal(custom, ctx.RequireGame().Game.Root);
        }

        using var again = ModLoaderContext.Create(paths, new FakeSteam.FakeRegistry(null), new NotRunning());
        Assert.Equal(GameSource.Custom, again.RequireGame().Game.Source);
    }
}
