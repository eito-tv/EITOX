using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Modpacks;
using ModLoader.Tests.Install;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Modpacks;

public class ProfileStoreTests
{
    [Fact]
    public void SaveListFindAndUniqueNames()
    {
        using var t = new TempDir();
        var store = new ProfileStore(new AppDataPaths(t.Path));
        store.Save(new Profile { Name = "Versus: limpio?", Mods = [new ModRef("a.vpk", null, "A", null, 1)] });
        Assert.Single(store.List());
        Assert.Equal("a.vpk", store.Find("Versus: limpio?")!.Mods[0].FileName);
        Assert.Equal("Versus: limpio? (2)", store.UniqueName("Versus: limpio?"));
        Assert.Throws<ModLoaderException>(() => store.Delete("Versus: limpio?", false));
        store.Delete("Versus: limpio?", true);
        Assert.Empty(store.List());
    }

    // H-3: whatever the visible name, the shortcut's command line must parse to exactly these three arguments, and the id must find the package.
    [Theory]
    [InlineData("x\" --render-icon \"C:\\a.txt")]
    [InlineData("Mi paquete\\")]
    [InlineData("Versus: limpio?")]
    public void ShortcutArgumentsNeverSplitAndFindThePackage(string name)
    {
        using var t = new TempDir();
        var paths = new AppDataPaths(t.Path);
        var store = new ProfileStore(paths);
        // Written by hand: packages saved before the fix may still carry these names.
        File.WriteAllText(Path.Combine(paths.Profiles, PathGuard.ToSafeFileName(name, "perfil") + ".json"), JsonSerializer.Serialize(new { Name = name, Mods = Array.Empty<object>() }));

        var args = CommandLineToArgs(ProfileStore.ShortcutArguments(name));

        Assert.Equal(3, args.Length);
        Assert.Equal("--activate-package", args[0]);
        Assert.Equal("--launch", args[2]);
        Assert.DoesNotContain("--render-icon", args);
        Assert.Equal(name, store.Find(args[1])!.Name);
    }

    // Over 80 chars with a dot or space at 80: the shortcut must find the package again (it was cut after trimming).
    [Theory]
    [InlineData('.')]
    [InlineData(' ')]
    public void LongNameCutAtADotOrSpaceIsFoundFromTheShortcut(char at80)
    {
        using var t = new TempDir();
        var store = new ProfileStore(new AppDataPaths(t.Path));
        var name = new string('a', 79) + at80 + "resto del nombre";
        store.Save(new Profile { Name = name });

        var args = CommandLineToArgs(ProfileStore.ShortcutArguments(name));

        Assert.Equal(name, store.Find(args[1])!.Name);
    }

    // H-12: Windows device names (with or without extension, any case) get a valid file name and the package is still found.
    [Theory]
    [InlineData("CON")]
    [InlineData("prn")]
    [InlineData("Aux")]
    [InlineData("NUL")]
    [InlineData("com1")]
    [InlineData("COM9")]
    [InlineData("lpt1")]
    [InlineData("LPT9")]
    [InlineData("con.txt")]
    [InlineData("Nul.tar.gz")]
    public void ReservedWindowsNamesGetAValidFileAndAreFound(string name)
    {
        using var t = new TempDir();
        var paths = new AppDataPaths(t.Path);
        var store = new ProfileStore(paths);
        store.Save(new Profile { Name = name });

        var file = Path.GetFileName(Assert.Single(Directory.EnumerateFiles(paths.Profiles, "*.json")));
        Assert.False(IsReservedStem(file), file);
        Assert.Equal(name, store.Find(name)!.Name);
        Assert.Equal(name, store.Find(CommandLineToArgs(ProfileStore.ShortcutArguments(name))[1])!.Name);
        Assert.Equal([name], store.List().Select(p => p.Name));
    }

