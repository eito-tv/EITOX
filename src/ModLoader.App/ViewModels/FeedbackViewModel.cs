using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

public sealed record FeedbackKind(string Title, string Hint, string Glyph);

/// <summary>A person in the credits, with only the links that can be opened.</summary>
public sealed record TeamMember(string Name, string Role, string Summary, IReadOnlyList<SocialLink> Links)
{
    /// <summary><see cref="Branding.Team"/> in order, Eito first.</summary>
    public static IReadOnlyList<TeamMember> All { get; } =
        [.. Branding.Team.Select(p => new TeamMember(p.Name, p.Role, p.Summary, [.. PublicLink.Usable(p.Links).Select(l => new SocialLink(l.Name, l.Url))]))];
}

/// <summary>
/// «Comentarios»: what the beta is, a simple way to write a report (copied or saved as a text file, there is no server
/// behind it), where to send it, and the credits. Nothing is sent anywhere by EITOX.
/// </summary>
public sealed partial class FeedbackViewModel : PageViewModel
{
    public FeedbackViewModel(AppState state)
        : base(state)
    {
        _kind = Kinds[0];
    }

    public override string Title => "Opinar";
    public override string Sprite => "menu/opinar";
    public override string Glyph => "";
    public override SectionLook Look => SectionLooks.Feedback;

    public string VersionText => AppEdition.DisplayName;
    public bool IsBeta => AppEdition.IsBeta;

    public IReadOnlyList<FeedbackKind> Kinds { get; } =
    [
        new("Algo falló", "Qué hacías, qué esperabas y qué pasó.", ""),
        new("No entiendo algo", "Qué pantalla o botón y qué te confundió.", ""),
        new("Me gustaría…", "Qué te gustaría poder hacer.", ""),
        new("Sugerencia", "Cualquier idea sirve.", ""),
        new("Se ve mal", "Qué se ve mal o cuesta encontrar.", ""),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    private FeedbackKind _kind;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyReportCommand), nameof(SaveReportCommand))]
    private string _message = string.Empty;

    public string Hint => Kind.Hint;

    /// <summary>Where reports go. There is no public channel yet: the tester sends the text to Eito directly.</summary>
    public string ContactText => Branding.FeedbackUrl is null
        ? "Cópialo y pégaselo a Eito en Discord. Si algo falló, manda también el historial."
        : "Pulsa «Abrir el canal» y pégalo ahí. Si algo falló, manda también el historial.";

    public bool HasFeedbackUrl => Branding.FeedbackUrl is not null;

    public IReadOnlyList<TeamMember> Team => TeamMember.All;

    public IReadOnlyList<string> Credits { get; } = Branding.Credits;

    [RelayCommand]
    private void OpenLink(SocialLink link) => Guard(() => Branding.Open(link?.Url));

    [RelayCommand]
    private void ChooseKind(FeedbackKind kind) => Kind = kind;

    private bool HasMessage() => Message.Trim().Length > 0;

    /// <summary>The report: the user's words and what helps to reproduce it (version, Windows, whether the game was found). No paths or names.</summary>
    public string BuildReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"Reporte de {AppEdition.DisplayName}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Tipo: {Kind.Title}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Windows: {Environment.OSVersion.Version} ({(Environment.Is64BitOperatingSystem ? "64 bits" : "32 bits")})");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Left 4 Dead 2: {(State.GameFound ? State.GameStatus : "no encontrado")}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Mods en la biblioteca: {State.Mods.Count}");
        sb.AppendLine();
        sb.AppendLine(Message.Trim());
        return sb.ToString();
    }

    [RelayCommand(CanExecute = nameof(HasMessage))]
    private void CopyReport()
    {
        try
        {
            Clipboard.SetText(BuildReport());
            Status = "✓ Copiado. Pégalo en Discord.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Status = "No se pudo copiar. Prueba «Guardar en un archivo».";
        }
    }

    [RelayCommand(CanExecute = nameof(HasMessage))]
    private void SaveReport()
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var file = Path.Combine(desktop, $"EITOX-reporte-{DateTime.Now:yyyyMMdd-HHmm}.txt");
        try
        {
            File.WriteAllText(file, BuildReport(), new UTF8Encoding(false));
            Status = $"✓ Guardado en el Escritorio: {Path.GetFileName(file)}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = $"No se pudo guardar ({ex.Message}).";
        }
    }

    [RelayCommand]
    private void OpenLogs() => Guard(() => ExternalApps.OpenFolder(Context.Paths.Logs));

    [RelayCommand]
    private void OpenFeedbackChannel() => Guard(() => Branding.Open(Branding.FeedbackUrl));
}
