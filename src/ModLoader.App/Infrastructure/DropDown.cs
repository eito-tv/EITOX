using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace ModLoader.App.Infrastructure;

/// <summary>Makes a button open its ContextMenu below it on a normal click (used by «Más acciones»).</summary>
public static class DropDown
{
    public static readonly DependencyProperty OpensMenuProperty =
        DependencyProperty.RegisterAttached("OpensMenu", typeof(bool), typeof(DropDown), new PropertyMetadata(false, OnChanged));

    public static bool GetOpensMenu(DependencyObject element) => (bool)element.GetValue(OpensMenuProperty);

    public static void SetOpensMenu(DependencyObject element, bool value) => element.SetValue(OpensMenuProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Button button && e.NewValue is true)
        {
            button.Click += (_, _) =>
            {
                if (button.ContextMenu is { } menu)
                {
                    menu.PlacementTarget = button;
                    menu.Placement = PlacementMode.Bottom;
                    menu.IsOpen = true;
                }
            };
        }
    }
}
