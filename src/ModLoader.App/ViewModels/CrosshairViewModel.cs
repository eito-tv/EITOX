using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Services.Crosshair;
using ModLoader.Services.OwnMods;
using ModLoader.Services.Sounds;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>What the left side of «Mira» shows.</summary>
public enum CrosshairTab
{
    Shapes,
    Pieces,
    Picture,
    Mine,
}

/// <summary>
/// «Mira»: a ready-made shape, one made of pieces or a picture, always in the middle of the screen. This half has the saved ones
/// and putting one into the game; the editor is in CrosshairViewModel.Editor.cs.
/// </summary>
public sealed partial class CrosshairViewModel : OwnPartPage
{
    private static string DefaultName => Lang.T("Mi mira");
    private static string Seen => Lang.T("Se ve al abrir el juego.");

    /// <summary>For which list of mods what the game has was read.</summary>
    private IReadOnlyList<ModRecord>? _readFor;

    /// <summary>The one open in the editor, as it was saved; null for a new one.</summary>
    private CrosshairDesign? _design;

    private bool _isShown, _hasStarted;

    public CrosshairViewModel(AppState state) : base(state, "mira")
    {
        SetUpEditor();
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Mods) && _isShown)
            {
                _ = RefreshAsync();
            }
        };
    }

    public override string Title => Lang.T("Mira");
    public override string Glyph => "\uE81D";
    public override SectionLook Look => SectionLooks.Crosshair;
    public override string Sprite => "menu/mira";

    public override async Task OnShownAsync()
    {
        _isShown = true;
        await RefreshAsync();
        // The first time, theirs is already open when it is the one in the game, or the last one that was if they were left without any.
        if (!_hasStarted && _design is null && !_editor.IsDirty
            && (Rows.FirstOrDefault(r => r.IsMine && r.Use is not null) ?? (IsPlaceWarning ? Rows.FirstOrDefault(r => r.Design?.InGame is not null) : null)) is { } mine)
        {
            await RunAsync("Abriendo la mira", () => OpenAsync(mine));
        }

        _hasStarted = true;
    }

    public override void OnHidden() => _isShown = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShapes), nameof(IsPieces), nameof(IsPicture), nameof(IsMine))]
    private CrosshairTab _tab;

    /// <summary>For the row of tabs.</summary>
    public int TabIndex
    {
        get => (int)Tab;
        set => Tab = (CrosshairTab)Math.Max(0, value);
    }

    public bool IsShapes => Tab is CrosshairTab.Shapes;
    public bool IsPieces => Tab is CrosshairTab.Pieces;
    public bool IsPicture => Tab is CrosshairTab.Picture;
    public bool IsMine => Tab is CrosshairTab.Mine;

    partial void OnTabChanged(CrosshairTab value)
    {
        OnPropertyChanged(nameof(TabIndex));
        if (value is not CrosshairTab.Mine && IsLocked)
        {
            MakeMine(); // to change the one of a mod, a copy of it
        }

        if (value is CrosshairTab.Shapes)
        {
            _editor.Select(null); // here the controls are for all of it
        }

        Show();
    }

    // ---------- The list ----------

    /// <summary>The mods are being looked at: the list is still short.</summary>
    [ObservableProperty]
    private bool _isReading;

    public bool HasRows => Rows.Count > 0;

    /// <summary>The one of a mod is open: it is seen and used, not changed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked), nameof(IsEditing), nameof(LockedText))]
    private OwnRow? _locked;

    public bool IsLocked => Locked is not null;
    public bool IsEditing => Locked is null;
    public string LockedText => Locked is { } row ? Lang.F($"Viene con el mod «{row.Name}», que se queda como está. Úsala tal cual o haz una copia y cámbiala a tu gusto.") : string.Empty;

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
            var service = Context.GameServices?.Crosshair;
            if (service is not null && !ReferenceEquals(mods, _readFor))
            {
                IsReading = true;
                InGame = await Task.Run(() => service.Read(mods));
                _readFor = mods;
            }

            var state = InGame;
            var (rows, isGames) = await Task.Run(() => (MakeRows(Context.Crosshairs, service, state), service?.IsTheGamesOn() ?? true));
            _isTheGamesOn = isGames;
            var selected = open ?? (Rows.FirstOrDefault(r => r.IsSelected) is { } now ? KeyOf(now) : null);
            Rows.Clear();
            foreach (var row in rows)
            {
                row.IsSelected = KeyOf(row) == selected;
                Rows.Add(row);
            }

            if (Locked is not null)
            {
                Locked = Rows.FirstOrDefault(x => x is { IsSelected: true, IsMine: false });
            }

            ShowUse();
            ShowPlace();
            OnPropertyChanged(nameof(HasRows));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Error("mira", "Leer las miras", ex);
        }
        finally
        {
            IsReading = false;
        }
    }

    private static string KeyOf(OwnRow row) => row.Design?.Id ?? row.Mod!.Mod.Id;

    /// <summary>It works outside the interface: pictures of every crosshair.</summary>
    private static List<OwnRow> MakeRows(CrosshairStore store, CrosshairService? service, PartState? state)
    {
        var rows = new List<OwnRow>();
        foreach (var design in store.List())
        {
            BitmapSource? thumb = null;
            try
            {
                thumb = store.Thumbnail(design) is { } png ? WicImageLoader.ToBitmap(PictureFiles.FromPng(png)) : null;
            }
            catch (ModLoaderException)
            {
                // Without its little picture it can still be opened.
            }

            rows.Add(new OwnRow(design.Name, Describe(design.Look), thumb)
            {
                Design = design, Crc = store.Texture(design) is { } texture ? CrosshairService.CrcOf(new CrosshairTexture(design.Name, SideOf(texture), texture, null)) : null,
            });
        }

        foreach (var mod in state?.Mods.Where(m => m.Crc != PartState.None) ?? [])
        {
            var picture = service!.PictureOf(mod.Mod)?.Image;
            rows.Add(new OwnRow(mod.Mod.DisplayTitle, WhereIs(mod.Mod), picture is null ? null : WicImageLoader.ToBitmap(ImageOps.Fit(picture, 96, 96, FitMode.Contain)))
            {
                Mod = mod, Crc = mod.Crc, Heading = rows.All(r => r.Mod is null) ? Lang.T("De tus mods") : null,
            });
        }

        return rows;
    }

    /// <summary>What it takes in the game goes with the size of its texture.</summary>
    private static int SideOf(byte[] texture)
    {
        try
        {
            return CrosshairPainter.SideInGame(VtfFile.ReadInfo(texture).Width);
        }
        catch (ModLoaderException)
        {
            return 0; // damaged: it is not the one in the game
        }
    }

    private static string Describe(CrosshairLook look)
    {
        var size = CrosshairPainter.SideInGame(look, new Dictionary<string, RgbaImage>()) switch { 16 => Lang.T("pequeña"), 32 => Lang.T("mediana"), _ => Lang.T("grande") };
        return look.Pieces.Any(p => p.Kind is PieceKind.Picture) ? Lang.T("Con imagen") : look.Pieces.Count == 1 ? Lang.F($"Una pieza, {size}") : Lang.F($"{look.Pieces.Count} piezas, {size}");
    }

    // ---------- Where it will go ----------

    private bool _isTheGamesOn = true;

    /// <summary>What happens on using it, or what happens now.</summary>
    [ObservableProperty]
    private string _placeNote = string.Empty;

    [ObservableProperty]
    private bool _isPlaceWarning;

    /// <summary>«Volver a la original»: not when it is the one there is.</summary>
    [ObservableProperty]
    private bool _canUseGame;

    private void ShowPlace()
    {
        var shown = InGame?.Shown ?? PartState.None;
        var isNone = shown == PartState.None;
        var mine = Rows.FirstOrDefault(r => r.Use is not null);
        CanUseGame = Context.GameServices is not null && (!isNone || !_isTheGamesOn);
        IsPlaceWarning = isNone && !_isTheGamesOn;
        PlaceNote = InGame is null ? string.Empty
            : IsPlaceWarning ? Lang.T("Ahora juegas sin mira. Pulsa «Guardar y usar» para ponerte esta, o vuelve a la original.")
            : InGame.Seen.FirstOrDefault() is { } rival ? Lang.F($"Ahora se ve la de «{rival.Mod.DisplayTitle}». Si usas la tuya, la otra no se borra.")
            : mine is not null && ReferenceEquals(mine, Rows.FirstOrDefault(r => r.IsSelected)) && !_editor.IsDirty ? Lang.T("Es la que llevas puesta.")
            : Lang.T("Se ve en todos los modos de juego.");
    }

    // ---------- Opening ----------

    [RelayCommand]
    private Task Open(OwnRow? row) => row is null || row.IsSelected ? Task.CompletedTask : LeavingAsync(() => RunAsync("Abriendo la mira", () => OpenAsync(row)));

    [RelayCommand]
    private Task New() => LeavingAsync(() =>
    {
        OpenNew(Start(), string.Empty);
        Tab = CrosshairTab.Shapes;
        return Task.CompletedTask;
    });

    /// <summary>«Hacer mi versión»: the picture of a mod, at its size, to change it.</summary>
    [RelayCommand]
    private void MakeMine()
    {
        if (Locked is not { Mod: { } mod } row)
        {
            return;
        }

        if (_lockedPicture is not { } picture)
        {
            OpenNew(Start(), string.Empty);
            Status = Lang.F($"No pudimos leer el dibujo de «{row.Name}»: empezamos con una nuestra.");
            return;
        }

        var file = NewPictureFile();
        var piece = CrosshairPiece.New(PieceKind.Picture, _editor.Color) with { File = file, Size = Math.Min(CrosshairEditor.LargestSize, Math.Max(picture.Width, picture.Height)) };
        OpenNew(new CrosshairState(new CrosshairLook { Pieces = [piece], Outline = 0 }, new Dictionary<string, RgbaImage> { [file] = PictureFiles.LimitSize([picture.Image])[0] }, null),
            Context.Crosshairs.FreeName(Lang.F($"{mod.Mod.DisplayTitle} a mi gusto")));
        Tab = CrosshairTab.Pieces;
    }

    private static CrosshairState Start() => CrosshairState.Empty with { Look = new CrosshairLook { Pieces = CrosshairShape.All.First(s => s.Name == "Cruz y punto").In(CrosshairLook.FirstColor) } };

    private void OpenNew(CrosshairState state, string name)
    {
        Mark(null);
        _design = null;
        _stored.Clear();
        (DesignName, _suggested) = name.Length == 0 ? (DefaultName, DefaultName) : (name, string.Empty);
        _editor.Open(state);
    }

    private void Mark(OwnRow? row)
    {
        foreach (var other in Rows)
        {
            other.IsSelected = ReferenceEquals(other, row);
        }

        Locked = row is { IsMine: false } ? row : null;
    }

    /// <summary>How the one of the open mod is seen.</summary>
    private (RgbaImage Image, double Width, double Height)? _lockedPicture;

    private async Task OpenAsync(OwnRow row)
    {
        if (row.Mod is { } mod)
        {
            var service = Context.RequireGame().Crosshair;
            _lockedPicture = await Task.Run(() => service.PictureOf(mod.Mod));
            Mark(row);
            Show();
            return;
        }

        var (design, store) = ((CrosshairDesign)row.Design!, Context.Crosshairs);
        var (pictures, missing) = await Task.Run(() =>
        {
            Dictionary<string, RgbaImage> found = [];
            var lost = 0;
            foreach (var file in design.Files.OfType<string>().Distinct())
            {
                try
                {
                    if (store.Read(design, file) is { } png)
                    {
                        found[file] = PictureFiles.FromPng(png);
                        continue;
                    }
                }
                catch (ModLoaderException ex)
                {
                    Context.Log.Warn("mira", $"{design.Name}: {ex.Message}");
                }

                lost++;
            }

            return (found, lost);
        });
        var look = design.Look with { Pieces = [.. design.Look.Pieces.Where(p => p.Kind is not PieceKind.Picture || (p.File is { } file && pictures.ContainsKey(file)))] };
        Mark(row);
        _design = design;
        _stored.Clear();
        _stored.UnionWith(pictures.Keys);
        (DesignName, _suggested) = (design.Name, string.Empty);
        _editor.Open(new CrosshairState(look, pictures, null));
        if (missing > 0)
        {
            Status = Lang.T("Falta una imagen de esta mira: la abrimos sin ella.");
        }
    }

    [RelayCommand]
    private Task Delete(OwnRow? row) => row?.Design is not CrosshairDesign design ? Task.CompletedTask : RunAsync("Borrando la mira", async () =>
    {
        if (!ConfirmDelete(row))
        {
            return;
        }

        await Task.Run(() => Context.Crosshairs.Delete(design));
        if (_design?.Id == design.Id)
        {
            OpenNew(Start(), string.Empty);
        }

        ResultSound = UiSound.Discard;
        await RefreshAsync();
        Status = Lang.F($"✓ «{design.Name}» está en la papelera.");
    });

    // ---------- Saving and using ----------

    protected override bool HasChanges => IsEditing && _editor.IsDirty;

    protected override Task StoreOpenAsync() => StoreAsync();

    /// <summary>Files of the open one that are already on disk.</summary>
    private readonly HashSet<string> _stored = [];

    [ObservableProperty]
    private string _designName = DefaultName;

    /// <summary>The name EITOX put: it changes with the shape until the player writes theirs.</summary>
    private string _suggested = DefaultName;

    private bool CanSave => IsEditing && _editor.State.Look.Pieces.Count > 0;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task Save() => RunAsync("Guardando tu mira", async () =>
    {
        var used = _design?.InGame is { } crc && crc == InGame?.Shown;
        var (design, texture) = await StoreAsync();
        await RefreshAsync(design.Id);
        Status = used && CrosshairService.CrcOf(texture) != design.InGame
            ? Lang.F($"✓ «{design.Name}» guardada. En el juego sigue como estaba: pulsa «Guardar y usar» para cambiarla.")
            : Lang.F($"✓ «{design.Name}» guardada en «Mis miras».");
    });

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveAndUse() => RunAsync("Guardando tu mira", async () =>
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

        var crc = CrosshairService.CrcOf(texture);
        if (await PutAsync(game.Crosshair, crc, Lang.F($"✓ «{design.Name}» guardada."), Seen, p => game.Crosshair.UseAsync(texture, p)))
        {
            _design = await Task.Run(() => Context.Crosshairs.MarkUsed(design, crc));
            await RefreshAsync(design.Id);
        }
    });

    /// <summary>«Usar esta»: the one of a mod, as it is.</summary>
    [RelayCommand]
    private Task UseLocked() => RunAsync("Poniendo la mira", async () =>
    {
        if (Locked is { Mod: { } mod })
        {
            var game = Context.RequireGame();
            game.Engine.EnsureGameClosed();
            await PutAsync(game.Crosshair, mod.Crc, string.Empty, Seen, p => game.Crosshair.UseAsync(mod, p));
        }
    });

    /// <summary>«Volver a la original».</summary>
    [RelayCommand]
    private Task UseGame() => RunAsync("Volviendo a la mira del juego", async () =>
    {
        var game = Context.RequireGame();
        game.Engine.EnsureGameClosed();
        if (await PutAsync(game.Crosshair, PartState.None, string.Empty, Seen, p => game.Crosshair.UseGameAsync(p)))
        {
            await RefreshAsync();
            Status = game.Crosshair.IsTheGamesOn() ? Lang.T("✓ Tienes otra vez la mira del juego. Su color se cambia en «Autoexec».") : Status;
        }
    });

    private async Task<(CrosshairDesign Design, CrosshairTexture Texture)> StoreAsync()
    {
        var (state, store) = (_editor.State, Context.Crosshairs);
        var name = DesignName.Trim() is { Length: > 0 } written ? written : DefaultName;
        var design = new CrosshairDesign
        {
            Id = _design?.Id ?? OwnDesign.NewId(),
            Name = name == _design?.Name ? name : store.FreeName(name),
            Look = state.Look,
            InGame = _design?.InGame,
        };
        var texture = await Task.Run(() =>
        {
            var pictures = design.Files.OfType<string>().Distinct().Where(f => !_stored.Contains(f)).ToDictionary(f => f, f => PictureFiles.ToPng(state.Pictures[f]));
            var (image, side) = CrosshairPainter.ForGame(state.Look, state.Pictures);
            var (bytes, preview) = (CrosshairPainter.Texture(image), PictureFiles.ToPng(Thumb(state)));
            store.Save(design, pictures, bytes, preview);
            return new CrosshairTexture(design.Name, side, bytes, preview);
        });
        _design = design;
        _stored.Clear();
        _stored.UnionWith(design.Files.OfType<string>());
        (DesignName, _suggested) = (design.Name, string.Empty);
        _editor.MarkSaved();
        return (design, texture);
    }

    /// <summary>Close, on a dark background: a small crosshair would not be seen in the list, nor a black one.</summary>
    private static RgbaImage Thumb(CrosshairState state) =>
        ImageOps.OnBackground(CrosshairPainter.Paint(state.Look, state.Pictures, 192, Math.Max(20, (state.Area.Reach + state.Look.Outline) * 2.5)), 0x2A, 0x33, 0x45);
}