    private static bool IsReservedStem(string fileName) =>
        System.Text.RegularExpressions.Regex.IsMatch(fileName.Split('.')[0].TrimEnd(' '), "^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    // H-6: one damaged profiles/*.json must not take down the package list, nor activating a package from its shortcut.
    [Fact]
    public void CorruptPackageFileIsSkippedNotFatal()
    {
        using var t = new TempDir();
        var paths = new AppDataPaths(t.Path);
        var log = new ModLoader.Logging.MemoryOperationLog();
        var store = new ProfileStore(paths, log);
        store.Save(new Profile { Name = "Bueno", Mods = [new ModRef("a.vpk", null, "A", null, 1)] });
        var broken = Path.Combine(paths.Profiles, "Roto.json");
        File.WriteAllText(broken, "{ \"Name\": \"Roto\", \"Mods\": [");

        Assert.Equal(["Bueno"], store.List().Select(p => p.Name));
        Assert.Equal("a.vpk", store.Find("Bueno")!.Mods[0].FileName);
        var ex = Assert.Throws<ModLoaderException>(() => store.Find("Roto"));
        Assert.Contains("dañado", ex.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(broken));
        Assert.Contains(log.Entries, e => e.Level == ModLoader.Logging.LogLevel.Error);
    }

    [Theory]
    [InlineData("a\"b")]
    [InlineData("a\nb")]
    [InlineData("a\\")]
    public void SaveRejectsNamesThatCouldBreakACommandLine(string name)
    {
        using var t = new TempDir();
        var store = new ProfileStore(new AppDataPaths(t.Path));
        Assert.Throws<ModLoaderException>(() => store.Save(new Profile { Name = name }));
    }

    /// <summary>Same parser Windows uses to split a shortcut's arguments for a .NET app.</summary>
    private static string[] CommandLineToArgs(string arguments)
    {
        var argv = CommandLineToArgvW("app.exe " + arguments, out var argc);
        try
        {
            return [.. Enumerable.Range(1, argc - 1).Select(i => System.Runtime.InteropServices.Marshal.PtrToStringUni(System.Runtime.InteropServices.Marshal.ReadIntPtr(argv, i * IntPtr.Size))!)];
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(argv);
        }
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CommandLineToArgvW(string cmdLine, out int argc);

    [Fact]
    public void ResolveMatchesByWorkshopIdOrFileName()
    {
        using var f = new EngineFixture();
        f.AddInstalled("local.vpk", b => b.AddText("a.txt", "1"));
        f.AddInstalled("workshop/123456.vpk", b => b.AddText("b.txt", "2"));
        var profile = new Profile
        {
            Name = "p",
            Mods = [new ModRef("local.vpk", null, null, null, null), new ModRef("ignored.vpk", 123456, null, null, null), new ModRef("x.vpk", 777777, null, null, null)],
        };
        var r = ProfileStore.Resolve(profile, f.Scan());
        Assert.Equal(2, r.Present.Count);
        Assert.Equal(777777UL, Assert.Single(r.Missing).WorkshopId);
        Assert.False(r.IsComplete);
    }
}

public class DependencyResolverTests
{
    [Fact]
    public void ExtractsOnlyExplicitWorkshopLinks()
    {
        const string desc = "Requiere https://steamcommunity.com/sharedfiles/filedetails/?id=1234567 y también " +
                            "steamcommunity.com/workshop/filedetails/?searchtext=&id=7654321. El número 99999999 suelto no cuenta.";
        Assert.Equal([1234567UL, 7654321UL], DependencyResolver.ExtractFromText(desc, self: 5));
        Assert.Empty(DependencyResolver.ExtractFromText("https://steamcommunity.com/sharedfiles/filedetails/?id=5", self: 5));
    }

    [Fact]
    public void ResolvesTransitiveClosureMissingAndCycles()
    {
        var graph = new List<Dependency>
        {
            new(1, 2, DependencySource.AddonInfo),
            new(2, 3, DependencySource.WorkshopDescription),
            new(3, 2, DependencySource.Manual),
            new(1, 4, DependencySource.Manual),
        };
        var report = DependencyResolver.Resolve([1], graph, new HashSet<ulong> { 1, 2, 3 });
        Assert.Equal(new ulong[] { 1, 2, 3, 4 }.Order(), report.Closure.Order());
        Assert.Equal(new ulong[] { 2, 3, 4 }.Order(), report.MissingFromSelection.Select(d => d.On).Order());
        Assert.Equal([4UL], report.NotInstalled);
        Assert.NotEmpty(report.Cycles);
    }

    [Fact]
    public void BuildsGraphFromAddonInfoAndDescriptions()
    {
        var mod = new ModRecord
        {
            Id = "w", FileName = "100000.vpk", FullPath = "x", Source = ModSource.Workshop, WorkshopId = 100000, SizeBytes = 1, ModifiedUtc = DateTime.UtcNow,
            Info = new AddonInfo(null, null, null, null, null, [200000], AddonContent.None, null),
            Workshop = new WorkshopDetails(100000, null, "needs https://steamcommunity.com/sharedfiles/filedetails/?id=300000", null, null, null, null, []),
        };
        var graph = DependencyResolver.BuildGraph([mod]);
        Assert.Equal(2, graph.Count);
        Assert.Contains(graph, d => d.On == 200000 && d.Source == DependencySource.AddonInfo);
        Assert.Contains(graph, d => d.On == 300000 && d.Source == DependencySource.WorkshopDescription);
    }
}

public class PackArchiveTests
{
    [Fact]
    public void ExportImportRoundTripWithIncludedVpks()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        f.AddInstalled("workshop/123456.vpk", b => b.AddText("sound/b.wav", "B"));
        var library = f.Scan();
        var profile = new Profile { Name = "Mi pack", Author = "Yo", Mods = [.. library.Select(m => ModRef.From(m))] };
        var pack = f.Dir.Combine("out", "mi.mlpack");

        PackArchive.Export(profile, library, pack, includeVpks: true);
        var validation = PackArchive.Validate(pack);
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors));

