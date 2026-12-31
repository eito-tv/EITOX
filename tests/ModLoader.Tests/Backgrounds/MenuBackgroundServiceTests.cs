using System.Text;
using ModLoader.Backgrounds;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Backgrounds;

public sealed class MenuBackgroundServiceTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly AppDataPaths _paths;
    private readonly BackupStore _backups;
    private readonly GameInstallation _game;
    private bool _gameRunning;

    public MenuBackgroundServiceTests()
    {
        _paths = new AppDataPaths(_dir.Combine("data"));
        _backups = new BackupStore(_paths, Log, new TrashBin(_paths, Log));
        _game = new GameInstallation(_dir.Combine("game"), GameSource.Custom, IsSteam: false);
        for (var i = 1; i <= MenuBackgroundService.FileCount; i++)
        {
            _dir.WriteFile($"game/left4dead2/media/l4d2_background{i:D2}.bik", Bink('i', $"steam original {i}"));
        }

        Service = new MenuBackgroundService(_game, _paths, _backups, () => _gameRunning, Log);
    }

    private MemoryOperationLog Log { get; } = new();
    private MenuBackgroundService Service { get; }

    public void Dispose() => _dir.Dispose();

    private static byte[] Bink(char revision, string body) => [.. Encoding.ASCII.GetBytes("BIK" + revision), .. Encoding.ASCII.GetBytes(body)];

    private string NewBackground(string body = "eitox background") => _dir.WriteFile($"in/{Guid.NewGuid():N}.bik", Bink('i', body));

    private Dictionary<string, string> Hashes() => Service.Targets.ToDictionary(t => t, AtomicFile.Sha256);

    [Fact]
    public void ApplyWritesTheSameVideoUnderTheFiveNamesAndNothingElse()
    {
        var before = Directory.GetFiles(Service.MediaDir).Length;
        var bik = NewBackground();

        Service.Apply(bik, "foto.png");

        var hash = AtomicFile.Sha256(bik);
        Assert.All(Service.Targets, t => Assert.Equal(hash, AtomicFile.Sha256(t)));
        Assert.Equal(before, Directory.GetFiles(Service.MediaDir).Length);
        Assert.Equal(MenuBackgroundState.Applied, Service.GetStatus().State);
        Assert.Equal("foto.png", Service.GetStatus().SourceName);
    }

    [Fact]
    public void RestoreReturnsTheSteamFilesWithTheSameHash()
    {
        var original = Hashes();
        Service.Apply(NewBackground(), "foto.png");

        Assert.Equal(MenuBackgroundRestore.Restored, Service.Restore());

        Assert.Equal(original, Hashes());
        Assert.Equal(MenuBackgroundState.Original, Service.GetStatus().State);
        Assert.False(File.Exists(Service.StoredCopyPath));
    }

    [Fact]
    public void TheOriginalsAreBackedUpOnceAndAnEitoxBackgroundIsNeverTakenForThem()
    {
        var original = Hashes();
        Service.Apply(NewBackground("first"), "a.png");
        Service.Apply(NewBackground("second"), "b.png");
        Service.Apply(NewBackground("third"), "c.png");

        var baselineEntries = _backups.List().Where(s => s.IsBaseline).SelectMany(s => s.Entries).ToList();
        Assert.Equal(MenuBackgroundService.FileCount, baselineEntries.Count);

        Service.Restore();
        Assert.Equal(original, Hashes());
    }

    [Fact]
    public void OneVideoUnderTheFiveNamesFromAnotherModIsNotBackedUpAsTheOriginal()
    {
        var foreign = Bink('i', "background from a workshop mod");
        foreach (var t in Service.Targets)
        {
            File.WriteAllBytes(t, foreign);
        }

        Assert.Equal(MenuBackgroundState.Foreign, Service.GetStatus().State);
        Service.Apply(NewBackground(), "foto.png");

        Assert.DoesNotContain(_backups.List(), s => s.IsBaseline);
        Assert.Equal(MenuBackgroundRestore.NoBackup, Service.Restore());
        Assert.Equal(MenuBackgroundState.Applied, Service.GetStatus().State);
    }

    [Fact]
    public void NothingIsWrittenWhileTheGameIsRunning()
    {
        var original = Hashes();
        _gameRunning = true;

        var ex = Assert.Throws<ModLoaderException>(() => Service.Apply(NewBackground(), "foto.png"));

        Assert.Equal(ErrorCode.GameRunning, ex.Code);
        Assert.Equal(original, Hashes());
        Assert.Empty(_backups.List());
        Assert.Equal(ErrorCode.GameRunning, Assert.Throws<ModLoaderException>(() => Service.Restore()).Code);
    }

    [Fact]
    public void AfterSteamRestoresTheOriginalsEitoxOffersToApplyAgainUntilDismissed()
    {
        var steam = Service.Targets.ToDictionary(t => t, File.ReadAllBytes);
        Service.Apply(NewBackground(), "foto.png");
        Assert.False(Service.ShouldOfferReapply());

        // «Verificar integridad de los archivos» writes the game's own files back.
        foreach (var (path, bytes) in steam)
        {
            File.WriteAllBytes(path, bytes);
        }

        Assert.Equal(MenuBackgroundState.Replaced, Service.GetStatus().State);
        Assert.True(Service.ShouldOfferReapply());

        Service.DismissReapply();
        Assert.False(Service.ShouldOfferReapply());

        Service.Reapply();
        Assert.Equal(MenuBackgroundState.Applied, Service.GetStatus().State);
        Assert.Single(_backups.List(), s => s.IsBaseline);
    }

    [Fact]
    public void ACutOffApplyIsPutBackBeforeTheNextChange()
    {
        var original = Hashes();
        var first = Service.Targets[0];
        File.Move(first, first + ".eitox-prev");
        File.WriteAllBytes(first, Bink('i', "half written"));

        Assert.Equal(MenuBackgroundState.Interrupted, Service.GetStatus().State);
        Service.RecoverInterrupted();

        Assert.Equal(original, Hashes());
        Assert.Equal(MenuBackgroundState.Original, Service.GetStatus().State);
    }

    [Theory]
    [InlineData("KB2a", ErrorCode.Unsupported)]
    [InlineData("BIKk", ErrorCode.Unsupported)]
    [InlineData("RIFF", ErrorCode.InvalidFormat)]
    public void OnlyBinkFilesTheGameCanPlayAreApplied(string header, ErrorCode expected)
    {
        var original = Hashes();
        var file = _dir.WriteFile("in/bad.bik", Encoding.ASCII.GetBytes(header + "data"));

        Assert.Equal(expected, Assert.Throws<ModLoaderException>(() => Service.Apply(file, "x")).Code);
        Assert.Equal(original, Hashes());
    }

    [Fact]
    public void ThreeBackgroundsAreSharedOutOverTheFiveFilesSoOnlyTheyAreShown()
    {
        var bg = new[] { NewBackground("uno"), NewBackground("dos"), NewBackground("tres") };

        Service.Apply([.. bg.Select((b, i) => new MenuBackgroundSource(b, $"fondo{i}.png"))]);

        var expected = Enumerable.Range(0, MenuBackgroundService.FileCount).Select(i => AtomicFile.Sha256(bg[i % 3])).ToList();
        Assert.Equal(expected, Service.Targets.Select(AtomicFile.Sha256).ToList());
        Assert.Equal(MenuBackgroundState.Applied, Service.GetStatus().State);
        Assert.Contains("fondo1.png", Service.GetStatus().SourceName, StringComparison.Ordinal);
    }

    /// <summary>«Inicio» shows what is in the menu, also when the editor was emptied or the player's file is gone.</summary>
    [Fact]
    public void ThePictureOfEachBackgroundStaysWithItUntilTheOriginalOnesComeBack()
    {
        var picture = Path.Combine(Path.GetDirectoryName(NewBackground("sitio"))!, "foto.png");
        File.WriteAllText(picture, "foto");
        Service.Apply([new MenuBackgroundSource(NewBackground("a"), "a.png", picture), new MenuBackgroundSource(NewBackground("b"), "b.bik")]);
        File.Delete(picture);
        Assert.Equal("foto", File.ReadAllText(Assert.Single(Stills)));

        Service.Reapply();
        Assert.Single(Stills);

        Service.Apply(NewBackground("c"), "c.bik");
        Assert.Empty(Stills);

        File.WriteAllText(picture, "otra");
        Service.Apply([new MenuBackgroundSource(NewBackground("d"), "d.png", picture)]);
        var kept = Assert.Single(Stills);
        Service.Restore();
        Assert.Empty(Stills);
        Assert.False(File.Exists(kept));
    }

    private IReadOnlyList<string> Stills => [.. Service.InMenu.Select(m => m.Still).OfType<string>()];

    [Fact]
    public void AddingAnotherBackgroundKeepsTheOneThatWasInTheMenuInItsPlace()
    {
        var (first, picture) = (NewBackground("primero"), _dir.WriteFile("in/foto.png", "foto primero"u8.ToArray()));
        Service.Apply([new MenuBackgroundSource(first, "primero.png", picture, Place: 3)]);
        Assert.Equal((3, "primero.png"), (Service.InMenu.Single().Place, Service.InMenu.Single().SourceName));

        // The new one goes in an earlier square, so the kept one has to change the name of its file.
        var kept = Service.InMenu.Single();
        Service.Apply([new MenuBackgroundSource(NewBackground("nuevo"), "nuevo.png", null, Place: 1), kept]);

        Assert.Equal([(1, "nuevo.png"), (3, "primero.png")], Service.InMenu.Select(m => (m.Place!.Value, m.SourceName)));
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(Service.InMenu[1].BikPath));
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(Service.Targets[1]));
        Assert.Null(Service.InMenu[0].Still);
        Assert.Equal("foto primero", File.ReadAllText(Service.InMenu[1].Still!));
        Assert.Equal(3, Directory.GetFiles(Path.GetDirectoryName(kept.BikPath)!).Length);

        Service.Apply([Service.InMenu[1]]);
        Assert.All(Service.Targets, t => Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(t)));
        Assert.Equal("foto primero", File.ReadAllText(Service.InMenu.Single().Still!));
    }

    [Fact]
    public void SeveralBackgroundsRestoreToTheSteamFilesAndComeBackAfterAVerify()
    {
        var steam = Service.Targets.ToDictionary(t => t, File.ReadAllBytes);
        var original = Hashes();
        var bg = new[] { NewBackground("a"), NewBackground("b") };
        Service.Apply([new MenuBackgroundSource(bg[0], "a.png"), new MenuBackgroundSource(bg[1], "b.mp4")]);
        var applied = Hashes();

        foreach (var (path, bytes) in steam)
        {
            File.WriteAllBytes(path, bytes);
        }

        Assert.Equal(MenuBackgroundState.Replaced, Service.GetStatus().State);
        Service.Reapply();
        Assert.Equal(applied, Hashes());

        Assert.Equal(MenuBackgroundRestore.Restored, Service.Restore());
        Assert.Equal(original, Hashes());
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(Service.StoredCopyPath)!, "*.bik"));
    }

    [Fact]
    public void ApplyingFewerBackgroundsDropsTheOldStoredCopies()
    {
        Service.Apply([.. Enumerable.Range(0, 4).Select(i => new MenuBackgroundSource(NewBackground($"x{i}"), $"{i}.png"))]);
        Service.Apply(NewBackground("solo"), "solo.png");

        Assert.Equal(["applied-1.bik"], Directory.GetFiles(Path.GetDirectoryName(Service.StoredCopyPath)!, "*.bik").Select(Path.GetFileName));
        Assert.Single(Hashes().Values.Distinct());
    }

    [Fact]
    public void MoreThanFiveBackgroundsAreRefusedWithoutTouchingTheGame()
    {
        var original = Hashes();

        Assert.Equal(ErrorCode.InvalidFormat, Assert.Throws<ModLoaderException>(() =>
            Service.Apply([.. Enumerable.Range(0, 6).Select(i => new MenuBackgroundSource(NewBackground($"y{i}"), "y"))])).Code);
        Assert.Equal(original, Hashes());
    }

    [Fact]
    public void ARecordFromBeforeSeveralBackgroundsIsStillUnderstood()
    {
        // What PR #57/#58 wrote: one hash, the copy in applied.bik, no Sources.
        var bik = NewBackground("antiguo");
        Service.Apply(bik, "viejo.png");
        var store = Path.GetDirectoryName(Service.StoredCopyPath)!;
        File.Move(Service.StoredCopyPath, Path.Combine(store, "applied.bik"));
        var hash = AtomicFile.Sha256(bik);
        var stamps = Service.Targets.Select(t => new MenuBackgroundStamp(Path.GetFullPath(t), new FileInfo(t).Length, File.GetLastWriteTimeUtc(t).Ticks));
        File.WriteAllText(Path.Combine(_paths.Config, "menu-background.json"), System.Text.Json.JsonSerializer.Serialize(new
        {
            Sha256 = hash,
            Size = new FileInfo(bik).Length,
            SourceName = "viejo.png",
            AppliedAt = DateTimeOffset.Now,
            Stamps = stamps,
        }));

        Assert.Equal(MenuBackgroundState.Applied, Service.GetStatus().State);
        Assert.True(Service.GetStatus().CanReapply);
        Service.Reapply();
        Assert.All(Service.Targets, t => Assert.Equal(hash, AtomicFile.Sha256(t)));
    }
}

