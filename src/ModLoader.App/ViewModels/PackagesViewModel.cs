using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Modpacks;
using ModLoader.Services;
using ModLoader.Services.Sounds;

namespace ModLoader.App.ViewModels;

/// <summary>One saved package as a card: cover, name, description, mods, size, date and state.</summary>
public sealed class PackageCardViewModel(PackagesViewModel owner, Profile profile, PackageStatus status, string? coverPath)
{
    public PackagesViewModel Owner { get; } = owner;
    public Profile Profile { get; } = profile;
    public PackageStatus Status { get; } = status;
    public string Name => Profile.Name;
    public string Description => string.IsNullOrWhiteSpace(Profile.Description) ? Lang.T("Sin descripción.") : Profile.Description!;
    public bool IsVersus => ModPackageService.IsVersusPackage(Profile);
    public bool IsActive => Status.State == PackageState.Active;

    /// <summary>Its own cover, else the first mod's preview; null shows the EITOX placeholder.</summary>
    public string? Cover { get; } = coverPath ?? status.Resolved.Present.Select(ModPhoto.Of).FirstOrDefault(p => p is not null);

    /// <summary>Small previews of the next mods, as a hint of what is inside.</summary>
    public IReadOnlyList<string> Thumbs => [.. Status.Resolved.Present.Select(ModPhoto.Of).OfType<string>().Where(p => p != Cover).Take(6)];

    public int ModCount => Profile.Mods.Count;
    public string ModsText => ModCount == 1 ? Lang.T("1 mod") : Lang.F($"{ModCount} mods");

    public string StateLabel => Status.State switch
    {
        PackageState.Active => Lang.T("En uso"),
        PackageState.Incomplete => Lang.T("Faltan mods"),
        PackageState.Empty => Lang.T("Sin mods"),
        _ => Lang.T("Guardado"),
    };

    public Tone StateTone => Status.State switch
    {
        PackageState.Active => Tone.Good,
        PackageState.Incomplete => Tone.Warn,
        PackageState.Empty => Tone.Bad,
        _ => Tone.Info,
    };

    /// <summary>Plain notes about missing or blocked mods (empty when everything is fine).</summary>
    public string Notes
    {
        get
        {
            var lines = new List<string>();
            if (Status.Resolved.Missing.Count > 0)
            {
                lines.Add(Lang.F($"Te faltan: {string.Join(", ", Status.Resolved.Missing.Take(3).Select(m => m.Title ?? m.FileName))}{(Status.Resolved.Missing.Count > 3 ? "…" : string.Empty)}. Se usará sin ellos."));
            }

            if (IsVersus && Status.Blocked.Count > 0)
            {
                lines.Add(Lang.F($"No sirven en Versus y se quedan fuera: {string.Join(", ", Status.Blocked.Take(3).Select(m => m.DisplayTitle))}{(Status.Blocked.Count > 3 ? "…" : string.Empty)}."));
            }

            return string.Join(Environment.NewLine, lines);
        }
    }

    /// <summary>Something of it cannot be used: it is said over the photo.</summary>
    public bool NeedsNote => Status.State is PackageState.Incomplete or PackageState.Empty;

    public string CampaignText => IsVersus ? string.Empty : Lang.T(", solo campaña");

    /// <summary>What the player wrote about it; null when they wrote nothing.</summary>
    public string? OwnDescription => string.IsNullOrWhiteSpace(Profile.Description) ? null : Profile.Description;

    /// <summary>The colour of its label: always the same for the same name, so each one is known by it.</summary>
    public Brush Mark => Marks[(int)(Name.Aggregate(17u, (h, c) => (h * 31) + c) % (uint)Marks.Length)];

    private static readonly Brush[] Marks = [PixelArt.Paint("#C9A2FF"), PixelArt.Paint("#FF9A4D"), PixelArt.Paint("#5FE3C8"), PixelArt.Paint("#FF77D0"), PixelArt.Paint("#FFD95A"), PixelArt.Paint("#6FB8FF"), PixelArt.Paint("#A4DD55")];
}

/// <summary>
/// «Paquetes de mods» (formerly «Perfiles»): saved combinations of mods. Activating, switching or deactivating one goes
/// through the same engine and summary as the ModLoader page; nothing is written to the game before the user accepts.
/// </summary>
public sealed partial class PackagesViewModel : PageViewModel
{
    private readonly Action _goToMods;

