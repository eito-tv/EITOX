using System.Text.Json;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;

namespace ModLoader.Modpacks;

/// <summary>ToEnable/ToDisable are a preview for the user; activation recomputes against addonlist.txt inside one transaction.</summary>
public sealed record ActivationPlan(ResolvedProfile Resolved, IReadOnlyList<ModRecord> ToEnable, IReadOnlyList<ModRecord> ToDisable, IReadOnlyList<ModRecord> Library)
{
    public bool CanApply => Resolved.IsComplete;
}

/// <summary>
/// Switches the game to a profile. Addons mode: exactly the profile's mods enabled in addonlist.txt.
/// SearchPath mode: the profile's mods merged and mounted in profile order.
/// </summary>
public sealed class ProfileActivator(InstallEngine engine, AppDataPaths paths, IOperationLog log)
{
    private string StateFile => Path.Combine(paths.Config, "active-profile.json");

    /// <summary>
    /// Only a hint (the real state is addonlist.txt and the package marker) that the next activation writes again, so a damaged
    /// file means "none" plus a warning in the log (#26).
    /// </summary>
    public string? ActiveProfileName
    {
        get
        {
            try
            {
                return File.Exists(StateFile) ? JsonSerializer.Deserialize<string>(File.ReadAllText(StateFile)) : null;
            }
            catch (JsonException ex)
            {
                log.Warn("profile", $"active-profile.json ilegible: se toma como ningún paquete activo ({ex.Message}).");
                return null;
            }
        }
    }

    public static ActivationPlan Plan(Profile profile, IReadOnlyList<ModRecord> library)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(library);
        var resolved = ProfileStore.Resolve(profile, library);
        var wanted = resolved.Present.Select(m => m.Id).ToHashSet();
        if (profile.Mode == LoadMode.SearchPath)
        {
            return new ActivationPlan(resolved, resolved.Present, [], library);
        }

        return new ActivationPlan(
            resolved,
            [.. resolved.Present.Where(m => m.EnabledInAddonList != true)],
            [.. library.Where(m => !wanted.Contains(m.Id) && m.EnabledInAddonList == true)],
            library);
    }

    public void Activate(ActivationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.CanApply)
        {
            throw new ModLoaderException(ErrorCode.NotFound,
                $"El perfil está incompleto: faltan {plan.Resolved.Missing.Count} mod(s) y hay {plan.Resolved.Invalid.Count} inválido(s).");
        }

        engine.EnsureGameClosed();
        if (plan.Resolved.Profile.Mode == LoadMode.SearchPath)
        {
            engine.Mount(plan.Resolved.Present);
        }
        else
        {
            if (engine.GetMountState().LinePresent)
            {
                engine.Unmount();
            }

            // One transaction, computed against addonlist.txt as it is now (an unmount may have just re-enabled mods).
            engine.ApplyExactSet(plan.Resolved.Present, plan.Library, $"Aplicar perfil «{plan.Resolved.Profile.Name}»");
        }

        AtomicFile.WriteAllText(StateFile, JsonSerializer.Serialize(plan.Resolved.Profile.Name));
        log.Info("profile", $"Perfil activado: {plan.Resolved.Profile.Name}");
    }

    public void Deactivate(Profile profile, IReadOnlyList<ModRecord> library)
    {
        ArgumentNullException.ThrowIfNull(profile);
        engine.EnsureGameClosed();
        if (profile.Mode == LoadMode.SearchPath)
        {
            engine.Unmount();
        }
        else
        {
            engine.SetEnabled(ProfileStore.Resolve(profile, library).Present, false);
        }

        if (File.Exists(StateFile))
        {
            File.Delete(StateFile);
        }

        log.Info("profile", $"Perfil desactivado: {profile.Name}");
    }

    /// <summary>Called when a profile is deleted, so the app never reports a profile that no longer exists as active.</summary>
    public void ForgetIfActive(string profileName)
    {
        if (string.Equals(ActiveProfileName, profileName, StringComparison.Ordinal) && File.Exists(StateFile))
        {
            File.Delete(StateFile);
        }
    }
}
