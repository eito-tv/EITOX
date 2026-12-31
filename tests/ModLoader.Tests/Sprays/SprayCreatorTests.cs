using System.Buffers.Binary;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Sprays;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Sprays;

public class SprayBuilderTests
{
    [Fact]
    public void OpaqueImageUsesDxt1AndAnimatedVmtHasProxy()
    {
        var still = SprayBuilder.Build("Mi Spray!", [RgbaImage.Solid(300, 300, 10, 20, 30)]);
        Assert.Equal("mi_spray", still.Name);
        Assert.Equal(VtfFormat.Dxt1, still.Info.Format);
        Assert.Equal(256, still.Info.Width);
        Assert.DoesNotContain("AnimatedTexture", still.Vmt, StringComparison.Ordinal);

        var anim = SprayBuilder.Build("anim", [RgbaImage.Solid(64, 64, 255, 0, 0), RgbaImage.Solid(64, 64, 0, 255, 0)], new SprayOptions { Size = 128, FramesPerSecond = 12 });
        Assert.Equal(2, anim.Info.Frames);
        Assert.Contains("\"animatedtextureframerate\"\t\"12\"", anim.Vmt, StringComparison.Ordinal);
        Assert.Contains("\"animatedtextureframerate\"\t\"12\"", anim.UiVmt, StringComparison.Ordinal);
    }

    [Fact]
    public void MaterialsFollowTheGamesOwnImportFormat()
    {
        var spray = SprayBuilder.Build("logo", [RgbaImage.Solid(256, 256, 1, 2, 3)]);
        // The decal material is the one the game's own import writes: LightmappedGeneric, translucent decal, scale 0.25.
        Assert.StartsWith("\"LightmappedGeneric\"", spray.Vmt, StringComparison.Ordinal);
        Assert.Contains("\"$basetexture\"\t\"vgui/logos/custom/logo\"", spray.Vmt, StringComparison.Ordinal);
        Assert.Contains("\"$translucent\"\t\"1\"", spray.Vmt, StringComparison.Ordinal);
        Assert.Contains("\"$decal\"\t\"1\"", spray.Vmt, StringComparison.Ordinal);
        Assert.Contains("\"$decalscale\"\t\"0.250\"", spray.Vmt, StringComparison.Ordinal);
        Assert.DoesNotContain("$model", spray.Vmt, StringComparison.Ordinal);
        Assert.StartsWith("\"UnlitGeneric\"", spray.UiVmt, StringComparison.Ordinal);
        Assert.Contains("\"$basetexture\"\t\"vgui/logos/custom/logo\"", spray.UiVmt, StringComparison.Ordinal);
        Assert.Contains("\"$decalscale\"\t\"0.250\"", SprayBuilder.BuildVmt("x", null), StringComparison.Ordinal);
    }

    [Fact]
    public void AnyTransparentPixelSelectsDxt5()
    {
        var img = RgbaImage.Solid(32, 32, 255, 255, 255);
        Assert.Equal(VtfFormat.Dxt1, SprayBuilder.ChooseFormat([img]));
        img.Set(5, 5, 255, 255, 255, 254);
        Assert.Equal(VtfFormat.Dxt5, SprayBuilder.ChooseFormat([img]));
        img.Set(5, 5, 255, 255, 255, 0);
        Assert.Equal(VtfFormat.Dxt5, SprayBuilder.ChooseFormat([img]));
    }

