using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using ModLoader.App.Infrastructure;
using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>One of the big buttons on top of «Menú del juego»: what can be changed there and whether it already is.</summary>
public sealed partial class MenuSection(string id, string title, string summary, string sprite, SectionLook look) : ObservableObject
{
    public string Id { get; } = id;
    public string Title { get; } = title;
    public string Summary { get; } = summary;
    public string Sprite { get; } = sprite;
    public SectionLook Look { get; } = look;

    /// <summary>The player has put something of theirs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText), nameof(StateTone))]
    private bool _isMine;

    public string StateText => IsMine ? Lang.T("Puesto a tu gusto") : Lang.T("Original");

    public Tone StateTone => IsMine ? Tone.Good : Tone.Muted;
}

/// <summary>The picture of the start, the song or one of the sounds: the game's own and the player's, to hear and to change.</summary>
public sealed partial class MenuPartViewModel(MenuPart part, string? originalPath) : ObservableObject
{
    public MenuPart Part { get; } = part;

    public string Name => Lang.T(Part.Name);

    /// <summary>The game's own file, to listen to it.</summary>
    public string? OriginalPath { get; } = originalPath;

    public bool HasOriginal => OriginalPath is not null;

    /// <summary>What the player called their file; null while it is the game's own.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMine), nameof(StateText), nameof(ChooseText), nameof(PictureText))]
    private string? _mine;

    [ObservableProperty]
    private string? _minePath;

    public bool HasMine => Mine is not null;

    public string ChooseText => HasMine ? Lang.T("Cambiar") : Lang.T("Elegir el mío");
    public string PictureText => HasMine ? Lang.T("Cambiar mi imagen") : Lang.T("Elegir mi imagen");

    public string StateText => Mine is { } mine ? Lang.F($"Tuyo: {Path.GetFileNameWithoutExtension(mine)}")
        : Rivals.Count > 0 ? Lang.F($"Lo cambia tu mod «{Rivals[0].DisplayTitle}»")
        : Lang.T("Original del juego");

    /// <summary>Mods that are on and bring the same: the game may use theirs instead.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRivals), nameof(RivalText), nameof(CanSwitchRivalsOff), nameof(StateText))]
    private IReadOnlyList<ModRecord> _rivals = [];

    public bool HasRivals => Rivals.Count > 0;

    /// <summary>A mod inside the package goes out from «Paquetes»; a loose one can be switched off here.</summary>
    public bool CanSwitchRivalsOff => HasRivals && Rivals.All(m => !m.Mounted);

    public string RivalText => !HasRivals ? string.Empty
        : Lang.F($"Tu mod «{Rivals[0].DisplayTitle}»{(Rivals.Count > 1 ? Lang.F($" y {Rivals.Count - 1} más") : string.Empty)} cambia lo mismo y puede tapar lo tuyo.")
            + (CanSwitchRivalsOff ? string.Empty : Lang.T(" Está en tu paquete: quítalo en «Paquetes»."));

    [ObservableProperty]
    private bool _isOriginalPlaying;

    [ObservableProperty]
    private bool _isMinePlaying;

    public void ShowPlaying(string? path)
    {
        IsOriginalPlaying = path is not null && path == OriginalPath;
        IsMinePlaying = path is not null && path == MinePath;
    }
}
