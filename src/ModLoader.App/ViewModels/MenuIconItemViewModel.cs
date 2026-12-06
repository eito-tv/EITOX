using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using ModLoader.App.Infrastructure;
using ModLoader.Backgrounds;

namespace ModLoader.App.ViewModels;

/// <summary>One mode icon in «Menú principal › Íconos»: the game's picture and the player's replacement, side by side.</summary>
public sealed partial class MenuIconItemViewModel(MenuIconState state) : ObservableObject
{
    public MenuIcon Icon { get; } = state.Icon;

    public string Name => Icon.Name;

    public BitmapSource? Original { get; } = state.Original is { } o ? Freeze(WicImageLoader.ToBitmap(o)) : null;

    public bool HasOriginal => Original is not null;

    public string SizeText => state.OriginalInfo is { } i ? $"{i.Width}x{i.Height}" : "No está en esta versión del juego";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReplacement))]
    private BitmapSource? _replacement = state.Replacement is { } r ? Freeze(WicImageLoader.ToBitmap(r)) : null;

    public bool HasReplacement => Replacement is not null;

    private static BitmapSource Freeze(BitmapSource b)
    {
        b.Freeze();
        return b;
    }
}
