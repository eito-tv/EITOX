using System.IO;
using System.Windows.Media;
using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Sprays;

namespace ModLoader.App.Infrastructure;

/// <summary>Small stills of the backgrounds of the menu: the player's when they have put theirs, or the five of their game.</summary>
public sealed class MenuPictures(ModLoaderContext context)
{
    private const int Wide = 320, Tall = 180;

    /// <summary>Of the picture kept with a background, which «Menú del juego» shows big.</summary>
    private const int KeptWide = 768, KeptTall = 432;

    private string? _madeFor;
    private IReadOnlyList<ImageSource> _made = [];

    /// <summary>Empty when there is nothing to show (without the game, or a ready video that cannot be opened). They are kept until something changes.</summary>
    public async Task<IReadOnlyList<ImageSource>> LoadAsync(bool isMine)
    {
        List<string> stills = isMine ? [.. (context.GameServices?.Backgrounds.InMenu ?? []).Select(m => m.Still).OfType<string>()] : [];
        // Applied by an earlier version, there is no picture of it: what is in the editor is most likely the same.
        List<SavedBackground> slots = isMine && stills.Count == 0
            ? [.. new BackgroundEditorStore(context.Paths, context.Log).Load().Slots.OfType<SavedBackground>().Where(s => File.Exists(s.SourcePath))] : [];
        var key = isMine
            ? string.Join('|', stills.Select(s => $"{s}{File.GetLastWriteTimeUtc(s).Ticks}").Concat(slots.Select(s => $"{s}{File.GetLastWriteTimeUtc(s.SourcePath).Ticks}")))
            : $"juego|{context.GameServices?.Game.Root}";
        if (key == _madeFor)
        {
            return _made;
        }

        var pictures = new List<ImageSource>();
        if (isMine)
        {
            foreach (var background in stills.Select(s => new SavedBackground(s, BackgroundEdits.None)).Concat(slots))
            {
                if (await StillAsync(background) is { } still)
                {
                    pictures.Add(WicImageLoader.ToBitmap(still));
                }
            }
        }
        else if (context.GameServices?.MenuLook is { } menu)
        {
            pictures.AddRange(await Task.Run(() => Enumerable.Range(0, MenuBackgroundService.FileCount).Select(n => Original(menu, n)).OfType<ImageSource>().ToList()));
        }

        (_madeFor, _made) = (key, pictures);
        return pictures;
    }

    private System.Windows.Media.Imaging.BitmapSource? Original(MenuLookService menu, int index)
    {
        try
        {
            return menu.OriginalBackground(index) is { } picture ? WicImageLoader.ToBitmap(ImageOps.Fit(picture, Wide, Tall, FitMode.Stretch)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            context.Log.Warn("inicio", $"No se pudo ver un fondo del juego: {ex.Message}");
            return null;
        }
    }

    /// <summary>A picture of a background as it will be seen, kept with it when it is applied; null when it cannot be opened.</summary>
    public async Task<string?> SaveStillAsync(SavedBackground slot, string path)
    {
        if (await StillAsync(slot, KeptWide, KeptTall) is not { } still)
        {
            return null;
        }

        await File.WriteAllBytesAsync(path, PictureFiles.ToPng(still));
        return path;
    }

    private async Task<RgbaImage?> StillAsync(SavedBackground slot, int width = Wide, int height = Tall)
    {
        try
        {
            if (string.Equals(Path.GetExtension(slot.SourcePath), ".bik", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var source = VideoProbe.IsVideo(slot.SourcePath)
                ? WicImageLoader.ToRgba((await VideoProbe.ProbeAsync(slot.SourcePath, width * 2)).Frame)
                : await Task.Run(() => WicImageLoader.Load(slot.SourcePath).Frames[0]);
            return await Task.Run(() => BackgroundRenderer.Render(source, slot.Edits, width, height));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException or NotSupportedException)
        {
            context.Log.Warn("inicio", $"No se pudo ver un fondo tuyo: {ex.Message}");
            return null;
        }
    }
}
