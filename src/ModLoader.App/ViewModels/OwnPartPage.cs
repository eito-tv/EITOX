using System.Collections.ObjectModel;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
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
            row.Use = ReferenceEquals(row, exact) || (exact is null && row.Mod is { } mod && InGame!.InPackage.Any(m => m.Mod.Id == mod.Mod.Id)) ? Lang.T("En uso") : exact is null && shown is not (null or PartState.None) && row.Design?.InGame == shown ? Lang.T("En uso, sin los últimos cambios") : null;
        }
    }

    /// <summary>Asks about what is not saved before opening another; cancelling stays here.</summary>
    protected async Task LeavingAsync(Func<Task> go)
    {
        ArgumentNullException.ThrowIfNull(go);
        if (HasChanges)
        {
            switch (Dialogs.Choose(Lang.F($"Tu {Lang.T(noun)} tiene cambios"), Lang.T("¿La guardas antes de abrir otra?"), Lang.T("Guardar"), Lang.T("No guardar")))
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
        var inUse = row.Use is not null ? Environment.NewLine + Environment.NewLine + Lang.T("La tienes puesta: seguirá en el juego hasta que elijas otra.") : string.Empty;
        return Dialogs.Confirm(Lang.F($"Borrar «{row.Name}»"), Lang.T("Va a la papelera de EITOX, por si te arrepientes.") + inUse, danger: true, confirmText: Lang.T("Borrar"));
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
            var names = string.Join(Lang.T(" y "), plan.Replaces.Select(m => $"«{m.DisplayTitle}»").Take(2));
            if (Dialogs.Choose(Lang.F($"Ya tienes una {Lang.T(noun)}"), Lang.F($"Ahora usas la de {names}. ¿La cambias por esta?") + Environment.NewLine + Environment.NewLine
                + Lang.T("La otra no se borra: puedes volver a ella cuando quieras desde aquí.") + leaving,
                Lang.T("Sí, cambiarla"), Lang.T("Dejar la que tengo")) != true)
            {
                Status = saved.Length > 0 ? Lang.F($"{saved} Sigues con la que tenías.") : Lang.T("Cancelado: no se ha cambiado nada.");
                return false;
            }
        }
        else if (plan.Leaving > 0 && !Dialogs.Confirm(Lang.T("Tu paquete ha cambiado"), leaving.Trim(), confirmText: Lang.T("Continuar")))
        {
            Status = saved.Length > 0 ? Lang.F($"{saved} No la hemos puesto en el juego.") : Lang.T("Cancelado: no se ha cambiado nada.");
            return false;
        }

        var result = await put(MountProgressTo(Lang.F($"Poniendo tu {Lang.T(noun)}")));
        Progress = null;
        await State.ReloadLibraryAsync();
        ResultSound = UiSound.PackageReady;
        var name = Lang.T(noun);
        var title = Lang.F($"✓ {char.ToUpperInvariant(name[0]) + name[1..]} puesta.");
        Status = result.Problem is { } problem ? $"{title} {Lang.Show(problem)}"
            : (result.CreatedPackage ? Lang.F($"{title} Creamos tu paquete con ella: así se ve en todos los modos.") : $"{title} {how}")
            + (result.StillCover.Count > 0 ? Lang.F($" En campaña, «{result.StillCover[0].DisplayTitle}» trae la suya y es la que se verá con ese mod encendido.") : string.Empty);
        return true;
    }

    /// <summary>What happens to the mods of the package that are no longer in the computer.</summary>
    internal static string LeavingText(int leaving) =>
        Lang.F($"{(leaving == 1 ? Lang.T("Un mod de tu paquete ya no está") : Lang.F($"{leaving} mods de tu paquete ya no están"))} en tu PC: al rehacerlo {(leaving == 1 ? Lang.T("sale") : Lang.T("salen"))} de él.");

    protected static string WhereIs(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return mod.Mounted ? Lang.T("En tu paquete") : mod.IsActive ? Lang.T("Puesto, sin paquete") : Lang.T("Mod apagado");
    }
}
