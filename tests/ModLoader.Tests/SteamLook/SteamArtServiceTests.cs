using ModLoader.Core;
using ModLoader.Services.SteamLook;
using ModLoader.Steam;
using ModLoader.Tests.Install;

namespace ModLoader.Tests.SteamLook;

/// <summary>«Steam»: the pictures of the game in the library of the player.</summary>
public sealed class SteamArtServiceTests : IDisposable
{
    private const uint Eito = 111, Other = 222;

    private readonly EngineFixture _f = new();
    private readonly string _root;
    private readonly Registry _registry;
    private readonly SteamArtService _service;

    public SteamArtServiceTests()
    {
        _root = Path.Combine(_f.Paths.Root, "..", "steam-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _root = Path.GetFullPath(_root);
        Account(Eito);
        _registry = new Registry(_root) { User = Eito };
        _service = new SteamArtService(new SteamLocator(_registry), _f.Paths, _f.Journal, _f.Log);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
        _f.Dispose();
    }

    private sealed class Registry(string root) : ISteamRegistry
    {
        public uint User { get; set; }
        public string? GetSteamPath() => root;
        public uint GetActiveUser() => User;
    }

    private void Account(uint id, DateTime? used = null) =>
        File.SetLastWriteTimeUtc(Write(Path.Combine("userdata", $"{id}", "config", "localconfig.vdf"), "x"), used ?? DateTime.UtcNow);

    private string Write(string relative, string text)
    {
        var file = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        return file;
    }

    private void SignedInBefore(params (uint Id, string Name, long When, bool Last)[] users) => Write(Path.Combine("config", "loginusers.vdf"),
        "\"users\"\n{\n" + string.Concat(users.Select(u => $"\"{76561197960265728 + u.Id}\"\n{{\n\"PersonaName\"\t\"{u.Name}\"\n{(u.Last ? "\"MostRecent\"\t\"1\"\n" : "")}\"timestamp\"\t\"{u.When}\"\n}}\n")) + "}\n");

    private string Grid(string name, uint account = Eito) => Path.Combine(_root, "userdata", $"{account}", "config", "grid", name);

    private string[] InGrid() => Directory.Exists(Grid("")) ? [.. Directory.EnumerateFiles(Grid("")).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)] : [];

    private SteamArtPiece Piece(SteamArtKind kind) => _service.Read()!.Of(kind);

    [Theory]
    [InlineData(SteamArtKind.Cover, "550p.png")]
    [InlineData(SteamArtKind.Hero, "550_hero.png")]
    [InlineData(SteamArtKind.Logo, "550_logo.png")]
    [InlineData(SteamArtKind.Wide, "550.png")]
    public void EachPictureGoesWhereSteamLooksForIt(SteamArtKind kind, string file)
    {
        _service.Put(kind, [1, 2, 3]);

        Assert.Equal([file], InGrid());
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Grid(file)));
        Assert.Equal((SteamArtOwner.Mine, false), (Piece(kind).Owner, Piece(kind).HasPrevious));
    }

    [Fact]
    public void PuttingAnotherOfMineLeavesNothingBehind()
    {
        _service.Put(SteamArtKind.Cover, [1]);
        _service.Put(SteamArtKind.Cover, [2]);

        Assert.Equal([2], File.ReadAllBytes(Grid("550p.png")));
        Assert.False(Piece(SteamArtKind.Cover).HasPrevious);
        _service.Restore(SteamArtKind.Cover);
        Assert.Empty(InGrid());
        Assert.Equal(SteamArtOwner.Game, Piece(SteamArtKind.Cover).Owner);
    }

    [Fact]
    public void TheOneThePlayerPutInSteamIsKeptAndComesBack()
    {
        // Steam shows the JPG before the PNG: ours would not be seen if it stayed.
        Write(Path.GetRelativePath(_root, Grid("550p.jpg")), "la suya");
        Assert.Equal(SteamArtOwner.Player, Piece(SteamArtKind.Cover).Owner);

        _service.Put(SteamArtKind.Cover, [1]);

        Assert.Equal(["550p.png"], InGrid());
        Assert.True(Piece(SteamArtKind.Cover).HasPrevious);

        _service.Restore(SteamArtKind.Cover);
        Assert.Empty(InGrid());
        Assert.True(Piece(SteamArtKind.Cover).HasPrevious);

        _service.RestorePrevious(SteamArtKind.Cover);
        Assert.Equal(["550p.jpg"], InGrid());
        Assert.Equal("la suya", File.ReadAllText(Grid("550p.jpg")));
        Assert.Equal((SteamArtOwner.Player, false), (Piece(SteamArtKind.Cover).Owner, Piece(SteamArtKind.Cover).HasPrevious));
    }

    [Fact]
    public void WhatIsChangedInSteamAfterwardsIsThePlayers()
    {
        _service.Put(SteamArtKind.Logo, [1]);
        File.WriteAllText(Grid("550_logo.png"), "otra");

        Assert.Equal(SteamArtOwner.Player, Piece(SteamArtKind.Logo).Owner);
        _service.Restore(SteamArtKind.Logo);
        Assert.True(Piece(SteamArtKind.Logo).HasPrevious);
    }

    [Fact]
    public void TheRestOfTheFolderIsNotTouched()
    {
        foreach (var name in new[] { "220p.png", "550.json", "550_icon.png", "550_hero.jpg", "5500p.png" })
        {
            Write(Path.GetRelativePath(_root, Grid(name)), name);
        }

        _service.Put(SteamArtKind.Wide, [1]);
        _service.Restore(SteamArtKind.Wide);

        Assert.Equal(["220p.png", "550.json", "5500p.png", "550_hero.jpg", "550_icon.png"], InGrid());
    }

    [Fact]
    public void ItIsForTheAccountThatIsSignedIn()
    {
        Account(Other, DateTime.UtcNow.AddHours(1));

        _service.Put(SteamArtKind.Cover, [1]);

        Assert.True(File.Exists(Grid("550p.png", Eito)));
        Assert.False(File.Exists(Grid("550p.png", Other)));
        _registry.User = Other;
        Assert.Equal(SteamArtOwner.Game, Piece(SteamArtKind.Cover).Owner);
    }

    [Fact]
    public void WithSteamClosedItIsForTheLastOneWhoSignedIn()
    {
        Account(Other, DateTime.UtcNow.AddHours(-5));
        _registry.User = 0;
        Assert.Equal(Eito, _service.Read()!.Account.Id); // without the list of Steam, the folder used last

        SignedInBefore((Eito, "Eito", 10, false), (Other, "Juan", 20, false), (333, "Sin carpeta", 90, false));
        Assert.Equal((Other, "Juan"), (_service.Read()!.Account.Id, _service.Read()!.Account.Name));

        SignedInBefore((Eito, "Eito", 10, true), (Other, "Juan", 20, false));
        Assert.Equal(Eito, _service.Read()!.Account.Id);
    }

    [Fact]
    public void WithoutSteamOrAccountsThereIsNothingToChange()
    {
        _registry.User = 0;
        Directory.Delete(Path.Combine(_root, "userdata"), recursive: true);

        Assert.Null(_service.Read());
        Assert.Throws<ModLoaderException>(() => _service.Put(SteamArtKind.Cover, [1]));
    }

    [Theory]
    [InlineData("550/library_600x900.jpg")]
    [InlineData("550/0123abcd/library_600x900.jpg")]
    [InlineData("550/0123abcd/library_600x900_spanish.jpg")]
    [InlineData("550_library_600x900.jpg")]
    public void TheOriginalIsFoundWhereverSteamKeepsIt(string file)
    {
        Write("appcache/librarycache/550/library_hero_blur.jpg", "no");
        Write("appcache/librarycache/5501_library_600x900.jpg", "no");
        Assert.Null(Piece(SteamArtKind.Hero).Original);
        Assert.Null(Piece(SteamArtKind.Cover).Original);

        var expected = Write("appcache/librarycache/" + file, "sí");

        Assert.Equal(Path.GetFullPath(expected), Path.GetFullPath(Piece(SteamArtKind.Cover).Original!));
    }

    [Fact]
    public void WhenItCannotBeWrittenEverythingStaysAsItWas()
    {
        Write(Path.GetRelativePath(_root, Grid("550p.jpg")), "la suya");
        Directory.CreateDirectory(Grid("550p.png")); // a folder where the picture has to go

        Assert.ThrowsAny<Exception>(() => _service.Put(SteamArtKind.Cover, [1]));

        Assert.Equal("la suya", File.ReadAllText(Grid("550p.jpg")));
        Assert.Equal(SteamArtOwner.Player, Piece(SteamArtKind.Cover).Owner);
    }
}
