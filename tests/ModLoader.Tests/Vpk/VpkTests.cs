using System.Text;
using ModLoader.Core;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Vpk;

public class Crc32Tests
{
    [Fact]
    public void KnownVector() => Assert.Equal(0xCBF43926u, Crc32.Compute("123456789"u8));

    [Fact]
    public void IncrementalEqualsOneShot()
    {
        var c = new Crc32();
        c.Append("1234"u8);
        c.Append("56789"u8);
        Assert.Equal(0xCBF43926u, c.Value);
    }

    [Fact]
    public void EmptyInputIsZero() => Assert.Equal(0u, Crc32.Compute([]));

    /// <summary>
    /// The accelerated implementation gives exactly the values of the byte-table one it replaced (the VPKs already written
    /// and the ones of the community carry those values), for every length and however the data is split into appends.
    /// </summary>
    [Fact]
    public void MatchesTheByteTableReferenceForRandomDataAndSplits()
    {
        var random = new Random(550);
        foreach (var length in new[] { 1, 3, 15, 16, 17, 63, 64, 65, 255, 4096, 70_001, 1 << 20 })
        {
            var data = new byte[length];
            random.NextBytes(data);
            var expected = ReferenceCrc(data);
            Assert.Equal(expected, Crc32.Compute(data));

            var c = new Crc32();
            for (var at = 0; at < length;)
            {
                var size = Math.Min(length - at, random.Next(1, 9000));
                c.Append(data.AsSpan(at, size));
                at += size;
            }

            Assert.Equal(expected, c.Value);
        }
    }

    private static uint ReferenceCrc(ReadOnlySpan<byte> data)
    {
        var s = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            s ^= b;
            for (var k = 0; k < 8; k++)
            {
                s = (s & 1) != 0 ? 0xEDB88320u ^ (s >> 1) : s >> 1;
            }
        }

        return ~s;
    }
}

public class VpkArchiveTests
{
    private static readonly byte[] Big = Enumerable.Range(0, 70_000).Select(i => (byte)(i * 31)).ToArray();

    // H-7: the size comes from the VPK itself; over the cap ReadEntry refuses before reserving that memory.
    [Fact]
    public void ReadEntryRefusesADeclaredSizeOverTheCapWithoutAllocatingIt()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().AddText("addonimage.jpg", "JPEG")
            .Build(t.Combine("x.vpk"), corruptTree: tree => RawVpkBuilder.DeclareLength(tree, "addonimage", 200_000_000));
        var vpk = VpkArchive.Open(path);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<ModLoaderException>(() => vpk.ReadEntry(vpk.Entries.Single(), VpkArchive.MaxImageBytes));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1024 * 1024);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ReadsEmbeddedEntriesForBothVersions(int version)
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder()
            .AddText("addoninfo.txt", "\"AddonInfo\" { \"addontitle\" \"Hola\" }")
            .Add("mdl", "models/survivors", "survivor_coach", Big)
            .Build(t.Combine("a.vpk"), version);

        var vpk = VpkArchive.Open(path);
        Assert.Equal(version, vpk.Version);
        Assert.Equal(2, vpk.Entries.Count);
        Assert.Equal(Big, vpk.ReadEntry(vpk.Find("MODELS\\Survivors\\survivor_coach.mdl")!, VpkArchive.MaxTextBytes));
    }

    [Fact]
    public void ReadsPreloadBytes()
    {
        using var t = new TempDir();
        var data = "PRELOAD+REST"u8.ToArray();
        var path = new RawVpkBuilder().Add("txt", "scripts", "x", data, preload: 8).Build(t.Combine("p.vpk"));
        var vpk = VpkArchive.Open(path);
        var e = vpk.Entries.Single();
        Assert.Equal(8, e.PreloadLength);
        Assert.Equal(data, vpk.ReadEntry(e, VpkArchive.MaxTextBytes));
    }

    [Fact]
    public void ReadsSplitArchives()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().Add("bin", "data", "big", Big, split: true).Build(t.Combine("pak01_dir.vpk"));
        var vpk = VpkArchive.Open(path);
        Assert.Equal(t.Combine("pak01_000.vpk"), vpk.GetArchivePath(0));
        Assert.Equal(Big, vpk.ReadEntry(vpk.Entries.Single(), VpkArchive.MaxTextBytes));
    }

    [Fact]
    public void RootFilesWithSpaceDirectory()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().Add("txt", " ", "addoninfo", "x"u8.ToArray()).Build(t.Combine("r.vpk"));
        Assert.Equal("addoninfo.txt", VpkArchive.Open(path).Entries.Single().Path);
    }

    [Fact]
    public void RejectsWrongSignature()
    {
        using var t = new TempDir();
        var path = t.WriteFile("bad.vpk", new byte[64]);
        var ex = Assert.Throws<ModLoaderException>(() => VpkArchive.Open(path));
        Assert.Equal(ErrorCode.InvalidFormat, ex.Code);
    }

    [Fact]
    public void RejectsBrokenTerminator()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().Add("txt", "a", "b", "x"u8.ToArray()).Build(t.Combine("t.vpk"), corruptTree: tree =>
        {
            // ext "txt\0" (4) + dir "a\0" (2) + name "b\0" (2) + 16 bytes → terminator at 24.
            tree[24] = 0;
        });
        Assert.Throws<ModLoaderException>(() => VpkArchive.Open(path));
    }

    [Fact]
    public void RejectsTreeLargerThanFile()
    {
        using var t = new TempDir();
        var bytes = new byte[12];
        BitConverter.GetBytes(VpkArchive.Signature).CopyTo(bytes, 0);
        BitConverter.GetBytes(1u).CopyTo(bytes, 4);
        BitConverter.GetBytes(1000u).CopyTo(bytes, 8);
        Assert.Throws<ModLoaderException>(() => VpkArchive.Open(t.WriteFile("s.vpk", bytes)));
    }

    [Fact]
    public void RejectsUnsupportedVersion()
    {
        using var t = new TempDir();
        var bytes = new byte[12];
        BitConverter.GetBytes(VpkArchive.Signature).CopyTo(bytes, 0);
        BitConverter.GetBytes(3u).CopyTo(bytes, 4);
        var ex = Assert.Throws<ModLoaderException>(() => VpkArchive.Open(t.WriteFile("v3.vpk", bytes)));
        Assert.Equal(ErrorCode.Unsupported, ex.Code);
    }
}