        var profiles = new ProfileStore(f.Paths);
        var import = PackArchive.Import(pack, profiles, f.Paths);
        Assert.Equal("Mi pack", import.Profile.Name);
        Assert.Equal(2, import.ExtractedVpks.Count);
        Assert.All(import.ExtractedVpks, p => Assert.True(VpkValidator.Validate(p, verifyCrc: true).IsValid));

        var second = PackArchive.Import(pack, profiles, f.Paths);
        Assert.Equal("Mi pack (2)", second.Profile.Name);
    }

    [Fact]
    public void ManifestOnlyExportReferencesWithoutFiles()
    {
        using var f = new EngineFixture();
        f.AddInstalled("workshop/123456.vpk", b => b.AddText("a.txt", "x"));
        var lib = f.Scan();
        var pack = f.Dir.Combine("m.mlpack");
        PackArchive.Export(new Profile { Name = "solo lista", Mods = [ModRef.From(lib[0])] }, lib, pack, includeVpks: false);
        using var zip = ZipFile.OpenRead(pack);
        Assert.Equal(["modloader.json"], zip.Entries.Select(e => e.FullName));
        Assert.True(PackArchive.Validate(pack).IsValid);
    }

    private static string MakeZip(TempDir t, params (string Name, byte[] Data)[] entries)
    {
        var path = t.Combine(Guid.NewGuid() + ".mlpack");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, data) in entries)
        {
            using var s = zip.CreateEntry(name).Open();
            s.Write(data);
        }

        return path;
    }

    private static byte[] Manifest(string modsJson, int version = 1, string name = "\"x\"") =>
        Encoding.UTF8.GetBytes($$"""{"Format":"modloader-pack","Version":{{version}},"Name":{{name}},"Mods":[{{modsJson}}]}""");

    [Theory]
    [InlineData("x\" --render-icon \"C:\\a.txt")]
    [InlineData("x\\")]
    [InlineData("x\ny")]
    public void RejectsPackageNamesThatBreakTheShortcut(string name)
    {
        using var t = new TempDir();
        var bad = MakeZip(t, ("modloader.json", Manifest("""{"FileName":"a.vpk","Included":false}""", name: JsonSerializer.Serialize(name))));
        var v = PackArchive.Validate(bad);
        Assert.False(v.IsValid);
        Assert.Contains(v.Errors, e => e.Contains("nombre del paquete no es válido", StringComparison.Ordinal));
        Assert.False(ProfileStore.IsValidName(name));
    }

    [Fact]
    public void RejectsTraversalAndForeignFiles()
    {
        using var t = new TempDir();
        var bad = MakeZip(t,
            ("modloader.json", Manifest("""{"FileName":"a.vpk","Included":false}""")),
            ("../evil.dll", [1]),
            ("mods/run.exe", [1]));
        var v = PackArchive.Validate(bad);
        Assert.False(v.IsValid);
        Assert.Contains(v.Errors, e => e.Contains("insegura", StringComparison.Ordinal));
        Assert.Contains(v.Errors, e => e.Contains("no permitido", StringComparison.Ordinal));
    }

    [Fact]
    public void RejectsUnsafeModFileNamesInManifest()
    {
        using var t = new TempDir();
        var bad = MakeZip(t, ("modloader.json", Manifest("""{"FileName":"..\\..\\x.vpk","Included":false}""")));
        Assert.False(PackArchive.Validate(bad).IsValid);
    }

    [Fact]
    public void RejectsNewerVersionAndForeignFormat()
    {
        using var t = new TempDir();
        Assert.False(PackArchive.Validate(MakeZip(t, ("modloader.json", Manifest("""{"FileName":"a.vpk","Included":false}""", version: 99)))).IsValid);
        Assert.False(PackArchive.Validate(MakeZip(t, ("modloader.json", "{\"Format\":\"otro\",\"Name\":\"x\"}"u8.ToArray()))).IsValid);
        Assert.False(PackArchive.Validate(MakeZip(t, ("otro.txt", [1]))).IsValid);
    }

    [Fact]
    public void NotAZipIsRejected()
    {
        using var t = new TempDir();
        Assert.False(PackArchive.Validate(t.WriteFile("x.mlpack", "no soy un zip")).IsValid);
    }

    [Fact]
    public void ImportRejectsHashMismatchAndCleansUp()
    {
        using var t = new TempDir();
        var vpk = File.ReadAllBytes(new RawVpkBuilder().AddText("a.txt", "x").Build(t.Combine("a.vpk")));
        var pack = MakeZip(t,
            ("modloader.json", Manifest($$"""{"FileName":"a.vpk","Included":true,"Sha256":"{{new string('0', 64)}}","Size":{{vpk.Length}}}""")),
            ("mods/a.vpk", vpk));
        var paths = new AppDataPaths(t.Combine("app"));
        var ex = Assert.Throws<ModLoaderException>(() => PackArchive.Import(pack, new ProfileStore(paths), paths));
        Assert.Equal(ErrorCode.IntegrityMismatch, ex.Code);
        Assert.Empty(Directory.GetFiles(Path.Combine(paths.Storage, "packs"), "*.vpk", SearchOption.AllDirectories));
        Assert.Empty(new ProfileStore(paths).List());
    }
}

