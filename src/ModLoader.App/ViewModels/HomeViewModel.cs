using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>One of the five things the player takes to the match: what is in the slot, how it looks and where it is changed.</summary>
public sealed record HomeSlot(string Title, string Sprite, string Name, string Detail, bool IsEmpty, string Action, Action Open)
{
    /// <summary>The real spray, instead of the drawing.</summary>
    public ImageSource? Picture { get; init; }

    /// <summary>The player's own crosshair, drawn over the target.</summary>
    public Brush? Crosshair { get; init; }

    public double CrosshairThickness { get; init; } = 2;
}

/// <summary>Something to fix before playing, with the one button that fixes it.</summary>
public sealed record HomeAlert(string Text, string Action, Func<Task> Fix);

/// <summary>One of the three steps a new player follows until the first package is in the game.</summary>
public sealed record HomeStep(string Number, string Text, string Action, bool IsDone, bool IsNext, Action Open);

/// <summary>A public profile with its address; profiles without one are not listed (<see cref="Branding.UsableSocials"/>).</summary>
public sealed record SocialLink(string Name, string Url)
{
    public Geometry? Icon { get; } = SocialIcons.Icon(Name);
    public Brush? Brand { get; } = SocialIcons.Brand(Name);
}

/// <summary>
/// «Inicio»: the table with the player's gear (DU28). Five slots with what is in the game now, what to fix before playing
/// and the last change. A new player also sees three steps until the first package is installed.
/// </summary>
public sealed partial class HomeViewModel : PageViewModel
{
    private readonly MainViewModel _shell;
    private int _reading;

    public HomeViewModel(AppState state, MainViewModel shell)
        : base(state)
    {
        _shell = shell;
        Socials = [.. Branding.UsableSocials.Select(s => new SocialLink(s.Name, s.Url))];
        State.LibraryReloaded += async () => await RefreshAsync();
    }

    public override string Title => "Inicio";
    public override string Glyph => "\uE80F";
    public override string Sprite => "menu/inicio";

    public IReadOnlyList<SocialLink> Socials { get; }