    public PackagesViewModel(AppState state, Action goToMods)
        : base(state)
    {
        _goToMods = goToMods;
        State.LibraryReloaded += Reload;
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.HideFlashlights))
            {
                Reload();
            }
        };
    }

    /// <summary>Without mods there is nothing to put in a package: its buttons go to «Mis mods» first.</summary>
    public bool NeedsMods => State.Mods.Count == 0;

    public string CreateLabel => NeedsMods ? Lang.T("Primero, añadir mods") : Lang.T("Crear un paquete");

    public override string Title => Lang.T("Paquetes");
    public override string Sprite => "menu/paquetes";
    public override string Glyph => "";
    public override SectionLook Look => SectionLooks.Packages;

    public ObservableCollection<PackageCardViewModel> Packages { get; } = [];

    /// <summary>The one in the game now, that goes first and bigger; null when it is none of them.</summary>
    public PackageCardViewModel? InUse => Packages.FirstOrDefault(c => c.IsActive);

    /// <summary>The ones waiting on the shelf.</summary>
    public IReadOnlyList<PackageCardViewModel> Others => [.. Packages.Where(c => c != InUse)];

    public string OthersTitle => InUse is null ? Lang.T("Tus paquetes") : Lang.T("Cambiar a otro");

    [ObservableProperty]
    private PackageCardViewModel? _selected;

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private string _summary = string.Empty;

    /// <summary>Shown when the game has a Versus package installed that is not saved as a package yet.</summary>
    [ObservableProperty]
    private string _unsavedText = string.Empty;

    [ObservableProperty]
    private string _emptyText = string.Empty;

    /// <summary>There are saved packages, whatever the search hides: the search box stays, or its text could not be cleared.</summary>
    [ObservableProperty]
    private bool _hasPackages;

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

        OnPropertyChanged(nameof(InUse));
        OnPropertyChanged(nameof(Others));
        OnPropertyChanged(nameof(OthersTitle));
        Selected = Packages.FirstOrDefault(c => c.Name == selectedName) ?? Packages.FirstOrDefault();
        var anyActive = all.Count > 0 && mounted.Count > 0 && Service is { } s && all.Any(p => s.StatusOf(p, mods, mounted).State == PackageState.Active);
        Summary = all.Count == 0 ? Lang.T("Aún no tienes paquetes") : all.Count == 1 ? Lang.T("1 paquete guardado") : Lang.F($"{all.Count} paquetes guardados");
        UnsavedText = mounted.Count > 0 && !anyActive
            ? Lang.F($"Los {mounted.Count} mods que usas ahora no están guardados. Guárdalos para volver a ellos cuando quieras.")
            : string.Empty;
        HasPackages = all.Count > 0;
        EmptyText = Packages.Count > 0 ? string.Empty
            : all.Count > 0 ? Lang.T("Ningún paquete se llama así.")
            : NeedsMods ? Lang.T("Un paquete junta tus mods favoritos para ponerlos y quitarlos con un clic. Todavía no tienes mods.")
            : Lang.T("Junta tus mods favoritos en un paquete, ponle nombre y portada, y cámbialo con un clic.");
        OnPropertyChanged(nameof(NeedsMods));
        OnPropertyChanged(nameof(CreateLabel));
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
        if (NeedsMods)
        {
            _goToMods();
            return Task.CompletedTask;
        }

        var name = Dialogs.Prompt(Lang.T("Nuevo paquete"), Lang.T("¿Cómo se llama? Después eliges los mods."), Lang.T("Por ejemplo: Competitivo, Casual, Halloween…"));
        if (name is null)
        {
            return Task.CompletedTask;
        }

        if (Context.Profiles.Exists(name))
        {
            Dialogs.Info(Lang.T("Ese nombre ya existe"), Lang.F($"Ya tienes un paquete «{name}». Elige otro nombre."));
            return Task.CompletedTask;
        }

        var profile = new Profile { Name = name.Trim(), Mode = LoadMode.SearchPath };
        if (Dialogs.EditPackage(new PackageEditorViewModel(profile, State.Mods, null)) is not { } edited)
        {
            Status = Lang.T("Cancelado: no se ha creado el paquete.");
            return Task.CompletedTask;
        }

        profile.Description = edited.Description;
        profile.Mods.AddRange(edited.Mods);
        Context.Profiles.Create(profile);
        Reload();
        Selected = Packages.FirstOrDefault(c => c.Name == profile.Name);
        Status = Lang.F($"✓ Paquete «{profile.Name}» creado. Pulsa «Usar» para llevarlo al juego.");
        return Task.CompletedTask;
    });

    /// <summary>Saves the Versus package installed in the game as a package (never overwrites another one).</summary>
    [RelayCommand]
    private Task SaveInstalled() => RunAsync("Guardando el paquete", () =>
    {
        var service = Context.RequireGame().Packages;
        var mounted = service.MountedIds();
        var mods = mounted.Select(id => State.Mods.FirstOrDefault(m => m.Id == id)).OfType<ModRecord>().Where(m => !EitoxAddons.IsCompanion(m.Id)).ToList();
        if (mods.Count == 0)
        {
            Status = Lang.T("Ahora no tienes mods puestos.");
            return Task.CompletedTask;
        }

        var (package, created) = service.RecordGenerated(mods, State.Mods);
        Reload();
        Selected = Packages.FirstOrDefault(c => c.Name == package.Name);
        Status = created ? Lang.F($"✓ Guardado como «{package.Name}». Puedes cambiarle el nombre y la portada.") : Lang.F($"Ya estaba guardado como «{package.Name}».");
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task Toggle(PackageCardViewModel card) => card is null ? Task.CompletedTask : card.IsActive ? DeactivateAsync(card) : ActivateAsync(card);

    private Task ActivateAsync(PackageCardViewModel card) => RunAsync($"Poniendo «{card.Name}»", async () =>
    {
        var gs = Context.RequireGame();
        if (!card.IsVersus)
        {
            var legacy = ProfileActivator.Plan(card.Profile, State.Mods);
            if (!legacy.CanApply)
            {
                Dialogs.ShowError(Lang.T("Faltan mods"), card.Notes);
                return;
            }

            if (!Dialogs.Confirm(Lang.F($"Usar «{card.Name}»"), Lang.F($"Se ponen {legacy.ToEnable.Count} mods y se quitan {legacy.ToDisable.Count}. Antes se guarda una copia."), confirmText: Lang.T("Usar")))
            {
                return;
            }

            await Task.Run(() => gs.Activator.Activate(legacy));
            await State.ReloadLibraryAsync();
            ResultSound = UiSound.PackageReady;
            Status = Lang.F($"✓ «{card.Name}» ya está en el juego.");
            return;
        }

        var library = State.Mods;
        var mounted = gs.Packages.MountedIds();
        var plan = await Task.Run(() => gs.Packages.PlanActivation(card.Profile, library));
        if (plan.Included.Count == 0)
        {
            Dialogs.Info(Lang.T("No hay mods que poner"), Lang.F($"Ningún mod de «{card.Name}» se puede usar ahora.{Environment.NewLine}{Environment.NewLine}{card.Notes}"));
            return;
        }

        if (!Dialogs.ConfirmPackage(PackageGuide.Summarize(plan, mounted)))
        {
            Status = Lang.T("Cancelado: no se ha cambiado nada.");
            return;
        }

        var progress = MountProgressTo(Lang.F($"Poniendo «{card.Name}»"));
        var result = await Task.Run(() => gs.Packages.Activate(card.Profile, plan, progress));
        await State.ReloadLibraryAsync();
        ResultSound = UiSound.PackageReady;
        Status = Lang.F($"✓ «{card.Name}» ya está en el juego, con {LibraryViewModel.Count(result.Mounted.Count, Lang.T("mod"), Lang.T("mods"))}") + (result.Excluded.Count > 0 ? Lang.F($" ({result.Excluded.Count} se quedaron fuera)") : string.Empty) + Lang.T(". Se ve al abrir el juego.");
    });

    private Task DeactivateAsync(PackageCardViewModel card) => RunAsync($"Quitando «{card.Name}»", async () =>
    {
        var gs = Context.RequireGame();
        if (!Dialogs.Confirm(Lang.F($"Quitar «{card.Name}» del juego"), Lang.T("El paquete sigue guardado aquí para cuando lo quieras."), confirmText: Lang.T("Quitar")))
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
        ResultSound = UiSound.Unload;
        Status = Lang.F($"✓ «{card.Name}» ya no está en el juego.");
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
        Status = Lang.F($"✓ «{profile.Name}» guardado.");
        if (card.IsActive && card.IsVersus && Dialogs.Confirm(Lang.T("Aplicar los cambios"), Lang.F($"Estás usando «{profile.Name}». ¿Llevar los cambios al juego ahora?"), confirmText: Lang.T("Sí, ahora"))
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

        var name = Dialogs.Prompt(Lang.T("Cambiar nombre"), Lang.F($"Nuevo nombre para «{card.Name}»."), card.Name);
        if (name is null || name == card.Name)
        {
            return Task.CompletedTask;
        }

        Context.Profiles.Rename(card.Name, name);
        Service?.Renamed(card.Name, name);
        Context.GameServices?.Activator.ForgetIfActive(card.Name);
        Reload();
        Selected = Packages.FirstOrDefault(c => c.Name == name);
        Status = Lang.F($"✓ Ahora se llama «{name}». Si tenía acceso directo, créalo otra vez.");
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task ChangeCover(PackageCardViewModel card) => RunAsync("Cambiando portada", () =>
    {
        if (card is null || Dialogs.OpenFile(Lang.T("Imágenes (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg")) is not { } file)
        {
            return Task.CompletedTask;
        }

        Context.Profiles.SetCover(card.Profile, file);
        Reload();
        Status = Lang.F($"✓ Portada de «{card.Name}» cambiada.");
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task Export(PackageCardViewModel card) => RunAsync("Preparando el archivo", async () =>
    {
        if (card is null)
        {
            return;
        }

        var include = Dialogs.Choose(Lang.T("Compartir paquete"),
            Lang.T("Con los mods: pesa más, pero funciona tal cual.\nSolo la lista: pesa poco, y quien lo reciba baja los mods de Steam."),
            Lang.T("Con los mods"), Lang.T("Solo la lista"));
        if (include is null)
        {
            return;
        }

        var path = Dialogs.SaveFile(Lang.F($"Paquete de EITOX (*{PackArchive.Extension})|*{PackArchive.Extension}"), card.Name + PackArchive.Extension);
        if (path is null)
        {
            return;
        }

        var profile = card.Profile;
        var cover = Context.Profiles.CoverPath(profile);
        await Task.Run(() => PackArchive.Export(profile, State.Mods, path, include.Value, cover));
        Status = Lang.F($"✓ Guardado en {path}");
    });

    [RelayCommand]
    private Task Import() => RunAsync("Abriendo el paquete", async () =>
    {
        var path = Dialogs.OpenFile(Lang.F($"Paquete de EITOX (*{PackArchive.Extension})|*{PackArchive.Extension}"));
        if (path is null)
        {
            return;
        }

        var validation = await Task.Run(() => PackArchive.Validate(path));
        if (!validation.IsValid)
        {
            Dialogs.ShowError(Lang.T("No se puede abrir"), string.Join(Environment.NewLine, validation.Errors.Select(Lang.Show)));
            return;
        }

        var result = await Task.Run(() => PackArchive.Import(path, Context.Profiles, Context.Paths));
        if (result.ExtractedVpks.Count > 0 && Dialogs.Confirm(Lang.T("Trae sus propios mods"), Lang.F($"Son {result.ExtractedVpks.Count}. ¿Añadirlos a los tuyos? Los que ya tengas no cambian."), confirmText: Lang.T("Añadir")))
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
        Status = Lang.F($"✓ Añadido como «{result.Profile.Name}».");
    });

    [RelayCommand]
    private Task Delete(PackageCardViewModel card) => RunAsync("Borrando el paquete", () =>
    {
        if (card is null)
        {
            return Task.CompletedTask;
        }

        var extra = card.IsActive ? Lang.T("\n\nLo estás usando: sus mods siguen en el juego hasta que los quites en «Mis mods».") : string.Empty;
        if (!Dialogs.Confirm(Lang.T("Borrar paquete"), Lang.F($"¿Borrar «{card.Name}»? Tus mods no se borran, solo este paquete.{extra}"), danger: true, confirmText: Lang.T("Borrar")))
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
        Status = Lang.F($"«{card.Name}» borrado.");
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task CreateShortcut(PackageCardViewModel card) => RunAsync("Creando acceso directo", () =>
    {
        if (card is null)
        {
            return Task.CompletedTask;
        }

        var exe = Environment.ProcessPath!;
        var lnk = ShortcutService.CreateDesktopShortcut(card.Name, exe, ProfileStore.ShortcutArguments(card.Name), exe,
            Lang.F($"Pone el paquete «{card.Name}» y abre Left 4 Dead 2"));
        Status = Lang.F($"✓ Acceso directo creado en el escritorio: {Path.GetFileName(lnk)}");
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
        if (!Dialogs.Confirm(Lang.T("¿Dónde lo quieres usar?"), toVersus
                ? Lang.T("Servirá en Versus y en campaña. Es lo recomendado.")
                : Lang.T("Servirá solo en campaña: los servidores de Versus suelen ignorar los mods puestos así."), confirmText: Lang.T("Cambiar")))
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
