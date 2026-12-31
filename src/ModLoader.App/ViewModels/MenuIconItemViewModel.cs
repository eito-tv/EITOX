using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using ModLoader.App.Infrastructure;
using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>One mode icon in «Menú principal › Íconos»: the game's picture or the player's in its place.</summary>
public sealed partial class MenuIconItemViewModel(MenuIconState state) : ObservableObject
{
    public MenuIcon Icon { get; } = state.Icon;

    public string Name => Lang.T(Icon.Name);

    public BitmapSource? Original { get; } = state.Original is { } o ? Freeze(WicImageLoader.ToBitmap(o)) : null;

    /// <summary>The shape and the size a new one is made at.</summary>
    public VtfInfo? OriginalInfo { get; } = state.OriginalInfo;

    public bool HasOriginal => Original is not null;

    public string StateText => HasReplacement ? Lang.T("Tuyo") : HasOriginal ? Lang.T("Original") : Lang.T("No está en esta versión del juego");

    /// <summary>The one the menu shows.</summary>
    public BitmapSource? Shown => Replacement ?? Original;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReplacement), nameof(StateText), nameof(Shown))]
    private BitmapSource? _replacement = state.Replacement is { } r ? Freeze(WicImageLoader.ToBitmap(r)) : null;

    public bool HasReplacement => Replacement is not null;

    private static BitmapSource Freeze(BitmapSource b)
    {
        b.Freeze();
        return b;
    }
}
