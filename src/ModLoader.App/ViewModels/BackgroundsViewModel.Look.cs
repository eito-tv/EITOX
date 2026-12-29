using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Backgrounds;
using ModLoader.Library;
using ModLoader.Services;
using ModLoader.Services.Sounds;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>«Menú del juego» › Al abrir, Música and Sonidos (<see cref="MenuLookService"/>), and the game's own pictures for every section.</summary>
public sealed partial class BackgroundsViewModel
{
    private static readonly string AudioFilter = "Canciones, sonidos y videos|" + string.Join(';', SoundFile.Extensions.Select(e => "*" + e));

    private Listening? _listening;

    public MenuPartViewModel? Opening => _parts.FirstOrDefault(p => p.Part.Id == MenuLookService.Opening.Id);

    public MenuPartViewModel? Song => _parts.FirstOrDefault(p => p.Part.Id == MenuLookService.Song.Id);

    public IReadOnlyList<MenuPartViewModel> SoundParts => [.. _parts.Where(p => MenuLookService.Sounds.Contains(p.Part))];

    private IReadOnlyList<MenuPartViewModel> _parts = [];

    /// <summary>What the game shows while it opens: the player's picture or its own.</summary>
    [ObservableProperty]
    private BitmapSource? _openingPicture;

    /// <summary>The menu's own background, behind the outline of the menu while the slot is empty.</summary>
    public BitmapSource? OriginalPicture => Slot.Original;

    partial void OnSlotChanged(BackgroundSlotViewModel value) => OnPropertyChanged(nameof(OriginalPicture));

    private async Task LoadOriginalsAsync()
    {
        if (Context.GameServices?.MenuLook is not { } service || Slots.Any(s => s.Original is not null))
        {
            return;
        }

        var pictures = await Task.Run(() => Slots.Select(s => Bitmap(Lighten(service.OriginalBackground(s.Index)))).ToList());
        foreach (var slot in Slots)
        {
            slot.Original = pictures[slot.Index];
        }

        OnPropertyChanged(nameof(OriginalPicture));
    }

    private async Task LoadLookAsync()
    {
        if (Context.GameServices?.MenuLook is not { } service)
        {
            return;
        }

        if (_listening is null)
        {
            _listening = new Listening(State);
            _listening.PropertyChanged += (_, _) => ShowPlaying();
            State.LibraryReloaded += () => _ = FindRivalsAsync();
        }

        if (_parts.Count == 0)
        {
            _parts = [.. MenuLookService.Sounds.Append(MenuLookService.Song).Append(MenuLookService.Opening).Select(p => new MenuPartViewModel(p, service.OriginalSound(p)))];
            OnPropertyChanged(nameof(Opening));
            OnPropertyChanged(nameof(Song));
            OnPropertyChanged(nameof(SoundParts));
        }

        OpeningPicture = await Task.Run(() => Bitmap(service.CurrentOpening() ?? service.OriginalOpening()));
        foreach (var part in _parts)
        {
            (part.Mine, part.MinePath) = (service.NameOf(part.Part), service.FileOf(part.Part));
        }

        Mark(OpeningId, Opening!.HasMine);
        Mark(SongId, Song!.HasMine);
        Mark(SoundsId, SoundParts.Any(p => p.HasMine));
        await FindRivalsAsync();
    }

    private async Task FindRivalsAsync()
    {
        var (mods, parts) = (State.Mods, _parts);
        var rivals = await Task.Run(() => parts.Select(p => MenuRivals.Find(mods, p.Part)).ToList());
        for (var i = 0; i < parts.Count; i++)
        {
            parts[i].Rivals = rivals[i];
        }
    }

    private void Mark(string section, bool mine) => Sections.First(s => s.Id == section).IsMine = mine;

    private void ShowPlaying()
    {
        foreach (var part in _parts)
        {
            part.ShowPlaying(_listening?.Playing);
        }
    }

    [RelayCommand]
    private void ListenOriginal(MenuPartViewModel? part) => _listening?.Toggle(part?.OriginalPath);

    [RelayCommand]
    private void ListenMine(MenuPartViewModel? part) => _listening?.Toggle(part?.MinePath);

