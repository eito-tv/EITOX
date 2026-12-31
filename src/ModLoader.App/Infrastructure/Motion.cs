using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// How things come and go: they arrive one after another when a page opens, rise under the pointer and fade away. All of it
/// is short, runs at the screen's own rhythm and does not exist when animations are off.
/// </summary>
public static class Motion
{
    /// <summary>Place in the line of what arrives with the page (0 first). Negative: it is simply there.</summary>
    public static readonly DependencyProperty ArriveProperty = DependencyProperty.RegisterAttached("Arrive", typeof(int), typeof(Motion),
        new PropertyMetadata(-1, (d, e) => Hook((FrameworkElement)d, (int)e.NewValue)));

    /// <summary>It lifts a little: the object that can be picked.</summary>
    public static readonly DependencyProperty RaisedProperty = DependencyProperty.RegisterAttached("Raised", typeof(bool), typeof(Motion),
        new PropertyMetadata(false, (d, e) => Raise((FrameworkElement)d, (bool)e.NewValue)));

    /// <summary>Out of sight and out of reach of the mouse and the keyboard, fading.</summary>
    public static readonly DependencyProperty GoneProperty = DependencyProperty.RegisterAttached("Gone", typeof(bool), typeof(Motion),
        new PropertyMetadata(false, (d, e) => Fade((FrameworkElement)d, (bool)e.NewValue)));

    /// <summary>The items of a list arrive one after another when its page opens, with their pictures (<see cref="MosaicImage"/>).</summary>
    public static readonly DependencyProperty CascadeProperty = DependencyProperty.RegisterAttached("Cascade", typeof(bool), typeof(Motion),
        new PropertyMetadata(false, (d, _) => ((ItemsControl)d).Loaded += (s, _) => WhenFilled((ItemsControl)s)));

    /// <summary>It comes in softly each time it is shown: the parts of a page that take turns under its tabs.</summary>
    public static readonly DependencyProperty AppearProperty = DependencyProperty.RegisterAttached("Appear", typeof(bool), typeof(Motion),
        new PropertyMetadata(false, (d, _) => ((FrameworkElement)d).IsVisibleChanged += (s, e) => Appear((FrameworkElement)s, (bool)e.NewValue)));

    private const double Between = 0.035, ArriveTime = 0.45, Height = 16, Lift = 12, EnterTime = 0.42, EnterHeight = 12;

    /// <summary>From here on everything arrives together: a long list must not make anybody wait.</summary>
    private const int Longest = 14;