    [Fact]
    public void LargeOutputWarnsButDoesNotFail()
    {
        var result = SprayBuilder.Build("big", [RgbaImage.Solid(64, 64, 1, 1, 1)], new SprayOptions { Size = 512, WarnAboveBytes = 1024 });
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void RejectsInvalidSizes() =>
        Assert.Throws<ModLoaderException>(() => SprayBuilder.Build("x", [RgbaImage.Solid(8, 8, 0, 0, 0)], new SprayOptions { Size = 300 }));

    [Theory]
    [InlineData(256, true, 1, VtfFormat.Dxt5)]
    [InlineData(128, false, 7, VtfFormat.Dxt1)]
    [InlineData(64, true, 3, VtfFormat.Dxt5)]
    public void EstimateMatchesTheWrittenFile(int size, bool mips, int frames, VtfFormat format)
    {
        var imgs = Enumerable.Range(0, frames).Select(_ => RgbaImage.Solid(size, size, 9, 9, 9, 128)).ToList();
        Assert.Equal(VtfFile.Write(imgs, format, mips).Length, SprayBuilder.EstimateBytes(size, mips, frames, format));
    }

    [Fact]
    public void StillImageStaysAt256WithMipmaps()
    {
        var spray = SprayBuilder.BuildForGame("foto", [RgbaImage.Solid(256, 256, 200, 10, 10, 200)], 10);
        Assert.Equal((256, 9, VtfFormat.Dxt5), (spray.Info.Width, spray.Info.MipCount, spray.Info.Format));
        Assert.Empty(spray.Warnings);
    }

    [Theory]
    [InlineData(7, 256, 1)] // 7 × 64 KB fits without mipmaps
    [InlineData(20, 160, 1)] // 20 frames fit at 160 (not a power of two, so without mipmaps): more than the 128 of before
    [InlineData(30, 128, 1)] // 30 frames fit at 128 without mipmaps
    public void AnimationPicksTheLargestSizeUnder510Kb(int frames, int expectedSize, int expectedMips)
    {
        var imgs = Enumerable.Range(0, frames).Select(i => RgbaImage.Solid(256, 256, (byte)i, 0, 0, 128)).ToList();
        var spray = SprayBuilder.BuildForGame("gif", imgs, 15);
        Assert.Equal((expectedSize, expectedMips, frames), (spray.Info.Width, spray.Info.MipCount, spray.Info.Frames));
        Assert.True(spray.Vtf.Length <= SprayBuilder.GameLimitBytes);
        Assert.Empty(spray.Warnings);
    }

    [Fact]
    public void LongAnimationKeepsEveryFrameAtALowerResolution()
    {
        var imgs = Enumerable.Range(0, 64).Select(i => RgbaImage.Solid(256, 256, (byte)i, 0, 0, 128)).ToList();
        var spray = SprayBuilder.BuildForGame("largo", imgs, 20);
        // 64 DXT5 frames do not fit at 128 (1 MB) but do at 88 (≈ 484 KB): every frame is kept, at the largest side that fits.
        Assert.Equal((88, 64), (spray.Info.Width, spray.Info.Frames));
        Assert.True(spray.Vtf.Length <= SprayBuilder.SafeLimitBytes);
        Assert.Empty(spray.Warnings);
    }

    [Fact]
    public void VeryLongAnimationDropsFramesOnlyBelow64AndKeepsItsDuration()
    {
        var imgs = Enumerable.Range(0, 200).Select(i => RgbaImage.Solid(64, 64, (byte)i, 0, 0, 128)).ToList();
        var spray = SprayBuilder.BuildForGame("larguisimo", imgs, 20);
        // 127 frames of 4 KB (+ header) is the most that fits in 510 KB at 64×64; 20 fps × 127/200 ≈ 13 fps keeps the duration.
        Assert.Equal((64, 127), (spray.Info.Width, spray.Info.Frames));
        Assert.Contains("\"animatedtextureframerate\"\t\"13\"", spray.Vmt, StringComparison.Ordinal);
        Assert.True(spray.Vtf.Length <= SprayBuilder.SafeLimitBytes);
        Assert.Contains(spray.Warnings, w => w.Contains("127 de las 200", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(5, false, 456)]   // DXT1, 5 frames: 512 does not fit (≈ 640 KB), 456 does (before: 256)
    [InlineData(8, true, 252)]    // DXT5, 8 frames at 256 = 512 KB + header: over 510, 252 fits (before: 128)
    [InlineData(24, true, 144)]   // DXT5, 24 frames: 144 (before: 128)
    [InlineData(30, false, 184)]  // DXT1, 30 frames: 184 (before: 128)
    [InlineData(100, true, 72)]   // DXT5, 100 frames: 72 (before: 64)
    public void PlanPrefersAllFramesAtLowerResolution(int frames, bool alpha, int expectedSize)
    {
        var plan = SprayBuilder.PlanForGame(frames, alpha ? VtfFormat.Dxt5 : VtfFormat.Dxt1);
        Assert.Equal(frames, plan.Frames);
        Assert.True(plan.Bytes <= SprayBuilder.SafeLimitBytes);
        Assert.Equal(expectedSize, plan.Size);
        // Nothing larger would have fitted.
        if (plan.Size < SprayBuilder.MaxSize)
        {
            Assert.True(SprayBuilder.EstimateBytes(plan.Size * 2, false, frames, alpha ? VtfFormat.Dxt5 : VtfFormat.Dxt1) > SprayBuilder.SafeLimitBytes);
        }
    }
}

public class SprayEditingTests
{
    [Fact]
    public void FlatBackgroundFillsTransparencyWithoutTouchingTheCutOut()
    {
        // A cut-out character: opaque red pixel, a soft (half transparent) edge pixel and empty pixels.
        var cut = new RgbaImage(4, 1);
        cut.Pixels[0] = 255;
        cut.Pixels[3] = 255;
        cut.Pixels[4] = 255;
        cut.Pixels[7] = 128;
        var before = (byte[])cut.Pixels.Clone();

        var pink = ImageOps.OnBackground(cut, 255, 105, 180);
        Assert.Equal((255, 0, 0, 255), (pink.Get(0, 0).R, pink.Get(0, 0).G, pink.Get(0, 0).B, pink.Get(0, 0).A));
        Assert.Equal((255, 105, 180, 255), (pink.Get(3, 0).R, pink.Get(3, 0).G, pink.Get(3, 0).B, pink.Get(3, 0).A));
        Assert.Equal(255, pink.Get(1, 0).A);
        Assert.InRange(pink.Get(1, 0).G, 50, 55); // the hair edge blends half way into the colour
        Assert.False(pink.HasTransparency());
        Assert.Equal(before, cut.Pixels); // the cut-out (and its transparency) is untouched

        // Changing the colour again and again always starts from the same cut-out: nothing degrades.
        foreach (var (r, g, b) in new[] { ((byte)0, (byte)0, (byte)0), ((byte)255, (byte)255, (byte)255), ((byte)30, (byte)200, (byte)90) })
        {
            _ = ImageOps.OnBackground(cut, r, g, b);
        }

        Assert.Equal(pink.Pixels, ImageOps.OnBackground(cut, 255, 105, 180).Pixels);
    }

    [Fact]
    public void PlaceMovesAndScalesOnTheCanvas()
    {
        var img = ImageOps.Place(RgbaImage.Solid(10, 10, 0, 255, 0), 64, 64, 2, 2, 30, 30);
        Assert.Equal(0, img.Get(29, 29).A);
        Assert.Equal((0, 255, 0, 255), (img.Get(30, 30).R, img.Get(30, 30).G, img.Get(30, 30).B, img.Get(30, 30).A));
        Assert.Equal(255, img.Get(49, 49).A);
        Assert.Equal(0, img.Get(50, 50).A);

        // Partly outside: only the visible part is drawn.
        var cut = ImageOps.Place(RgbaImage.Solid(10, 10, 0, 0, 255), 16, 16, 1, 1, -5, 12);
        Assert.Equal(255, cut.Get(0, 15).A);
        Assert.Equal(0, cut.Get(5, 15).A);
    }

    [Fact]
    public void TrimUsesTheSameRectangleForEveryFrame()
    {
        var a = new RgbaImage(20, 20);
        var b = new RgbaImage(20, 20);
        a.Set(2, 3, 255, 0, 0, 255);
        b.Set(10, 15, 0, 255, 0, 255);

        var trimmed = ImageOps.TrimTransparent([a, b]);

        Assert.All(trimmed, f => Assert.Equal((9, 13), (f.Width, f.Height)));
        Assert.Equal(255, trimmed[0].Get(0, 0).A);
        Assert.Equal(255, trimmed[1].Get(8, 12).A);
    }

    [Fact]
    public void TrimLeavesAnEmptyImageAlone()
    {
        var empty = new RgbaImage(8, 8);
        Assert.Same(empty, Assert.Single(ImageOps.TrimTransparent([empty])));
    }

    [Fact]
    public void BackgroundRemovalFloodsFromTheBorderOnly()
    {
        // White background, red square, and a white hole inside the square that must stay (not connected to the border).
        var img = RgbaImage.Solid(40, 40, 250, 250, 250);
        for (var y = 10; y < 30; y++)
        {
            for (var x = 10; x < 30; x++)
            {
                img.Set(x, y, 220, 20, 20, 255);
            }
        }

        img.Set(20, 20, 250, 250, 250, 255);
        img.Set(0, 0, 245, 252, 248, 255); // slight noise in the background is still background

        var result = Assert.Single(BackgroundRemover.Remove([img]));

        Assert.Equal(0, result.Get(0, 0).A);
        Assert.Equal(0, result.Get(5, 35).A);
        Assert.Equal(255, result.Get(15, 15).A);
        Assert.Equal(255, result.Get(20, 20).A);
        Assert.Equal(250, img.Get(5, 35).R); // the input is untouched
        Assert.Equal(255, img.Get(5, 35).A);
    }

    [Fact]
    public void BackgroundRemovalUsesTheFirstFramesColourForAll()
    {
        var f1 = RgbaImage.Solid(8, 8, 0, 0, 0);
        var f2 = RgbaImage.Solid(8, 8, 0, 0, 0);
        f2.Set(0, 0, 255, 255, 0, 255);
        var result = BackgroundRemover.Remove([f1, f2]);
        Assert.All(result[0].Pixels.Where((_, i) => i % 4 == 3), a => Assert.Equal(0, a));
        Assert.Equal(255, result[1].Get(0, 0).A);
        Assert.Equal(0, result[1].Get(4, 4).A);
    }

    [Fact]
    public void AlreadyTransparentBorderIsKept()
    {
        var img = new RgbaImage(8, 8);
        img.Set(4, 4, 10, 10, 10, 255);
        Assert.Null(BackgroundRemover.EstimateBackground(img));
        Assert.Equal(img.Pixels, Assert.Single(BackgroundRemover.Remove([img])).Pixels);
    }
}

public class VtfReadTests
{
    [Fact]
    public void ReadsVtf73WithResourceDirectory()
    {
        // Turn a 7.2 file into a 7.3 one: one resource entry (high-res image, tag 0x30) right after the 80-byte header.
        var frame = RgbaImage.Solid(16, 16, 0, 0, 255);
        var v72 = VtfFile.Write([frame], VtfFormat.Dxt1, mipmaps: false);
        var v73 = new byte[v72.Length + 8];
        v72.AsSpan(0, 80).CopyTo(v73);
        v72.AsSpan(80).CopyTo(v73.AsSpan(88));
        BinaryPrimitives.WriteUInt32LittleEndian(v73.AsSpan(8), 3);
        BinaryPrimitives.WriteUInt32LittleEndian(v73.AsSpan(12), 88);
        BinaryPrimitives.WriteUInt32LittleEndian(v73.AsSpan(68), 1);
        v73[80] = 0x30;
        BinaryPrimitives.WriteUInt32LittleEndian(v73.AsSpan(84), 88);

        Assert.Equal(frame.Pixels, Assert.Single(VtfFile.ReadFrames(v73)).Pixels);
    }

    [Fact]
    public void ReadsVtf71WithoutLowResImageAndOddWidth()
    {
        // Like sprays made by other tools: 7.1, 64-byte header, low-res DXT1 of 0×0, one mip, width not a power of two.
        var px = RgbaImage.Solid(20, 8, 255, 0, 0);
        var data = Dxt.Compress(px, dxt5: false);
        var vtf = new byte[64 + data.Length];
        "VTF\0"u8.CopyTo(vtf);
        BinaryPrimitives.WriteUInt32LittleEndian(vtf.AsSpan(4), 7);
        BinaryPrimitives.WriteUInt32LittleEndian(vtf.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(vtf.AsSpan(12), 64);
        BinaryPrimitives.WriteUInt16LittleEndian(vtf.AsSpan(16), 20);
        BinaryPrimitives.WriteUInt16LittleEndian(vtf.AsSpan(18), 8);
        BinaryPrimitives.WriteUInt16LittleEndian(vtf.AsSpan(24), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(vtf.AsSpan(52), (uint)VtfFormat.Dxt1);
        vtf[56] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(vtf.AsSpan(57), (uint)VtfFormat.Dxt1);
        data.CopyTo(vtf.AsSpan(64));

        Assert.Equal(px.Pixels, Assert.Single(VtfFile.ReadFrames(vtf)).Pixels);
    }
}

public class SprayInstallerTests
{
    private static (SprayInstaller Installer, TrashBin Trash, string GameDir) NewInstaller(TempDir t)
    {
        var root = FakeSteam.CreateGame(t.Combine("lib"));
        var game = new GameInstallation(root, GameSource.Custom, true);
        var log = new MemoryOperationLog();
        var paths = new AppDataPaths(t.Combine("app"));
        var trash = new TrashBin(paths, log);
        var journal = new TransactionJournal(paths, new BackupStore(paths, log, trash), trash, log);
        return (new SprayInstaller(game, paths, journal, trash, log), trash, game.GameDir);
    }

    private static SprayResult Spray(string name, byte red = 9) => SprayBuilder.Build(name, [RgbaImage.Solid(64, 64, red, 9, 9)], new SprayOptions { Size = 64 });

    [Fact]
    public void InstallWritesTheGameFormatAndACollectionCopy()
    {
        using var t = new TempDir();
        var (installer, _, gameDir) = NewInstaller(t);
        var spray = Spray("logo");

        var lines = installer.Install(spray);

        Assert.Equal("cl_logofile \"materials/vgui/logos/custom/logo.vtf\"", Assert.Single(lines));
        Assert.Equal(spray.Vtf, File.ReadAllBytes(Path.Combine(installer.CustomDir, "logo.vtf")));
        Assert.Equal(spray.Vmt, File.ReadAllText(Path.Combine(installer.CustomDir, "logo.vmt")));
        Assert.Equal(spray.UiVmt, File.ReadAllText(Path.Combine(installer.MenuDir, "logo.vmt")));
        Assert.Equal(spray.Vtf, File.ReadAllBytes(Path.Combine(gameDir, "sprays", "logo.vtf")));
        var listed = Assert.Single(installer.ListLibrary());
        Assert.Equal(("logo", true, spray.Vtf.Length), (listed.Name, listed.InstalledByEitox, (int)listed.Bytes));
        Assert.Equal(ErrorCode.Conflict, Assert.Throws<ModLoaderException>(() => installer.Install(spray)).Code);
    }

    [Fact]
    public void FreeNameSkipsEveryNameAlreadyTakenWhoeverMadeIt()
    {
        using var t = new TempDir();
        var (installer, _, _) = NewInstaller(t);
        Assert.Equal("mi_spray", installer.FreeName());

        installer.Install(Spray("mi_spray"));
        Assert.Equal("mi_spray_2", installer.FreeName());

        // Another program's file, in only one of the four places a spray uses, and in another case.
        Directory.CreateDirectory(installer.MenuDir);
        File.WriteAllText(Path.Combine(installer.MenuDir, "MI_SPRAY_2.vmt"), "de otro programa");
        Assert.Equal("mi_spray_3", installer.FreeName());

        installer.Install(Spray(installer.FreeName()));
        Assert.Equal("de otro programa", File.ReadAllText(Path.Combine(installer.MenuDir, "MI_SPRAY_2.vmt")));
    }

    [Fact]
    public void FreeNameSkipsASprayOfTheOlderLayout()
    {
        using var t = new TempDir();
        var (installer, _, _) = NewInstaller(t);
        var old = Spray("mi_spray");
        Directory.CreateDirectory(installer.LogosDir);
        var vtf = Path.Combine(installer.LogosDir, "mi_spray.vtf");
        var vmt = Path.Combine(installer.LogosDir, "mi_spray.vmt");
        File.WriteAllBytes(vtf, old.Vtf);
        File.WriteAllText(vmt, old.Vmt);
        var registry = Path.Combine(t.Combine("app"), "config", "sprays.json");
        Directory.CreateDirectory(Path.GetDirectoryName(registry)!);
        File.WriteAllText(registry, System.Text.Json.JsonSerializer.Serialize(new[] { new InstalledSpray("mi_spray", AtomicFile.Sha256(vtf), AtomicFile.Sha256(vmt), DateTimeOffset.Now) }));

        Assert.Equal("mi_spray_2", installer.FreeName());
    }

    [Theory]
    [InlineData("Corazón Ñandú", "corazon_nandu")]
    [InlineData("  Mi Spray 1 ", "mi_spray_1")]
    [InlineData("../../fuera", "fuera")]
    [InlineData("日本", "spray")]
    [InlineData("gato \uD83D", "gato_")] // half an emoji
    [InlineData(null, "spray")]
    public void NamesKeepTheirLettersWithoutAccents(string? typed, string expected) => Assert.Equal(expected, SprayBuilder.SanitizeName(typed));

    [Theory]
    [InlineData("nul")]
    [InlineData("CON")]
    [InlineData("com1")]
    public void NamesReservedByWindowsAreNeverUsed(string typed) => Assert.Equal(typed.ToLowerInvariant() + "_", SprayBuilder.SanitizeName(typed));

    [Fact]
    public void ListLibraryCreatesTheFolderAndListsForeignSprays()
    {
        using var t = new TempDir();
        var (installer, _, _) = NewInstaller(t);
        Assert.False(Directory.Exists(installer.SpraysDir));

        Assert.Empty(installer.ListLibrary());
        Assert.True(Directory.Exists(installer.SpraysDir));

        File.WriteAllText(Path.Combine(installer.SpraysDir, "Bocchi.vtf"), "otro programa");
        File.WriteAllText(Path.Combine(installer.SpraysDir, "notas.txt"), "no es un spray");
        var foreign = Assert.Single(installer.ListLibrary());
        Assert.Equal(("Bocchi", false), (foreign.Name, foreign.InstalledByEitox));
    }

    [Fact]
    public void ReplaceOwnSprayButNeverAForeignOrModifiedOne()
    {
        using var t = new TempDir();
        var (installer, _, _) = NewInstaller(t);
        installer.Install(Spray("logo"));
        var v2 = Spray("logo", 200);
        installer.Install(v2, replaceOwn: true);
        Assert.Equal(v2.Vtf, File.ReadAllBytes(Path.Combine(installer.SpraysDir, "logo.vtf")));
        Assert.Equal("logo", Assert.Single(installer.ListInstalled()).Name);

        File.AppendAllText(Path.Combine(installer.MenuDir, "logo.vmt"), "// editado a mano");
        Assert.Equal(ErrorCode.NotOwned, Assert.Throws<ModLoaderException>(() => installer.Install(Spray("logo", 50), replaceOwn: true)).Code);

        Directory.CreateDirectory(installer.CustomDir);
        File.WriteAllText(Path.Combine(installer.CustomDir, "ajeno.vtf"), "de otro programa");
        Assert.Equal(ErrorCode.NotOwned, Assert.Throws<ModLoaderException>(() => installer.Install(Spray("ajeno"), replaceOwn: true)).Code);
        Assert.Equal("de otro programa", File.ReadAllText(Path.Combine(installer.CustomDir, "ajeno.vtf")));
    }

    [Fact]
    public void MaterialsAreNeverLeftReadOnlyAndOldReadOnlyOnesStillUpdateAndRemove()
    {
        using var t = new TempDir();
        var (installer, trash, _) = NewInstaller(t);
        var vmt = Path.Combine(installer.CustomDir, "logo.vmt");
        installer.Install(SprayBuilder.BuildForGame("logo", [RgbaImage.Solid(64, 64, 9, 9, 9)], 5));
        Assert.False(File.GetAttributes(vmt).HasFlag(FileAttributes.ReadOnly));

        // EITOX 0.6.0 left some decal materials read-only: updating and removing such a spray still works.
        File.SetAttributes(vmt, File.GetAttributes(vmt) | FileAttributes.ReadOnly);
        installer.Install(SprayBuilder.BuildForGame("logo", [RgbaImage.Solid(64, 64, 200, 9, 9)], 5), replaceOwn: true);
        Assert.False(File.GetAttributes(vmt).HasFlag(FileAttributes.ReadOnly));
        Assert.StartsWith("\"LightmappedGeneric\"", File.ReadAllText(vmt), StringComparison.Ordinal);

        File.SetAttributes(vmt, File.GetAttributes(vmt) | FileAttributes.ReadOnly);
        installer.Remove("logo", userConfirmed: true);
        Assert.False(File.Exists(vmt));
        Assert.Contains(trash.List(), e => e.OriginalPath.EndsWith("logo.vmt", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AMaterialRewrittenByTheGameKeepsTheSprayOurs()
    {
        using var t = new TempDir();
        var (installer, _, _) = NewInstaller(t);
        installer.Install(Spray("logo"));
        // The game's own import rewrites the decal material when the spray is picked in its menu.
        File.WriteAllText(Path.Combine(installer.CustomDir, "logo.vmt"), "LightmappedGeneric\r\n{\r\n\t\"$decal\" \"1\"\r\n}\r\n");

        Assert.True(installer.IsOwned("logo"));
        installer.Install(Spray("logo", 120), replaceOwn: true);
        Assert.Equal(Spray("logo", 120).Vmt, File.ReadAllText(Path.Combine(installer.CustomDir, "logo.vmt")));
    }

    [Fact]
    public void RemoveMovesAForeignSprayAndItsGamePairToTheTrash()
    {
        using var t = new TempDir();
        var (installer, trash, _) = NewInstaller(t);
        Directory.CreateDirectory(installer.SpraysDir);
        Directory.CreateDirectory(installer.CustomDir);
        Directory.CreateDirectory(installer.MenuDir);
        File.WriteAllText(Path.Combine(installer.SpraysDir, "Bocchi.vtf"), "vtf");
        File.WriteAllText(Path.Combine(installer.CustomDir, "Bocchi.vtf"), "vtf");
        File.WriteAllText(Path.Combine(installer.CustomDir, "Bocchi.vmt"), "vmt");
        File.WriteAllText(Path.Combine(installer.MenuDir, "bocchi.vmt"), "ui");
        File.WriteAllText(Path.Combine(installer.CustomDir, "Otro.vtf"), "se queda");

        Assert.Equal(ErrorCode.Cancelled, Assert.Throws<ModLoaderException>(() => installer.Remove("Bocchi", userConfirmed: false)).Code);
        var moved = installer.Remove("Bocchi", userConfirmed: true);

        Assert.Equal(4, moved.Count);
        Assert.Equal(4, trash.List().Count);
        Assert.Empty(installer.ListLibrary());
        Assert.Empty(Directory.GetFiles(installer.MenuDir));
        Assert.True(File.Exists(Path.Combine(installer.CustomDir, "Otro.vtf")));
        Assert.Equal(ErrorCode.NotFound, Assert.Throws<ModLoaderException>(() => installer.Remove("Bocchi", userConfirmed: true)).Code);
    }

    [Fact]
    public void RemoveOwnSprayClearsTheRegistryAndCanBeRestored()
    {
        using var t = new TempDir();
        var (installer, trash, _) = NewInstaller(t);
        installer.Install(Spray("logo"));

        installer.Remove("logo", userConfirmed: true);

        Assert.Empty(installer.ListInstalled());
        Assert.False(installer.Exists("logo"));
        foreach (var item in trash.List())
        {
            trash.RestoreItem(item);
        }

        Assert.True(File.Exists(Path.Combine(installer.SpraysDir, "logo.vtf")));
        Assert.True(File.Exists(Path.Combine(installer.MenuDir, "logo.vmt")));
    }

    [Fact]
    public void RemoveAlsoTakesSpraysOfTheOlderLayout()
    {
        using var t = new TempDir();
        var (installer, trash, _) = NewInstaller(t);
        var legacy = Spray("viejo");
        Directory.CreateDirectory(installer.LogosDir);
        var vtf = Path.Combine(installer.LogosDir, "viejo.vtf");
        var vmt = Path.Combine(installer.LogosDir, "viejo.vmt");
        File.WriteAllBytes(vtf, legacy.Vtf);
        File.WriteAllText(vmt, legacy.Vmt);
        var registry = Path.Combine(t.Combine("app"), "config", "sprays.json");
        Directory.CreateDirectory(Path.GetDirectoryName(registry)!);
        File.WriteAllText(registry, System.Text.Json.JsonSerializer.Serialize(new[] { new InstalledSpray("viejo", AtomicFile.Sha256(vtf), AtomicFile.Sha256(vmt), DateTimeOffset.Now) }));

        Assert.True(installer.IsOwned("viejo"));
        Assert.Equal("viejo", Assert.Single(installer.ListInstalled()).Name);
        installer.Remove("viejo", userConfirmed: true);

        Assert.False(File.Exists(vtf));
        Assert.False(File.Exists(vmt));
        Assert.Equal(2, trash.List().Count);
        Assert.Empty(installer.ListInstalled());
    }
}
