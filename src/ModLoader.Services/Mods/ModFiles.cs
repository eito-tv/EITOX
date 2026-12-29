using System.IO.Compression;

namespace ModLoader.Services.Mods;

/// <summary>
/// What a player hands over to add: VPK files, the ZIP they were downloaded in or the folder where they are. What a ZIP carries is
/// taken out to a folder of its own that disappears with this. Whatever cannot be used says why, with what to do.
/// </summary>
public sealed class ModFiles : IDisposable
{
    private readonly string _work;
    private readonly List<string> _vpks = [], _problems = [];

    private ModFiles(string work) => _work = work;

    public IReadOnlyList<string> Vpks => _vpks;

    /// <summary>One sentence for each thing that cannot be added.</summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <param name="work">A folder of our own, that does not exist yet: only used, and then deleted, when there is a ZIP.</param>
    public static ModFiles Open(IEnumerable<string> paths, string work)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var files = new ModFiles(work);
        try
        {
            foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                files.Take(path);
            }
        }
        catch
        {
            files.Dispose();
            throw;
        }

        return files;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_work))
            {
                Directory.Delete(_work, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An antivirus still reading it: it stays in the temporary folder of Windows, which cleans itself.
        }
    }

    private void Take(string path)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        if (Directory.Exists(path))
        {
            var inside = Directory.EnumerateFiles(path, "*.vpk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Order(StringComparer.OrdinalIgnoreCase).ToList();
            _vpks.AddRange(inside);
            if (inside.Count == 0)
            {
                _problems.Add($"«{name}» no trae ningún mod (.vpk).");
            }

            return;
        }

        if (!File.Exists(path))
        {
            _problems.Add($"«{name}» ya no está donde estaba.");
            return;
        }

        switch (Path.GetExtension(path).ToUpperInvariant())
        {
            case ".VPK":
                _vpks.Add(path);
                break;
            case ".ZIP":
                Unzip(path, name);
                break;
            case ".RAR" or ".7Z":
                _problems.Add($"«{name}» está comprimido: ábrelo, saca el archivo .vpk y arrástralo aquí.");
                break;
            default:
                _problems.Add($"«{name}» no es un mod: los mods de Left 4 Dead 2 terminan en .vpk.");
                break;
        }
    }

    private void Unzip(string path, string name)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var mods = zip.Entries.Where(e => e.Length > 0 && Path.GetExtension(e.FullName).Equals(".vpk", StringComparison.OrdinalIgnoreCase)).ToList();
            if (mods.Count == 0)
            {
                _problems.Add($"«{name}» no trae ningún mod (.vpk).");
                return;
            }

            Directory.CreateDirectory(_work);
            foreach (var entry in mods)
            {
                var target = FreeName(Path.GetFileName(entry.FullName.Replace('\\', '/'))); // the name alone: a ZIP never chooses the folder
                using var from = entry.Open();
                using var to = File.Create(target);
                Copy(from, to, entry.Length);
                _vpks.Add(target);
            }
        }
        catch (InvalidDataException)
        {
            _problems.Add($"«{name}» está dañado o tiene contraseña. Descárgalo otra vez.");
        }
    }

    /// <summary>Never more than what the ZIP says it carries: one that lies cannot fill the disk.</summary>
    private static void Copy(Stream from, Stream to, long length)
    {
        var buffer = new byte[128 * 1024];
        int read;
        while ((read = from.Read(buffer)) > 0)
        {
            if ((length -= read) < 0)
            {
                throw new InvalidDataException("El ZIP trae más de lo que dice.");
            }

            to.Write(buffer, 0, read);
        }
    }

    private string FreeName(string name)
    {
        var target = Path.Combine(_work, name);
        for (var n = 2; File.Exists(target); n++)
        {
            target = Path.Combine(_work, $"{Path.GetFileNameWithoutExtension(name)} ({n}).vpk");
        }

        return target;
    }
}
