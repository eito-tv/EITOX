using System.IO;
using System.Windows;
using System.Windows.Interop;
using ModLoader.App.ViewModels;
using ModLoader.App.Views;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services;

namespace ModLoader.App.Infrastructure;

/// <summary>«Hay una versión nueva de EITOX»: asked once each time EITOX opens; nothing is downloaded or installed without a yes.</summary>
public static class UpdateOffer
{
    public static async Task RunAsync(Window owner, AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!AppUpdater.IsOffered(AppEdition.IsBeta, Path.GetDirectoryName(Environment.ProcessPath)!, AppUpdater.PublicKey))
        {
            return;
        }

        var log = state.Context.Log;
        try
        {
            using var updater = new AppUpdater(AppUpdater.FeedUrl, AppUpdater.PublicKey, AppEdition.Version, state.Context.Settings.Language, state.Context.Paths, log);
            // Not in the middle of something the player started meanwhile: it is asked again the next time EITOX opens.
            if (await updater.CheckAsync() is not { } version || !state.IsIdle || ComponentDispatcher.IsThreadModal)
            {
                return;
            }

            DialogChoice choice;
            while ((choice = EitoxDialog.Show(owner, DialogKind.Info, Lang.T("Hay una versión nueva de EITOX"),
                Lang.F($"Tienes la {AppEdition.Version}. Ya está la {version}.\n\nEITOX se cierra, se actualiza y se vuelve a abrir. Tus mods y ajustes se quedan como están."),
                Lang.T("Actualizar ahora"), Lang.T("Ver novedades"), Lang.T("Más tarde"))) == DialogChoice.Secondary)
            {
                Branding.Open(AppUpdater.NewsUrl);
            }

            if (choice == DialogChoice.Primary && await DownloadAsync(owner, updater, version) is { } installer)
            {
                await updater.InstallAsync(installer, () => Application.Current.Dispatcher.Invoke(Application.Current.Shutdown));
            }
        }
        catch (Exception ex)
        {
            // Whatever goes wrong, the version there is keeps working.
            log.Error("actualizar", ex.Message, ex);
            state.Dialogs.ShowError(Lang.T("No se pudo actualizar"), Lang.F($"{Lang.Show(ex.Message)}\n\nSigues con la {AppEdition.Version}. La próxima vez que abras EITOX lo intentamos otra vez."));
        }
    }

    /// <summary>The download with its progress over the window, so nothing else starts meanwhile; null when cancelled.</summary>
    private static async Task<string?> DownloadAsync(Window owner, AppUpdater updater, string version)
    {
        var dialog = new EitoxDialog(DialogKind.Info, Lang.F($"Descargando EITOX {version}"), Lang.T("Empezando…"), Lang.T("Cancelar"), cancel: null) { Owner = owner };
        using var cancel = new CancellationTokenSource();
        var download = updater.DownloadAsync(new Progress<double>(p => dialog.Body.Text = $"{p:P0}"), cancel.Token);
        _ = download.ContinueWith(_ => dialog.Close(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
        dialog.ShowDialog();
        await cancel.CancelAsync(); // closed by the player; does nothing once the download is over
        try
        {
            var installer = await download;
            return dialog.Choice == DialogChoice.Cancel ? installer : null; // its only button is «Cancelar»
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }
}
