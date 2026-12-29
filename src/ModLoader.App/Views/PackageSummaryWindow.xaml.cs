using System.Windows;
using System.Windows.Automation;
using ModLoader.App.ViewModels;
using ModLoader.Services;

namespace ModLoader.App.Views;

public partial class PackageSummaryWindow : Window
{
    /// <param name="vanilla">«Quitar todos»: nothing is built, the package is removed, so the window says that instead.</param>
    public PackageSummaryWindow(PackageSummary summary, bool vanilla = false)
    {
        ArgumentNullException.ThrowIfNull(summary);
        InitializeComponent();
        DataContext = summary;
        SizeRun.Text = ModItemViewModel.FormatSize(summary.TotalBytes);
        if (!vanilla)
        {
            return;
        }

        Title = "EITOX · Quitar todos los mods";
        Heading.Text = "Quitar todos los mods";
        Subtitle.Text = summary.Removed.Count > 0 ? $"Salen {LibraryViewModel.Count(summary.Removed.Count, "mod", "mods")} del juego." : "Salen tus mods del juego.";
        Note.Text = "El juego queda como vino. Tus mods no se borran y puedes volver a ponerlos cuando quieras. Antes se guarda una copia.";
        AcceptText.Text = "Quitar todos";
        AutomationProperties.SetName(CreateButton, "Quitar todos");
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
