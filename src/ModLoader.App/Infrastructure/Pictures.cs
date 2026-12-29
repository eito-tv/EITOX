using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The pictures of mods and packages: read without locking the file and at the size they are seen. The last ones are kept,
/// so going back up a list does not read them again; a file that changes is another picture.
/// </summary>
internal static class Pictures
{
    /// <summary>Some 60 MB of cards at most.</summary>
    private const int Kept = 160;

    private static readonly Dictionary<Key, LinkedListNode<(Key Key, BitmapSource Picture)>> Index = [];

    /// <summary>The last one used is the first.</summary>
    private static readonly LinkedList<(Key Key, BitmapSource Picture)> Latest = new();

    private static readonly Lock Gate = new();

    /// <summary>The picture if it is at hand; it reads nothing.</summary>
    public static BitmapSource? Cached(string file, int width)
    {
        var key = Key.Of(file, width);
        lock (Gate)
        {
            if (!Index.TryGetValue(key, out var found))
            {
                return null;
            }

            Latest.Remove(found);
            Latest.AddFirst(found);
            return found.Value.Picture;
        }
    }

    /// <summary>Reads it, from any thread. Null when there is no file or it is not a picture.</summary>
    public static BitmapSource? Read(string file, int width)
    {
        if (Cached(file, width) is { } ready)
        {
            return ready;
        }

        try
        {
            if (!File.Exists(file))
            {
                return null;
            }

            var key = Key.Of(file, width);
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.CreateOptions = BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.IgnoreImageCache;
            picture.DecodePixelWidth = width;
            picture.UriSource = new Uri(file);
            picture.EndInit();
            picture.Freeze();
            Keep(key, picture);
            return picture;
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or UnauthorizedAccessException or FileFormatException or ArgumentException or InvalidOperationException or OverflowException or ExternalException)
        {
            return null; // a broken preview: the card shows the logo
        }
    }

    private static void Keep(Key key, BitmapSource picture)
    {
        lock (Gate)
        {
            if (Index.ContainsKey(key))
            {
                return; // two cards asked for it at once
            }

            Index[key] = Latest.AddFirst((key, picture));
            if (Latest.Count > Kept)
            {
                Index.Remove(Latest.Last!.Value.Key);
                Latest.RemoveLast();
            }
        }
    }

    private readonly record struct Key(string File, int Width, long Written)
    {
        public static Key Of(string file, int width) => new(file, width, System.IO.File.GetLastWriteTimeUtc(file).Ticks);
    }
}