public class VpkValidatorTests
{
    [Fact]
    public void ValidArchivePassesWithCrc()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().AddText("scripts/a.txt", "hola").AddText("b.txt", "mundo").Build(t.Combine("ok.vpk"));
        var r = VpkValidator.Validate(path, verifyCrc: true);
        Assert.True(r.IsValid, string.Join("; ", r.Errors));
        Assert.Equal(2, r.EntryCount);
    }

    [Fact]
    public void DetectsTruncatedDownload()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().Add("bin", "d", "x", new byte[5000]).Build(t.Combine("cut.vpk"));
        var bytes = File.ReadAllBytes(path);
        File.WriteAllBytes(path, bytes[..^1000]);
        var r = VpkValidator.Validate(path);
        Assert.False(r.IsValid);
        Assert.Contains("incompleta", r.Errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void DetectsCorruptedData()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().AddText("x.txt", "contenido original").Build(t.Combine("crc.vpk"));
        var bytes = File.ReadAllBytes(path);
        bytes[^3] ^= 0xFF;
        File.WriteAllBytes(path, bytes);
        Assert.True(VpkValidator.Validate(path).IsValid);
        var r = VpkValidator.Validate(path, verifyCrc: true);
        Assert.False(r.IsValid);
        Assert.Contains("CRC", r.Errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void DetectsMissingSplitArchive()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().Add("bin", "d", "x", new byte[10], split: true).Build(t.Combine("pak01_dir.vpk"));
        File.Delete(t.Combine("pak01_000.vpk"));
        Assert.False(VpkValidator.Validate(path).IsValid);
    }

    [Fact]
    public void NonVpkFails() =>
        Assert.False(VpkValidator.Validate(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".vpk")).IsValid);
}

public class VpkWriterTests
{
    [Fact]
    public void RoundTripPreservesContentAndCrc()
    {
        using var t = new TempDir();
        var files = new Dictionary<string, byte[]>
        {
            ["addoninfo.txt"] = "\"AddonInfo\" {}"u8.ToArray(),
            ["models/a.mdl"] = Enumerable.Repeat((byte)7, 100_000).ToArray(),
            ["models/b.mdl"] = [1, 2, 3],
            ["sound/x/y.wav"] = [],
            ["README"] = "sin extensión"u8.ToArray(),
        };
        var path = t.Combine("out.vpk");
        VpkWriter.Write(path, files.Select(kv => VpkSourceFile.FromBytes(kv.Key, kv.Value)).ToList());

        var vpk = VpkArchive.Open(path);
        Assert.Equal(files.Count, vpk.Entries.Count);
        foreach (var (name, data) in files)
        {
            var e = vpk.Find(name);
            Assert.NotNull(e);
            Assert.Equal(data, vpk.ReadEntry(e!, VpkArchive.MaxTextBytes));
        }

        Assert.True(VpkValidator.Validate(path, verifyCrc: true).IsValid);
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("C:/x.txt")]
    public void RejectsUnsafePaths(string path)
    {
        using var t = new TempDir();
        Assert.Throws<ModLoaderException>(() =>
            VpkWriter.Write(t.Combine("x.vpk"), [VpkSourceFile.FromBytes(path, [1])]));
        Assert.False(File.Exists(t.Combine("x.vpk")));
    }

