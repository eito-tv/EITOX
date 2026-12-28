using System.Text;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Vpk;

namespace ModLoader.Backgrounds;

/// <summary>
/// An addon EITOX writes itself (<see cref="EitoxAddons"/>), always whole: with files it is written and switched on in
/// addonlist.txt; without any, both go away. One transaction: a failure puts everything back as it was.
/// </summary>
internal sealed class OwnAddon(GameInstallation game, TransactionJournal journal, string fileName, string title, string description)
{
    private readonly string _key = AddonListFile.KeyFor(fileName);

    public string FilePath => Path.Combine(game.AddonsDir, fileName);

    /// <summary>In place and switched on (another tool could have changed addonlist.txt).</summary>
    public bool IsActive() => File.Exists(FilePath) && File.Exists(game.AddonListPath) && AddonListFile.Load(game.AddonListPath).Get(_key) == true;

    public void Write(string label, IReadOnlyCollection<VpkSourceFile> files)
    {
        using var tx = journal.Begin(label, [FilePath, game.AddonListPath]);
        if (files.Count == 0)
        {
            tx.Step("quitar el addon", () =>
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }
            });
            tx.Step("quitar su entrada de addonlist.txt", () => EditAddonList(list => list.Remove(_key)));
        }
        else
        {
            if (!File.Exists(FilePath))
            {
                tx.TrackCreated(FilePath);
            }

            tx.Step("escribir el addon", () =>
            {
                Directory.CreateDirectory(game.AddonsDir);
                AtomicFile.Write(FilePath, output => VpkWriter.Write(output, [VpkSourceFile.FromBytes("addoninfo.txt", Encoding.UTF8.GetBytes(Info())), .. files]));
            });
            tx.Step("activarlo en addonlist.txt", () => EditAddonList(list => list.Set(_key, true)));
        }

        tx.Commit();
    }

    private void EditAddonList(Action<AddonListFile> change)
    {
        var list = AddonListFile.Load(game.AddonListPath);
        change(list);
        list.Save(game.AddonListPath);
    }

    private string Info() => $$"""
        "AddonInfo"
        {
            addonSteamAppID     550
            addontitle          "{{title}}"
            addonversion        1
            addonauthor         "EITOX"
            addonDescription    "{{description}}"
            addonContent_Campaign 0
        }
        """;
}
