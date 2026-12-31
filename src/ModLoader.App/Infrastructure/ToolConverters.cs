using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Infrastructure;

/// <summary>Colour of the state of a theme of «Autoexec».</summary>
public sealed class ToolToneToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => (Brush)Application.Current.FindResource(value switch
    {
        ToolTone.Ok => "Ok",
        ToolTone.Warn or ToolTone.Pending => "Warn",
        ToolTone.Off => "Danger",
        _ => "TextDim",
    });

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>True when both bound values are the same object (highlights the chosen item of a list).</summary>
public sealed class SameItemConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is { Length: 2 } && ReferenceEquals(values[0], values[1]);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A part of a length, so something never takes all the room there is.</summary>
public sealed class ShareConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is double length ? length * double.Parse((string)parameter, CultureInfo.InvariantCulture) : double.PositiveInfinity;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