public class StillPlanTests
{
    [Theory]
    [InlineData(1920, 1080, 1920, 1088)]
    [InlineData(3840, 2160, 1920, 1088)]
    [InlineData(4000, 3000, 1920, 1088)]
    [InlineData(1080, 1920, 1072, 608)]
    [InlineData(2560, 1080, 1920, 1088)]
    [InlineData(1280, 720, 1280, 720)]
    [InlineData(1366, 768, 1360, 768)]
    public void OutputSidesAreMultiplesOf16AndThePictureIsNeverEnlarged(int w, int h, int ow, int oh)
    {
        var plan = StillPlan.For(w, h);

        Assert.Equal((ow, oh), (plan.OutputWidth, plan.OutputHeight));
        Assert.Equal(0, plan.OutputWidth % StillPlan.Block);
        Assert.Equal(0, plan.OutputHeight % StillPlan.Block);
        Assert.True(plan.OutputWidth <= Math.Min(w, StillPlan.MaxWidth));
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(4000, 3000)]
    [InlineData(1080, 1920)]
    [InlineData(2560, 1080)]
    public void TheFrameHasTheOutputShapeIsCentredAndInsideThePicture(int w, int h)
    {
        var plan = StillPlan.For(w, h);

        Assert.InRange(plan.CropWidth / (double)plan.CropHeight / (plan.OutputWidth / (double)plan.OutputHeight), 0.995, 1.005);
        Assert.True(plan.CropX >= 0 && plan.CropY >= 0 && plan.CropX + plan.CropWidth <= w && plan.CropY + plan.CropHeight <= h);
        Assert.InRange(w - plan.CropWidth - (2 * plan.CropX), -1, 1);
        Assert.InRange(h - plan.CropHeight - (2 * plan.CropY), -1, 1);
    }

