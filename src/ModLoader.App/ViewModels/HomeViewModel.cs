using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Services.Flashlight;
using ModLoader.Services.Sounds;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>One of the five things the player takes to the match: what is in the slot, how it looks and where it is changed.</summary>
public sealed partial class HomeSlot(string title, string sprite) : ObservableObject
{
    public string Title { get; } = title;

    /// <summary>The object that stands on the ground: a strip of Assets/Pixel.</summary>
    public string Sprite { get; } = sprite;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _detail = string.Empty;

    /// <summary>What its button says.</summary>
    [ObservableProperty]
    private string _action = string.Empty;

    /// <summary>Nothing of the player's in it: the object is only hinted.</summary>
    [ObservableProperty]
    private bool _isEmpty;

    /// <summary>The real spray, instead of the drawing.</summary>
    [ObservableProperty]
    private ImageSource? _picture;

    /// <summary>A framed photo: the cover of the package.</summary>
    [ObservableProperty]
    private ImageSource? _poster;

    /// <summary>The light of the flashlight, on a wall.</summary>
    [ObservableProperty]
    private ImageSource? _light;

    /// <summary>What the television shows.</summary>
    [ObservableProperty]
    private IReadOnlyList<ImageSource> _channels = [];

    /// <summary>The player's own crosshair, drawn over the target.</summary>
    [ObservableProperty]
    private Brush? _crosshair;

    [ObservableProperty]
    private double _crosshairThickness = 2;

    /// <summary>The one made in «Mira» or of a mod, in the same place.</summary>
    [ObservableProperty]
    private ImageSource? _sight;

    [ObservableProperty]
    private double _sightSize;

    public Action Open { get; private set; } = () => { };

    /// <summary>Changes what is in it without making the slot again, so nothing blinks on the page.</summary>
    internal void Fill(string name, string detail, bool isEmpty, string action, Action open)
    {
        (Name, Detail, IsEmpty, Action, Open) = (name, detail, isEmpty, action, open);
    }
}

/// <summary>Something to fix before playing, with the one button that fixes it.</summary>
public sealed record HomeAlert(string Text, string Action, Func<Task> Fix);

/// <summary>One of the three steps a new player follows until the first package is in the game.</summary>
public sealed record HomeStep(string Number, string Text, string Action, bool IsDone, bool IsNext, Action Open);

/// <summary>A public profile with its address; profiles without one are not listed (<see cref="Branding.UsableSocials"/>).</summary>
public sealed record SocialLink(string Name, string Url)
{
    /// <summary>The profiles of Eito, for the pages that show them.</summary>
    public static IReadOnlyList<SocialLink> Eitos { get; } = [.. Branding.UsableSocials.Select(s => new SocialLink(s.Name, s.Url))];

    /// <summary>The ones that fit at the foot of «Inicio»; the rest, on his page.</summary>
    public static IReadOnlyList<SocialLink> Main { get; } = [.. Eitos.Take(5)];

    public Geometry? Icon { get; } = SocialIcons.Icon(Name);
    public Brush? Brand { get; } = SocialIcons.Brand(Name);
    public Brush? Edge { get; } = SocialIcons.Edge(Name);
    public Brush Inner { get; } = SocialIcons.Inner(Name);
    public string Handle { get; } = PublicLink.Handle(Url);
}

/// <summary>
/// «Inicio»: a place of a campaign, alive, with the player's gear standing on its ground (DU28). Five slots with what is in
/// the game now, what to fix before playing and the last change. A new player also sees three steps until the first
/// package is installed.
/// </summary>
public sealed partial class HomeViewModel : PageViewModel
{
    private readonly MainViewModel _shell;
    private readonly HomeSlot _mods = new(Lang.T("Mods"), "objetos/municion"), _spray = new(Lang.T("Spray"), "objetos/spray"), _crosshair = new(Lang.T("Mira"), "objetos/diana"),
        _flashlight = new(Lang.T("Linterna"), "objetos/linterna"), _menu = new(Lang.T("Menú del juego"), "objetos/tele");
    private readonly MenuPictures _menuPictures;
    private int _reading;

    public HomeViewModel(AppState state, MainViewModel shell, SceneChoice scenes)
        : base(state)
    {
        _shell = shell;
        _menuPictures = new MenuPictures(state.Context);
        Slots = [_mods, _spray, _crosshair, _flashlight, _menu];
        Scenes = scenes;
        State.LibraryReloaded += async () => await RefreshAsync();
    }

