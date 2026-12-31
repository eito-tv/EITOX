using System.Buffers.Binary;
using System.Text;

namespace ModLoader.Core;

/// <summary>
/// Where the light of the flashlight comes from. The model of each weapon of the first person says it with a point called
/// «flashlight», and in most of them that point is turned a quarter: a drawing is seen lying down. The game puts the light in the
/// middle of the view, upright and always the same size, with the weapons that do not have it (H32 of docs/hallazgos.md). The
/// setting of the game that does the same (r_flashlight_attach_to_viewmodel) is a cheat: it does nothing in Versus.
/// </summary>
public static class WeaponLight
{
    /// <summary>
    /// In the mod and in the package of a flashlight that is drawn upright, with whose it is: the weapons that come with it have to be put right too.
    /// </summary>
    public const string MarkPath = "materials/effects/flashlight001_eitox.txt";

    /// <summary>Bigger than any weapon there is.</summary>
    public const int LargestModel = 16 * 1024 * 1024;

    private const string PointName = "flashlight";
    private const int PointSize = 92, CountAt = 240, FirstAt = 244;

    /// <summary>The model of something held in the hand, as the player sees it.</summary>
    /// <param name="path">Inside the mod, in lower case.</param>
    public static bool IsHeld(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.StartsWith("models/", StringComparison.Ordinal) && path.EndsWith(".mdl", StringComparison.Ordinal)
            && path.AsSpan(path.LastIndexOf('/') + 1).StartsWith("v_", StringComparison.Ordinal);
    }

    /// <summary>The files that say what a mod is about: without the weapons that only come for the flashlight.</summary>
    public static IReadOnlyList<string> WithoutHelpers(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var all = paths.ToList();
        return all.Contains(MarkPath) ? [.. all.Where(p => p != MarkPath && !IsHeld(p))] : all;
    }

    /// <summary>
    /// The same model without that point: nothing else of it changes, not even the number that ties it to its other files. The very
    /// same when it does not have it or it is not understood.
    /// </summary>
    public static byte[] Free(byte[] model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Length < FirstAt + 4 || !model.AsSpan(0, 4).SequenceEqual("IDST"u8))
        {
            return model;
        }

        byte[]? free = null;
        var (count, first) = (Int(model, CountAt), Int(model, FirstAt));
        for (var i = 0; i < count && first > 0 && first + ((i + 1L) * PointSize) <= model.Length; i++)
        {
            var point = first + (i * PointSize);
            var name = point + (long)Int(model, point);
            if (name > 0 && name + PointName.Length < model.Length && model[name + PointName.Length] == 0
                && Encoding.ASCII.GetString(model, (int)name, PointName.Length).Equals(PointName, StringComparison.OrdinalIgnoreCase))
            {
                // Its name starts one letter later: the game no longer finds it, and the text, which others can share, stays.
                BinaryPrimitives.WriteInt32LittleEndian((free ??= [.. model]).AsSpan(point), Int(model, point) + 1);
            }
        }

        return free ?? model;
    }

    /// <summary>What ties a model to its other files; null when it is not a model.</summary>
    public static int? BuildOf(byte[] model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.Length >= 12 && model.AsSpan(0, 4).SequenceEqual("IDST"u8) ? Int(model, 8) : null;
    }

    private static int Int(byte[] bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));
}