    [Fact]
    public void RejectsDuplicatePathsCaseInsensitive()
    {
        using var t = new TempDir();
        Assert.Throws<ModLoaderException>(() => VpkWriter.Write(t.Combine("x.vpk"),
            [VpkSourceFile.FromBytes("a/B.txt", [1]), VpkSourceFile.FromBytes("A/b.txt", [2])]));
    }
}

public class VpkMergerTests
{
    [Fact]
    public void FirstInputWinsAndCollisionsAreReported()
    {
        using var t = new TempDir();
        var a = new RawVpkBuilder().AddText("addoninfo.txt", "A").AddText("models/shared.mdl", "from-A").AddText("models/a.mdl", "a").Build(t.Combine("a.vpk"));
        var b = new RawVpkBuilder().AddText("addoninfo.txt", "B").AddText("models/shared.mdl", "from-B").AddText("sound/b.wav", "b").Build(t.Combine("b.vpk"));
        var output = t.Combine("merged", "pak01_dir.vpk");

        var result = VpkMerger.Merge([a, b], output);

        Assert.Equal(3, result.FileCount);
        var collision = Assert.Single(result.Collisions);
        Assert.Equal("models/shared.mdl", collision.Path);
        Assert.Equal("a.vpk", collision.Winner);
        Assert.Equal(["b.vpk"], collision.Overridden);

        var merged = VpkArchive.Open(output);
        Assert.Equal("from-A", Encoding.UTF8.GetString(merged.ReadEntry(merged.Find("models/shared.mdl")!, VpkArchive.MaxTextBytes)));
        Assert.Null(merged.Find("addoninfo.txt"));
        Assert.True(VpkValidator.Validate(output, verifyCrc: true).IsValid);
    }

    [Fact]
    public void OneThatBlendsWorksOnTheFilesUnderItAndNotOnTheOnesOver()
    {
        using var t = new TempDir();
        string Input(string name, params string[] paths) => paths.Aggregate(new RawVpkBuilder(), (b, p) => b.AddText(p, $"{name}:{p}")).Build(t.Combine(name + ".vpk"));
        string[] inputs = [Input("over", "ui/a.res"), Input("mine", "ui/a.res", "ui/b.res"), Input("under", "ui/a.res", "ui/b.res", "ui/c.res", "models/c.mdl"), Input("last", "ui/b.res", "ui/c.res")];
        var blend = new VpkBlend("mine.vpk", p => p.EndsWith(".res", StringComparison.Ordinal),
            (first, under) => Encoding.UTF8.GetBytes($"[{(first is null ? "-" : Encoding.UTF8.GetString(first))}+{Encoding.UTF8.GetString(under)}]"));

        var result = VpkMerger.Merge(inputs, t.Combine("out_dir.vpk"), blends: [blend]);

        var merged = VpkArchive.Open(t.Combine("out_dir.vpk"));
        string Read(string path) => Encoding.UTF8.GetString(merged.ReadEntry(merged.Find(path)!, VpkArchive.MaxTextBytes));
        Assert.Equal("over:ui/a.res [mine:ui/b.res+under:ui/b.res] [-+under:ui/c.res] under:models/c.mdl", $"{Read("ui/a.res")} {Read("ui/b.res")} {Read("ui/c.res")} {Read("models/c.mdl")}");
        Assert.Equal(VpkMerger.Plan(inputs, blends: [blend]).TotalBytes, result.TotalBytes);
    }

