using System.IO;
using System.Windows;
using System.Windows.Controls;
using ModLoader.App.Infrastructure;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

/// <summary>«Autoexec» (<see cref="ToolsViewModel"/>): the themes, the preview, the options, the autoexec and the bar that saves.</summary>
public partial class ToolsPage : UserControl
{
    public ToolsPage() => InitializeComponent();

    /// <summary>Another theme starts from its top.</summary>
    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        Options.ScrollToTop();
        if (IsLoaded)
        {
            Motion.Enter(Options);
        }
    }

    // ---------- a cfg dropped on the page ----------

    private static string? DroppedCfg(DragEventArgs e) =>
        e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files
            ? files.FirstOrDefault(f => Path.GetExtension(f).ToUpperInvariant() is ".CFG" or ".TXT")
            : null;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedCfg(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (DroppedCfg(e) is { } file && DataContext is ToolsViewModel vm)
        {
            e.Handled = true;
            await vm.ImportAsync(file);
        }
    }
}
