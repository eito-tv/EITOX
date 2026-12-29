using System.Windows;
using System.Windows.Input;

namespace ModLoader.App.Infrastructure;

/// <summary>Files dropped from the Explorer onto a part of the page go to a command; while they hover over it, <see cref="IsOverProperty"/> says so.</summary>
public static class FileDrop
{
    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.RegisterAttached("Command", typeof(ICommand), typeof(FileDrop), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty IsOverProperty =
        DependencyProperty.RegisterAttached("IsOver", typeof(bool), typeof(FileDrop), new PropertyMetadata(false));

    public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject element, ICommand? value) => element.SetValue(CommandProperty, value);

    public static bool GetIsOver(DependencyObject element) => (bool)element.GetValue(IsOverProperty);

    public static void SetIsOver(DependencyObject element, bool value) => element.SetValue(IsOverProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement target || e.OldValue is not null)
        {
            return;
        }

        target.AllowDrop = true;
        target.DragOver += (_, a) =>
        {
            var files = Files(a);
            a.Effects = files is null ? DragDropEffects.None : DragDropEffects.Copy;
            SetIsOver(target, files is not null);
            a.Handled = true;
        };
        target.DragLeave += (_, _) => SetIsOver(target, false);
        target.Drop += (_, a) =>
        {
            SetIsOver(target, false);
            a.Handled = true;
            if (Files(a) is { } files && GetCommand(target) is { } command && command.CanExecute(files))
            {
                // After the drop is over: until then the Explorer waits, and a dialog would freeze it.
                target.Dispatcher.BeginInvoke(() => command.Execute(files));
            }
        };
    }

    private static string[]? Files(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) as string[] is { Length: > 0 } files ? files : null;
}
