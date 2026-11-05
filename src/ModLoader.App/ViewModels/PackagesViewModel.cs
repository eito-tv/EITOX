using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Library;
using ModLoader.Modpacks;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>One saved package as a card: cover, name, description, mods, size, date and state.</summary>
public sealed class PackageCardViewModel(PackagesViewModel owner, Profile profile, PackageStatus status, string? coverPath)
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    public PackagesViewModel Owner { get; } = owner;
    public Profile Profile { get; } = profile;
    public PackageStatus Status { get; } = status;
    public string Name => Profile.Name;
    public string Description => string.IsNullOrWhiteSpace(Profile.Description) ? "Sin descripción." : Profile.Description!;
    public bool IsVersus => ModPackageService.IsVersusPackage(Profile);
    public bool IsActive => Status.State == PackageState.Active;

    /// <summary>Its own cover, else the first mod's preview; null shows the EITOX placeholder.</summary>
    public string? Cover { get; } = coverPath ?? status.Resolved.Present.Select(m => m.PreviewPath).FirstOrDefault(p => p is not null);

    /// <summary>Small previews of the next mods, as a hint of what is inside.</summary>
    public IReadOnlyList<string> Thumbs => [.. Status.Resolved.Present.Select(m => m.PreviewPath).OfType<string>().Where(p => p != Cover).Take(4)];

    public int ModCount => Profile.Mods.Count;
    public string ModsText => ModCount == 1 ? "1 mod" : $"{ModCount} mods";
    public string SizeText => ModItemViewModel.FormatSize(Status.SizeBytes);

    public string DateText => Profile.UpdatedAt is { } u
        ? $"Editado {u.ToString("d MMM yyyy", Es)}"
        : $"Creado {Profile.CreatedAt.ToString("d MMM yyyy", Es)}";

    public string StateLabel => Status.State switch
    {
        PackageState.Active => "Activo",
        PackageState.Incomplete => "Incompleto",
        PackageState.Empty => "Sin mods utilizables",
        _ => "Inactivo",
    };

    public Tone StateTone => Status.State switch
    {
        PackageState.Active => Tone.Good,
        PackageState.Incomplete => Tone.Warn,
        PackageState.Empty => Tone.Bad,
        _ => Tone.Info,
    };

    public string ModeLabel => IsVersus ? "Paquete Versus" : "Clásico (addons)";

    /// <summary>Plain notes about missing or blocked mods (empty when everything is fine).</summary>
    public string Notes
    {
        get
        {
            var lines = new List<string>();
            if (Status.Resolved.Missing.Count > 0)
            {
                lines.Add($"Faltan {Status.Resolved.Missing.Count} mod(s) en tu biblioteca: {string.Join(", ", Status.Resolved.Missing.Take(3).Select(m => m.Title ?? m.FileName))}{(Status.Resolved.Missing.Count > 3 ? "…" : string.Empty)}. Se activará sin ellos.");
            }

            if (IsVersus && Status.Blocked.Count > 0)
            {
                lines.Add($"{Status.Blocked.Count} mod(s) no pueden ir en el paquete Versus y se dejarán fuera: {string.Join(", ", Status.Blocked.Take(3).Select(m => m.DisplayTitle))}{(Status.Blocked.Count > 3 ? "…" : string.Empty)}.");
            }

            return string.Join(Environment.NewLine, lines);
        }
    }

    public string PrimaryLabel => IsActive ? "Desactivar" : "Activar";
    public string PrimaryGlyph => IsActive ? "" : "";
}

/// <summary>
/// «Paquetes de mods» (formerly «Perfiles»): saved combinations of mods. Activating, switching or deactivating one goes
/// through the same engine and summary as the ModLoader page; nothing is written to the game before the user accepts.
/// </summary>
public sealed partial class PackagesViewModel : PageViewModel
{
    public PackagesViewModel(AppState state)
        : base(state) => State.LibraryReloaded += Reload;

    public override string Title => "Paquetes de mods";
    public override string Glyph => "";

    public ObservableCollection<PackageCardViewModel> Packages { get; } = [];

    [ObservableProperty]
    private PackageCardViewModel? _selected;

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private string _activeName = "ninguno";

    [ObservableProperty]
    private string _summary = string.Empty;

    /// <summary>Shown when the game has a Versus package installed that is not saved as a package yet.</summary>
    [ObservableProperty]
    private string _unsavedText = string.Empty;

    [ObservableProperty]
    private string _emptyText = string.Empty;

    partial void OnQueryChanged(string value) => Reload();

    public override Task OnShownAsync()
    {
        Reload();
        return Task.CompletedTask;
    }

    private ModPackageService? Service => Context.GameServices?.Packages;

