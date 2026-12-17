using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ModLoader.Services;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The Configuración › Accesibilidad options as the interface reads them, live: the XAML binds to
/// <c>{x:Static inf:UiPrefs.Current}</c>, and every window's content takes <see cref="Transform"/> as its layout scale.
/// </summary>
public sealed partial class UiPrefs : ObservableObject
{
    private MotionPreference _motion = MotionPreference.FollowWindows;

    private UiPrefs()
    {
        // «Efectos de animación» in Windows can change while EITOX is open.
        SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
            {
                OnPropertyChanged(nameof(Animate));
            }
        };
    }

    public static UiPrefs Current { get; } = new();

    /// <summary>Shared by every window's content, so a new scale applies everywhere at once.</summary>
    public ScaleTransform Transform { get; } = new(1, 1);

    public double Scale => Transform.ScaleX;

    /// <summary>
    /// Decorative motion (page and notice entrances, the lift of a card under the cursor). Progress spinners and the
    /// spray animation preview always move: they carry information.
    /// </summary>
    public bool Animate => _motion switch
    {
        MotionPreference.Full => true,
        MotionPreference.Reduced => false,
        _ => SystemParameters.ClientAreaAnimation,
    };

    public void Apply(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var scale = settings.UiScaleOrDefault();
        Transform.ScaleX = scale;
        Transform.ScaleY = scale;
        _motion = settings.Motion;
        OnPropertyChanged(nameof(Scale));
        OnPropertyChanged(nameof(Animate));
    }

    /// <summary>
    /// Gives every window that opens the interface scale (registered once at startup). Dialogs designed with a fixed width
    /// or height grow by the same factor, centred where they were, so nothing is cut; the main window keeps the user's size.
    /// </summary>
    public static void ScaleEveryWindow() =>
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is not Window { Content: FrameworkElement content } window)
            {
                return;
            }

            var designedWidth = content.ActualWidth;
            content.LayoutTransform = Current.Transform;
            var scale = Current.Scale;
            if (scale == 1 || ReferenceEquals(window, Application.Current?.MainWindow))
            {
                return;
            }

            var work = SystemParameters.WorkArea;
            if (window.SizeToContent == SizeToContent.Height && designedWidth > 0)
            {
                // A window that fits its height to the content resets a new Width: fix the content's width instead and
                // let the window fit both sides.
                window.Left -= window.ActualWidth * (scale - 1) / 2;
                content.Width = designedWidth;
                window.SizeToContent = SizeToContent.WidthAndHeight;
            }
            else if (window.SizeToContent == SizeToContent.Manual && !double.IsNaN(window.Width))
            {
                var width = Math.Min(window.Width * scale, work.Width);
                window.Left -= (width - window.Width) / 2;
                window.Width = width;
            }

            if (window.SizeToContent is SizeToContent.Manual or SizeToContent.Width && !double.IsNaN(window.Height))
            {
                var height = Math.Min(window.Height * scale, work.Height);
                window.Top -= (height - window.Height) / 2;
                window.Height = height;
            }
        }));
}
