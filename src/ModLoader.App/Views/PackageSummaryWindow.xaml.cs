using System.Windows;
using System.Windows.Automation;
using ModLoader.App.ViewModels;
using ModLoader.Core;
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

        Title = Lang.T("EITOX · Quitar todos los mods");
        Heading.Text = Lang.T("Quitar todos los mods");
        Subtitle.Text = summary.Removed.Count > 0 ? Lang.F($"Salen {LibraryViewModel.Count(summary.Removed.Count, Lang.T("mod"), Lang.T("mods"))} del juego.") : Lang.T("Salen tus mods del juego.");
        Note.Text = Lang.T("El juego queda como vino. Tus mods no se borran y puedes volver a ponerlos cuando quieras. Antes se guarda una copia.");
        AcceptText.Text = Lang.T("Quitar todos");
        AutomationProperties.SetName(CreateButton, Lang.T("Quitar todos"));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
