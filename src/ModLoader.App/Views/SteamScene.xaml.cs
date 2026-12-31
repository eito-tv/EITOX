using System.Windows;
using System.Windows.Controls;
using ModLoader.App.ViewModels;
using ModLoader.Steam;

namespace ModLoader.App.Views;

/// <summary>A drawing of the part of Steam where a picture is seen, with the pictures of the player in it.</summary>
public partial class SteamScene : UserControl
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(SteamArtKind), typeof(SteamScene),
        new PropertyMetadata(SteamArtKind.Cover, (d, _) => ((SteamScene)d).ShowKind()));

    public static readonly DependencyProperty PicturesProperty = DependencyProperty.Register(nameof(Pictures), typeof(SteamPictures), typeof(SteamScene), new PropertyMetadata(SteamPictures.None));

    public SteamScene()
    {
        InitializeComponent();
        ShowKind();
    }

    public SteamArtKind Kind
    {
        get => (SteamArtKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public SteamPictures Pictures
    {
        get => (SteamPictures)GetValue(PicturesProperty);
        set => SetValue(PicturesProperty, value);
    }

    private void ShowKind()
    {
        static Visibility When(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;
        var isLogo = Kind is SteamArtKind.Logo;
        Library.Visibility = When(Kind is SteamArtKind.Cover);
        Game.Visibility = When(isLogo || Kind is SteamArtKind.Hero);
        Recent.Visibility = When(Kind is SteamArtKind.Wide);
        LogoMark.Visibility = When(isLogo);
        HeroMark.Visibility = When(!isLogo);
        // What does not change is a little behind.
        HeroImage.Opacity = isLogo ? 0.45 : 1;
        LogoImage.Opacity = isLogo ? 1 : 0.85;
    }
}