    [Fact]
    public void A1080pPictureBecomes1920x1088SoTheGameShowsNoPaddingStrip()
    {
        var plan = StillPlan.For(1920, 1080);

        Assert.Equal((1920, 1088), (plan.OutputWidth, plan.OutputHeight));
        Assert.Equal(1080, plan.CropHeight);
    }

    [Fact]
    public void TinyPicturesAreRefused() =>
        Assert.Equal(ErrorCode.InvalidFormat, Assert.Throws<ModLoaderException>(() => StillPlan.For(200, 100)).Code);

    [Fact]
    public void TheCompressorWritesOldBink1WithoutSound()
    {
        var plan = StillPlan.For(4000, 3000);
        var args = BinkEncoder.StillArguments("in.lst", "out.bik", plan, dataRate: null);

        Assert.Equal(["Bink", "in.lst", "out.bik"], args.Take(3));
        Assert.Contains("/Bink1Old", args);
        Assert.Contains("/NoSound", args);
        Assert.Contains($"/Crop{plan.CropX},{plan.CropY},{plan.CropWidth},{plan.CropHeight}", args);
        Assert.Contains("/Scale1920,1088", args);
        Assert.DoesNotContain(args, a => a.StartsWith("/Bink2", StringComparison.Ordinal) || a == "/Bink1");
    }
}

