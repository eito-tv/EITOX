using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// A button made of an icon and some words is a box without a name for a screen reader. In the shared styles this gives it the
/// words that are seen on it, and follows them when they change. One with its own AutomationProperties.Name keeps it.
/// </summary>
public static class SpokenName
{
    public static readonly DependencyProperty FromTextProperty =
        DependencyProperty.RegisterAttached("FromText", typeof(bool), typeof(SpokenName), new PropertyMetadata(false, OnChanged));

    public static bool GetFromText(DependencyObject element) => (bool)element.GetValue(FromTextProperty);

    public static void SetFromText(DependencyObject element, bool value) => element.SetValue(FromTextProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ButtonBase button && e.NewValue is true)
        {
            button.Loaded += (_, _) => Name(button);
        }
    }

    private static void Name(ButtonBase button)
    {
        if (button.Content is DependencyObject content && DependencyPropertyHelper.GetValueSource(button, AutomationProperties.NameProperty).BaseValueSource == BaseValueSource.Default
            && Words(content) is { } words)
        {
            BindingOperations.SetBinding(button, AutomationProperties.NameProperty, new Binding(nameof(TextBlock.Text)) { Source = words });
        }
    }

    /// <summary>The first text that is not an icon: those are a single character of the icon font.</summary>
    private static TextBlock? Words(DependencyObject content) =>
        content is TextBlock text ? (text.Text.Length > 1 ? text : null)
            : LogicalTreeHelper.GetChildren(content).OfType<DependencyObject>().Select(Words).FirstOrDefault(t => t is not null);
}
