using System.Net;
using System.Text;
using System.Text.Json;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Library;

public sealed class GameFixture : IDisposable
{
    public GameFixture()
    {
        var root = FakeSteam.CreateGame(Dir.Combine("lib"));
        Game = new GameInstallation(root, GameSource.Custom, true);
        Paths = new AppDataPaths(Dir.Combine("appdata"));
    }

    public TempDir Dir { get; } = new();
    public GameInstallation Game { get; }
    public AppDataPaths Paths { get; }
    public MemoryOperationLog Log { get; } = new();

    public string AddVpk(string relativeToAddons, Action<RawVpkBuilder> build)
    {
        var b = new RawVpkBuilder();
        build(b);
        var path = Path.Combine(Game.AddonsDir, relativeToAddons);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return b.Build(path);
    }

    public void Dispose() => Dir.Dispose();
}

public class AddonListFileTests
{
    private const string Real = "\"AddonList\"\n{\n\t\"260848171.vpk\"\t\t\"1\"\n\t\"workshop\\1087086518.vpk\"\t\t\"0\"\n}\n";

    [Fact]
    public void RoundTripsRealFormatByteForByte()
    {
        using var t = new TempDir();
        var path = t.WriteFile("addonlist.txt", Real);
        var list = AddonListFile.Load(path);
        Assert.True(list.Get("260848171.vpk"));
        Assert.False(list.Get("workshop/1087086518.vpk"));
        Assert.Equal(Real, list.Serialize());
    }

    [Fact]
    public void SetUpdatesInPlaceAndAppendsNew()
    {
        var list = new AddonListFile();
        list.Set("a.vpk", true);
        list.Set("workshop/2.vpk", false);
        list.Set("A.VPK", false);
        Assert.Equal(2, list.Entries.Count);
        Assert.False(list.Get("a.vpk"));
        Assert.Equal("workshop\\2.vpk", list.Entries[1].Key);
        Assert.True(list.Remove("workshop\\2.vpk"));
        Assert.Single(list.Entries);
    }

    [Fact]
    public void PreservesCrLf()
    {
        using var t = new TempDir();
        var path = t.WriteFile("addonlist.txt", Real.Replace("\n", "\r\n", StringComparison.Ordinal));
        Assert.Contains("\r\n", AddonListFile.Load(path).Serialize(), StringComparison.Ordinal);
    }

    [Fact]
    public void MissingFileIsEmpty() => Assert.Empty(AddonListFile.Load("Z:\\no\\addonlist.txt").Entries);
}

public class LibraryScannerTests
{
    /// <summary>The door and «Mis mods» show how far the reading is: it starts at zero, never goes back and ends with every file.</summary>
    [Fact]
    public void SaysHowManyModsItHasRead()
    {
        using var f = new GameFixture();
        for (var i = 0; i < 130; i++)
        {
            f.AddVpk($"mod{i}.vpk", b => b.AddText("models/a.mdl", "a"));
        }

        var seen = new Progress();
        new LibraryScanner(f.Paths, f.Log).Scan(f.Game, progress: seen);

        Assert.Equal(new ScanProgress(0, 130), seen.Steps[0]);
        Assert.Equal(new ScanProgress(130, 130), seen.Steps[^1]);
        Assert.Equal(seen.Steps.Select(s => s.Done).Order(), seen.Steps.Select(s => s.Done));
        Assert.InRange(seen.Steps.Count, 10, 70); // enough to look smooth, never one notice per file
    }

    private sealed class Progress : IProgress<ScanProgress>
    {
        private readonly Lock _gate = new();

        public List<ScanProgress> Steps { get; } = [];

        public void Report(ScanProgress value)
        {
            lock (_gate)
            {
                Steps.Add(value);
            }
        }
    }

    [Fact]
    public void ScansLocalAndWorkshopWithMetadataStateAndPreview()
    {
        using var f = new GameFixture();
        f.AddVpk("local_skin.vpk", b => b.AddText("addoninfo.txt", "\"AddonInfo\" { \"addontitle\" \"Piel local\" }").AddText("models/survivors/x.mdl", "m"));
        f.AddVpk("workshop/123456.vpk", b => b.AddText("sound/a.wav", "w"));
        File.WriteAllText(Path.Combine(f.Game.WorkshopDir, "123456.jpg"), "jpg");
        File.WriteAllText(f.Game.AddonListPath, "\"AddonList\"\n{\n\t\"local_skin.vpk\"\t\t\"1\"\n\t\"workshop\\123456.vpk\"\t\t\"0\"\n}\n");
        File.WriteAllBytes(Path.Combine(f.Game.AddonsDir, "broken.vpk"), new byte[20]);

        var mods = new LibraryScanner(f.Paths, f.Log).Scan(f.Game, [123456UL]);

        Assert.Equal(3, mods.Count);
        var local = mods.Single(m => m.FileName == "local_skin.vpk");
        Assert.Equal("Piel local", local.DisplayTitle);
        Assert.Equal(ModCategory.Survivor, local.Category);
        Assert.True(local.EnabledInAddonList);
        var ws = mods.Single(m => m.Source == ModSource.Workshop);
        Assert.Equal(123456UL, ws.WorkshopId);
        Assert.True(ws.Subscribed);
        Assert.False(ws.EnabledInAddonList);
        Assert.Equal("workshop\\123456.vpk", ws.AddonListKey);
        Assert.NotNull(ws.PreviewPath);
        Assert.Equal(ModCategory.Sound, ws.Category);
        var broken = mods.Single(m => m.FileName == "broken.vpk");
        Assert.False(broken.IsValid);
        Assert.NotEmpty(broken.Errors);
    }

