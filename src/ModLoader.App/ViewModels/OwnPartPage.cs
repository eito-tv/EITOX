using System.Collections.ObjectModel;
using ModLoader.App.Infrastructure;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Services.OwnMods;
using ModLoader.Services.Sounds;

namespace ModLoader.App.ViewModels;

/// <summary>What «Linterna» and «Mira» have in common: the list of the ones there are and putting one into the game.</summary>
/// <param name="noun">Feminine and in lower case: «linterna».</param>
public abstract class OwnPartPage(AppState state, string noun) : PageViewModel(state)
{
    /// <summary>What the game has; null until it has been read.</summary>
    protected PartState? InGame { get; set; }

    public ObservableCollection<OwnRow> Rows { get; } = [];

    /// <summary>Something open is not saved.</summary>
    protected abstract bool HasChanges { get; }

    protected abstract Task StoreOpenAsync();

    /// <summary>Which one is in the game, by what it shows and not by what was last pressed.</summary>
    protected void ShowUse()
    {
        var shown = InGame?.Shown;
        var exact = shown is null or PartState.None ? null : Rows.FirstOrDefault(r => r.Crc == shown);
        foreach (var row in Rows)
        {
            // Two mods can be seen at once, each in its file.
            row.Use = ReferenceEquals(row, exact) || (exact is null && row.Mod is { } mod && InGame!.InPackage.Any(m => m.Mod.Id == mod.Mod.Id)) ? "En uso" : exact is null && shown is not (null or PartState.None) && row.Design?.InGame == shown ? "En uso, sin los últimos cambios" : null;
        }
    }

    /// <summary>Asks about what is not saved before opening another; cancelling stays here.</summary>
    protected async Task LeavingAsync(Func<Task> go)
    {
        ArgumentNullException.ThrowIfNull(go);
        if (HasChanges)
        {
            switch (Dialogs.Choose($"Tu {noun} tiene cambios", "¿La guardas antes de abrir otra?", "Guardar", "No guardar"))
            {
                case null:
                    return;
                case true:
                    var saved = false;
                    await RunAsync($"Guardando tu {noun}", async () =>
                    {
                        await StoreOpenAsync();
                        saved = true;
                    });
                    if (!saved)
                    {
                        return;
                    }

                    break;
            }
        }

        await go();
    }

    protected bool ConfirmDelete(OwnRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var inUse = row.Use is not null ? $"{Environment.NewLine}{Environment.NewLine}La tienes puesta: seguirá en el juego hasta que elijas otra." : string.Empty;
        return Dialogs.Confirm($"Borrar «{row.Name}»", $"Va a la papelera de EITOX, por si te arrepientes.{inUse}", danger: true, confirmText: "Borrar");
    }

    /// <summary>One question at most, before touching anything; false when the player stays with the one they have.</summary>
    /// <param name="saved">What has already been done, for the notice.</param>
    /// <param name="how">When it will be seen: «Se ve al abrir el juego.»</param>
    protected async Task<bool> PutAsync(CompanionService service, uint? wanted, string saved, string how, Func<IProgress<MountProgress>, Task<PartResult>> put)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(put);
        var plan = await Task.Run(() => service.Plan(State.Mods, wanted));
        var leaving = plan.Leaving == 0 ? string.Empty : $"{Environment.NewLine}{Environment.NewLine}{LeavingText(plan.Leaving)}";
        if (plan.Replaces.Count > 0)
        {
            var names = string.Join(" y ", plan.Replaces.Select(m => $"«{m.DisplayTitle}»").Take(2));
            if (Dialogs.Choose($"Ya tienes una {noun}", $"Ahora usas la de {names}. ¿La cambias por esta?{Environment.NewLine}{Environment.NewLine}La otra no se borra: puedes volver a ella cuando quieras desde aquí.{leaving}",
                "Sí, cambiarla", "Dejar la que tengo") != true)
            {
                Status = saved.Length > 0 ? $"{saved} Sigues con la que tenías." : "Cancelado: no se ha cambiado nada.";
                return false;
            }
        }
        else if (plan.Leaving > 0 && !Dialogs.Confirm("Tu paquete ha cambiado", leaving.Trim(), confirmText: "Continuar"))
        {
            Status = saved.Length > 0 ? $"{saved} No la hemos puesto en el juego." : "Cancelado: no se ha cambiado nada.";
            return false;
        }

        var result = await put(MountProgressTo($"Poniendo tu {noun}"));
        Progress = null;
        await State.ReloadLibraryAsync();
        ResultSound = UiSound.PackageReady;
        var title = $"✓ {char.ToUpperInvariant(noun[0])}{noun[1..]} puesta.";
        Status = result.Problem is { } problem ? $"{title} {problem}"
            : (result.CreatedPackage ? $"{title} Creamos tu paquete con ella: así se ve en todos los modos." : $"{title} {how}")
            + (result.StillCover.Count > 0 ? $" En campaña, «{result.StillCover[0].DisplayTitle}» trae la suya y es la que se verá con ese mod encendido." : string.Empty);
        return true;
    }

    /// <summary>What happens to the mods of the package that are no longer in the computer.</summary>
    internal static string LeavingText(int leaving) =>
        $"{(leaving == 1 ? "Un mod de tu paquete ya no está" : $"{leaving} mods de tu paquete ya no están")} en tu PC: al rehacerlo {(leaving == 1 ? "sale" : "salen")} de él.";

    protected static string WhereIs(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return mod.Mounted ? "En tu paquete" : mod.IsActive ? "Puesto, sin paquete" : "Mod apagado";
    }
}
