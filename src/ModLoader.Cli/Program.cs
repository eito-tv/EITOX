using System.Globalization;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Services;
using ModLoader.Steam;
using ModLoader.Vpk;

namespace ModLoader.Cli;

internal static class Program
{
    internal static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try
        {
            return args.FirstOrDefault()?.ToLowerInvariant() switch
            {
                "detect" => Detect(),
                "inspect" when args.Length >= 2 => Inspect(args[1], args.Contains("--crc")),
                "diagnose" => Diagnose(),
                "library" => Library(),
                "download" when args.Length >= 2 => Download(args[1]),
                "versus" => Versus(args.Contains("--activate-enabled"), args.Contains("--deactivate"), args.Contains("--activate-compatible")),
                _ => Usage(),
            };
        }
        catch (ModLoaderException ex)
        {
            Console.Error.WriteLine($"[{ex.Code}] {ex.Message}");
            return 2;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            // A file another program keeps open (the game with the Versus package), no permission or no connection: a message
            // and an exit code, like the errors above, instead of an unhandled exception.
            Console.Error.WriteLine($"No se pudo completar la operación: {ex.Message}");
            return 2;
        }
    }

    /// <summary>The CLI never moves the data folder of ModLoader to EITOX: only the app does (E-9).</summary>
    private static Services.ModLoaderContext OpenContext() => Services.ModLoaderContext.Create(AppDataPaths.Default(migrate: false));

    private static int Usage()
    {
        Console.WriteLine("EITOX CLI (uso avanzado; la aplicación normal es EITOX.exe)");
        Console.WriteLine("  detect                 Detecta Steam y Left 4 Dead 2 (solo lectura)");
        Console.WriteLine("  inspect <vpk> [--crc]  Muestra metadatos y valida un VPK");
        Console.WriteLine("  diagnose               Diagnóstico de la instalación (solo lectura, no repara)");
        Console.WriteLine("  library                Lista la biblioteca de mods (solo lectura)");
        Console.WriteLine("  download <id|enlace>   Descarga y verifica un elemento del Workshop (no lo instala)");
        Console.WriteLine("  versus                 Compatibilidad Versus/VScript y estado de la ruta de carga (solo lectura)");
        Console.WriteLine("  versus --activate-enabled  Carga en Versus los mods activados (como el botón «Activar»)");
        Console.WriteLine("  versus --activate-compatible  Carga en Versus todos los mods compatibles de la biblioteca");
        Console.WriteLine("  versus --deactivate    Quita la ruta de carga Versus (mods\\pak01_dir.vpk y la línea de gameinfo.txt)");
        return 1;
    }

    private static int Versus(bool activateEnabled, bool deactivate, bool activateCompatible)
    {
        using var ctx = OpenContext();
        var engine = ctx.RequireGame().Engine;
        var mods = ctx.LoadLibraryAsync().GetAwaiter().GetResult();
        if (deactivate)
        {
            engine.Unmount();
        }
        else if (activateEnabled || activateCompatible)
        {
            var plan = engine.PlanVersus([.. mods.Where(m => activateCompatible ? m.VersusCompatible : m.IsActive)], [], mods);
            Console.WriteLine($"Plan: {plan.Included.Count} mod(s), {plan.Excluded.Count} excluido(s), {plan.Conflicts.Count} grupo(s) en conflicto, {plan.TotalBytes / 1024 / 1024} MB");
            foreach (var g in plan.Conflicts)
            {
                Console.WriteLine($"  conflicto: {string.Join(" ↔ ", g.Mods.Select(m => m.DisplayTitle))} · {g.Files.Count} archivo(s) · gana {g.Winner.DisplayTitle}");
            }

            // Same thresholds as the interface and the shortcut (VersusPlan): over 4 GB the engine refuses to write it.
            if (PackageGuide.CapacityWarning(plan.TotalBytes) is { } sizeWarning)
            {
                Console.WriteLine($"  aviso: {sizeWarning}");
            }

            if (plan.TooLarge)
            {
                return 1;
            }

            var result = engine.ApplyVersusPlan(plan);
            Console.WriteLine($"Cargados en Versus: {result.Mounted.Count} · excluidos: {result.Excluded.Count} · colisiones: {result.Merge?.Collisions.Count ?? 0}");
            mods = ctx.LoadLibraryAsync().GetAwaiter().GetResult();
        }

        foreach (var m in mods.OrderBy(m => m.Versus?.Verdict).ThenBy(m => m.DisplayTitle, StringComparer.CurrentCultureIgnoreCase))
        {
            var state = m.Mounted ? "VERSUS" : m.EnabledInAddonList == true ? "addon " : "  -   ";
            var why = m.Versus?.Findings.Where(f => f.Tag is not (VersusTag.Compatible or VersusTag.Incompatible or VersusTag.CampaignOnly)).Select(f => f.Reason).FirstOrDefault();
            Console.WriteLine($"{state} {m.VersusLabel,-26} {m.DisplayTitle}{(why is null ? string.Empty : $"  ← {why}")}");
        }

        var mount = engine.GetMountState();
        var audit = engine.AuditGameInfo();
        Console.WriteLine(string.Join(" · ", Enum.GetValues<VersusVerdict>().Select(v => $"{v}: {mods.Count(m => m.Versus?.Verdict == v)}")) + $" · dañados: {mods.Count(m => !m.IsValid)}");
        Console.WriteLine($"gameinfo.txt: Valve {audit.Valve.Count} · ModLoader {(audit.Current is null ? 0 : 1)} · restos antiguos {audit.Obsolete.Count} · ajenas {string.Join(", ", audit.Foreign.Select(f => f.Line.Value + (f.FolderExists ? string.Empty : " (no existe)")))} · repetidas {audit.DuplicatedValues.Count}");
        Console.WriteLine(mount.IsMounted
            ? $"Ruta de carga: activa, {mount.ModIds.Count} mod(s) en {engine.MountDir}\\{ModLoader.Install.InstallEngine.PakName}"
            : $"Ruta de carga: inactiva (línea={mount.LinePresent}, paquete={mount.FolderPresent})");
        return 0;
    }

    private static int Download(string input)
    {
        if (ModLoader.Library.WorkshopClient.ParseId(input) is not { } id)
        {
            Console.Error.WriteLine("ID o enlace del Workshop no válido.");
            return 1;
        }

        using var ctx = OpenContext();
        var found = ctx.Workshop.GetDetailsAsync([id]).GetAwaiter().GetResult();
        if (found.Count == 0)
        {
            Console.Error.WriteLine($"La Web API no devuelve el elemento {id}.");
            return 3;
        }

        var details = found[0];
        Console.WriteLine($"{details.Title} · {details.FileSize} bytes");
        var path = ctx.Downloader.DownloadAsync(details).GetAwaiter().GetResult();
        Console.WriteLine($"Verificado (tamaño + estructura + CRC): {path}");
        Console.WriteLine($"SHA-256: {AtomicFile.Sha256(path)}");
        return 0;
    }

    private static int Diagnose()
    {
        using var ctx = OpenContext();
        var report = ctx.RequireGame().Diagnostics.Run();
        foreach (var issue in report.Issues.OrderByDescending(i => i.Severity))
        {
            Console.WriteLine($"[{issue.Severity}] {issue.Title}");
            Console.WriteLine($"    {issue.Detail}");
            if (issue.RepairLabel is not null)
            {
                Console.WriteLine($"    Reparación disponible (desde la aplicación): {issue.RepairLabel}");
            }
        }

        Console.WriteLine(report.Healthy ? "Estado: correcto" : $"Estado: {report.Issues.Count} hallazgo(s)");
        return report.Healthy ? 0 : 5;
    }

    private static int Library()
    {
        using var ctx = OpenContext();
        var mods = ctx.LoadLibraryAsync().GetAwaiter().GetResult();
        foreach (var m in mods.OrderBy(m => m.DisplayTitle, StringComparer.CurrentCultureIgnoreCase))
        {
            var state = m.EnabledInAddonList switch { true => "ON ", false => "off", null => " - " };
            Console.WriteLine($"{state} {m.Source,-8} {m.Category,-9} {m.SizeBytes / 1024,8} KB  {m.DisplayTitle}{(m.IsValid ? string.Empty : "  [DAÑADO]")}");
        }

        Console.WriteLine($"Total: {mods.Count} mod(s), {mods.Count(m => m.EnabledInAddonList == true)} activado(s).");
        return 0;
    }

    private static int Detect()
    {
        var steam = new SteamLocator(new WindowsSteamRegistry());
        var steamRoot = steam.FindSteamRoot();
        Console.WriteLine($"Steam: {steamRoot ?? "(no encontrado)"}");
        if (steamRoot is not null)
        {
            foreach (var lib in steam.GetLibraryFolders(steamRoot))
            {
                Console.WriteLine($"  Biblioteca: {lib}");
            }

            Console.WriteLine($"  Suscripciones Workshop (550): {WorkshopSubscriptions.Load(steamRoot).Count}");
        }

        var game = new GameLocator(steam).Locate();
        Console.WriteLine(game is null ? "L4D2: (no encontrado)" : $"L4D2: {game.Root} [{game.Source}, Steam={game.IsSteam}]");
        return game is null ? 3 : 0;
    }

    private static int Inspect(string path, bool crc)
    {
        var vpk = VpkArchive.Open(path);
        var info = AddonInfo.Read(vpk);
        var v = VpkValidator.Validate(path, crc);
        Console.WriteLine($"Archivo: {Path.GetFileName(path)}  v{vpk.Version}  entradas={vpk.Entries.Count}  tamaño={new FileInfo(path).Length.ToString("N0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Título: {info.Title ?? "-"} | Autor: {info.Author ?? "-"} | Versión: {info.Version ?? "-"}");
        Console.WriteLine($"Contenido: {info.Content} | Vista previa: {info.PreviewEntry ?? "-"} | Dependencias: {string.Join(",", info.DeclaredDependencies)}");
        Console.WriteLine($"Validación{(crc ? " (CRC)" : string.Empty)}: {(v.IsValid ? "OK" : "FALLO")}");
        foreach (var e in v.Errors)
        {
            Console.WriteLine($"  - {e}");
        }

        return v.IsValid ? 0 : 4;
    }
}
