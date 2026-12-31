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

    [Fact]
    public void DamagedSettingsStartFromDefaultsAndAreKeptAside()
    {
        using var t = new TempDir();
        var paths = new AppDataPaths(t.Combine("app"));
        var file = Path.Combine(paths.Config, "settings.json");
        File.WriteAllText(file, "{ \"CustomGamePath\": ");
        var log = new ModLoader.Logging.MemoryOperationLog();
        var store = new SettingsStore(paths, log);

        var settings = store.Load();
        Assert.Null(settings.CustomGamePath);
        Assert.NotNull(store.DamagedCopy);
        Assert.True(File.Exists(store.DamagedCopy));
        Assert.Contains(log.Entries, e => e.Operation == "ajustes" && e.Level == ModLoader.Logging.LogLevel.Warning);

        // Saving again is allowed: the damaged copy is what keeps the old content.
        settings.CustomGamePath = t.Combine("juego");
        store.Save(settings);
        Assert.Equal(t.Combine("juego"), new SettingsStore(paths).Load().CustomGamePath);
    }

    [Fact]
    public void ConfiguracionSettingsRoundTripAndOldFilesGetDefaults()
    {
        using var t = new TempDir();
        var paths = new AppDataPaths(t.Combine("app"));

        // A settings.json from before Configuración existed: the new options take their defaults.
        File.WriteAllText(Path.Combine(paths.Config, "settings.json"), "{ \"FetchWorkshopDetails\": false, \"Window\": { \"Left\": 10, \"Top\": 10, \"Width\": 1200, \"Height\": 700, \"Maximized\": false } }");
        var old = new SettingsStore(paths).Load();
        Assert.False(old.FetchWorkshopDetails);
        Assert.Equal(AfterLaunch.Close, old.AfterLaunch);
        Assert.False(old.OpenInWindow); // fills the screen, also for whoever left it in a window before
        Assert.Equal(MotionPreference.FollowWindows, old.Motion);
        Assert.Equal(1, old.UiScaleOrDefault());
        Assert.True(old.LibraryGrid);
        Assert.False(old.RailCollapsed);

        old.AfterLaunch = AfterLaunch.Minimize;
        old.OpenInWindow = true;
        old.Motion = MotionPreference.Reduced;
        old.UiScale = 1.25;
        old.RailCollapsed = true;
        old.LibraryGrid = false;
        old.LibrarySort = 2;
        new SettingsStore(paths).Save(old);

        var back = new SettingsStore(paths).Load();
        Assert.Equal(AfterLaunch.Minimize, back.AfterLaunch);
        Assert.True(back.OpenInWindow);
        Assert.Equal(MotionPreference.Reduced, back.Motion);
        Assert.Equal(1.25, back.UiScaleOrDefault());
        Assert.True(back.RailCollapsed);
        Assert.False(back.LibraryGrid);
        Assert.Equal(2, back.LibrarySort);
    }

    [Theory]
    [InlineData(0.2)]
    [InlineData(3)]
    [InlineData(double.NaN)]
    public void HandEditedScaleOutsideTheOfferedOnesFallsBackTo100(double scale) =>
        Assert.Equal(1, new AppSettings { UiScale = scale }.UiScaleOrDefault());

    [Fact]
    public void UnreadableSettingsAreNeverOverwrittenWithDefaults()
    {
        using var t = new TempDir();
        var paths = new AppDataPaths(t.Combine("app"));
        var file = Path.Combine(paths.Config, "settings.json");
        File.WriteAllText(file, "{ \"CustomGamePath\": \"C:\\\\juego\" }");
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var store = new SettingsStore(paths, new ModLoader.Logging.MemoryOperationLog());
            var settings = store.Load();
            Assert.Null(settings.CustomGamePath);
            Assert.Null(store.DamagedCopy);
            Assert.Throws<ModLoaderException>(() => store.Save(settings));
        }

        Assert.Equal("C:\\juego", new SettingsStore(paths).Load().CustomGamePath);
    }

    [Fact]
    public void SprayBlockWrittenByEitoxIsNotAnExternalChange()
    {
        // E-11: equipping a spray writes autoexec.cfg through ConfigManager; Herramientas must not call that «fuera de EITOX».
        using var t = new TempDir();
        var custom = FakeSteam.CreateGame(t.Combine("juego"), withManifest: false);
        using var ctx = ModLoaderContext.Create(new AppDataPaths(t.Combine("app")), new FakeSteam.FakeRegistry(null), new NotRunning());
        ctx.SetCustomGamePath(custom);
        var gs = ctx.RequireGame();

        gs.Autoexec.ApplyModule("fps", new Dictionary<string, string> { ["fps_max"] = "240" });
        gs.Config.ApplyBlock("spray", ["cl_logofile \"materials/vgui/logos/custom/foto.vtf\""]);
        Assert.False(gs.Autoexec.Read().ChangedOutsideEitox);

        // A real outside edit is still reported, even if EITOX writes the spray block afterwards.
        File.AppendAllText(gs.Game.AutoexecPath, "echo hola\n");
        gs.Config.ApplyBlock("spray", ["cl_logofile \"materials/vgui/logos/custom/otra.vtf\""]);
        Assert.True(gs.Autoexec.Read().ChangedOutsideEitox);
    }
}
