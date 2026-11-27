using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>
/// «Fondos»: a picture of the player's choice as the background of L4D2's menus (main menu and match selection). The picture
/// is cropped to 16:9 from its centre, turned into a short Bink loop with RAD Video Tools and written over the game's five
/// background videos; «Volver al fondo original» puts the game's own back.
/// </summary>
public sealed partial class BackgroundsViewModel(AppState state) : PageViewModel(state)
{
    public const string ImageFilter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp";

    public override string Title => "Fondos";
    public override string Glyph => ""; // TV monitor (Segoe Fluent / MDL2)

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPicture))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private string? _picturePath;

    /// <summary>The part of the picture the menu will show (the 16:9 crop), for the preview.</summary>
    [ObservableProperty]
    private BitmapSource? _preview;

    [ObservableProperty]
    private string _pictureText = string.Empty;

    [ObservableProperty]
    private string _stateTitle = string.Empty;

    [ObservableProperty]
    private string _stateText = string.Empty;

    [ObservableProperty]
    private Tone _stateTone = Tone.Info;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _canRestore;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReapplyCommand))]
    private bool _canReapply;

    [ObservableProperty]
    private string _details = string.Empty;

    private StillPlan? _plan;

    public bool HasPicture => PicturePath is not null;

    public static bool IsSupportedImage(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp";

    public override Task OnShownAsync() => RefreshAsync(offerReapply: false);

    /// <summary>At start: when Steam put the game's backgrounds back over the player's one, offer to apply it again.</summary>
    public async Task CheckAtStartupAsync()
    {
        if (Context.GameServices?.Backgrounds is not { } service)
        {
            return;
        }

        var offer = await Task.Run(service.ShouldOfferReapply);
        if (offer)
        {
            await RefreshAsync(offerReapply: true);
        }
    }

    [RelayCommand]
    private void PickPicture()
    {
        if (Dialogs.OpenFile(ImageFilter) is { } file)
        {
            LoadPicture(file);
        }
    }

    [RelayCommand]
    private void LoadPicture(string? file)
    {
        if (file is null || !IsSupportedImage(file))
        {
            Status = "Elige una imagen PNG, JPG o BMP.";
            return;
        }

        try
        {
            var decoder = BitmapDecoder.Create(new Uri(file), BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            var plan = StillPlan.For(frame.PixelWidth, frame.PixelHeight);
            var crop = new CroppedBitmap(frame, new Int32Rect(plan.CropX, plan.CropY, plan.CropWidth, plan.CropHeight));
            // The preview only needs to fill the box: a smaller copy keeps the page light with a 6000 px photo.
            var scale = Math.Min(1, 960.0 / plan.CropWidth);
            var preview = new TransformedBitmap(crop, new System.Windows.Media.ScaleTransform(scale, scale));
            preview.Freeze();

            _plan = plan;
            Preview = preview;
            PicturePath = file;
            var cropped = plan.CropWidth != frame.PixelWidth || plan.CropHeight != frame.PixelHeight;
            PictureText = string.Create(CultureInfo.CurrentCulture,
                $"{Path.GetFileName(file)} · {frame.PixelWidth}x{frame.PixelHeight}") +
                (cropped ? " · se usa el centro en 16:9" : string.Empty);
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or IOException or UnauthorizedAccessException or ModLoaderException or ArgumentException)
        {
            Status = ex is ModLoaderException ? ex.Message : "No se pudo abrir esa imagen. Prueba con otra (PNG o JPG).";
        }
    }

    private bool CanApply() => PicturePath is not null && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private Task Apply() => RunAsync("Aplicando el fondo", async () =>
    {
        var services = Context.RequireGame();
        if (PicturePath is not { } picture || _plan is not { } plan)
        {
            return;
        }

        if (Context.Monitor.IsGameRunning())
        {
            Dialogs.ShowError("Cierra el juego", "Cierra Left 4 Dead 2 para cambiar el fondo del menú y vuelve a pulsar «Aplicar fondo».");
            return;
        }

        if (await EnsureRadAsync() is not { } rad)
        {
            return;
        }

        Progress = null;
        Status = "Convirtiendo la imagen…";
        var output = Path.Combine(Context.Paths.Cache, "menu-background.bik");
        var encoder = new BinkEncoder(rad, Context.Log);
        var size = await encoder.EncodeStillAsync(picture, plan, output);

        Status = "Escribiendo el fondo en el juego…";
        var progress = new Progress<double>(p => Progress = p);
        await Task.Run(() => services.Backgrounds.Apply(output, Path.GetFileName(picture), progress));
        TryDelete(output);
        Progress = null;
        await RefreshAsync(offerReapply: false);
        Status = string.Create(CultureInfo.CurrentCulture, $"✓ Fondo aplicado ({FormatMb(size)}). Abre Left 4 Dead 2 para verlo.");
    });

    [RelayCommand(CanExecute = nameof(CanReapply))]
    private Task Reapply() => RunAsync("Volviendo a aplicar el fondo", async () =>
    {
        var services = Context.RequireGame();
        var progress = new Progress<double>(p => Progress = p);
        await Task.Run(() => services.Backgrounds.Reapply(progress));
        Progress = null;
        await RefreshAsync(offerReapply: false);
        Status = "✓ Tu fondo vuelve a estar en el menú.";
    });

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() => RunAsync("Volviendo al fondo original", async () =>
    {
        var services = Context.RequireGame();
        if (!Dialogs.Confirm("Volver al fondo original", "Se pondrán otra vez los fondos del menú que trae el juego. Tu imagen no se borra de tu PC.", confirmText: "Volver al original"))
        {
            return;
        }

        var result = await Task.Run(services.Backgrounds.Restore);
        await RefreshAsync(offerReapply: false);
        if (result == MenuBackgroundRestore.NoBackup)
        {
            Dialogs.Info("Sin copia del fondo original", NoBackupHelp);
            return;
        }

        Status = "✓ El menú vuelve a tener el fondo original del juego.";
    });

    private const string NoBackupHelp =
        "EITOX no tiene una copia de los fondos originales (cuando aplicaste el primero ya había otro fondo puesto).\n\n" +
        "Para recuperarlos: en Steam, clic derecho en Left 4 Dead 2 › Propiedades › Archivos instalados › «Verificar integridad de los archivos». " +
        "Steam descargará los fondos del juego.";

    /// <summary>Finds RAD Video Tools, or installs it with the player's permission. Null when the player says no.</summary>
    private async Task<string?> EnsureRadAsync()
    {
        if (Context.RadTools.FindExecutable() is { } existing)
        {
            return existing;
        }

        if (!Dialogs.Confirm("Hace falta RAD Video Tools",
                "El menú de Left 4 Dead 2 usa videos Bink. Para convertir tu imagen, EITOX usa RAD Video Tools, el programa gratuito " +
                "de Epic Games que los crea.\n\n" +
                "Se descarga una sola vez (unos 1,3 MB) de radgametools.com, EITOX comprueba su firma digital y lo instala en su carpeta " +
                "de datos. Windows lo mostrará en «Aplicaciones» y abrirá los archivos .bik con él.",
                confirmText: "Descargar e instalar"))
        {
            Status = "Sin RAD Video Tools no se puede convertir la imagen.";
            return null;
        }

        Status = "Descargando RAD Video Tools…";
        var progress = new Progress<double>(p => Progress = p);
        var exe = await Context.RadTools.InstallAsync(progress);
        Progress = null;
        return exe;
    }

    private async Task RefreshAsync(bool offerReapply)
    {
        if (Context.GameServices?.Backgrounds is not { } service)
        {
            StateTitle = "Juego no encontrado";
            StateText = "EITOX necesita encontrar Left 4 Dead 2 para cambiar el fondo del menú (página Juego).";
            StateTone = Tone.Warn;
            CanRestore = CanReapply = false;
            return;
        }

        var status = await Task.Run(service.GetStatus);
        var source = status.SourceName ?? "tu imagen";
        (StateTitle, StateText, StateTone) = status.State switch
        {
            MenuBackgroundState.Applied => ("Tu fondo está puesto", $"El menú muestra «{source}».", Tone.Good),
            MenuBackgroundState.Replaced => ("Steam devolvió el fondo original",
                $"Tu fondo «{source}» ya no está: Steam puso los del juego (al verificar los archivos o al actualizarse).", Tone.Warn),
            MenuBackgroundState.Foreign => ("Hay un fondo de otro mod",
                "Los fondos del menú son un mismo video que no puso EITOX. Si aplicas uno, «Volver al fondo original» no podrá recuperar ese.", Tone.Info),
            MenuBackgroundState.Interrupted => ("Un cambio de fondo quedó a medias",
                "Al aplicar o volver al original, EITOX deja primero los archivos como estaban.", Tone.Warn),
            MenuBackgroundState.MissingMediaFolder => ("No se encontró la carpeta de fondos",
                "Falta left4dead2\\media en el juego. Verifica los archivos del juego en Steam.", Tone.Bad),
            _ => ("Fondo original del juego", "El menú muestra los fondos que trae Left 4 Dead 2.", Tone.Info),
        };
        CanReapply = status.CanReapply && status.State is MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted;
        CanRestore = status.State is MenuBackgroundState.Applied or MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted;
        Details = string.Join('\n',
            $"Carpeta: {service.MediaDir}",
            $"Archivos: {string.Join(", ", MenuBackgroundService.FileNames)} (el mismo video con los 5 nombres)",
            status.AppliedBytes is { } bytes ? $"Fondo aplicado: {FormatMb(bytes)}, Bink 1 (BIKi), {BinkEncoder.FrameRate} fps, {BinkEncoder.StillSeconds} s en bucle, sin sonido" : "Fondo aplicado: ninguno",
            $"Copia de los originales: {(status.HasOriginalBackup ? "sí" : "no")}",
            $"RAD Video Tools: {Context.RadTools.FindExecutable() ?? "sin instalar (se descarga al aplicar el primer fondo)"}");

        if (offerReapply && status is { State: MenuBackgroundState.Replaced, CanReapply: true })
        {
            var choice = Dialogs.Choose("Fondo del menú",
                $"Steam devolvió los fondos originales del menú (al verificar los archivos o al actualizarse el juego). ¿Vuelves a poner «{source}»?",
                "Volver a aplicar", "Ahora no");
            if (choice == true)
            {
                await ReapplyCommand.ExecuteAsync(null);
            }
            else
            {
                await Task.Run(service.DismissReapply);
            }
        }
    }

    private static string FormatMb(long bytes) => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024d / 1024:0.0} MB");

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // A leftover in the cache folder does no harm.
        }
    }
}
