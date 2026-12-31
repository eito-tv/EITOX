using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Services.MenuArt;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>What <see cref="MenuArtViewModel"/> makes for each part of «Menú del juego»: what it starts from and where it goes.</summary>
public sealed partial class BackgroundsViewModel
{
    /// <summary>The editor of the pictures, over the page while it is open.</summary>
    public MenuArtViewModel Art { get; }

    [ObservableProperty]
    private bool _isDownloadingModel;

    /// <summary>The last picture got to the game.</summary>
    private bool _isPut;

    private MenuArtViewModel NewEditor() =>
        new(State, new LayerHost(Context, Dialogs, "menu", Lang.T("Aquí no se mueve: usamos un cuadro de tu animación."), () => true, RunAsync, text => Status = text, d => IsDownloadingModel = d));

    /// <summary>What a picture put before there was an editor looks like, to go on from it.</summary>
    private static MenuArtState? From(BitmapSource? shown, MenuArtPlace place) => shown is null ? null
        : MenuArtPainter.From(ImageOps.Fit(WicImageLoader.ToRgba(shown), place.Width, place.Height, FitMode.Stretch), BackgroundEdits.None, place);

    // ---------------- Fondo ----------------

    [RelayCommand]
    private Task EditSlot(BackgroundSlotViewModel? slot) => EditBackgroundAsync(slot ?? Slot);

    /// <param name="file">A picture chosen or dropped; null opens the one there is, or an empty canvas.</param>
    private async Task EditBackgroundAsync(BackgroundSlotViewModel slot, string? file = null)
    {
        var place = MenuArtPlace.Background(slot.Index);
        MenuArtState? start = null;
        if (file is null)
        {
            var design = await Task.Run(() => Context.MenuArts.Of(place));
            if (design is null || slot.SourcePath != Context.MenuArts.FinishedPath(design))
            {
                start = MenuArtState.Empty;
                if (slot is { IsPicture: true, SourcePath: { } path })
                {
                    var edits = slot.Edits;
                    await RunAsync("Abriendo tu imagen", async () => start = await Task.Run(() => MenuArtPainter.From(WicImageLoader.Load(path).Frames[0], edits, place)));
                }
            }
        }

        await Art.OpenAsync(new MenuArtJob(place, slot.HasSource ? slot.Preview : slot.Behind, PutBackgroundAsync)
        {
            Start = start,
            Kept = finished => KeepBackgroundAsync(slot, finished, place.Name),
        }, file);
    }

    /// <summary>It takes its square, in place of what was there.</summary>
    private async Task KeepBackgroundAsync(BackgroundSlotViewModel slot, string finished, string name)
    {
        await slot.LoadAsync(finished, name: name);
        SaveEditor();
        NotifyChosen();
    }

    /// <summary>It goes with the other ones the player has: the page shows how it is going.</summary>
    private async Task<bool> PutBackgroundAsync(RgbaImage picture)
    {
        Art.Close();
        await ApplyCommand.ExecuteAsync(null);
        return true;
    }

    // ---------------- Al abrir ----------------

    private async Task EditOpeningAsync(string? file = null)
    {
        var place = MenuArtPlace.Opening;
        var isSaved = await Task.Run(() => Context.MenuArts.Of(place)) is not null;
        await Art.OpenAsync(new MenuArtJob(place, OpeningPicture, async picture =>
        {
            _isPut = false;
            await PutOpeningAsync(picture);
            return _isPut;
        })
        {
            Start = !isSaved && Opening is { HasMine: true } ? From(OpeningPicture, place) : null,
        }, file);
    }

    // ---------------- Íconos ----------------

    /// <param name="file">A picture dropped on it; null opens the one there is, or an empty canvas.</param>
    public async Task EditIconAsync(MenuIconItemViewModel item, string? file = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.OriginalInfo is not { } original)
        {
            Dialogs.ShowError(Lang.T("Ícono no disponible"), Lang.F($"Esta versión del juego no tiene el ícono «{item.Name}»."));
            return;
        }

        var place = MenuArtPlace.Icon(item.Icon, original);
        var isSaved = await Task.Run(() => Context.MenuArts.Of(place)) is not null;
        await Art.OpenAsync(new MenuArtJob(place, item.Shown, picture => PutIconAsync(item, picture))
        {
            Start = isSaved ? null : From(item.Replacement, place),
        }, file);
    }

    private async Task<bool> PutIconAsync(MenuIconItemViewModel item, RgbaImage picture)
    {
        _isPut = false;
        await RunAsync($"Cambiando el ícono «{item.Name}»", async () =>
        {
            var service = Context.RequireGame().MenuIcons;
            await Task.Run(() => service.SetIcon(item.Icon, picture));
            await LoadIconsAsync();
            _isPut = true;
            Status = Lang.F($"✓ Ícono «{item.Name}» cambiado. Abre Left 4 Dead 2 para verlo.");
        });
        return _isPut;
    }
}