    [ObservableProperty]
    private IReadOnlyList<HomeSlot> _slots = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady))]
    private IReadOnlyList<HomeAlert> _alerts = [];

    /// <summary>Nothing to fix: «Todo listo».</summary>
    public bool IsReady => Alerts.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSteps))]
    private IReadOnlyList<HomeStep> _steps = [];

    public bool ShowSteps => Steps.Count > 0;

    [ObservableProperty]
    private string _lastChange = string.Empty;

    [ObservableProperty]
    private string _lastChangeWhen = string.Empty;

    public override Task OnShownAsync() => RefreshAsync();

    private async Task RefreshAsync()
    {
        var turn = ++_reading;
        var mods = State.Mods;
        var (gear, picture) = await Task.Run(() =>
        {
            var g = LoadoutReader.Read(Context, mods);
            return (g, g.Spray is { } spray ? SprayCreatorViewModel.LoadPicture(spray, 256) : null);
        });
        if (turn == _reading)
        {
            Show(gear, picture, mods.Count);
        }
    }

    private void Show(Loadout gear, ImageSource? picture, int modCount)
    {
        Slots =
        [
            gear.ModCount > 0
                ? new("Mods", "objetos/municion", gear.PackageName ?? "Paquete sin nombre", $"{Count(gear.ModCount, "mod", "mods")} · {ModItemViewModel.FormatSize(gear.ModBytes)}", false, "Cambiar", () => _shell.Current = _shell.Packages)
                : new("Mods", "objetos/municion", "Sin mods puestos", "Elige los que quieras llevar", true, "Elegir mods", () => _shell.Current = _shell.Library),
            gear.SprayName is { } spray
                ? new("Spray", "objetos/spray", spray, "Lo pintas con la T", false, "Cambiar", () => _shell.Current = _shell.Sprays) { Picture = picture }
                : new("Spray", "objetos/spray", "Sin spray", "Usa cualquier imagen tuya", true, "Crear spray", () => _shell.Current = _shell.Sprays),
            gear.Crosshair is { } look
                ? new("Mira", "objetos/diana", look.Visible ? "Tu mira" : "Mira apagada", look.Visible ? "Color y grosor a tu gusto" : "Juegas sin mira", false, "Cambiar", () => _shell.OpenTools("crosshair"))
                {
                    Crosshair = look.Visible ? Frozen(Color.FromArgb(look.Alpha, look.Red, look.Green, look.Blue)) : null,
                    CrosshairThickness = Math.Clamp(Math.Round(look.Thickness) * 2, 2, 8),
                }
                : new("Mira", "objetos/diana", "La del juego", "Cambia su color y grosor", true, "Hacer la mía", () => _shell.OpenTools("crosshair")),
            gear.Commands > 0
                ? new("Comandos", "objetos/libreta", Count(gear.Commands, "comando", "comandos"), "Se cargan solos al abrir el juego", false, "Cambiar", () => _shell.OpenTools(null))
                : new("Comandos", "objetos/libreta", "Sin comandos", "Teclas, conexión y rendimiento", true, "Ajustar", () => _shell.OpenTools(null)),
            gear.BackgroundName is { } background
                ? new("Menú del juego", "objetos/tele", background, "Tu fondo en el menú", false, "Cambiar", () => _shell.Current = _shell.Backgrounds)
                : new("Menú del juego", "objetos/tele", "Fondo original", "Pon una imagen o un video", true, "Poner fondo", () => _shell.Current = _shell.Backgrounds),
        ];

        Alerts = State.GameFound
            ? [.. gear.Warnings.Select(ToAlert)]
            : [new("No encuentro Left 4 Dead 2 en esta PC.", "Buscar carpeta", () => _shell.Game.ChangePathCommand.ExecuteAsync(null))];

        Steps = !State.GameFound || gear.ModCount > 0 ? [] :
        [
            new("1", "Añade tus mods", "Añadir mods", modCount > 0, modCount == 0, () => _shell.Current = _shell.Library),
            new("2", "Marca los que quieras y ponlos en el juego", "Elegir mods", false, modCount > 0, () => _shell.Current = _shell.Library),
            new("3", "Pulsa «Jugar» y disfruta", string.Empty, false, false, () => { }),
        ];

        LastChange = gear.LastChange?.Change ?? "Todavía no has cambiado nada.";
        LastChangeWhen = gear.LastChange is { } change ? When(change.CreatedAt.LocalDateTime) : string.Empty;
    }

    private HomeAlert ToAlert(LoadoutWarning warning) => warning switch
    {
        LoadoutWarning.PackageBroken => new("Tu paquete de mods quedó a medias.", "Reparar", Go(() => _shell.OpenRepair(RepairTab.Checkup))),
        LoadoutWarning.BackgroundInterrupted => new("El cambio de fondo quedó a medias.", "Arreglar", Go(() => _shell.Current = _shell.Backgrounds)),
        _ => new("Steam quitó tu fondo del menú.", "Ponerlo otra vez", Go(() => _shell.Current = _shell.Backgrounds)),
    };

    private static string When(DateTime at)
    {
        var day = (DateTime.Today - at.Date).Days;
        return (day switch { 0 => "Hoy", 1 => "Ayer", _ => $"{at:d}" }) + $", {at:t}";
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
    private void ShowCopies() => _shell.OpenRepair(RepairTab.Copies);

    [RelayCommand]
    private void OpenSocial(SocialLink link) => Guard(() => Branding.Open(link?.Url));

    private static Func<Task> Go(Action navigate) => () =>
    {
        navigate();
        return Task.CompletedTask;
    };
}

public sealed partial class EitoViewModel(AppState state) : PageViewModel(state)
{
    public override string Title => "Eito";
    public override string Glyph => "";

    public IReadOnlyList<SocialLink> Socials { get; } = [.. Branding.UsableSocials.Select(s => new SocialLink(s.Name, s.Url))];
    public bool CanDonate => Branding.CanDonate;

    /// <summary>The team after Eito, in a small line at the foot of his page.</summary>
    public IReadOnlyList<TeamMember> Collaborators { get; } = [.. TeamMember.All.Skip(1)];

    [RelayCommand]
    private void OpenSocial(SocialLink link) => Guard(() => Branding.Open(link?.Url));

    [RelayCommand]
    private void Donate() => Guard(() => Branding.Open(Branding.DonationUrl));
}
