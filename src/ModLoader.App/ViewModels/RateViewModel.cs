using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>«Califica nuestra app»: how to give EITOX a star on GitHub, step by step, and how many it has.</summary>
public sealed partial class RateViewModel(AppState state) : PageViewModel(state)
{
    /// <summary>Long enough not to ask GitHub each time the page is opened.</summary>
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);

    private DateTime _countedUtc;

    public override string Title => Lang.T("Califica nuestra app");
    public override string NavTitle => Lang.T("Califica\nnuestra app");
    public override string Sprite => "menu/estrella";
    public override string Glyph => "\uE734";
    public override SectionLook Look => SectionLooks.Rate;

    public bool CanDonate => Branding.CanDonate;

    [RelayCommand]
    private void Donate() => Guard(() => Branding.Open(Branding.DonationUrl));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKnown), nameof(CountText), nameof(CountHint))]
    private ProjectStars? _stars;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountHint))]
    [NotifyCanExecuteChangedFor(nameof(CountCommand))]
    private bool _isCounting;

    public bool IsKnown => Stars is { Answer: StarsAnswer.Known };

    public string CountText => IsKnown ? Stars!.Count.ToString("N0", System.Globalization.CultureInfo.CurrentCulture) : "?";

    public string CountHint => (IsCounting, Stars?.Answer) switch
    {
        (true, _) => Lang.T("Contando…"),
        (_, StarsAnswer.Known) => Stars!.Count switch
        {
            0 => Lang.T("Aún ninguna. ¡Estrena el contador!"),
            1 => Lang.T("estrella hasta ahora. ¿Pones la segunda?"),
            _ => Lang.T("estrellas hasta ahora. ¡Gracias!"),
        },
        (_, StarsAnswer.NotPublic) => Lang.T("EITOX todavía es privado en GitHub: por ahora solo entra el equipo. Cuando se abra, aquí saldrá la cuenta."),
        _ => Lang.T("No pudimos contarlas. Revisa tu internet y prueba otra vez."),
    };

    public override Task OnShownAsync() => IsKnown && DateTime.UtcNow - _countedUtc < Fresh ? Task.CompletedTask : CountAsync();

    private bool CanCount => !IsCounting;

    [RelayCommand(CanExecute = nameof(CanCount))]
    private async Task CountAsync()
    {
        if (IsCounting)
        {
            return;
        }

        IsCounting = true;
        try
        {
            var now = await Context.CountStarsAsync();
            if (now.Answer is not StarsAnswer.Unknown || !IsKnown)
            {
                (Stars, _countedUtc) = (now, DateTime.UtcNow); // without internet, the last count is better than none
            }
        }
        finally
        {
            IsCounting = false;
        }
    }

    public IReadOnlyList<SocialLink> Socials => SocialLink.Eitos;

    /// <summary>Juan's, under Eito's: the second of the team.</summary>
    public IReadOnlyList<SocialLink> JuanSocials => TeamMember.All[1].Links;

    [RelayCommand]
    private void OpenSocial(SocialLink link) => Guard(() => Branding.Open(link?.Url));

    [RelayCommand]
    private void OpenProject()
    {
        _countedUtc = default; // back from GitHub, perhaps there is one more
        Guard(() => Branding.Open(ProjectStars.PageUrl));
    }
}