    private void Reload()
    {
        var selectedName = Selected?.Name;
        var mods = State.Mods;
        var mounted = SafeMounted();
        var all = Context.Profiles.List();
        var cards = all
            .Where(p => Query.Length == 0 || p.Name.Contains(Query, StringComparison.CurrentCultureIgnoreCase)
                        || (p.Description?.Contains(Query, StringComparison.CurrentCultureIgnoreCase) ?? false))
            .Select(p => new PackageCardViewModel(this, p,
                Service?.StatusOf(p, mods, mounted) ?? new PackageStatus(PackageState.Inactive, ProfileStore.Resolve(p, mods), [], 0),
                Context.Profiles.CoverPath(p)))
            .OrderByDescending(c => c.IsActive)
            .ThenByDescending(c => c.Profile.UpdatedAt ?? c.Profile.CreatedAt)
            .ToList();

        Packages.Clear();
        foreach (var c in cards)
        {
            Packages.Add(c);
        }

        Selected = Packages.FirstOrDefault(c => c.Name == selectedName) ?? Packages.FirstOrDefault();
        var anyActive = all.Count > 0 && mounted.Count > 0 && Service is { } s && all.Any(p => s.StatusOf(p, mods, mounted).State == PackageState.Active);
        ActiveName = Packages.FirstOrDefault(c => c.IsActive)?.Name ?? (mounted.Count > 0 ? (anyActive ? "oculto por la búsqueda" : "paquete sin guardar") : "ninguno");
        Summary = all.Count == 0 ? "Aún no tienes paquetes" : all.Count == 1 ? "1 paquete guardado" : $"{all.Count} paquetes guardados";
        UnsavedText = mounted.Count > 0 && !anyActive
            ? $"Tu juego tiene un paquete Versus instalado con {mounted.Count} mod(s) que no está guardado aquí. Guárdalo para poder volver a él cuando cambies de paquete."
            : string.Empty;
        EmptyText = Packages.Count > 0 ? string.Empty
            : all.Count > 0 ? "Ningún paquete coincide con la búsqueda."
            : "Crea tu primer paquete: elige mods, ponle nombre y portada, y actívalo cuando quieras. Cada paquete que crees en el ModLoader también se guarda aquí.";
    }

