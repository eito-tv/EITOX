using System.IO;
using ModLoader.Core;

namespace ModLoader.App.Infrastructure;

/// <summary>The network of «Quitar fondo», one for the whole app: loaded the first time an editor needs it, downloaded once with the user's permission.</summary>
public static class SubjectModel
{
    private static SubjectSegmenter? s_segmenter;

    /// <summary>The user said no to the download (or it failed) this session: do not ask again until EITOX restarts.</summary>
    private static bool s_declined;

    private static CancellationTokenSource? s_download;

    public static void CancelDownload() => s_download?.Cancel();

    /// <summary>
    /// The segmentation network, ready to use: loaded from disk, or downloaded once with the user's permission (only the
    /// model travels; pictures never leave the PC). Null when it is not available: the colour method is used then.
    /// </summary>
    /// <param name="status">What to tell the user while it works.</param>
    /// <param name="downloading">Whether there is a download that can be cancelled.</param>
    public static async Task<SubjectSegmenter?> EnsureAsync(AppDataPaths paths, IDialogService dialogs, Action<string> status, Action<bool> downloading)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(downloading);
        if (s_segmenter is not null)
        {
            return s_segmenter;
        }

        if (s_declined)
        {
            return null;
        }

        // Before downloading 176 MB that could not be used.
        if (!SubjectSegmenter.HasRuntime())
        {
            s_declined = true;
            if (dialogs.Confirm(Lang.T("Quitar el fondo con IA"),
                Lang.T("A tu Windows le falta una pieza gratuita de Microsoft (Visual C++) que la IA necesita.\n\n" +
                "Descárgala, instálala y vuelve a abrir EITOX. Mientras, el fondo se quita por colores."),
                confirmText: Lang.T("Descargar de Microsoft")))
            {
                ExternalApps.OpenUrl(SubjectSegmenter.RuntimeUrl);
            }

            return null;
        }

        if (!SubjectSegmenter.IsInstalled(paths))
        {
            if (!dialogs.Confirm(Lang.T("Quitar el fondo con IA"),
                Lang.T("Para recortar bien, hasta el pelo, EITOX usa una IA que trabaja en tu PC. " +
                "Se descarga una sola vez (176 MB, de Hugging Face).\n\nTus imágenes no salen de tu PC. " +
                "Si no la quieres, el fondo se quita por colores."),
                confirmText: Lang.T("Descargar (176 MB)")))
            {
                s_declined = true;
                return null;
            }

            using var cancel = new CancellationTokenSource();
            s_download = cancel;
            downloading(true);
            try
            {
                status(Lang.T("Descargando la IA… 0 %"));
                var progress = new Progress<double>(p => status(Lang.F($"Descargando la IA… {p * 100:0} %")));
                await SubjectSegmenter.DownloadAsync(paths, progress, cancel.Token);
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                status(Lang.T("Descarga cancelada. El fondo se quita por colores."));
                return null;
            }
            catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or IOException or UnauthorizedAccessException or TimeoutException or ModLoaderException)
            {
                s_declined = true;
                dialogs.Info(Lang.T("Quitar el fondo"), Lang.F($"No se pudo descargar la IA ({Lang.Show(ex.Message)}). Por ahora se quita por colores. Prueba otra vez al reiniciar EITOX."));
                return null;
            }
            finally
            {
                downloading(false);
                s_download = null;
            }
        }

        try
        {
            status(Lang.T("Preparando la IA…"));
            s_segmenter = await Task.Run(() => SubjectSegmenter.Open(SubjectSegmenter.ModelPath(paths)));
        }
        catch (Exception ex) when (ex is Microsoft.ML.OnnxRuntime.OnnxRuntimeException or IOException or UnauthorizedAccessException or DllNotFoundException or TypeInitializationException or ModLoaderException)
        {
            s_declined = true;
            status(Lang.F($"La IA no arrancó ({Lang.Show(ex.Message)}). El fondo se quita por colores."));
            return null;
        }

        return s_segmenter;
    }
}