    [Fact]
    public void CacheIsReusedAndInvalidatedOnChange()
    {
        using var f = new GameFixture();
        var path = f.AddVpk("a.vpk", b => b.AddText("addoninfo.txt", "\"AddonInfo\" { \"addontitle\" \"V1\" }"));
        var scanner = new LibraryScanner(f.Paths, f.Log);
        Assert.Equal("V1", scanner.Scan(f.Game).Single().DisplayTitle);
        Assert.True(File.Exists(Path.Combine(f.Paths.Library, "scan-cache.json")));

        new RawVpkBuilder().AddText("addoninfo.txt", "\"AddonInfo\" { \"addontitle\" \"Version dos\" }").Build(path);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
        Assert.Equal("Version dos", scanner.Scan(f.Game).Single().DisplayTitle);
    }
}

public class LibraryStoreTests
{
    private static ModRecord Mod(string id, string title, ModCategory cat = ModCategory.Other, bool? enabled = null, int minutesAgo = 0, long size = 1)
    {
        var content = cat switch
        {
            ModCategory.Sound => ModLoader.Vpk.AddonContent.Sound,
            ModCategory.Weapon => ModLoader.Vpk.AddonContent.Weapon,
            _ => ModLoader.Vpk.AddonContent.None,
        };
        return new ModRecord
        {
            Id = id, FileName = id + ".vpk", FullPath = id, Source = ModSource.Local, SizeBytes = size,
            ModifiedUtc = DateTime.UtcNow.AddMinutes(-minutesAgo), EnabledInAddonList = enabled,
            Info = new ModLoader.Vpk.AddonInfo(title, null, "Autor", null, null, [], content, null),
        };
    }

    [Fact]
    public void SearchIgnoresAccentsAndCase()
    {
        using var t = new TempDir();
        var store = new LibraryStore(new AppDataPaths(t.Path));
        var mods = new[] { Mod("a", "Camión de bomberos"), Mod("b", "Rifle") };
        Assert.Equal("a", Assert.Single(store.Query(mods, new LibraryQuery("CAMION"))).Id);
    }

    [Fact]
    public void FavoritesPersistAndFilter()
    {
        using var t = new TempDir();
        var paths = new AppDataPaths(t.Path);
        new LibraryStore(paths).SetFavorite("b", true);
        var store = new LibraryStore(paths);
        var mods = new[] { Mod("a", "A"), Mod("b", "B") };
        Assert.Equal("b", Assert.Single(store.Query(mods, new LibraryQuery(FavoritesOnly: true))).Id);
    }

    [Fact]
    public void CategoryOverrideFilterEnabledAndSort()
    {
        using var t = new TempDir();
        var store = new LibraryStore(new AppDataPaths(t.Path));
        var mods = new[] { Mod("a", "Zeta", ModCategory.Sound, true, 10, 5), Mod("b", "Alfa", ModCategory.Weapon, false, 1, 50) };
        store.SetCategory("a", ModCategory.Weapon);
        Assert.Equal(2, store.Query(mods, new LibraryQuery(Category: ModCategory.Weapon)).Count);
        Assert.Equal("a", Assert.Single(store.Query(mods, new LibraryQuery(Enabled: true))).Id);
        Assert.Equal(["b", "a"], store.Query(mods, new LibraryQuery(Sort: LibrarySort.Title)).Select(m => m.Id));
        Assert.Equal(["b", "a"], store.Query(mods, new LibraryQuery(Sort: LibrarySort.Recent)).Select(m => m.Id));
        Assert.Equal(["b", "a"], store.Query(mods, new LibraryQuery(Sort: LibrarySort.Size)).Select(m => m.Id));
    }
}