    [Theory]
    [InlineData(true, "[over:m/v_a.mdl] [under:m/v_b.mdl] mine:m/v_c.mdl [last:m/v_d.mdl]")]
    [InlineData(false, "over:m/v_a.mdl mine:m/v_b.mdl mine:m/v_c.mdl last:m/v_d.mdl")] // without its mark it is a mod like the others
    public void OneThatBlendsEverywhereNeverCoversTheFilesOfTheOthers(bool isMarked, string expected)
    {
        using var t = new TempDir();
        string Input(string name, params string[] paths) => paths.Aggregate(new RawVpkBuilder(), (b, p) => b.AddText(p, $"{name}:{p}")).Build(t.Combine(name + ".vpk"));
        string[] own = ["m/v_a.mdl", "m/v_b.mdl", "m/v_c.mdl"];
        string[] inputs = [Input("over", "m/v_a.mdl"), Input("mine", isMarked ? [.. own, "mark.txt"] : own), Input("under", "m/v_a.mdl", "m/v_b.mdl"), Input("last", "m/v_b.mdl", "m/v_d.mdl")];
        var blend = new VpkBlend("mine.vpk", p => p.EndsWith(".mdl", StringComparison.Ordinal), (_, theirs) => Encoding.UTF8.GetBytes($"[{Encoding.UTF8.GetString(theirs)}]")) { IsEverywhere = true, OnlyWith = "mark.txt" };

        VpkMerger.Merge(inputs, t.Combine("out_dir.vpk"), blends: [blend]);

        var merged = VpkArchive.Open(t.Combine("out_dir.vpk"));
        Assert.Equal(expected, string.Join(' ', "abcd".Select(x => Encoding.UTF8.GetString(merged.ReadEntry(merged.Find($"m/v_{x}.mdl")!, VpkArchive.MaxTextBytes)))));
    }

    [Fact]
    public void PlanDoesNotWrite()
    {
        using var t = new TempDir();
        var a = new RawVpkBuilder().AddText("x.txt", "1").Build(t.Combine("a.vpk"));
        var plan = VpkMerger.Plan([a]);
        Assert.Equal(1, plan.FileCount);
        Assert.Single(Directory.GetFiles(t.Path));
    }

    [Fact]
    public void MergesPreloadAndSplitSources()
    {
        using var t = new TempDir();
        var data = Enumerable.Range(0, 3000).Select(i => (byte)i).ToArray();
        var a = new RawVpkBuilder().Add("bin", "d", "pre", data, preload: 100).Add("bin", "d", "split", data, split: true).Build(t.Combine("pak_dir.vpk"));
        var output = t.Combine("m.vpk");
        VpkMerger.Merge([a], output);
        var m = VpkArchive.Open(output);
        Assert.Equal(data, m.ReadEntry(m.Find("d/pre.bin")!, VpkArchive.MaxTextBytes));
        Assert.Equal(data, m.ReadEntry(m.Find("d/split.bin")!, VpkArchive.MaxTextBytes));
    }
}

public class AddonInfoTests
{
    [Fact]
    public void ReadsMetadataDependenciesAndContent()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder()
            .AddText("addoninfo.txt", """
                "AddonInfo"
                {
                	addonSteamAppId		550
                	addontitle		"Mi Mod"
                	addonversion	"1.2"
                	addonauthor		"Autor"
                	addonDescription	"Descripción"
                	addondependencies	"123456789, 987654321"
                }
                """)
            .AddText("models/survivors/coach.mdl", "m")
            .AddText("maps/c1m1.bsp", "b")
            .AddText("scripts/vscripts/x.nut", "s")
            .AddText("addonimage.jpg", "jpg")
            .Build(t.Combine("i.vpk"));

        var info = AddonInfo.Read(VpkArchive.Open(path));
        Assert.Equal("Mi Mod", info.Title);
        Assert.Equal("1.2", info.Version);
        Assert.Equal("Autor", info.Author);
        Assert.Equal("Descripción", info.Description);
        Assert.Equal([123456789UL, 987654321UL], info.DeclaredDependencies);
        Assert.True(info.Content.HasFlag(AddonContent.Survivor));
        Assert.True(info.Content.HasFlag(AddonContent.Map));
        Assert.True(info.Content.HasFlag(AddonContent.Script));
        Assert.Equal("addonimage.jpg", info.PreviewEntry);
    }

    [Fact]
    public void MissingAddonInfoGivesNullFields()
    {
        using var t = new TempDir();
        var path = new RawVpkBuilder().AddText("sound/a.wav", "w").Build(t.Combine("n.vpk"));
        var info = AddonInfo.Read(VpkArchive.Open(path));
        Assert.Null(info.Title);
        Assert.Equal(AddonContent.Sound, info.Content);
        Assert.Null(info.PreviewEntry);
    }
}
