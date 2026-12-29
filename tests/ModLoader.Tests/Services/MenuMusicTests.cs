using ModLoader.Library;
using ModLoader.Core;
using ModLoader.Services;
using ModLoader.Services.Sounds;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

/// <summary>EITOX plays the music of the player's own game menu: the original songs or, if they ask for it, the ones their mods put in their place.</summary>
public sealed class MenuMusicTests : IDisposable
{
    private const string Songs = "sound/music/l4d2";
    private readonly TempDir _tmp = new();

    public void Dispose() => _tmp.Dispose();

    private string Game => _tmp.Path;

    private string Original(int number, string content = "original")
    {
        var path = Path.Combine(Game, "left4dead2", Songs.Replace('/', Path.DirectorySeparatorChar), $"l4d2_c{number}_pc.mp3");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content + number);
        return path;
    }

    private ModRecord Mod(string name, bool on, params (int Number, string Content)[] songs)
    {
        var path = Path.Combine(Game, "left4dead2", "addons", name + ".vpk");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var vpk = new RawVpkBuilder().AddText("materials/otra/cosa.vmt", "x");
        foreach (var (number, content) in songs)
        {
            vpk.AddText($"{Songs}/l4d2_c{number}_pc.mp3", content);
        }

        vpk.Build(path);
        return new ModRecord
        {
            Id = name,
            FileName = name + ".vpk",
            FullPath = path,
            Source = ModSource.Local,
            SizeBytes = new FileInfo(path).Length,
            ModifiedUtc = DateTime.UtcNow,
            EnabledInAddonList = on,
        };
    }

    [Fact]
    public void TheSongsAreTheOnesOfTheGameMenu()
    {
        var first = Original(1);
        var third = Original(3);

        var songs = MenuMusic.Songs(Game);

        Assert.Equal([1, 3], songs.Select(s => s.Number));
        Assert.Equal([first, third], songs.Select(s => GameMusic.Prepare(s, _tmp.Combine("cache"))));
        Assert.Equal(["la del menú de Dead Center", "la del menú de Swamp Fever"], songs.Select(s => s.Name));
        Assert.DoesNotContain(songs, s => s.FromMod);
    }

    [Fact]
    public void WithoutTheGameOrItsFilesThereIsNoMusic()
    {
        Assert.Empty(MenuMusic.Songs(null));
        Assert.Empty(MenuMusic.Songs(Game));
        Assert.Null(GameMusic.Next([], null, new Random(1)));
    }

    [Fact]
    public void AModThatIsOnChangesTheSongAndOneThatIsOffDoesNot()
    {
        Original(1);
        Original(2);
        var on = Mod("encendido", on: true, (1, "del mod"));
        var off = Mod("apagado", on: false, (2, "nadie la oye"));

        var songs = MenuMusic.Songs(Game, [off, on]);

        Assert.Equal([true, false], songs.Select(s => s.FromMod));
        Assert.Contains("encendido", songs[0].Name, StringComparison.Ordinal);
        Assert.Equal("del mod", File.ReadAllText(GameMusic.Prepare(songs[0], _tmp.Combine("cache"))!));
    }

    [Fact]
    public void OneSongFiveTimesInAModIsOneSong()
    {
        var mod = Mod("musica", on: true, (1, "igual"), (2, "igual"), (3, "igual"), (4, "igual"), (5, "igual"));

        Assert.Single(MenuMusic.Songs(Game, [mod]));
    }

    [Fact]
    public void ASongInsideThePackageThatIsInTheGameCounts()
    {
        Original(4);
        var pak = Path.Combine(Game, "mods", "pak01_dir.vpk");
        Directory.CreateDirectory(Path.GetDirectoryName(pak)!);
        new RawVpkBuilder().AddText($"{Songs}/l4d2_c4_pc.mp3", "del paquete").Build(pak);
        var mounted = Mod("en el paquete", on: false) with { Mounted = true };

        var song = Assert.Single(MenuMusic.Songs(Game, [mounted]));

        Assert.True(song.FromMod);
        Assert.Equal("del paquete", File.ReadAllText(GameMusic.Prepare(song, _tmp.Combine("cache"))!));

        // The same file left behind by a package that is no longer in the game changes nothing.
        Assert.False(Assert.Single(MenuMusic.Songs(Game)).FromMod);
    }

    [Fact]
    public void WithoutAskingForTheModsTheSongsAreTheOriginalOnes()
    {
        var path = Original(1);
        Mod("musica", on: true, (1, "del mod"));

        var song = Assert.Single(MenuMusic.Songs(Game));

        Assert.False(song.FromMod);
        Assert.Equal(path, GameMusic.Prepare(song, _tmp.Combine("cache")));
        Assert.False(new AppSettings().ModMusic);
    }

    [Fact]
    public void ADamagedModLeavesTheOriginalSong()
    {
        Original(1);
        var mod = Mod("roto", on: true, (1, "del mod"));
        File.WriteAllText(mod.FullPath, "esto no es un VPK");

        Assert.False(Assert.Single(MenuMusic.Songs(Game, [mod])).FromMod);
    }

    [Fact]
    public void OnlyTheSongThatIsPlayingStaysInTheCache()
    {
        var cache = _tmp.Combine("cache");
        var songs = MenuMusic.Songs(Game, [Mod("musica", on: true, (1, "una"), (2, "otra"))]);

        var first = GameMusic.Prepare(songs[0], cache)!;
        Assert.Equal(first, GameMusic.Prepare(songs[0], cache));
        var second = GameMusic.Prepare(songs[1], cache)!;

        Assert.Equal("otra", File.ReadAllText(second));
        Assert.Equal([second], Directory.GetFiles(cache));
    }

    [Fact]
    public void TheTitleThatArrivesLaterOrAPackageMadeAgainDoNotChangeTheMusic()
    {
        var mod = Mod("musica", on: true, (1, "una"));
        var before = Assert.Single(MenuMusic.Songs(Game, [mod]));
        var titled = mod with { Workshop = new WorkshopDetails(1, "Mi canción", null, null, null, null, null, []) };
        var moved = Mod("otro mod", on: true, (1, "una"));

        var after = Assert.Single(MenuMusic.Songs(Game, [titled]));

        Assert.Contains("Mi canción", after.Name, StringComparison.Ordinal);
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(before.Id, Assert.Single(MenuMusic.Songs(Game, [moved])).Id);
        Assert.NotEqual(before.Id, Assert.Single(MenuMusic.Songs(Game, [Mod("tercero", on: true, (1, "distinta"))])).Id);
    }

    [Fact]
    public void AModThatDisappearsIsSilenceNotAnError()
    {
        var mod = Mod("musica", on: true, (1, "una"));
        var song = Assert.Single(MenuMusic.Songs(Game, [mod]));
        File.Delete(mod.FullPath);

        Assert.Null(GameMusic.Prepare(song, _tmp.Combine("cache")));
    }

    [Fact]
    public void TheNextSongIsAnotherOneWhenThereIs()
    {
        Original(1);
        Original(2);
        Original(3);
        var songs = MenuMusic.Songs(Game);
        var random = new Random(7);

        var current = GameMusic.Next(songs, null, random);
        for (var i = 0; i < 20; i++)
        {
            var next = GameMusic.Next(songs, current, random);
            Assert.NotEqual(current, next);
            current = next;
        }

        Assert.Equal(songs[0], GameMusic.Next([songs[0]], songs[0], random));
    }

    [Theory]
    [InlineData(1, false, true)] // it has just ended for the first time: once more
    [InlineData(2, false, false)] // and now the songs of the menu
    [InlineData(2, true, true)]
    [InlineData(50, true, true)]
    public void TheWelcomeSoundsTwiceOrAlwaysIfThePlayerWants(int heard, bool always, bool again) =>
        Assert.Equal(again, MenuMusic.WelcomeAgain(heard, always));

    [Fact]
    public void TheWelcomeIsTheMusicOfTheSafeRoomAndNeverOneOfTheRest()
    {
        Original(1);
        Assert.Null(MenuMusic.Welcome(null));
        Assert.Null(MenuMusic.Welcome(Game));
        var file = Path.Combine(Game, "left4dead2", "sound", "music", "cpmusic", "prayfordeath.wav");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, WavClip.Write([1, 2], 1, 100));

        var welcome = MenuMusic.Welcome(Game)!;

        Assert.Equal(file, GameMusic.Prepare(welcome, _tmp.Combine("cache"))); // played where it is, never copied
        Assert.False(welcome.FromMod);
        Assert.DoesNotContain(welcome, MenuMusic.Songs(Game));
    }

    [Fact]
    public void ThePlayerChoosesHowOftenTheSceneChanges()
    {
        Assert.Equal(30, new AppSettings().SceneSecondsOrDefault());
        Assert.Equal(0, new AppSettings { SceneSeconds = 0 }.SceneSecondsOrDefault());
        Assert.Equal(30, new AppSettings { SceneSeconds = -7 }.SceneSecondsOrDefault());
    }

    [Theory]
    [InlineData(3, 30)] // the pace of the house, that nobody chose
    [InlineData(1, 30)] // the fastest there was is the fastest there is
    [InlineData(10, 600)]
    [InlineData(0, 0)] // another one each time EITOX opens
    public void ThePaceOfAnEarlierVersionIsKept(int minutes, int seconds)
    {
        var paths = new AppDataPaths(_tmp.Combine("datos"));
        Directory.CreateDirectory(paths.Config);
        var file = Path.Combine(paths.Config, "settings.json");
        File.WriteAllText(file, $$"""{ "SceneMinutes": {{minutes}}, "HideSprays": true }""");
        var store = new SettingsStore(paths);

        var settings = store.Load();
        Assert.Equal(seconds, settings.SceneSecondsOrDefault());
        Assert.True(settings.HideSprays);

        settings.SceneSeconds = 180; // from here on, what the player says now
        store.Save(settings);
        Assert.Equal(180, store.Load().SceneSecondsOrDefault());
        Assert.DoesNotContain("SceneMinutes", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact]
    public void WhenASongEndsTheOneOfThePlaceOnScreenComesIn()
    {
        Original(1);
        Original(2);
        var songs = MenuMusic.Songs(Game);

        Assert.Equal(2, MenuMusic.After(songs, 2, MenuMusic.For(songs, 1), new Random(1))!.Number);
        Assert.Equal(1, MenuMusic.After(songs, 2, MenuMusic.For(songs, 2), new Random(1))!.Number); // it has just sounded: another
        Assert.Equal(1, MenuMusic.After(songs, 4, MenuMusic.For(songs, 2), new Random(1))!.Number); // the game does not have it
        Assert.Null(MenuMusic.After([], 2, null, new Random(1)));
    }

    [Fact]
    public void AWaveThatIsWrittenCanBeReadAgain()
    {
        var clip = WavClip.TryRead(WavClip.Write([1, -2, 300, -400], 2, 44100))!;

        Assert.Equal([1, -2, 300, -400], clip.Samples);
        Assert.Equal((2, 44100), (clip.Channels, clip.SampleRate));
    }

    [Fact]
    public void TheVolumeGrowsAsTheEarHearsIt()
    {
        Assert.Equal(0, GameMusic.Gain(0));
        Assert.Equal(1, GameMusic.Gain(100));
        Assert.Equal(0.25, GameMusic.Gain(50), 3);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(70, 70)]
    [InlineData(-5, 40)]
    [InlineData(1000, 40)]
    public void AVolumeEditedByHandNeverGetsOutOfRange(int saved, int used) =>
        Assert.Equal(used, new AppSettings { MusicVolume = saved }.MusicVolumeOrDefault());

    [Fact]
    public void EachSceneHasTheSongOfItsCampaign()
    {
        Original(2);
        var fourth = Original(4);
        var songs = MenuMusic.Songs(Game);

        Assert.Equal(fourth, MenuMusic.For(songs, 4)?.FilePath);
        Assert.Null(MenuMusic.For(songs, 5));
    }
}