public class ConflictDetectorTests
{
    [Fact]
    public void ReportsSharedFilesButNotBenignOnes()
    {
        using var f = new GameFixture();
        f.AddVpk("a.vpk", b => b.AddText("addoninfo.txt", "A").AddText("models/survivors/coach.mdl", "a").AddText("missions/x.txt", "m"));
        f.AddVpk("b.vpk", b => b.AddText("addoninfo.txt", "B").AddText("models/survivors/coach.mdl", "b").AddText("missions/x.txt", "m"));
        f.AddVpk("c.vpk", b => b.AddText("sound/x.wav", "c"));
        var mods = new LibraryScanner(f.Paths, f.Log).Scan(f.Game);

        var conflict = Assert.Single(ConflictDetector.FindConflicts(mods));
        Assert.Equal("models/survivors/coach.mdl", conflict.InternalPath);
        Assert.Equal(ConflictKind.Model, conflict.Kind);
        Assert.Equal(["local/a.vpk", "local/b.vpk"], conflict.ModIds);
    }

    [Fact]
    public void FindsByteIdenticalDuplicatesOnly()
    {
        using var f = new GameFixture();
        var a = f.AddVpk("a.vpk", b => b.AddText("x.txt", "same"));
        File.Copy(a, Path.Combine(f.Game.WorkshopDir, "999999.vpk"));
        f.AddVpk("c.vpk", b => b.AddText("x.txt", "diff"));
        var mods = new LibraryScanner(f.Paths, f.Log).Scan(f.Game);
        var dup = Assert.Single(ConflictDetector.FindDuplicates(mods));
        Assert.Equal(2, dup.ModIds.Count);
    }

    [Theory]
    [InlineData("materials/vgui/hud/a.vtf", ConflictKind.Interface)]
    [InlineData("materials/models/a.vtf", ConflictKind.Material)]
    [InlineData("sound/a.wav", ConflictKind.Sound)]
    [InlineData("scripts/vscripts/a.nut", ConflictKind.Script)]
    [InlineData("maps/c1.bsp", ConflictKind.Map)]
    public void Classifies(string path, ConflictKind kind) => Assert.Equal(kind, ConflictDetector.Classify(path));
}

public class WorkshopClientTests
{
    private const string SampleResponse = """
        {"response":{"result":1,"resultcount":2,"publishedfiledetails":[
          {"publishedfileid":"123","result":1,"title":"Mod A","description":"desc","preview_url":"https://cdn.example/p.jpg",
           "file_url":"http://insecure.example/f.vpk","file_size":"2048","time_updated":1700000000,"tags":[{"tag":"Survivors"}]},
          {"publishedfileid":"456","result":9}
        ]}}
        """;

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return respond(request);
        }
    }

    [Theory]
    [InlineData("2045656755", 2045656755UL)]
    [InlineData("  1670648768 ", 1670648768UL)]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=2291790932", 2291790932UL)]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?searchtext=123456789&id=3444909233", 3444909233UL)]
    [InlineData("hola", null)]
    [InlineData("12345", null)]
    [InlineData("", null)]
    public void ParsesWorkshopIdsFromInput(string input, ulong? expected) => Assert.Equal(expected, WorkshopClient.ParseId(input));

    [Fact]
    public void ParsesDetailsSkipsFailedItemsAndRejectsNonHttps()
    {
        using var doc = JsonDocument.Parse(SampleResponse);
        var d = Assert.Single(WorkshopClient.ParseDetails(doc));
        Assert.Equal(123UL, d.Id);
        Assert.Equal("Mod A", d.Title);
        Assert.Equal(2048, d.FileSize);
        Assert.Equal("https://cdn.example/p.jpg", d.PreviewUrl);
        Assert.Null(d.FileUrl);
        Assert.Equal(["Survivors"], d.Tags);
    }

    [Fact]
    public async Task PostsFormToOfficialEndpoint()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(SampleResponse, Encoding.UTF8, "application/json") });
        using var http = new HttpClient(handler);
        using var t = new TempDir();
        var client = new WorkshopClient(http, new AppDataPaths(t.Path), new MemoryOperationLog());

        var result = await client.GetDetailsAsync([123, 456, 123]);

        Assert.Single(result);
        var req = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, req.Method);
        Assert.Equal(WorkshopClient.DetailsUrl, req.RequestUri!.ToString());
        Assert.Contains("itemcount=2", handler.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("publishedfileids%5B1%5D=456", handler.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PreviewIsCachedAfterFirstDownload()
    {
        var calls = 0;
        var handler = new StubHandler(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
        });
        using var http = new HttpClient(handler);
        using var t = new TempDir();
        var client = new WorkshopClient(http, new AppDataPaths(t.Path), new MemoryOperationLog());
        var details = new WorkshopDetails(1, "x", null, "https://cdn.example/p.jpg", null, null, null, []);

        var p1 = await client.GetPreviewAsync(details);
        var p2 = await client.GetPreviewAsync(details);

        Assert.Equal(p1, p2);
        Assert.Equal(1, calls);
        Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(p1!));
    }
}
