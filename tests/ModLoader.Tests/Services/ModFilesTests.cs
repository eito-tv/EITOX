using System.IO.Compression;
using ModLoader.Install;
using ModLoader.Services;
using ModLoader.Services.Mods;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Services;

/// <summary>What the player hands over to add: a VPK, several, the ZIP they came in, or something that is not a mod.</summary>
public class ModFilesTests
{
    [Fact]
    public void SeveralVpksGoStraightThrough()
    {
        using var dir = new TempDir();
        var a = dir.WriteFile("a.vpk", "a");
        var b = dir.WriteFile("B.VPK", "b");

        using var files = ModFiles.Open([a, b, a], dir.Combine("trabajo"));

        Assert.Equal([a, b], files.Vpks);
        Assert.Empty(files.Problems);
        Assert.False(Directory.Exists(dir.Combine("trabajo")));
    }

    [Fact]
    public void AZipGivesTheModsItCarriesAndLeavesNothingBehind()
    {
        using var dir = new TempDir();
        var zip = Zip(dir, "mod.zip", ("leeme.txt", "hola"), ("carpeta/arma.vpk", "uno"), ("otra/arma.vpk", "dos"), ("../../fuera.vpk", "tres"));

        string[] found;
        using (var files = ModFiles.Open([zip], dir.Combine("trabajo")))
        {
            Assert.Empty(files.Problems);
            found = [.. files.Vpks];
            Assert.Equal(["uno", "dos", "tres"], found.Select(File.ReadAllText));
            Assert.All(found, f => Assert.StartsWith(dir.Combine("trabajo"), f, StringComparison.OrdinalIgnoreCase));
            Assert.Equal(["arma.vpk", "arma (2).vpk", "fuera.vpk"], found.Select(Path.GetFileName));
        }

        Assert.False(Directory.Exists(dir.Combine("trabajo")));
        Assert.True(File.Exists(zip));
    }

    [Fact]
    public void AFolderGivesTheModsInsideIt()
    {
        using var dir = new TempDir();
        var inside = dir.WriteFile("descargas/mods/skin.vpk", "x");
        dir.WriteFile("descargas/foto.png", "x");

        using var files = ModFiles.Open([dir.Combine("descargas")], dir.Combine("trabajo"));

        Assert.Equal([Path.GetFullPath(inside)], files.Vpks);
        Assert.Empty(files.Problems);
    }

    [Theory]
    [InlineData("mod.rar", "saca el archivo .vpk")]
    [InlineData("mod.7z", "saca el archivo .vpk")]
    [InlineData("foto.png", "no es un mod")]
    [InlineData("roto.zip", "dañado")]
    [InlineData("no-existe.vpk", "ya no está")]
    public void WhatIsNotAModSaysWhatToDo(string name, string expected)
    {
        using var dir = new TempDir();
        var path = name.StartsWith("no-", StringComparison.Ordinal) ? dir.Combine(name) : dir.WriteFile(name, "nada de esto es un archivo de verdad");

        using var files = ModFiles.Open([path], dir.Combine("trabajo"));

        Assert.Empty(files.Vpks);
        var problem = Assert.Single(files.Problems);
        Assert.Contains($"«{name}»", problem, StringComparison.Ordinal);
        Assert.Contains(expected, problem, StringComparison.Ordinal);
    }

    [Fact]
    public void AZipWithoutModsSaysSoAndTheOthersStillGoIn()
    {
        using var dir = new TempDir();
        var zip = Zip(dir, "vacio.zip", ("leeme.txt", "hola"));
        var good = dir.WriteFile("bueno.vpk", "x");

        using var files = ModFiles.Open([zip, good], dir.Combine("trabajo"));

        Assert.Equal([good], files.Vpks);
        Assert.Contains("no trae ningún mod", Assert.Single(files.Problems), StringComparison.Ordinal);
    }

    private static string Zip(TempDir dir, string name, params (string Path, string Text)[] entries)
    {
        var path = dir.Combine(name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entry, text) in entries)
        {
            using var writer = new StreamWriter(zip.CreateEntry(entry).Open());
            writer.Write(text);
        }

        return path;
    }
}

/// <summary>Why a VPK did not go in, said to somebody who has never seen one.</summary>
public class WhyNotTests
{
    [Fact]
    public void EachReasonSaysWhatToDo()
    {
        static InstallPlan Plan(bool valid = true, bool exists = false, bool same = false, long free = 10) =>
            new("a/arma.vpk", "b/arma.vpk", new VpkValidationResult(valid, 1, valid ? [] : ["firma"]), [], exists, same, 5, free);

        Assert.Null(ModPresentation.WhyNot(Plan()));
        Assert.Equal("«arma.vpk» está dañado. Descárgalo otra vez.", ModPresentation.WhyNot(Plan(valid: false)));
        Assert.Equal("«arma.vpk» ya lo tienes.", ModPresentation.WhyNot(Plan(exists: true, same: true)));
        Assert.Contains("mismo nombre", ModPresentation.WhyNot(Plan(exists: true)), StringComparison.Ordinal);
        Assert.Contains("espacio", ModPresentation.WhyNot(Plan(free: 1)), StringComparison.Ordinal);
    }
}