    private IReadOnlyList<string> SafeMounted()
    {
        try
        {
            return Service?.MountedIds() ?? [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Core.ModLoaderException)
        {
            return [];
        }
    }

    [RelayCommand]
    private Task Create() => RunAsync("Creando paquete", () =>
    {
        var name = Dialogs.Prompt("Nuevo paquete de mods", "¿Cómo quieres llamarlo? Después eliges sus mods.", "Por ejemplo: Competitivo, Casual, Halloween…");
        if (name is null)
        {
            return Task.CompletedTask;
        }

        if (Context.Profiles.Exists(name))
        {
            Dialogs.Info("Ese nombre ya existe", $"Ya tienes un paquete llamado «{name}». Para no sobrescribirlo, elige otro nombre.");
            return Task.CompletedTask;
        }

        var profile = new Profile { Name = name.Trim(), Mode = LoadMode.SearchPath };
        if (Dialogs.EditPackage(new PackageEditorViewModel(profile, State.Mods, null)) is not { } edited)
        {
            Status = "Cancelado: no se ha creado el paquete.";
            return Task.CompletedTask;
        }

        profile.Description = edited.Description;
        profile.Mods.AddRange(edited.Mods);
        Context.Profiles.Create(profile);
        Reload();
        Selected = Packages.FirstOrDefault(c => c.Name == profile.Name);
        Status = $"✓ Paquete «{profile.Name}» creado con {profile.Mods.Count} mod(s). Pulsa «Activar» para usarlo.";
        return Task.CompletedTask;
    });

    /// <summary>Saves the Versus package installed in the game as a package (never overwrites another one).</summary>
    [RelayCommand]
    private Task SaveInstalled() => RunAsync("Guardando el paquete instalado", () =>
    {
        var service = Context.RequireGame().Packages;
        var mounted = service.MountedIds();
        var mods = mounted.Select(id => State.Mods.FirstOrDefault(m => m.Id == id)).OfType<ModRecord>().ToList();
        if (mods.Count == 0)
        {
            Status = "No hay ningún paquete Versus instalado en el juego.";
            return Task.CompletedTask;
        }

        var (package, created) = service.RecordGenerated(mods, State.Mods);
        Reload();
        Selected = Packages.FirstOrDefault(c => c.Name == package.Name);
        Status = created ? $"✓ Guardado como «{package.Name}». Puedes cambiarle el nombre y la portada." : $"Ya estaba guardado como «{package.Name}».";
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task Toggle(PackageCardViewModel card) => card is null ? Task.CompletedTask : card.IsActive ? DeactivateAsync(card) : ActivateAsync(card);

    private Task ActivateAsync(PackageCardViewModel card) => RunAsync($"Activando «{card.Name}»", async () =>
    {
        var gs = Context.RequireGame();
        if (!card.IsVersus)
        {
            var legacy = ProfileActivator.Plan(card.Profile, State.Mods);
            if (!legacy.CanApply)
            {
                Dialogs.ShowError("Paquete incompleto", card.Notes);
                return;
            }

            if (!Dialogs.Confirm($"Activar «{card.Name}»", $"Se activarán {legacy.ToEnable.Count} mod(s) y se desactivarán {legacy.ToDisable.Count} en addonlist.txt. Antes se guarda una copia.", confirmText: "Activar"))
            {
                return;
            }

            await Task.Run(() => gs.Activator.Activate(legacy));
            await State.ReloadLibraryAsync();
            Status = $"✓ «{card.Name}» activado.";
            return;
        }

        var library = State.Mods;
        var mounted = gs.Packages.MountedIds();
        var plan = await Task.Run(() => gs.Packages.PlanActivation(card.Profile, library));
        if (plan.Included.Count == 0)
        {
            Dialogs.Info("No hay mods que activar", $"Ninguno de los mods de «{card.Name}» se puede instalar en el paquete Versus ahora mismo.{Environment.NewLine}{Environment.NewLine}{card.Notes}");
            return;
        }

        if (!Dialogs.ConfirmPackage(PackageGuide.Summarize(plan, mounted)))
        {
            Status = "Cancelado: no se ha cambiado nada.";
            return;
        }

        var result = await Task.Run(() => gs.Packages.Activate(card.Profile, plan));
        await State.ReloadLibraryAsync();
        Status = $"✓ «{card.Name}» activado con {result.Mounted.Count} mod(s)" + (result.Excluded.Count > 0 ? $" · {result.Excluded.Count} no incluido(s)" : string.Empty) + ". Reinicia el juego para verlo.";
    });

    private Task DeactivateAsync(PackageCardViewModel card) => RunAsync($"Desactivando «{card.Name}»", async () =>
    {
        var gs = Context.RequireGame();
        if (!Dialogs.Confirm($"Desactivar «{card.Name}»", "Se quitará el paquete del juego y tus mods volverán a cargarse como antes. El paquete sigue guardado aquí para activarlo cuando quieras.", confirmText: "Desactivar"))
        {
            return;
        }

        if (card.IsVersus)
        {
            var plan = await Task.Run(() => gs.Packages.PlanDeactivation(State.Mods));
            await Task.Run(() => gs.Packages.Deactivate(plan));
        }
        else
        {
            await Task.Run(() => gs.Activator.Deactivate(card.Profile, State.Mods));
        }

        await State.ReloadLibraryAsync();
        Status = $"✓ «{card.Name}» desactivado. El juego vuelve a como estaba.";
    });

    [RelayCommand]
    private Task Edit(PackageCardViewModel card) => RunAsync("Editando paquete", async () =>
    {
        if (card is null)
        {
            return;
        }

        var profile = card.Profile;
        if (Dialogs.EditPackage(new PackageEditorViewModel(profile, State.Mods, card.Cover)) is not { } edited)
        {
            return;
        }

        profile.Description = edited.Description;
        profile.Mods.Clear();
        profile.Mods.AddRange(edited.Mods);
        profile.UpdatedAt = DateTimeOffset.Now;
        Context.Profiles.Save(profile);
        Reload();
        Status = $"✓ «{profile.Name}» guardado con {profile.Mods.Count} mod(s).";
        if (card.IsActive && card.IsVersus && Dialogs.Confirm("Aplicar los cambios", $"«{profile.Name}» está activo. ¿Quieres aplicar los cambios al juego ahora?", confirmText: "Aplicar ahora")
            && Packages.FirstOrDefault(c => c.Name == profile.Name) is { } fresh)
        {
            await ActivateAsync(fresh);
        }
    });

    [RelayCommand]
    private Task Rename(PackageCardViewModel card) => RunAsync("Cambiando nombre", () =>
    {
        if (card is null)
        {
            return Task.CompletedTask;
        }

        var name = Dialogs.Prompt("Cambiar nombre", $"Nuevo nombre para «{card.Name}».", card.Name);
        if (name is null || name == card.Name)
        {
            return Task.CompletedTask;
        }

        Context.Profiles.Rename(card.Name, name);
        Service?.Renamed(card.Name, name);
        Context.GameServices?.Activator.ForgetIfActive(card.Name);
        Reload();
        Selected = Packages.FirstOrDefault(c => c.Name == name);
        Status = $"✓ Ahora se llama «{name}». Si tenías un acceso directo, vuelve a crearlo.";
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task ChangeCover(PackageCardViewModel card) => RunAsync("Cambiando portada", () =>
    {
        if (card is null || Dialogs.OpenFile("Imágenes (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg") is not { } file)
        {
            return Task.CompletedTask;
        }

        Context.Profiles.SetCover(card.Profile, file);
        Reload();
        Status = $"✓ Portada de «{card.Name}» actualizada.";
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task Export(PackageCardViewModel card) => RunAsync("Exportando", async () =>
    {
        if (card is null)
        {
            return;
        }

        var include = Dialogs.Choose("Exportar paquete",
            "¿Qué quieres guardar en el archivo?\n\nCompleto: incluye los VPK (más grande, no necesita el Workshop).\nSolo la lista: nombres, orden y portada.",
            "Completo", "Solo la lista");
        if (include is null)
        {
            return;
        }

        var path = Dialogs.SaveFile($"Paquete de EITOX (*{PackArchive.Extension})|*{PackArchive.Extension}", card.Name + PackArchive.Extension);
        if (path is null)
        {
            return;
        }

        var profile = card.Profile;
        var cover = Context.Profiles.CoverPath(profile);
        await Task.Run(() => PackArchive.Export(profile, State.Mods, path, include.Value, cover));
        Status = $"✓ Exportado: {path}";
    });

    [RelayCommand]
    private Task Import() => RunAsync("Importando", async () =>
    {
        var path = Dialogs.OpenFile($"Paquete de EITOX (*{PackArchive.Extension})|*{PackArchive.Extension}");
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
        if (result.ExtractedVpks.Count > 0 && Dialogs.Confirm("Instalar mods del paquete", $"El paquete incluye {result.ExtractedVpks.Count} VPK verificados. ¿Copiarlos a tu carpeta addons? (Los que ya tengas no se sobrescriben.)", confirmText: "Copiar"))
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
        Selected = Packages.FirstOrDefault(c => c.Name == result.Profile.Name);
        Status = $"✓ Importado como «{result.Profile.Name}».";
    });

    [RelayCommand]
    private Task Delete(PackageCardViewModel card) => RunAsync("Eliminando paquete", () =>
    {
        if (card is null)
        {
            return Task.CompletedTask;
        }

        var extra = card.IsActive ? "\n\nEstá activo: el juego no cambia. Sus mods siguen instalados hasta que actives otro paquete o los quites en el ModLoader." : string.Empty;
        if (!Dialogs.Confirm("Eliminar paquete", $"¿Eliminar «{card.Name}»? Tus mods no se borran; solo desaparece este paquete guardado.{extra}", danger: true, confirmText: "Eliminar"))
        {
            return Task.CompletedTask;
        }

        Context.Profiles.Delete(card.Name, userConfirmed: true);
        Context.GameServices?.Activator.ForgetIfActive(card.Name);
        if (card.IsActive)
        {
            Service?.ClearActive();
        }

        Reload();
        Status = $"«{card.Name}» eliminado.";
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task CreateShortcut(PackageCardViewModel card) => RunAsync("Creando acceso directo", () =>
    {
        if (card is null)
        {
            return Task.CompletedTask;
        }

        if (!ProfileStore.IsValidName(card.Name))
        {
            throw new Core.ModLoaderException(Core.ErrorCode.InvalidFormat, $"«{card.Name}» no sirve para un acceso directo: renombra el paquete sin comillas ni \\ al final.");
        }

        var exe = Environment.ProcessPath!;
        var lnk = ShortcutService.CreateDesktopShortcut(card.Name, exe, $"--activate-package \"{card.Name}\" --launch", exe,
            $"Activa el paquete «{card.Name}» y abre Left 4 Dead 2");
        Status = $"✓ Acceso directo creado en el escritorio: {Path.GetFileName(lnk)}";
        return Task.CompletedTask;
    });

    /// <summary>Kept from «Perfiles»: switch a package between the Versus package and the official addons system.</summary>
    [RelayCommand]
    private Task ToggleMode(PackageCardViewModel card) => RunAsync("Cambiando modo", () =>
    {
        if (card is null)
        {
            return Task.CompletedTask;
        }

        var profile = card.Profile;
        var toVersus = profile.Mode == LoadMode.Addons;
        if (!Dialogs.Confirm("Modo de carga", toVersus
                ? "Se usará como paquete Versus: al activarlo, sus mods se combinan en pak01_dir.vpk (con copia de seguridad)."
                : "Se usará en modo clásico: al activarlo solo se encienden sus mods en addonlist.txt. En Versus, los servidores pueden no cargar esos addons.", confirmText: "Cambiar"))
        {
            return Task.CompletedTask;
        }

        profile.Mode = toVersus ? LoadMode.SearchPath : LoadMode.Addons;
        profile.UpdatedAt = DateTimeOffset.Now;
        Context.Profiles.Save(profile);
        Reload();
        return Task.CompletedTask;
    });
}
