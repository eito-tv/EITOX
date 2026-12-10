#:project ../../src/ModLoader.Vpk/ModLoader.Vpk.csproj
#:property TreatWarningsAsErrors=false
using System.Diagnostics;
using ModLoader.Vpk;

// Times VpkMerger.Merge + VpkValidator.Validate(verifyCrc) on the real mods, the CPU part of creating the Versus package.
// Usage: dotnet run scripts/medicion/medir-paquete.cs -c Release -- "<L4D2>\left4dead2\addons" <carpeta de salida> <medidas>
// Read-only on the game: the mods are only opened for reading; the merged pak goes to the output folder and is deleted.
// Takes valid VPKs (workshop first) up to about 2 GB.
var addons = args[0];
var outDir = args[1];
var runs = int.Parse(args[2]);
var inputs = new List<string>();
long total = 0;
foreach (var f in Directory.EnumerateFiles(Path.Combine(addons, "workshop"), "*.vpk").Concat(Directory.EnumerateFiles(addons, "*.vpk")).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
{
    try { _ = VpkArchive.Open(f); } catch { continue; }
    var len = new FileInfo(f).Length;
    if (total + len > 2_100_000_000L) continue;
    inputs.Add(f); total += len;
}
Console.WriteLine($"Entradas: {inputs.Count} VPK, {total / 1048576} MB");
for (var r = 0; r <= runs; r++)
{
    var output = Path.Combine(outDir, "pak01_dir.vpk");
    if (File.Exists(output)) File.Delete(output);
    var cpu0 = Process.GetCurrentProcess().TotalProcessorTime;
    var sw = Stopwatch.StartNew();
    var merged = VpkMerger.Merge(inputs, output);
    var tMerge = sw.Elapsed.TotalSeconds;
    var cpu1 = Process.GetCurrentProcess().TotalProcessorTime;
    sw.Restart();
    var v = VpkValidator.Validate(output, verifyCrc: true);
    var tVerify = sw.Elapsed.TotalSeconds;
    var cpu2 = Process.GetCurrentProcess().TotalProcessorTime;
    var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(output)))[..16];
    Console.WriteLine($"{(r == 0 ? "calentamiento" : $"medida {r}")}: combinar {tMerge:0.0} s + verificar {tVerify:0.0} s = {tMerge + tVerify:0.0} s | CPU combinar {(cpu1 - cpu0).TotalSeconds:0.0} s, verificar {(cpu2 - cpu1).TotalSeconds:0.0} s | valido={v.IsValid} archivos={merged.FileCount} sha256={hash}");
    File.Delete(output);
}
