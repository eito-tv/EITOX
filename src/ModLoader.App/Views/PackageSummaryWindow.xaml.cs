using System.Windows;
using System.Windows.Automation;
using ModLoader.App.ViewModels;
using ModLoader.Services;

namespace ModLoader.App.Views;

public partial class PackageSummaryWindow : Window
{
    /// <param name="vanilla">«Dejar Vanilla»: nothing is built, the package is removed, so the window says that instead.</param>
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

        Title = "EITOX · Dejar Vanilla";
        Heading.Text = "Dejar el juego vanilla";
        Subtitle.Text = summary.Removed.Count > 0
            ? $"Se quita el paquete Versus de EITOX con sus {summary.Removed.Count} mod(s)."
            : "Se quita el paquete Versus de EITOX.";
        Note.Text = "Se quita del juego el archivo mods\\pak01_dir.vpk que creó EITOX (con sus dos notas) y su línea en gameinfo.txt: "
            + "el juego vuelve a vanilla y ya no carga el paquete.\n\n"
            + "Tus mods siguen instalados: ningún archivo suyo se mueve ni se borra, la carpeta mods se queda y cada mod vuelve a cargarse "
            + "como antes de entrar en el paquete. Antes de cambiar nada se guarda una copia de gameinfo.txt y addonlist.txt; si algo falla, "
            + "todo vuelve a como estaba.";
        AcceptText.Text = "Dejar Vanilla";
        AutomationProperties.SetName(CreateButton, "Dejar Vanilla");
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
