using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ModLoader.Sprays;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>
/// A small still picture of a scene, to choose it. It is taken once, at half size, and kept; the art of the scene is read
/// aside and put away again.
/// </summary>
public sealed class ScenePicture : Image
{
    /// <summary>A moment when every scene looks its best: nothing fades or flashes.</summary>
    private const double Moment = 6;

    private static readonly Dictionary<LivingScene, BitmapSource> Taken = [];

    public static readonly DependencyProperty SceneProperty = DependencyProperty.Register(nameof(Scene), typeof(LivingScene), typeof(ScenePicture),
        new PropertyMetadata(null, (d, _) => ((ScenePicture)d).Show()));

    public LivingScene? Scene
    {
        get => (LivingScene?)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    /// <summary>The whole picture of a scene in that moment, 0xRRGGBB, <see cref="PixelCanvas.Width"/> pixels a row.</summary>
    public static async Task<uint[]> StillAsync(LivingScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        await Task.Run(scene.Load);
        var art = new PixelCanvas();
        scene.Render(art, Moment); // here and not aside: the page may be drawing it too
        scene.Unload();
        return art.Pixels;
    }

    /// <summary>A scene as a picture that covers that size. Each pixel, a square: as it is drawn on the screen.</summary>
    public static async Task<RgbaImage> EnlargedAsync(LivingScene scene, int width, int height)
    {
        var times = (int)Math.Ceiling(Math.Max(width / (double)PixelCanvas.Width, height / (double)PixelCanvas.Height));
        var pixels = await StillAsync(scene);
        return await Task.Run(() =>
        {
            var image = new RgbaImage(PixelCanvas.Width * times, PixelCanvas.Height * times);
            for (var y = 0; y < image.Height; y++)
            {
                for (var x = 0; x < image.Width; x++)
                {
                    var c = pixels[(y / times * PixelCanvas.Width) + (x / times)];
                    image.Set(x, y, (byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                }
            }

            return image;
        });
    }

    private async void Show()
    {
        if (Scene is not { } scene)
        {
            return;
        }

        if (!Taken.ContainsKey(scene))
        {
            await Task.Run(scene.Load);
            await Dispatcher.InvokeAsync(() => Take(scene), DispatcherPriority.Background); // here and not aside: the page may be drawing it too
            scene.Unload();
        }

        if (Scene == scene)
        {
            Source = Taken.GetValueOrDefault(scene);
        }
    }

    private static void Take(LivingScene scene)
    {
        if (Taken.ContainsKey(scene) || !scene.IsReady)
        {
            return;
        }

        var art = new PixelCanvas();
        scene.Render(art, Moment);
        var whole = BitmapSource.Create(PixelCanvas.Width, PixelCanvas.Height, 96, 96, PixelFormats.Bgr32, null, art.Pixels, PixelCanvas.Width * 4);
        var half = new WriteableBitmap(new TransformedBitmap(whole, new ScaleTransform(0.5, 0.5)));
        half.Freeze();
        Taken[scene] = half;
    }
}