    public override string Title => Lang.T("Inicio");
    public override string Glyph => "\uE80F";
    public override string Sprite => "menu/inicio";

    public IReadOnlyList<SocialLink> Socials => SocialLink.Main;

    /// <summary>The place behind the page, and its song.</summary>
    public SceneChoice Scenes { get; }

    public IReadOnlyList<HomeSlot> Slots { get; }

    /// <summary>Only the place, without anything over it: somebody is just watching.</summary>
    [ObservableProperty]
    private bool _isWatching;

    [RelayCommand]
    private void StopWatching() => IsWatching = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady), nameof(Greeting), nameof(GreetingText))]
    private IReadOnlyList<HomeAlert> _alerts = [];

    /// <summary>Nothing to fix: «Todo listo».</summary>
    public bool IsReady => Alerts.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSteps), nameof(Greeting), nameof(GreetingText))]
    private IReadOnlyList<HomeStep> _steps = [];

    public bool ShowSteps => Steps.Count > 0;

    /// <summary>Until the first mods are in the game nothing is «listo»: the steps below say what comes next.</summary>
    public string Greeting => ShowSteps ? Lang.T("¡Bienvenido!") : Lang.T("Todo listo");

    public string GreetingText => ShowSteps ? Lang.T("Cambia cómo se ve y suena tu Left 4 Dead 2. Empieza por aquí:") : Lang.T("Entras a la partida con esto. Toca lo que quieras cambiar.");

    [ObservableProperty]
    private string _lastChange = string.Empty;

    [ObservableProperty]
    private string _lastChangeWhen = string.Empty;

    public override Task OnShownAsync() => RefreshAsync();

    public override void OnHidden() => IsWatching = false;

    private async Task RefreshAsync()
    {
        var turn = ++_reading;
        var mods = State.Mods;
        var (gear, picture, poster, light) = await Task.Run(() =>
        {
            var g = LoadoutReader.Read(Context, mods);
            return (g, g.Spray is { } spray ? SprayCreatorViewModel.LoadPicture(spray, 256) : null, g.PackageCover is { } cover ? Photo(cover) : null,
                g.Flashlight.Picture is { } lit ? WicImageLoader.ToBitmap(FlashlightPainter.OnWall(lit, 240, 240)) : null);
        });
        if (turn != _reading)
        {
            return;
        }

        (_spray.Picture, _mods.Poster, _flashlight.Light) = (picture, poster, light);
        Show(gear, mods.Count);
        var channels = await _menuPictures.LoadAsync(gear.BackgroundName is not null);
        if (turn == _reading)
        {
            _menu.Channels = channels;
        }
    }

    /// <summary>The cover of the package; null when that file cannot be read any more.</summary>
    private BitmapSource? Photo(string file)
    {
        try
        {
            return WicImageLoader.ToBitmap(ImageOps.Fit(WicImageLoader.Load(file).Frames[0], 336, 200, FitMode.Cover));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException or NotSupportedException)
        {
            Context.Log.Warn("inicio", $"No se pudo ver la portada del paquete: {ex.Message}");
            return null;
        }
    }

    private void Show(Loadout gear, int modCount)
    {
        if (gear.ModCount > 0)
        {
            _mods.Fill(gear.PackageName ?? Lang.T("Tus mods"), $"{Count(gear.ModCount, Lang.T("mod puesto"), Lang.T("mods puestos"))}", false, Lang.T("Cambiar"), () => _shell.Current = _shell.Packages);
        }
        else if (gear.Warnings.Contains(LoadoutWarning.ModsGone))
        {
            _mods.Fill(Lang.T("Mods que borraste"), Lang.T("El juego aún los usa"), true, Lang.T("Reparar"), () => _shell.OpenRepair(RepairTab.Checkup));
        }
        else
        {
            _mods.Fill(Lang.T("Sin mods puestos"), Lang.T("Elige los que quieras llevar"), true, Lang.T("Elegir mods"), () => _shell.Current = _shell.Library);
        }

        _spray.Fill(gear.SprayName ?? Lang.T("Sin spray"), gear.SprayName is null ? Lang.T("Usa cualquier imagen tuya") : Lang.T("Lo pintas con la T"), gear.SprayName is null,
            gear.SprayName is null ? Lang.T("Crear spray") : Lang.T("Cambiar"), () => _shell.Current = _shell.Sprays);

        var look = gear.Crosshair;
        if (gear.Sight.Name is { } sight)
        {
            _crosshair.Fill(sight, Lang.T("Fija, a tu gusto"), false, Lang.T("Cambiar"), () => _shell.Current = _shell.Crosshair);
            look = null;
        }
        else
        {
            _crosshair.Fill(look is null ? Lang.T("La del juego") : look.Visible ? Lang.T("Tu mira") : Lang.T("Mira apagada"),
                look is null ? Lang.T("Ponle la forma que quieras") : look.Visible ? Lang.T("Color y grosor a tu gusto") : Lang.T("Juegas sin mira"), look is null,
                look is null ? Lang.T("Hacer la mía") : Lang.T("Cambiar"), () =>
                {
                    if (look is null)
                    {
                        _shell.Current = _shell.Crosshair;
                    }
                    else
                    {
                        _shell.OpenTools("crosshair");
                    }
                });
        }

        _crosshair.Sight = gear.Sight.Picture is { } drawing ? WicImageLoader.ToBitmap(ImageOps.Fit(drawing, 128, 128, FitMode.Contain)) : null;
        _crosshair.SightSize = Math.Clamp(gear.Sight.Size * 1.6, 12, 68); // a small one is still seen small
        _crosshair.CrosshairThickness = Math.Clamp(Math.Round(look?.Thickness ?? 1) * 2, 2, 8);
        _crosshair.Crosshair = look is { Visible: true } ? Frozen(Color.FromArgb(look.Alpha, look.Red, look.Green, look.Blue)) : null;

        var isOriginal = gear.Flashlight.Name is null;
        _flashlight.Fill(gear.Flashlight.Name ?? Lang.T("La del juego"), isOriginal ? Lang.T("Ponle tu imagen a la luz") : Lang.T("Se enciende con la F"), isOriginal,
            isOriginal ? Lang.T("Hacer la mía") : Lang.T("Cambiar"), () => _shell.Current = _shell.Flashlight);
        _menu.Fill(gear.BackgroundName is null ? Lang.T("Fondo original") : Lang.T("Tu fondo"), gear.BackgroundName is null ? Lang.T("Pon una imagen o un video") : Lang.T("Sale en el menú"), gear.BackgroundName is null,
            gear.BackgroundName is null ? Lang.T("Poner fondo") : Lang.T("Cambiar"), () => _shell.Current = _shell.Backgrounds);

        Alerts = State.GameFound
            ? [.. gear.Warnings.Select(ToAlert)]
            : [new(Lang.T("No encuentro Left 4 Dead 2 en esta PC."), Lang.T("Buscar carpeta"), () => _shell.Game.ChangePathCommand.ExecuteAsync(null))];

        Steps = !State.GameFound || gear.ModCount > 0 || gear.Warnings.Any(w => w is LoadoutWarning.GameDamaged or LoadoutWarning.NotesDamaged or LoadoutWarning.ModsNotUsed or LoadoutWarning.ModsGone) ? [] :
        [
            new("1", Lang.T("Añade tus mods"), Lang.T("Añadir mods"), modCount > 0, modCount == 0, () => _shell.Current = _shell.Library),
            new("2", Lang.T("Marca los que quieras y ponlos en el juego"), Lang.T("Elegir mods"), false, modCount > 0, () => _shell.Current = _shell.Library),
            new("3", Lang.T("Pulsa «Jugar» y disfruta"), string.Empty, false, false, () => { }),
        ];

        LastChange = Lang.Show(gear.LastChange?.Change) ?? Lang.T("Todavía no has cambiado nada.");
        LastChangeWhen = gear.LastChange is { } change ? When(change.CreatedAt.LocalDateTime) : string.Empty;
    }

    private Task UseModsAgainAsync() => RunAsync("Poniendo tus mods", async () =>
    {
        await Task.Run(() => Context.RequireGame().Engine.RepairMountMarks());
        await State.ReloadLibraryAsync();
        ResultSound = UiSound.Load;
        Status = Lang.T("✓ Listo: el juego usa tus mods otra vez.");
    });

    private HomeAlert ToAlert(LoadoutWarning warning) => warning switch
    {
        LoadoutWarning.GameDamaged => new(Lang.T("Un archivo de Left 4 Dead 2 está dañado."), Lang.T("Reparar"), Go(() => _shell.OpenRepair(RepairTab.Checkup))),
        LoadoutWarning.NotesDamaged => new(Lang.T("EITOX perdió sus notas. Arréglalo para poner o quitar mods."), Lang.T("Arreglar"), Go(() => _shell.OpenRepair(RepairTab.Checkup))),
        LoadoutWarning.ModsNotUsed => new(Lang.T("Left 4 Dead 2 dejó de usar tus mods. Pasa cuando Steam lo actualiza."), Lang.T("Usarlos otra vez"), UseModsAgainAsync),
        LoadoutWarning.PackageBroken => new(Lang.T("Tu paquete de mods quedó a medias."), Lang.T("Reparar"), Go(() => _shell.OpenRepair(RepairTab.Checkup))),
        LoadoutWarning.ModsGone => new(Lang.T("El juego usa mods que ya borraste."), Lang.T("Reparar"), Go(() => _shell.OpenRepair(RepairTab.Checkup))),
        LoadoutWarning.BackgroundInterrupted => new(Lang.T("El cambio de fondo quedó a medias."), Lang.T("Arreglar"), Go(() => _shell.Current = _shell.Backgrounds)),
        LoadoutWarning.NoCrosshair => new(Lang.T("Te quedaste sin mira: la tuya salió con tu paquete."), Lang.T("Ponerla otra vez"), Go(() => _shell.Current = _shell.Crosshair)),
        LoadoutWarning.WeaponsOld => new(Lang.T("Steam cambió las armas del juego. Vuelve a poner tu linterna para que se vean bien."), Lang.T("Ir a Linterna"), Go(() => _shell.Current = _shell.Flashlight)),
        _ => new(Lang.T("Steam quitó tu fondo del menú."), Lang.T("Ponerlo otra vez"), Go(() => _shell.Current = _shell.Backgrounds)),
    };

    internal static string When(DateTime at)
    {
        var day = (DateTime.Today - at.Date).Days;
        return (day switch { 0 => Lang.T("Hoy"), 1 => Lang.T("Ayer"), _ => $"{at:d}" }) + $", {at:t}";
    }

    private static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    [RelayCommand]
    private static void OpenSlot(HomeSlot slot) => slot?.Open();

    [RelayCommand]
    private static void OpenStep(HomeStep step) => step?.Open();

    [RelayCommand]
    private static Task Fix(HomeAlert alert) => alert?.Fix() ?? Task.CompletedTask;

    [RelayCommand]
    private void ToggleSpray() => State.HideSprays = !State.HideSprays;

    [RelayCommand]
    private void ToggleFlashlight() => State.HideFlashlights = !State.HideFlashlights;

    [RelayCommand]
    private void ShowCopies() => _shell.OpenRepair(RepairTab.Copies);

    [RelayCommand]
    private void OpenSocial(SocialLink link) => Guard(() => Branding.Open(link?.Url));

    /// <summary>EITOX itself: its page on GitHub, with the downloads, the news and the code.</summary>
    public SocialLink Project { get; } = new("GitHub", ProjectStars.PageUrl);

    private static Func<Task> Go(Action navigate) => () =>
    {
        navigate();
        return Task.CompletedTask;
    };
}

public sealed partial class EitoViewModel(AppState state, SceneChoice scenes) : PageViewModel(state)
{
    public override string Title => "Eito";
    public override string Glyph => "";

    public IReadOnlyList<SocialLink> Socials => SocialLink.Eitos;
    public bool CanDonate => Branding.CanDonate;

    /// <summary>Where to write to him: his Discord. Null hides the button.</summary>
    public SocialLink? Contact => Socials.FirstOrDefault(s => s.Name == "Discord");

    /// <summary>The place of «Inicio», also behind this page.</summary>
    public SceneChoice Scenes => scenes;

    /// <summary>The team after Eito, in a small line at the foot of his page.</summary>
    public IReadOnlyList<TeamMember> Collaborators { get; } = [.. TeamMember.All.Skip(1)];

    [RelayCommand]
    private void OpenSocial(SocialLink link) => Guard(() => Branding.Open(link?.Url));

    [RelayCommand]
    private void Donate() => Guard(() => Branding.Open(Branding.DonationUrl));
}
