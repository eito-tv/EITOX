using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Services.Opening;
using ModLoader.Services.Sounds;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>«Menú del juego» › Al abrir (<see cref="OpeningService"/>), Música and Sonidos (<see cref="MenuLookService"/>), and the game's own pictures for every section.</summary>
public sealed partial class BackgroundsViewModel
{
    private static readonly string AudioFilter = Lang.T("Canciones, sonidos y videos|") + string.Join(';', SoundFile.Extensions.Select(e => "*" + e));

    private Listening? _listening;

    public MenuPartViewModel? Opening => _parts.FirstOrDefault(p => p.Part == OpeningService.Part);

    public MenuPartViewModel? Song => _parts.FirstOrDefault(p => p.Part.Id == MenuLookService.Song.Id);

    public IReadOnlyList<MenuPartViewModel> SoundParts => [.. _parts.Where(p => MenuLookService.Sounds.Contains(p.Part))];

    private IReadOnlyList<MenuPartViewModel> _parts = [];

    /// <summary>What the game shows while it opens: the player's picture or its own.</summary>
    [ObservableProperty]
    private BitmapSource? _openingPicture;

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
            _parts = [.. MenuLookService.Sounds.Append(MenuLookService.Song).Append(OpeningService.Part).Select(p => new MenuPartViewModel(p, service.OriginalSound(p)))];
            OnPropertyChanged(nameof(Opening));
            OnPropertyChanged(nameof(Song));
            OnPropertyChanged(nameof(SoundParts));
        }

        foreach (var part in _parts.Where(p => p != Opening))
        {
            (part.Mine, part.MinePath) = (service.NameOf(part.Part), service.FileOf(part.Part));
        }

        Mark(SongId, Song!.HasMine);
        Mark(SoundsId, SoundParts.Any(p => p.HasMine));
        await FindRivalsAsync();
    }

    private async Task FindRivalsAsync()
    {
        var (mods, parts) = (State.Mods, _parts.Where(p => p != Opening).ToList());
        var rivals = await Task.Run(() => parts.Select(p => MenuRivals.Find(mods, p.Part)).ToList());
        for (var i = 0; i < parts.Count; i++)
        {
            parts[i].Rivals = rivals[i];
        }

        await ShowOpeningAsync(mods);
    }

    /// <summary>What the game shows while it opens, and whose it is.</summary>
    private async Task ShowOpeningAsync(IReadOnlyList<ModRecord> mods)
    {
        if (Opening is not { } part || Context.GameServices?.Opening is not { } service)
        {
            return;
        }

        try
        {
            var (state, picture) = await Task.Run(() => (service.Read(mods), Bitmap(service.Shown())));
            OpeningPicture = picture;
            part.Mine = state.IsOurs && state.Package != state.Game ? service.NameIn(mods) : null;
            part.Rivals = state.IsOurs ? [] : [.. state.InPackage.Select(m => m.Mod)];
            Mark(OpeningId, part.HasMine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Warn("menu", $"No se pudo ver la imagen al abrir: {ex.Message}");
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
        if (part is not null && part == Opening)
        {
            await EditOpeningAsync();
        }
        else if (part is not null && Dialogs.OpenFile(AudioFilter) is { } file)
        {
            await PutAsync(part, file);
        }
    }

    public static bool Takes(MenuPartViewModel part, string file)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Part == OpeningService.Part ? BackgroundSlotViewModel.IsSupportedImage(file) : SoundFile.IsSupported(file);
    }

    /// <summary>A file chosen or dropped: a sound is turned into what the game expects and put in its place; a picture opens its editor.</summary>
    public Task PutAsync(MenuPartViewModel part, string file) => part == Opening ? EditOpeningAsync(file) : RunAsync($"Poniendo «{Path.GetFileName(file)}»", async () =>
    {
        var service = Context.RequireGame().MenuLook;
        _listening?.Stop();
        var name = Path.GetFileName(file);
        await Task.Run(() =>
        {
            if (part.Part == MenuLookService.Song)
            {
                service.Set(part.Part, SoundFile.ToMenuSong(file, Context.Paths.Cache), name);
            }
            else
            {
                service.Set(part.Part, SoundFile.ToMenuSound(file, part.Part.MaxSeconds, LoudnessOf(part.OriginalPath)), name);
            }
        });
        await LoadLookAsync();
        Status = Lang.F($"✓ «{part.Name}» cambiado. Abre Left 4 Dead 2 para comprobarlo.");
    });

    /// <summary>The picture of when the game opens goes into the package.</summary>
    /// <param name="picture">Null: back to the game's own.</param>
    private Task PutOpeningAsync(RgbaImage? picture) => RunAsync(picture is null ? "Volviendo a la imagen del juego" : "Poniendo tu imagen", async () =>
    {
        var service = Context.RequireGame().Opening;
        // Making the package again leaves out the mods of it that are no longer here: that is said before.
        var leaving = await Task.Run(() => service.Plan(State.Mods, null).Leaving);
        if (leaving > 0 && !Dialogs.Confirm(Lang.T("Tu paquete ha cambiado"), OwnPartPage.LeavingText(leaving), confirmText: Lang.T("Continuar")))
        {
            Status = Lang.T("Cancelado: no se ha cambiado nada.");
            return;
        }

        var progress = MountProgressTo(Lang.T("Poniendo tu imagen"));
        var result = picture is null ? await service.UseGameAsync(progress)
            : await Task.Run(() => service.UseAsync(picture, Lang.T("Mi imagen al abrir"), PictureFiles.ToPng(ImageOps.Fit(picture, 320, 180, FitMode.Cover)), progress));
        Progress = null;
        await State.ReloadLibraryAsync();
        await ShowOpeningAsync(State.Mods);
        _isPut = true;
        Status = picture is null ? Lang.T("✓ Al abrir sale otra vez la imagen del juego.")
            : result.CreatedPackage ? Lang.T("✓ Imagen puesta. Creamos tu paquete con ella: el juego solo la lee de ahí.")
            : Lang.T("✓ Imagen puesta. Sale al abrir Left 4 Dead 2.");
    });

    [RelayCommand]
    private Task RevertPart(MenuPartViewModel? part) => part is null ? Task.CompletedTask : part == Opening ? PutOpeningAsync(null) : RunAsync($"Volviendo al original en «{part.Name}»", async () =>
    {
        var service = Context.RequireGame().MenuLook;
        _listening?.Stop();
        await Task.Run(() => service.Revert(part.Part));
        await LoadLookAsync();
        Status = Lang.F($"✓ «{part.Name}» vuelve a ser como lo trae el juego.");
    });

    /// <summary>Switches off, not deletes, the loose mods that change the same thing.</summary>
    [RelayCommand]
    private Task SwitchRivalsOff(MenuPartViewModel? part) => part is not { CanSwitchRivalsOff: true } ? Task.CompletedTask : RunAsync("Apagando el mod", async () =>
    {
        var engine = Context.RequireGame().Engine;
        IReadOnlyList<ModRecord> rivals = part.Rivals;
        if (!Dialogs.Confirm(Lang.T("Apagar el mod"), Lang.F($"«{rivals[0].DisplayTitle}»{(rivals.Count > 1 ? Lang.F($" y {rivals.Count - 1} más dejan") : Lang.T(" deja"))} de funcionar por completo, no solo en el menú. Puedes volver a ponerlo en «Mods»."), confirmText: Lang.T("Apagar")))
        {
            return;
        }

        await Task.Run(() => engine.SetEnabled(rivals, enabled: false));
        await State.ReloadLibraryAsync();
        Status = Lang.T("✓ Listo: ahora manda lo tuyo.");
    });

    /// <summary>The player's sound ends up as loud as the one it replaces.</summary>
    private static double LoudnessOf(string? original) =>
        original is not null && WavClip.TryRead(File.ReadAllBytes(original)) is { Loudness: > 0 } clip ? Math.Max(clip.Loudness, 0.06) : 0.12;

    /// <summary>They are made to be seen full screen in the dark: as small as here nobody would recognise them.</summary>
    private static RgbaImage? Lighten(RgbaImage? picture)
    {
        if (picture is not null)
        {
            var lighter = Enumerable.Range(0, 256).Select(v => (byte)Math.Round(Math.Pow(v / 255d, 0.5) * 255)).ToArray();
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
