using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Library;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>A home page tile. Without an action it is shown as «Próximamente».</summary>
public sealed record HomeCard(string Title, string Description, string Glyph, string ColorKey, Func<Task>? Action, bool CrosshairIcon = false)
{
    public bool Available => Action is not null;
    public string ActionLabel => Available ? "Entrar" : "Próximamente";
    public Brush? Brush => Application.Current?.TryFindResource(ColorKey) as Brush;
}

/// <summary>A public profile with its address; profiles without one are not listed (<see cref="Branding.UsableSocials"/>).</summary>
public sealed record SocialLink(string Name, string Url)
{
    public Geometry? Icon { get; } = SocialIcons.Icon(Name);
    public Brush? Brand { get; } = SocialIcons.Brand(Name);
}

public sealed partial class HomeViewModel : PageViewModel
{
    private readonly MainViewModel _shell;

    public HomeViewModel(AppState state, MainViewModel shell)
        : base(state)
    {
        _shell = shell;
        Tools =
        [
            new("ModLoader", "Instala, organiza y administra mods.", "", "Violet", Go(() => _shell.Current = _shell.Library)),
            new("Sprites", "Convierte imágenes en sprays e instálalos.", "", "Blue", Go(() => _shell.Current = _shell.Sprays)),
            new("HUD", "Personaliza la interfaz del juego.", "", "Orange", null),
            new("Crosshair", "Configura y personaliza la mira.", string.Empty, "Ok", Go(() => _shell.OpenTools("crosshair")), CrosshairIcon: true),
            new("Autoexec", "Administra configuraciones y comandos.", "", "Accent", Go(() => _shell.OpenTools(null))),
            new("Optimización", "Ajustes orientados a FPS y estabilidad.", "", "Warn", null),
            new("Herramientas", "Glows, binds, LERP, controles y más.", "", "Pink", Go(() => _shell.Current = _shell.Tools)),
            new("Eito", "Conoce a Eito y sigue sus redes.", "", "VioletHover", Go(() => _shell.Current = _shell.Eito)),
        ];

        // Only «Personalizado» exists today (the user's own mod packages); the presets are not implemented yet.
        Profiles =
        [
            new("Casual", "Equilibrado y sencillo.", "", "Blue", null),
            new("Rendimiento FPS", "Máximos FPS y menos lag.", "", "Ok", null),
            new("Competitivo", "Mayor claridad y respuesta.", string.Empty, "Violet", null, CrosshairIcon: true),
            new("Personalizado", "Tus paquetes de mods guardados.", "", "Accent", Go(() => _shell.Current = _shell.Packages)),
        ];

        QuickActions =
        [
            new("Restaurar archivos del juego", "Analiza la instalación y repara lo que encuentre.", "", "Accent", Go(() => _shell.Current = _shell.Diagnostics)),
            new("Volver a la configuración original", "gameinfo.txt y addonlist.txt como antes de EITOX.", "", "Orange", RestoreOriginalsAsync),
            new("Limpiar caché", "Elimina datos temporales de EITOX.", "", "TextDim", null),
        ];

        // The Beta shows only what works today; «Próximamente» cards stay on the full build.
        if (AppEdition.IsBeta)
        {
            Tools = [.. Tools.Where(t => t.Action is not null)];
            Profiles = [.. Profiles.Where(t => t.Action is not null)];
            QuickActions = [.. QuickActions.Where(t => t.Action is not null)];
        }

        Socials = [.. Branding.UsableSocials.Select(s => new SocialLink(s.Name, s.Url))];
        State.LibraryReloaded += RefreshStats;
    }

    public override string Title => "Inicio";
    public override string Glyph => "";

    public IReadOnlyList<HomeCard> Tools { get; }
    public IReadOnlyList<HomeCard> Profiles { get; }
    public IReadOnlyList<HomeCard> QuickActions { get; }
    public IReadOnlyList<SocialLink> Socials { get; }
    public bool CanDonate => Branding.CanDonate;

    [ObservableProperty]
    private string _modsText = "—";

    [ObservableProperty]
    private string _packageText = "—";

    [ObservableProperty]
    private string _compatibleText = "—";

    [ObservableProperty]
    private string _profilesText = string.Empty;

    public override Task OnShownAsync()
    {
        RefreshStats();
        return Task.CompletedTask;
    }

    private void RefreshStats()
    {
        var mods = State.Mods;
        ModsText = State.GameFound ? mods.Count.ToString(System.Globalization.CultureInfo.CurrentCulture) : "—";
        PackageText = State.GameFound ? mods.Count(m => m.Mounted).ToString(System.Globalization.CultureInfo.CurrentCulture) : "—";
        CompatibleText = State.GameFound ? ModPresentation.CountWorksInVersus(mods).ToString(System.Globalization.CultureInfo.CurrentCulture) : "—";
        var count = Context.Profiles.List().Count;
        // Since 99feca5 (2026-11-03) a package built in ModLoader is not saved by itself: say so instead of «no packages».
        ProfilesText = count == 0
            ? (State.GameFound && mods.Any(m => m.Mounted) ? "Tu paquete instalado aún no está guardado" : "Aún no tienes paquetes de mods")
            : count == 1 ? "1 paquete de mods guardado" : $"{count} paquetes de mods guardados";
    }

    [RelayCommand]
    private Task Open(HomeCard card) => card?.Action?.Invoke() ?? Task.CompletedTask;

    [RelayCommand]
    private void OpenSocial(SocialLink link) => Guard(() => Branding.Open(link?.Url));

    [RelayCommand]
    private void Donate() => Guard(() => Branding.Open(Branding.DonationUrl));

    [RelayCommand]
    private void ShowEito() => _shell.Current = _shell.Eito;

    /// <summary>Same operation as «Restaurar originales» on the Juego page (it asks for confirmation first).</summary>
    private async Task RestoreOriginalsAsync()
    {
        await _shell.Game.RestoreOriginalsCommand.ExecuteAsync(null);
        if (!string.IsNullOrEmpty(_shell.Game.Status))
        {
            Status = _shell.Game.Status;
        }
    }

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

    /// <summary>What is still missing under the buttons, or null (hidden) when every link is filled in.</summary>
    public string? PendingText => (Socials.Count > 0, CanDonate) switch
    {
        (false, false) => "Las donaciones y los enlaces se activarán cuando estén disponibles.",
        (true, false) => "Las donaciones se activarán cuando estén disponibles.",
        (false, true) => "Los enlaces se activarán cuando estén disponibles.",
        _ => null,
    };

    [RelayCommand]
    private void OpenSocial(SocialLink link) => Guard(() => Branding.Open(link?.Url));

    [RelayCommand]
    private void Donate() => Guard(() => Branding.Open(Branding.DonationUrl));
}
