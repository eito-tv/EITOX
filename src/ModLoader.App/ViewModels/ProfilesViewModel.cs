using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Library;
using ModLoader.Modpacks;

namespace ModLoader.App.ViewModels;

public sealed partial class ProfilesViewModel : PageViewModel
{
    public ProfilesViewModel(AppState state)
        : base(state) => State.LibraryReloaded += Reload;

    public override string Title => "Perfiles";
    public override string Glyph => "";

    public ObservableCollection<Profile> Profiles { get; } = [];

    [ObservableProperty]
    private Profile? _selected;

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private string _details = string.Empty;

    [ObservableProperty]
    private string _activeName = "—";

    partial void OnSelectedChanged(Profile? value) => Describe();

    public override Task OnShownAsync()
    {
        Reload();
        return Task.CompletedTask;
    }

    private void Reload()
    {
        var name = Selected?.Name;
        Profiles.Clear();
        foreach (var p in Context.Profiles.List())
        {
            Profiles.Add(p);
        }

        Selected = Profiles.FirstOrDefault(p => p.Name == name) ?? Profiles.FirstOrDefault();
        ActiveName = Context.GameServices?.Activator.ActiveProfileName ?? "—";
        Describe();
    }

    private void Describe()
    {
        if (Selected is null)
        {
            Details = "Crea un perfil a partir de los mods activados o importa un paquete .mlpack.";
            return;
        }

        var resolved = ProfileStore.Resolve(Selected, State.Mods);
        var graph = DependencyResolver.BuildGraph(State.Mods);
        var installed = State.Mods.Where(m => m.WorkshopId is not null).Select(m => m.WorkshopId!.Value).ToHashSet();
        var selection = resolved.Present.Where(m => m.WorkshopId is not null).Select(m => m.WorkshopId!.Value).ToList();
        var deps = DependencyResolver.Resolve(selection, graph, installed);
        var lines = new List<string>
        {
            $"Modo: {(Selected.Mode == LoadMode.Addons ? "Addons oficiales (addonlist.txt)" : "Ruta de carga (opcional, gameinfo.txt)")}",
            $"Mods: {Selected.Mods.Count} · presentes {resolved.Present.Count} · faltan {resolved.Missing.Count} · dañados {resolved.Invalid.Count}",
        };
        lines.AddRange(resolved.Missing.Select(m => $"  Falta: {m.Title ?? m.FileName}{(m.WorkshopId is { } id ? $" (Workshop {id})" : string.Empty)}"));
        if (deps.MissingFromSelection.Count > 0)
        {
            lines.Add($"Dependencias no incluidas: {string.Join(", ", deps.MissingFromSelection.Select(d => d.On))}");
        }

        if (deps.Cycles.Count > 0)
        {
            lines.Add("Aviso: hay dependencias circulares.");
        }

        Details = string.Join(Environment.NewLine, lines);
    }