public class ProfileActivatorTests
{
    [Fact]
    public void AddonsModeEnablesExactlyTheProfile()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.AddInstalled("b.vpk", b => b.AddText("b.txt", "2"));
        f.AddInstalled("c.vpk", b => b.AddText("c.txt", "3"));
        var lib = f.Scan();
        f.Engine.SetEnabled(lib.Where(m => m.FileName == "c.vpk"), true);
        lib = f.Scan();

        var profile = new Profile { Name = "AB", Mods = [.. lib.Where(m => m.FileName != "c.vpk").Select(m => ModRef.From(m))] };
        var activator = new ProfileActivator(f.Engine, f.Paths, f.Log);
        var plan = ProfileActivator.Plan(profile, lib);
        Assert.Equal(2, plan.ToEnable.Count);
        Assert.Equal("c.vpk", Assert.Single(plan.ToDisable).FileName);

        activator.Activate(plan);

        var list = AddonListFile.Load(f.Game.AddonListPath);
        Assert.True(list.Get("a.vpk"));
        Assert.True(list.Get("b.vpk"));
        Assert.False(list.Get("c.vpk"));
        Assert.Equal("AB", activator.ActiveProfileName);

        activator.Deactivate(profile, f.Scan());
        Assert.False(AddonListFile.Load(f.Game.AddonListPath).Get("a.vpk"));
        Assert.Null(activator.ActiveProfileName);
    }

    [Fact]
    public void SearchPathModeMountsInOrderAndDeactivateUnmounts()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("shared.txt", "A"));
        f.AddInstalled("b.vpk", b => b.AddText("shared.txt", "B"));
        var lib = f.Scan();
        var profile = new Profile { Name = "SP", Mode = LoadMode.SearchPath, Mods = [ModRef.From(lib.Single(m => m.FileName == "b.vpk")), ModRef.From(lib.Single(m => m.FileName == "a.vpk"))] };
        var activator = new ProfileActivator(f.Engine, f.Paths, f.Log);

        activator.Activate(ProfileActivator.Plan(profile, lib));

        var pak = VpkArchive.Open(Path.Combine(f.Engine.MountDir, "pak01_dir.vpk"));
        Assert.Equal("B", Encoding.UTF8.GetString(pak.ReadEntry(pak.Find("shared.txt")!, VpkArchive.MaxTextBytes)));
        activator.Deactivate(profile, lib);
        Assert.False(f.Engine.GetMountState().LinePresent);
    }

    [Fact]
    public void IncompleteProfileIsRefused()
    {
        using var f = new EngineFixture();
        var profile = new Profile { Name = "x", Mods = [new ModRef("missing.vpk", null, null, null, null)] };
        var plan = ProfileActivator.Plan(profile, f.Scan());
        Assert.False(plan.CanApply);
        Assert.Throws<ModLoaderException>(() => new ProfileActivator(f.Engine, f.Paths, f.Log).Activate(plan));
    }
}