public class VideoPlanTests
{
    [Fact]
    public void AShortVideoIsUsedWholeAtTheLevelsBestRate()
    {
        var plan = VideoPlan.For(1920, 1080, 10);

        Assert.False(plan.Trimmed);
        Assert.True(plan.IsWhole);
        Assert.Equal(10, plan.Seconds);
        Assert.Equal(VideoQualityLevel.Of(VideoQuality.Balanced).MaxRate, plan.DataRate);
        Assert.Equal((1920, 1088), (plan.Frame.OutputWidth, plan.Frame.OutputHeight));
    }

    [Fact]
    public void TheChosenPartIsExactlyTheOneGivenToRad()
    {
        var plan = VideoPlan.For(1920, 1080, 60, start: 20, end: 35);

        Assert.Equal((20, 35), (plan.Start, plan.End));
        Assert.Contains("/Include(t20-t35)", BinkEncoder.VideoArguments("v.mp4", "o.bik", plan, plan.DataRate));
    }

    [Theory]
    [InlineData(VideoQuality.Light)]
    [InlineData(VideoQuality.Balanced)]
    [InlineData(VideoQuality.Maximum)]
    public void EachLevelStaysUnderItsSizeAndNoFileCanPass250MB(VideoQuality quality)
    {
        var level = VideoQualityLevel.Of(quality);
        foreach (var seconds in new[] { 5.0, 15, 30, 60, 300 })
        {
            var plan = VideoPlan.For(3840, 2160, seconds, quality: quality);

            Assert.True(plan.EstimatedBytes <= level.MaxBytes * VideoQualityLevel.Margin + 1);
            // The rate is a whole number of bytes per second: at the level's longest part it can be 1 under the minimum.
            Assert.True(plan.DataRate >= level.MinRate - 1);
            Assert.True(plan.Seconds <= level.MaxSeconds + 0.001);
        }

        Assert.True(level.MaxBytes <= VideoQualityLevel.HardCapBytes);
    }

