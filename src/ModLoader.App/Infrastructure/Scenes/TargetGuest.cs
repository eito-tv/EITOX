using System.Windows;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>Somebody to aim at: a common infected that sways in its place, with the middle of the picture on its chest.</summary>
public sealed class TargetGuest : ISceneGuest
{
    private const int Height = 44;

    /// <summary>From its feet to the chest, which is what is aimed at.</summary>
    private const int Chest = 31;

    /// <summary>It moves by itself: nothing else changes it.</summary>
    public event Action? Changed
    {
        add { }
        remove { }
    }

    public void Paint(PixelCanvas art, Int32Rect view, double t)
    {
        ArgumentNullException.ThrowIfNull(art);
        Commons.Of(Height).Draw(art, Commons.Waiting(t, 1, view.X + (view.Width / 2.0)), view.Y + (view.Height / 2) + Chest, new Shade(0xFF0B0E16, 0xFF8AB6DC));
    }
}
