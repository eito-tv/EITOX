using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Services.Editing;
using ModLoader.Services.Flashlight;
using ModLoader.Services.OwnMods;
using ModLoader.Services.Sounds;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>
/// «Linterna»: the player's picture in the light of the flashlight. On the left, the ones there are (made here, of the mods,
/// the game's); in the middle, the editor; on the right, how it will be seen. The other half is FlashlightViewModel.Editor.cs.
/// </summary>
public sealed partial class FlashlightViewModel : OwnPartPage
{
    private static string DefaultName => Lang.T("Mi linterna");
    private static string Seen => Lang.T("Se ve al abrir el juego, con la F.");

    /// <summary>For which list of mods what the game has was read.</summary>
    private IReadOnlyList<ModRecord>? _readFor;

    private RgbaImage? _gamePicture;
    private double _gameLight = FlashlightPainter.UsualGameLight;

    /// <summary>The one open in the editor, as it was saved; null for a new one.</summary>
    private FlashlightDesign? _design;

    public FlashlightViewModel(AppState state) : base(state, "linterna")
    {
        SetUpEditor();
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Mods) && _isShown)
            {
                _ = RefreshAsync();
            }
            else if (e.PropertyName == nameof(AppState.HideFlashlights))
            {
                Cover();
            }
        };
    }

    public override string Title => Lang.T("Linterna");
    public override string Glyph => "\uE754";
    public override SectionLook Look => SectionLooks.Flashlight;
    public override string Sprite => "menu/linterna";

    private bool _isShown, _hasStarted;

    public override async Task OnShownAsync()
    {
        _isShown = true;
        await RefreshAsync();
        // The first time, theirs is already open when it is the one in the game.
        if (!_hasStarted && !State.HideFlashlights && _design is null && !_editor.IsDirty && Rows.FirstOrDefault(r => r.IsMine && r.Use is not null) is { } mine)
        {
            await RunAsync("Abriendo la linterna", () => OpenAsync(mine));
        }

        _hasStarted = true;
    }

    public override void OnHidden() => _isShown = false;

    // ---------- The list ----------

    /// <summary>The one in the game, for the top of the page; null while it is the game's own.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Moving))]
    private BitmapSource? _worn;

    /// <summary>What goes along the top of the page; nothing while the flashlights are covered.</summary>
    public BitmapSource? Moving => State.HideFlashlights ? null : Worn;

    /// <summary>Covers the player's flashlights, or shows them. The one that is open goes too, unless it is being changed.</summary>
    private void Cover()
    {
        foreach (var row in Rows)
        {
            row.IsCovered = State.HideFlashlights && !row.IsGame;
        }

        OnPropertyChanged(nameof(Moving));
        if (State.HideFlashlights && !_editor.IsDirty && (_design is not null || Locked is { IsGame: false }))
        {
            OpenNew(FlashlightState.Empty, string.Empty);
        }
    }

    /// <summary>The mods are being looked at: the list is still short.</summary>
    [ObservableProperty]
    private bool _isReading;

    /// <summary>A flashlight that is not the player's is open: it is seen and used, not changed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked), nameof(IsEditing), nameof(LockedText), nameof(ShowStart), nameof(ShowRail), nameof(CanCompare))]
    private OwnRow? _locked;

    partial void OnLockedChanged(OwnRow? value) => Tools.Refresh();

    public bool IsLocked => Locked is not null;
    public bool IsEditing => Locked is null;

    /// <summary>The game's own with itself, no.</summary>
    public bool CanCompare => _gamePicture is not null && Locked is not { IsGame: true };

    public string LockedText => Locked is not { } row ? string.Empty
        : row.IsGame ? Lang.T("Es la original de Left 4 Dead 2. Úsala tal cual o haz una copia y cámbiala a tu gusto.")
        : Lang.F($"Viene con el mod «{row.Name}», que se queda como está. Úsala tal cual o haz una copia y cámbiala a tu gusto.");

    private Task _refreshing = Task.CompletedTask;

    /// <summary>One at a time: two could be asked for at once (the page is shown and the mods have just been read).</summary>
    /// <param name="open">The design that is left as the open one.</param>
    private Task RefreshAsync(string? open = null) => _refreshing = ReadRowsAsync(_refreshing, open);

    private async Task ReadRowsAsync(Task before, string? open)
    {
        await before;
        try
        {
            var mods = State.Mods;
            var service = Context.GameServices?.Flashlight;
            if (service is not null && !ReferenceEquals(mods, _readFor))
            {
                IsReading = true;
                (InGame, _gamePicture, Worn) = await Task.Run(() =>
                {
                    var now = service.Read(mods);
                    return (now, service.GamePicture(), service.Worn(now) is { } worn ? LightSweep.From(worn) : null);
                });
                _gameLight = _gamePicture is { } own ? FlashlightPainter.LightOf(own) : FlashlightPainter.UsualGameLight;
                _readFor = mods;
            }

            var (state, picture) = (InGame, _gamePicture);
            var rows = await Task.Run(() => MakeRows(Context.Flashlights, service, state, picture));
            var selected = open ?? (Rows.FirstOrDefault(r => r.IsSelected) is { } now ? KeyOf(now) : null);
            Rows.Clear();
            foreach (var row in rows)
            {
                row.IsSelected = KeyOf(row) == selected;
                row.IsCovered = State.HideFlashlights && !row.IsGame;
                Rows.Add(row);
            }

            if (Locked is not null)
            {
                Locked = Rows.FirstOrDefault(x => x.IsSelected && !x.IsMine);
            }

            ShowUse();
            OnPropertyChanged(nameof(RivalNote));
            OnPropertyChanged(nameof(CanCompare));
            Repaint(); // the game's own light sets the limit
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Error("linterna", "Leer las linternas", ex);
        }
        finally
        {
            IsReading = false;
        }
    }

    private static string KeyOf(OwnRow row) => row.Design?.Id ?? row.Mod?.Mod.Id ?? "juego";

    /// <summary>It works outside the interface: pictures of every flashlight.</summary>
    private static List<OwnRow> MakeRows(FlashlightStore store, FlashlightService? service, PartState? state, RgbaImage? game)
    {
        var rows = new List<OwnRow>();
        foreach (var design in store.List())
        {
            BitmapSource? thumb = null;
            try
            {
                thumb = store.Thumbnail(design) is { } png ? Small(PictureFiles.FromPng(png)) : null;
            }
            catch (ModLoaderException)
            {
                // Without its little picture it can still be opened.
            }

            rows.Add(new OwnRow(design.Name, Describe(design), thumb) { Design = design, Crc = store.Texture(design) is { } t ? FlashlightService.CrcOf(t) : null });
        }

        foreach (var mod in state?.Mods ?? [])
        {
            if (service!.PictureOf(mod) is { } picture)
            {
                var seen = FlashlightPainter.Upright(picture);
                rows.Add(new OwnRow(mod.Mod.DisplayTitle, WhereIs(mod.Mod), Small(seen))
                {
                    Mod = mod, Picture = seen, Crc = mod.Crc, Heading = rows.All(r => r.Mod is null) ? Lang.T("De tus mods") : null,
                });
            }
        }

        if (game is not null)
        {
            var seen = FlashlightPainter.Upright(game);
            rows.Add(new OwnRow(Lang.T("La del juego"), Lang.T("La original"), Small(seen)) { Picture = seen, Crc = state?.Game, Heading = Lang.T("De Left 4 Dead 2") });
        }

        return rows;
    }

    private static BitmapSource Small(RgbaImage image) => WicImageLoader.ToBitmap(ImageOps.Fit(image, 96, 96, FitMode.Contain));

    private static string Describe(FlashlightDesign design)
    {
        List<string> parts = [];
        var texts = design.Layers.Count(l => l.Text is not null);
        var pictures = design.Layers.Count - texts;
        parts.Add(pictures > 1 ? Lang.F($"{pictures} imágenes") : pictures == 1 ? Lang.T("Con imagen") : texts > 0 ? Lang.T("Con texto") : design.Look.Light is LightKind.Picture ? Lang.T("Copia a tu gusto") : Lang.T("Solo luz"));
        if (design.Look.Ring is not RingKind.None)
        {
            parts.Add(design.Look.Ring is RingKind.Rainbow ? Lang.T("aro arcoíris") : Lang.T("aro de color"));
        }

        return string.Join(", ", parts);
    }

    /// <summary>Whose flashlight is seen now, when it is not one made here.</summary>
    public string? RivalNote => InGame?.Seen.FirstOrDefault() is { } seen && (Locked is null || Locked.Crc != seen.Crc)
        ? Lang.F($"Ahora se ve la de «{seen.Mod.DisplayTitle}». Si usas {(IsLocked ? Lang.T("esta") : Lang.T("la tuya"))}, la otra no se borra.") : null;

    [RelayCommand]
    private Task Open(OwnRow? row) => row is null || row.IsSelected ? Task.CompletedTask : LeavingAsync(() => RunAsync("Abriendo la linterna", () => OpenAsync(row)));

    [RelayCommand]
    private Task New() => LeavingAsync(() =>
    {
        OpenNew(FlashlightState.Empty, string.Empty);
        return Task.CompletedTask;
    });

    /// <summary>«Hacer mi versión»: a copy of the game's or of a mod's, to change it.</summary>
    [RelayCommand]
    private void MakeMine()
    {
        if (Locked is { Picture: { } picture } row)
        {
            OpenCopy(picture, row.IsGame ? Lang.T("La del juego a mi gusto") : Lang.F($"{row.Name} a mi gusto"));
        }
    }

    private void OpenCopy(RgbaImage picture, string name)
    {
        OpenNew(FlashlightState.Empty with { Look = FlashlightLook.Copy }, Context.Flashlights.FreeName(name));
        _editor.SetLightPicture(picture);
        _editor.Open(_editor.State); // as a starting point: leaving it without changes loses nothing
    }

    private void OpenNew(FlashlightState state, string name)
    {
        Mark(null);
        _design = null;
        _stored.Clear();
        DesignName = name;
        _editor.Open(state);
    }

    private void Mark(OwnRow? row)
    {
        foreach (var other in Rows)
        {
            other.IsSelected = ReferenceEquals(other, row);
        }

        Locked = row is { IsMine: false } ? row : null;
        OnPropertyChanged(nameof(RivalNote));
    }

    private async Task OpenAsync(OwnRow row)
    {
        if (row.Design is not FlashlightDesign design)
        {
            Mark(row);
            Repaint();
            return;
        }

        var store = Context.Flashlights;
        var (light, pictures) = await Task.Run(() =>
            (DesignPictures.Read(store, design, design.LightFile, Context.Log), design.Layers.Select(l => DesignPictures.Read(store, design, l.File, Context.Log)).ToList()));
        List<EditorLayer> ready = [.. design.Layers.Zip(pictures, (l, p) => DesignPictures.Ready(l, p)).OfType<EditorLayer>()];
        Mark(row);
        _design = design;
        _stored.Clear();
        _stored.UnionWith(design.Layers.Select(l => l.File).Append(design.LightFile).OfType<string>());
        DesignName = design.Name;
        _editor.Open(new FlashlightState(design.Look, light, design.LightFile, ready, null));
        if (ready.Count < design.Layers.Count || (light is null && design.LightFile is not null))
        {
            Status = Lang.T("Falta una imagen de esta linterna: la abrimos sin ella.");
        }
    }

    protected override bool HasChanges => IsEditing && _editor.IsDirty;

    protected override Task StoreOpenAsync() => StoreAsync();

    [RelayCommand]
    private Task Delete(OwnRow? row) => row?.Design is not FlashlightDesign design ? Task.CompletedTask : RunAsync("Borrando la linterna", async () =>
    {
        if (!ConfirmDelete(row))
        {
            return;
        }

        await Task.Run(() => Context.Flashlights.Delete(design));
        if (_design?.Id == design.Id)
        {
            OpenNew(FlashlightState.Empty, string.Empty);
        }

        ResultSound = UiSound.Discard;
        await RefreshAsync();
        Status = Lang.F($"✓ «{design.Name}» está en la papelera.");
    });

    // ---------- Saving and using ----------

    /// <summary>Files of the open one that are already on disk.</summary>
    private readonly HashSet<string> _stored = [];

    [ObservableProperty]
    private string _designName = string.Empty;

    [RelayCommand]
    private Task Save() => RunAsync("Guardando tu linterna", async () =>
    {
        var used = _design?.InGame is { } crc && crc == InGame?.Shown;
        var (design, texture) = await StoreAsync();
        await RefreshAsync(design.Id);
        Status = used && FlashlightService.CrcOf(texture) != design.InGame
            ? Lang.F($"✓ «{design.Name}» guardada. En el juego sigue como estaba: pulsa «Guardar y usar» para cambiarla.")
            : Lang.F($"✓ «{design.Name}» guardada.");
    });

    [RelayCommand]
    private Task SaveAndUse() => RunAsync("Guardando tu linterna", async () =>
    {
        var (design, texture) = await StoreAsync();
        await RefreshAsync(design.Id);
        if (Context.GameServices is not { } game)
        {
            Status = Lang.F($"✓ «{design.Name}» guardada. La podrás usar cuando EITOX encuentre tu juego.");
            return;
        }

        if (State.GameRunning)
        {
            Status = Lang.F($"✓ «{design.Name}» guardada. Cierra el juego y pulsa otra vez «Guardar y usar» para ponerla.");
            return;
        }

        var preview = Context.Flashlights.Thumbnail(design);
        if (await PutAsync(game.Flashlight, FlashlightService.CrcOf(texture), Lang.F($"✓ «{design.Name}» guardada."), Seen, p => game.Flashlight.UseAsync(new FlashlightTexture(design.Name, texture, preview), p)))
        {
            _design = await Task.Run(() => Context.Flashlights.MarkUsed(design, FlashlightService.CrcOf(texture)));
            await RefreshAsync(design.Id);
        }
    });

    /// <summary>«Usar esta»: the one of a mod or the game's, as it is.</summary>
    [RelayCommand]
    private Task UseLocked() => RunAsync("Poniendo la linterna", async () =>
    {
        if (Locked is not { } row)
        {
            return;
        }

        var game = Context.RequireGame();
        game.Engine.EnsureGameClosed();
        if (await PutAsync(game.Flashlight, row.Crc, string.Empty, Seen, p => row.Mod is { } mod ? game.Flashlight.UseAsync(mod, p) : game.Flashlight.UseGameAsync(p)) && row.IsGame)
        {
            Status = Lang.T("✓ Tienes otra vez la linterna del juego.");
        }
    });

    private async Task<(FlashlightDesign Design, byte[] Texture)> StoreAsync()
    {
        var (state, light, store) = (_editor.State, _gameLight, Context.Flashlights);
        var name = DesignName.Trim() is { Length: > 0 } written ? written : DefaultName;
        var design = new FlashlightDesign
        {
            Id = _design?.Id ?? FlashlightDesign.NewId(),
            Name = name == _design?.Name ? name : store.FreeName(name),
            Look = state.Look,
            LightFile = state.LightFile,
            Layers = [.. state.Layers.Select(l => l.Design)],
            InGame = _design?.InGame,
        };
        var texture = await Task.Run(() =>
        {
            var pictures = DesignPictures.New(state.Layers.Select(l => (l.Design.File, (RgbaImage?)l.Source)).Append((state.LightFile, state.LightPicture)), _stored);
            var painted = FlashlightEditor.Paint(state, FlashlightPainter.TextureSide, light).Image;
            var bytes = FlashlightPainter.Texture(painted);
            store.Save(design, pictures, bytes, PictureFiles.ToPng(ImageOps.Fit(painted, 256, 256, FitMode.Stretch)));
            return bytes;
        });
        _design = design;
        _stored.Clear();
        _stored.UnionWith(design.Layers.Select(l => l.File).Append(design.LightFile).OfType<string>());
        DesignName = design.Name;
        _editor.MarkSaved();
        return (design, texture);
    }
}