    [RelayCommand]
    private async Task ChoosePart(MenuPartViewModel? part)
    {
        if (part is not null && Dialogs.OpenFile(part == Opening ? ImageFilter : AudioFilter) is { } file)
        {
            await PutAsync(part, file);
        }
    }

    public static bool Takes(MenuPartViewModel part, string file)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Part.Id == MenuLookService.Opening.Id ? BackgroundSlotViewModel.IsSupportedImage(file) : SoundFile.IsSupported(file);
    }

    /// <summary>A file chosen or dropped: it is turned into what the game expects and put in its place.</summary>
    public Task PutAsync(MenuPartViewModel part, string file) => RunAsync($"Poniendo «{Path.GetFileName(file)}»", async () =>
    {
        var service = Context.RequireGame().MenuLook;
        _listening?.Stop();
        var name = Path.GetFileName(file);
        await Task.Run(() =>
        {
            if (part.Part == MenuLookService.Opening)
            {
                service.SetOpening(WicImageLoader.Load(file).Frames[0], name);
            }
            else if (part.Part == MenuLookService.Song)
            {
                service.Set(part.Part, SoundFile.ToMenuSong(file, Context.Paths.Cache), name);
            }
            else
            {
                service.Set(part.Part, SoundFile.ToMenuSound(file, part.Part.MaxSeconds, LoudnessOf(part.OriginalPath)), name);
            }
        });
        await LoadLookAsync();
        Status = $"✓ «{part.Name}» cambiado. Abre Left 4 Dead 2 para comprobarlo.";
    });

    [RelayCommand]
    private Task RevertPart(MenuPartViewModel? part) => part is null ? Task.CompletedTask : RunAsync($"Volviendo al original en «{part.Name}»", async () =>
    {
        var service = Context.RequireGame().MenuLook;
        _listening?.Stop();
        await Task.Run(() => service.Revert(part.Part));
        await LoadLookAsync();
        Status = $"✓ «{part.Name}» vuelve a ser como lo trae el juego.";
    });

    /// <summary>Switches off, not deletes, the loose mods that change the same thing.</summary>
    [RelayCommand]
    private Task SwitchRivalsOff(MenuPartViewModel? part) => part is not { CanSwitchRivalsOff: true } ? Task.CompletedTask : RunAsync("Apagando el mod", async () =>
    {
        var engine = Context.RequireGame().Engine;
        IReadOnlyList<ModRecord> rivals = part.Rivals;
        if (!Dialogs.Confirm("Apagar el mod", $"«{rivals[0].DisplayTitle}»{(rivals.Count > 1 ? $" y {rivals.Count - 1} más dejan" : " deja")} de funcionar por completo, no solo en el menú. Puedes volver a ponerlo en «Mods».", confirmText: "Apagar"))
        {
            return;
        }

        await Task.Run(() => engine.SetEnabled(rivals, enabled: false));
        await State.ReloadLibraryAsync();
        Status = "✓ Listo: ahora manda lo tuyo.";
    });

    /// <summary>The player's sound ends up as loud as the one it replaces.</summary>
    private static double LoudnessOf(string? original) =>
        original is not null && WavClip.TryRead(File.ReadAllBytes(original)) is { Loudness: > 0 } clip ? Math.Max(clip.Loudness, 0.06) : 0.12;

    /// <summary>They are made to be seen full screen in the dark: as small as here nobody would recognise them.</summary>
    private static RgbaImage? Lighten(RgbaImage? picture)
    {
        if (picture is not null)
        {
            var lighter = Enumerable.Range(0, 256).Select(v => (byte)Math.Round(Math.Pow(v / 255d, 0.65) * 255)).ToArray();
            for (var i = 0; i < picture.Pixels.Length; i++)
            {
                if (i % 4 != 3)
                {
                    picture.Pixels[i] = lighter[picture.Pixels[i]];
                }
            }
        }

        return picture;
    }

    private static BitmapSource? Bitmap(RgbaImage? picture)
    {
        if (picture is null)
        {
            return null;
        }

        var bitmap = WicImageLoader.ToBitmap(picture);
        bitmap.Freeze();
        return bitmap;
    }
}
