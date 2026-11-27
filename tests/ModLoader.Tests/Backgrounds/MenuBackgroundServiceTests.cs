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
    public void AShortVideoKeepsItsLengthAndTheDefaultRate()
    {
        var plan = VideoPlan.For(1920, 1080, 10);

        Assert.False(plan.Trimmed);
        Assert.Equal(10, plan.Seconds);
        Assert.Equal(VideoPlan.DefaultDataRate, plan.DataRate);
        Assert.Equal((1920, 1088), (plan.Frame.OutputWidth, plan.Frame.OutputHeight));
    }

    [Fact]
    public void ALongVideoIsCutTo60SecondsAndItsRateFitsUnder100MB()
    {
        var plan = VideoPlan.For(3840, 2160, 300);

        Assert.True(plan.Trimmed);
        Assert.Equal(VideoPlan.MaxSeconds, plan.Seconds);
        Assert.True(plan.DataRate * (double)VideoPlan.MaxSeconds < VideoPlan.MaxBytes);
        Assert.Equal(1920, plan.Frame.OutputWidth);
    }

    [Fact]
    public void TheCompressorTakesOnlyTheFirstMinuteWithoutSoundAtMost30Fps()
    {
        var plan = VideoPlan.For(2560, 1440, 70);

        var args = BinkEncoder.VideoArguments("video.mp4", "out.bik", plan, plan.DataRate);

        Assert.Equal(["Bink", "video.mp4", "out.bik", "/Bink1Old"], args.Take(4));
        Assert.Contains("/Include(s-t60)", args);
        Assert.Contains("/AdjustFrameRate30", args);
        Assert.Contains("/NoSound", args);
        Assert.Contains("/Scale1920,1088", args);
        Assert.Contains($"/DataRate{plan.DataRate}", args);
    }

    [Fact]
    public void AVideoWithinTheLimitIsNotCut() =>
        Assert.DoesNotContain(BinkEncoder.VideoArguments("v.mp4", "o.bik", VideoPlan.For(1280, 720, 59), 1000), a => a.StartsWith("/Include", StringComparison.Ordinal));

    [Fact]
    public void AVideoWithoutALengthIsRefused() =>
        Assert.Equal(ErrorCode.InvalidFormat, Assert.Throws<ModLoaderException>(() => VideoPlan.For(1920, 1080, 0)).Code);
}