    private static readonly IEasingFunction Out = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });
    private static readonly IEasingFunction Soft = Frozen(new QuarticEase { EasingMode = EasingMode.EaseOut });
    private static readonly IEasingFunction Bounce = Frozen(new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.7 });

    /// <summary>Everything in its place from the start: the captures of whole pages.</summary>
    public static bool Still { get; set; }

    internal static bool Allowed => UiPrefs.Current.Animate && !Still;

    public static int GetArrive(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (int)element.GetValue(ArriveProperty);
    }

    public static void SetArrive(DependencyObject element, int value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(ArriveProperty, value);
    }

    public static bool GetRaised(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(RaisedProperty);
    }

    public static void SetRaised(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(RaisedProperty, value);
    }

    public static bool GetGone(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(GoneProperty);
    }

    public static void SetGone(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(GoneProperty, value);
    }

    public static bool GetCascade(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(CascadeProperty);
    }

    public static void SetCascade(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(CascadeProperty, value);
    }

    public static bool GetAppear(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(AppearProperty);
    }

    public static void SetAppear(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(AppearProperty, value);
    }

    /// <summary>Another page, or another part of one, takes the place of the one there was.</summary>
    public static void Enter(FrameworkElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (Allowed)
        {
            Move(element, TimeSpan.Zero, TimeSpan.FromSeconds(EnterTime), EnterHeight);
        }
    }

    private static void Appear(FrameworkElement element, bool shown)
    {
        if (shown)
        {
            Enter(element);
        }
    }

    /// <summary>Now, or as soon as the list has something: right after it is laid out, so it is never seen in its place before.</summary>
    private static void WhenFilled(ItemsControl list)
    {
        if (!Allowed || Cascade(list))
        {
            return;
        }

        list.LayoutUpdated += OnLayout;
        list.Unloaded += OnUnloaded;

        void OnLayout(object? sender, EventArgs e)
        {
            if (Cascade(list))
            {
                Forget();
            }
        }

        void OnUnloaded(object sender, RoutedEventArgs e) => Forget();

        void Forget()
        {
            list.LayoutUpdated -= OnLayout;
            list.Unloaded -= OnUnloaded;
        }
    }

    /// <summary>False when there is nothing on screen yet.</summary>
    private static bool Cascade(ItemsControl list)
    {
        var order = 0;
        for (var n = 0; n < list.Items.Count; n++)
        {
            if (list.ItemContainerGenerator.ContainerFromIndex(n) is FrameworkElement item)
            {
                Arrive(item, order);
                Reveal(item, (Math.Min(Longest, order++) * Between) + 0.15);
            }
            else if (order > 0)
            {
                break; // the rest is out of sight
            }
        }

        return order > 0;
    }

    private static void Reveal(DependencyObject item, double wait)
    {
        for (var n = 0; n < VisualTreeHelper.GetChildrenCount(item); n++)
        {
            var child = VisualTreeHelper.GetChild(item, n);
            if (child is MosaicImage picture)
            {
                picture.Reveal(wait);
            }
            else
            {
                Reveal(child, wait);
            }
        }
    }

    private static void Hook(FrameworkElement element, int order)
    {
        element.Loaded -= Arrive;
        if (order < 0)
        {
            return;
        }

        element.Loaded += Arrive;
        if (element.IsLoaded)
        {
            Arrive(element, order);
        }
    }

    private static void Arrive(object sender, RoutedEventArgs e) => Arrive((FrameworkElement)sender, GetArrive((FrameworkElement)sender));

    private static void Arrive(FrameworkElement element, int order)
    {
        if (!Allowed)
        {
            return;
        }

        var wait = TimeSpan.FromSeconds(Math.Min(Longest, order) * Between);
        Move(element, wait, wait + TimeSpan.FromSeconds(ArriveTime), Height);
    }

    /// <summary>
    /// Out of sight until it has been drawn once, and only then does it start: making a page takes a while, and that while used
    /// to be taken from the movement, which was then seen half way or not at all.
    /// </summary>
    private static void Move(FrameworkElement element, TimeSpan wait, TimeSpan end, double height)
    {
        var place = new TranslateTransform();
        element.RenderTransform = place;
        element.BeginAnimation(UIElement.OpacityProperty, Hidden);
        element.Dispatcher.InvokeAsync(() =>
        {
            // Asked to come in again meanwhile: that one starts it.
            if (element.RenderTransform == place)
            {
                element.BeginAnimation(UIElement.OpacityProperty, Late(0, 1, wait, end, Out));
                place.BeginAnimation(TranslateTransform.YProperty, Late(height, 0, wait, end, Soft));
            }
        }, DispatcherPriority.Loaded);
    }

    private static readonly DoubleAnimation Hidden = StillAt(0);

    private static DoubleAnimation StillAt(double value)
    {
        var still = new DoubleAnimation(value, value, TimeSpan.Zero);
        still.Freeze();
        return still;
    }

    /// <summary>It waits at the start (and not where it will end), then moves; afterwards it leaves no trace.</summary>
    private static DoubleAnimationUsingKeyFrames Late(double from, double to, TimeSpan wait, TimeSpan end, IEasingFunction easing) => new()
    {
        FillBehavior = FillBehavior.Stop,
        KeyFrames = { new DiscreteDoubleKeyFrame(from, TimeSpan.Zero), new DiscreteDoubleKeyFrame(from, wait), new EasingDoubleKeyFrame(to, end, easing) },
    };

    private static void Raise(FrameworkElement element, bool raised)
    {
        if (element.RenderTransform is not TranslateTransform { IsFrozen: false } place)
        {
            element.RenderTransform = place = new TranslateTransform();
        }

        if (Allowed)
        {
            place.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(raised ? -Lift : 0, TimeSpan.FromSeconds(raised ? 0.26 : 0.16)) { EasingFunction = raised ? Bounce : Out });
        }
    }

    private static void Fade(FrameworkElement element, bool gone)
    {
        element.IsHitTestVisible = !gone;
        if (!Allowed || !element.IsLoaded)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Visibility = gone ? Visibility.Hidden : Visibility.Visible;
            return;
        }

        element.Visibility = Visibility.Visible;
        var fade = new DoubleAnimation(gone ? 0 : 1, TimeSpan.FromSeconds(0.3)) { EasingFunction = Out };
        if (gone)
        {
            fade.Completed += (_, _) => element.Visibility = GetGone(element) ? Visibility.Hidden : Visibility.Visible;
        }

        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static EasingFunctionBase Frozen(EasingFunctionBase easing)
    {
        easing.Freeze();
        return easing;
    }
}
