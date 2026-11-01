using System.Text;

namespace ModLoader.Core;

/// <summary>
/// The game's left4dead2/addonlist.txt: ordered "key" "0|1" pairs where key is "name.vpk" or "workshop\&lt;id&gt;.vpk".
/// Backslashes are literal (no escaping) and line endings of the existing file are preserved.
/// </summary>
public sealed class AddonListFile
{
    private readonly List<KeyValuePair<string, bool>> _entries = [];

    public string NewLine { get; private set; } = "\n";

    public IReadOnlyList<KeyValuePair<string, bool>> Entries => _entries;

    public static string KeyFor(string relativeToAddons) => relativeToAddons.Replace('/', '\\');

    public static AddonListFile Load(string path)
    {
        var file = new AddonListFile();
        if (!File.Exists(path))
        {
            return file;
        }

        var text = File.ReadAllText(path, Encoding.UTF8);
        file.NewLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var list = KeyValuesParser.Parse(text, KvParseOptions.GameFile)["AddonList"];
        foreach (var child in list?.Children.Where(c => !c.IsBlock) ?? [])
        {
            file.Set(child.Key, child.Value == "1");
        }

        return file;
    }

    public bool? Get(string key)
    {
        var i = IndexOf(key);
        return i < 0 ? null : _entries[i].Value;
    }

    public void Set(string key, bool enabled)
    {
        var normalized = KeyFor(key);
        var i = IndexOf(normalized);
        if (i < 0)
        {
            _entries.Add(new(normalized, enabled));
        }
        else
        {
            _entries[i] = new(_entries[i].Key, enabled);
        }
    }

    public bool Remove(string key)
    {
        var i = IndexOf(key);
        if (i < 0)
        {
            return false;
        }

        _entries.RemoveAt(i);
        return true;
    }

    public string Serialize()
    {
        var sb = new StringBuilder();
        sb.Append("\"AddonList\"").Append(NewLine).Append('{').Append(NewLine);
        foreach (var (key, enabled) in _entries)
        {
            sb.Append('\t').Append('"').Append(key).Append("\"\t\t\"").Append(enabled ? '1' : '0').Append('"').Append(NewLine);
        }

        sb.Append('}').Append(NewLine);
        return sb.ToString();
    }

    public void Save(string path) => AtomicFile.WriteAllText(path, Serialize());

    private int IndexOf(string key)
    {
        var normalized = KeyFor(key);
        return _entries.FindIndex(e => string.Equals(e.Key, normalized, StringComparison.OrdinalIgnoreCase));
    }
}
