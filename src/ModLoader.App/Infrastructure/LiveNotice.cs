using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace ModLoader.App.Infrastructure;

/// <summary>Makes Narrator read a notice as soon as it appears. In WPF a live region is only announced when code
/// raises LiveRegionChanged; the LiveSetting property alone says nothing (DU19, criterion 3d).</summary>
public static class LiveNotice
{
    public static readonly DependencyProperty AnnounceProperty =
        DependencyProperty.RegisterAttached("Announce", typeof(bool), typeof(LiveNotice), new PropertyMetadata(false, OnChanged));

    public static bool GetAnnounce(DependencyObject element) => (bool)element.GetValue(AnnounceProperty);

    public static void SetAnnounce(DependencyObject element, bool value) => element.SetValue(AnnounceProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement element && e.NewValue is true)
        {
            AutomationProperties.SetLiveSetting(element, AutomationLiveSetting.Polite);
            element.Loaded += Announce;
        }
    }

    private static void Announce(object sender, RoutedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        element.Loaded -= Announce;
        UIElementAutomationPeer.CreatePeerForElement(element)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