    [Fact]
    public void APartLongerThanTheLevelAllowsIsShortenedFromItsStart()
    {
        var level = VideoQualityLevel.Of(VideoQuality.Light);

        var plan = VideoPlan.For(1920, 1080, 600, start: 100, end: 500, quality: VideoQuality.Light);

        Assert.True(plan.Trimmed);
        Assert.Equal(100, plan.Start);
        Assert.Equal(100 + level.MaxSeconds, plan.End, 3);
    }

    [Fact]
    public void TheCompressorAlwaysMakes30FpsWithoutSoundAndFadesTheLoop()
    {
        var plan = VideoPlan.For(2560, 1440, 70, start: 10, end: 25);

        var args = BinkEncoder.VideoArguments("video.mp4", "out.bik", plan, plan.DataRate);

        Assert.Equal(["Bink", "video.mp4", "out.bik", "/Bink1Old"], args.Take(4));
        Assert.Contains("/AdjustFrameRate30", args);
        Assert.Contains("/NoSound", args);
        Assert.Contains("/Scale1920,1088", args);
        Assert.Contains("/Brightness0,1(t10-t10.25)", args);
        Assert.Contains("/Brightness1,0(t24.75-t25)", args);
        Assert.Contains($"/DataRate{plan.DataRate}", args);
    }

    [Fact]
    public void WithoutTheFadeOrForTheWholeVideoNothingExtraIsAdded()
    {
        var plan = VideoPlan.For(1280, 720, 12, crossfade: false);

        var args = BinkEncoder.VideoArguments("v.mp4", "o.bik", plan, 1000);

        Assert.DoesNotContain(args, a => a.StartsWith("/Include", StringComparison.Ordinal) || a.StartsWith("/Brightness", StringComparison.Ordinal));
    }

    [Fact]
    public void AVideoWithoutALengthIsRefused() =>
        Assert.Equal(ErrorCode.InvalidFormat, Assert.Throws<ModLoaderException>(() => VideoPlan.For(1920, 1080, 0)).Code);
}
