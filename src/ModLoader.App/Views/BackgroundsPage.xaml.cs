using System.Windows;
using System.Windows.Controls;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

/// <summary>«Fondos». The code-behind only turns a dropped picture or video into a call on the view model.</summary>
public partial class BackgroundsPage : UserControl
{
    public BackgroundsPage() => InitializeComponent();

    private BackgroundsViewModel? Vm => DataContext as BackgroundsViewModel;

    private static string? DroppedImage(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && BackgroundsViewModel.IsSupported(files[0]) ? files[0] : null;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedImage(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DroppedImage(e) is { } file)
        {
            Vm?.LoadPictureCommand.Execute(file);
        }

        e.Handled = true;
    }
}
