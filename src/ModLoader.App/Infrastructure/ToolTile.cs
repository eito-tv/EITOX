using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ModLoader.App.Infrastructure;

/// <summary>A tool of the editors: a coloured drawing with its name (the Content) below, all of one size.</summary>
public sealed class ToolTile : Button
{
    public static readonly DependencyProperty SpriteProperty = DependencyProperty.Register(nameof(Sprite), typeof(string), typeof(ToolTile));

    public static readonly DependencyProperty MarkProperty = DependencyProperty.Register(nameof(Mark), typeof(Brush), typeof(ToolTile));

    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(nameof(IsOn), typeof(bool), typeof(ToolTile));

    /// <summary>It is being used: it stays lit.</summary>
    public bool IsOn
    {
        get => (bool)GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    /// <summary>A strip of Assets/Pixel/editor.</summary>
    public string? Sprite
    {
        get => (string?)GetValue(SpriteProperty);
        set => SetValue(SpriteProperty, value);
    }

    /// <summary>Its colour: a stripe on top, and the whole edge when the mouse is over it.</summary>
    public Brush? Mark
    {
        get => (Brush?)GetValue(MarkProperty);
        set => SetValue(MarkProperty, value);
    }
}
