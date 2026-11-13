using System.Globalization;
using System.Text.Json;

namespace ModLoader.Core;

public enum DataFolderMigrationOutcome
{
    /// <summary>Nothing to move: no earlier data, or a custom folder (EITOX_DATA / MODLOADER_DATA) is in use.</summary>
    NotNeeded,

    /// <summary>%LOCALAPPDATA%\ModLoader was renamed to %LOCALAPPDATA%\EITOX.</summary>
    Migrated,

    /// <summary>Both folders hold data: EITOX keeps its own and leaves the old one untouched (nothing is merged or overwritten).</summary>
    BothExist,

    /// <summary>The old folder could not be moved (in use, permissions): it is used as it is this time and the move is retried next start.</summary>
    UsingLegacy,
}

public sealed record DataFolderMigrationResult(DataFolderMigrationOutcome Outcome, string Root, string? Legacy = null, string? Error = null)
{
    public string Describe() => Outcome switch
    {
        DataFolderMigrationOutcome.Migrated => $"Datos de ModLoader trasladados de «{Legacy}» a «{Root}».",
        DataFolderMigrationOutcome.BothExist => $"Existen «{Root}» y la carpeta antigua «{Legacy}»: se usa la de EITOX y la antigua no se toca.",
        DataFolderMigrationOutcome.UsingLegacy => $"No se pudo trasladar «{Legacy}» ({Error}); se usa tal cual y se reintentará al volver a abrir EITOX.",
        _ => $"Carpeta de datos: «{Root}».",
    };
}

/// <summary>
/// Moves the data of ModLoader (the name of EITOX up to 0.6.0) to EITOX's folder, once. The whole folder is renamed in one
/// step on the same disk, so nothing is copied twice and nothing valid is overwritten: if EITOX's folder already has data
/// the old one is left alone. Stored records hold game paths, never paths of this folder, so they stay valid after the
/// rename. To undo it, close EITOX and rename the folder back. A record of the move is written in config.
/// </summary>
public static class DataFolderMigration
{
    public const string FolderName = "EITOX";
    public const string LegacyFolderName = "ModLoader";
    public const string RecordFileName = "migracion-desde-modloader.json";

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <param name="migrate">False for tools that only read (the CLI): the old folder is used as it is and nothing is renamed or removed; only the app migrates.</param>
    public static DataFolderMigrationResult Resolve(string localAppData, Func<string, string?> environment, bool migrate = true)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if ((environment("EITOX_DATA") ?? environment("MODLOADER_DATA")) is { Length: > 0 } custom)
        {
            return new(DataFolderMigrationOutcome.NotNeeded, Path.GetFullPath(custom));
        }

        var current = Path.Combine(localAppData, FolderName);
        var legacy = Path.Combine(localAppData, LegacyFolderName);
        if (!Directory.Exists(legacy))
        {
            return new(DataFolderMigrationOutcome.NotNeeded, current);
        }

        if (Directory.Exists(current))
        {
            if (Directory.EnumerateFileSystemEntries(current).Any())
            {
                return new(DataFolderMigrationOutcome.BothExist, current, legacy);
            }

            if (migrate)
            {
                Directory.Delete(current); // empty: left by a failed start, safe to replace
            }
        }

        if (!migrate)
        {
            return new(DataFolderMigrationOutcome.UsingLegacy, legacy, legacy, "solo la aplicación EITOX traslada la carpeta de datos");
        }

        try
        {
            Directory.Move(legacy, current);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(DataFolderMigrationOutcome.UsingLegacy, legacy, legacy, ex.Message);
        }

        try
        {
            var config = Directory.CreateDirectory(Path.Combine(current, "config")).FullName;
            var record = new
            {
                Fecha = DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture),
                Desde = legacy,
                Hacia = current,
                Nota = "Carpeta de datos de ModLoader renombrada a EITOX. Para deshacerlo: cierra EITOX y vuelve a llamarla ModLoader.",
            };
            AtomicFile.WriteAllText(Path.Combine(config, RecordFileName), JsonSerializer.Serialize(record, Indented));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The move itself succeeded; the record is only informative (the log entry also says it).
        }

        return new(DataFolderMigrationOutcome.Migrated, current, legacy);
    }
}
