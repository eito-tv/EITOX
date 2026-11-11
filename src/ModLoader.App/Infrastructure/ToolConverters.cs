using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Infrastructure;

/// <summary>Colour of a module state pill (Herramientas).</summary>
public sealed class ToolToneToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value switch
        {
            ToolTone.Ok => "Ok",
            ToolTone.Info => "Blue",
            ToolTone.Warn => "Warn",
            ToolTone.Pending => "VioletHover",
            ToolTone.Off => "Danger",
            _ => "TextDim",
        };
        return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Colour of an autoexec line: command names in cyan, comments dim, lines the game ignores in amber.</summary>
public sealed class LineToneToBrushConverter : IValueConverter
{
    private static readonly Brush CommentBrush = Frozen(Color.FromRgb(0x5E, 0x8C, 0x6A));
    private static readonly Brush BlockBrush = Frozen(Color.FromRgb(0xC0, 0x84, 0xFC));
    private static readonly Brush DisabledBrush = Frozen(Color.FromRgb(0x5B, 0x66, 0x85));

    /// <param name="parameter">«comment»: the colour of the trailing comment of that line.</param>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        LineTone.Code or LineTone.NotInGame or LineTone.Plain when parameter is "comment" => CommentBrush,
        LineTone.Code => Application.Current.TryFindResource("Accent") as Brush ?? Brushes.Cyan,
        LineTone.NotInGame => Application.Current.TryFindResource("Warn") as Brush ?? Brushes.Orange,
        LineTone.Block => BlockBrush,
        LineTone.Disabled => DisabledBrush,
        _ => CommentBrush,
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}

/// <summary>Rotation for the FOV preview: half the angle, negative for the left edge when the parameter is «neg».</summary>
public sealed class AngleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is double d ? (parameter is "neg" ? -d : d) : 0d;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>True when both bound values are the same object (highlights the chosen item of a list).</summary>
public sealed class SameItemConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is { Length: 2 } && ReferenceEquals(values[0], values[1]);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
