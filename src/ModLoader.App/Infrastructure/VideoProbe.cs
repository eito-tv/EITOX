using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ModLoader.Core;

namespace ModLoader.App.Infrastructure;

/// <summary>Size, length and one picture of a video, read through Windows' own media player (the same one Sprays uses).</summary>
public sealed record VideoInfo(int Width, int Height, double Seconds, BitmapSource Frame);

public static class VideoProbe
{
    /// <summary>Formats RAD Video Tools reads through Windows (Media Foundation).</summary>
    public static readonly string[] Extensions = [".mp4", ".m4v", ".mov", ".wmv", ".avi"];

    public static bool IsVideo(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// <paramref name="count"/> small pictures spread over the video, for the time line (on the UI thread, like
    /// <see cref="ProbeAsync"/>). Empty when the video cannot be read.
    /// </summary>
    public static async Task<IReadOnlyList<BitmapSource>> ThumbnailsAsync(string path, double seconds, int count, int height = 54)
    {
        var player = new MediaPlayer { ScrubbingEnabled = true, IsMuted = true, Volume = 0 };
        var opened = new TaskCompletionSource();
        player.MediaOpened += (_, _) => opened.TrySetResult();
        player.MediaFailed += (_, _) => opened.TrySetResult();
        var thumbs = new List<BitmapSource>();
        try
        {
            player.Open(new Uri(Path.GetFullPath(path)));
            if (await Task.WhenAny(opened.Task, Task.Delay(TimeSpan.FromSeconds(20))) != opened.Task)
            {
                return thumbs;
            }

            player.Play();
            for (var i = 0; i < 40 && player.NaturalVideoWidth == 0; i++)
            {
                await Task.Delay(50);
            }

            player.Pause();
            if (player.NaturalVideoWidth == 0)
            {
                return thumbs;
            }

            var w = Math.Max(1, (int)(player.NaturalVideoWidth * height / (double)player.NaturalVideoHeight));
            for (var i = 0; i < count; i++)
            {
                player.Position = TimeSpan.FromSeconds(seconds * (i + 0.5) / count);
                await Task.Delay(i == 0 ? 250 : 120);
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawVideo(player, new Rect(0, 0, w, height));
                }

                var bmp = new RenderTargetBitmap(w, height, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(visual);
                bmp.Freeze();
                thumbs.Add(bmp);
            }

            return thumbs;
        }
        finally
        {
            player.Close();
        }
    }

    /// <summary>Opens <paramref name="path"/> on the UI thread (the player needs it) and grabs the frame at about one second.</summary>
    public static async Task<VideoInfo> ProbeAsync(string path, int maxEdge = 960)
    {
        var player = new MediaPlayer { ScrubbingEnabled = true, IsMuted = true, Volume = 0 };
        var opened = new TaskCompletionSource();
        player.MediaOpened += (_, _) => opened.TrySetResult();
        player.MediaFailed += (_, e) => opened.TrySetException(e.ErrorException ?? new InvalidOperationException("formato no compatible"));
        try
        {
            player.Open(new Uri(Path.GetFullPath(path)));
            if (await Task.WhenAny(opened.Task, Task.Delay(TimeSpan.FromSeconds(20))) != opened.Task)
            {
                throw new ModLoaderException(ErrorCode.InvalidFormat, "El video tarda demasiado en abrirse.");
            }

            try
            {
                await opened.Task;
            }
            catch (Exception ex) when (ex is not ModLoaderException)
            {
                throw new ModLoaderException(ErrorCode.Unsupported, $"Windows no puede abrir este video ({ex.Message}). Prueba con un MP4.");
            }

            player.Play();
            for (var i = 0; i < 40 && player.NaturalVideoWidth == 0; i++)
            {
                await Task.Delay(50);
            }

            player.Pause();
            if (player.NaturalVideoWidth == 0 || player.NaturalVideoHeight == 0 || !player.NaturalDuration.HasTimeSpan)
            {
                throw new ModLoaderException(ErrorCode.InvalidFormat, "No se pudo leer la imagen o la duración del video.");
            }

            var seconds = player.NaturalDuration.TimeSpan.TotalSeconds;
            player.Position = TimeSpan.FromSeconds(Math.Min(1, seconds / 2));
            await Task.Delay(300);
            var k = Math.Min(1.0, (double)maxEdge / Math.Max(player.NaturalVideoWidth, player.NaturalVideoHeight));
            var w = Math.Max(1, (int)(player.NaturalVideoWidth * k));
            var h = Math.Max(1, (int)(player.NaturalVideoHeight * k));
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawVideo(player, new Rect(0, 0, w, h));
            }

            var frame = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            frame.Render(visual);
            frame.Freeze();
            return new VideoInfo(player.NaturalVideoWidth, player.NaturalVideoHeight, seconds, frame);
        }
        finally
        {
            player.Close();
        }
    }
}