    [RelayCommand]
    private Task CreateFromEnabled() => RunAsync("Creando perfil", () =>
    {
        var enabled = State.Mods.Where(m => m.EnabledInAddonList == true).ToList();
        if (enabled.Count == 0)
        {
            Dialogs.Info("Perfiles", "No hay mods activados para guardar en el perfil.");
            return Task.CompletedTask;
        }

        var name = Context.Profiles.UniqueName(string.IsNullOrWhiteSpace(NewName) ? "Mi perfil" : NewName);
        Context.Profiles.Save(new Profile { Name = name, Mods = [.. enabled.Select(m => ModRef.From(m))] });
        NewName = string.Empty;
        Reload();
        Selected = Profiles.FirstOrDefault(p => p.Name == name);
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task ToggleMode() => RunAsync("Cambiando modo", () =>
    {
        if (Selected is null)
        {
            return Task.CompletedTask;
        }

        if (Selected.Mode == LoadMode.Addons && !Dialogs.Confirm("Modo ruta de carga",
                "Este modo combina los mods en un único paquete y añade una línea marcada en gameinfo.txt (con respaldo y reversión).\n\n" +
                "Algunos servidores o comunidades pueden no permitirlo. Úsalo bajo tu responsabilidad y respeta sus normas.\n\n¿Activar este modo para el perfil?", danger: true))
        {
            return Task.CompletedTask;
        }

        Selected.Mode = Selected.Mode == LoadMode.Addons ? LoadMode.SearchPath : LoadMode.Addons;
        Context.Profiles.Save(Selected);
        Describe();
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task Activate() => RunAsync("Activando perfil", async () =>
    {
        if (Selected is null)
        {
            return;
        }

        var plan = ProfileActivator.Plan(Selected, State.Mods);
        if (!plan.CanApply)
        {
            Dialogs.ShowError("Perfil incompleto", Details);
            return;
        }

        var summary = Selected.Mode == LoadMode.Addons
            ? $"Se activarán {plan.ToEnable.Count} mod(s) y se desactivarán {plan.ToDisable.Count}."
            : $"Se combinarán {plan.ToEnable.Count} mod(s) en la ruta de carga.";
        if (!Dialogs.Confirm("Activar perfil", $"{summary}\nSe hace una copia de seguridad antes de cambiar nada. ¿Continuar?"))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Activator.Activate(plan));
        await State.ReloadLibraryAsync();
    });

    [RelayCommand]
    private Task Deactivate() => RunAsync("Desactivando perfil", async () =>
    {
        if (Selected is null)
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Activator.Deactivate(Selected, State.Mods));
        await State.ReloadLibraryAsync();
    });

    [RelayCommand]
    private Task Export() => RunAsync("Exportando", async () =>
    {
        if (Selected is null)
        {
            return;
        }

        var path = Dialogs.SaveFile("Paquete ModLoader (*.mlpack)|*.mlpack", Selected.Name + ".mlpack");
        if (path is null)
        {
            return;
        }

        var include = Dialogs.Confirm("Exportar", "¿Incluir los archivos VPK en el paquete? (Sí = paquete completo; No = solo la lista de mods)");
        var profile = Selected;
        await Task.Run(() => PackArchive.Export(profile, State.Mods, path, include));
        Dialogs.Info("Exportado", $"Paquete guardado en:\n{path}");
    });

    [RelayCommand]
    private Task Import() => RunAsync("Importando", async () =>
    {
        var path = Dialogs.OpenFile("Paquete ModLoader (*.mlpack)|*.mlpack");
        if (path is null)
        {
            return;
        }

        var validation = await Task.Run(() => PackArchive.Validate(path));
        if (!validation.IsValid)
        {
            Dialogs.ShowError("Paquete no válido", string.Join(Environment.NewLine, validation.Errors));
            return;
        }

        var result = await Task.Run(() => PackArchive.Import(path, Context.Profiles, Context.Paths));
        if (result.ExtractedVpks.Count > 0 && Dialogs.Confirm("Instalar mods del paquete", $"El paquete incluye {result.ExtractedVpks.Count} VPK verificados. ¿Instalarlos ahora en la carpeta addons?"))
        {
            var engine = Context.RequireGame().Engine;
            foreach (var vpk in result.ExtractedVpks)
            {
                var plan = await Task.Run(() => engine.PlanInstall(vpk, null, []));
                if (plan.CanApply)
                {
                    await Task.Run(() => engine.Install(plan, enable: false));
                }
            }
        }

        await State.ReloadLibraryAsync();
        Selected = Profiles.FirstOrDefault(p => p.Name == result.Profile.Name);
    });

    [RelayCommand]
    private Task Delete() => RunAsync("Eliminando perfil", () =>
    {
        if (Selected is null || !Dialogs.Confirm("Eliminar perfil", $"¿Eliminar el perfil '{Selected.Name}'? Los mods no se borran.", danger: true))
        {
            return Task.CompletedTask;
        }

        Context.Profiles.Delete(Selected.Name, userConfirmed: true);
        Context.GameServices?.Activator.ForgetIfActive(Selected.Name);
        Reload();
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task CreateShortcut() => RunAsync("Creando acceso directo", () =>
    {
        if (Selected is null)
        {
            return Task.CompletedTask;
        }

        var exe = Environment.ProcessPath!;
        var lnk = ShortcutService.CreateDesktopShortcut(Selected.Name, exe, $"--activate-profile \"{Selected.Name}\" --launch", exe,
            $"Activa el perfil '{Selected.Name}' y abre Left 4 Dead 2");
        Dialogs.Info("Acceso directo", $"Creado en el escritorio:\n{lnk}");
        return Task.CompletedTask;
    });
}
