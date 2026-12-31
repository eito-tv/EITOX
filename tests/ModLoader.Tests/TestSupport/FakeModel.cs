using System.Buffers.Binary;
using System.Text;

namespace ModLoader.Tests.TestSupport;

/// <summary>A model of the game with nothing but its points (muzzle, light).</summary>
internal static class FakeModel
{
    private const int First = 248, Size = 92;

    public static byte[] Weapon(int build, params string[] points)
    {
        var names = points.Select(p => Encoding.ASCII.GetBytes(p + '\0')).ToList();
        var model = new byte[First + (points.Length * Size) + names.Sum(n => n.Length)];
        void Set(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(at), value);
        "IDST"u8.CopyTo(model);
        Set(4, 49);
        Set(8, build);
        Set(240, points.Length);
        Set(244, First);
        var text = First + (points.Length * Size);
        for (var i = 0; i < points.Length; i++)
        {
            Set(First + (i * Size), text - First - (i * Size));
            names[i].CopyTo(model, text);
            text += names[i].Length;
        }

        return model;
    }

    public static string[] PointsOf(byte[] model)
    {
        int Get(int at) => BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(at));
        return [.. Enumerable.Range(0, Get(240)).Select(i => First + (i * Size) + Get(First + (i * Size))).Select(at => Encoding.ASCII.GetString(model, at, Array.IndexOf(model, (byte)0, at) - at))];
    }
}
