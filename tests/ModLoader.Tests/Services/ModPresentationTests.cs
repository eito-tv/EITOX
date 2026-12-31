using ModLoader.Library;
using ModLoader.Services;
using ModLoader.Vpk;

namespace ModLoader.Tests.Services;

public class ModPresentationTests
{
    private static ModRecord Mod(VersusAssessment? versus, bool valid = true, AddonContent content = AddonContent.None) => new()
    {
        Id = "m",
        FileName = "m.vpk",
        FullPath = "m.vpk",
        Source = ModSource.Local,
        SizeBytes = 1,
        ModifiedUtc = DateTime.UtcNow,
        IsValid = valid,
        Versus = versus,
        Info = new AddonInfo("M", null, null, null, null, [], content, null),
    };

    private static VersusAssessment Verdict(VersusVerdict v, params VersusFinding[] findings) => new(v, findings);

    public static TheoryData<VersusVerdict?, bool, bool, CompatStatus> Cases => new()
    {
        { VersusVerdict.Compatible, true, false, CompatStatus.Compatible },
        { VersusVerdict.Compatible, true, true, CompatStatus.CompatibleWithWarnings },
        { VersusVerdict.Unknown, true, false, CompatStatus.Unknown },
        { VersusVerdict.CampaignOnly, true, false, CompatStatus.CampaignOnly },
        { VersusVerdict.Incompatible, true, false, CompatStatus.Incompatible },
        { VersusVerdict.Compatible, false, false, CompatStatus.Damaged },
        { null, true, false, CompatStatus.NotAnalyzed },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void StatusFollowsTheClassifierAndSelectabilityMatchesTheEngine(VersusVerdict? verdict, bool valid, bool conflict, CompatStatus expected)
    {
        var mod = Mod(verdict is { } v ? Verdict(v) : null, valid);

        var status = ModPresentation.Status(mod, conflict);

        Assert.Equal(expected, status);
        Assert.Equal(mod.VersusCompatible, ModPresentation.IsSelectable(status));
    }

    [Fact]
    public void WhatAModChangesIsSaidInKindsWithTheBiggestFirst()
    {
        Assert.Equal([ModGroup.Weapons, ModGroup.Sounds], ModPresentation.GroupsOf(["models/v_models/a.mdl", "models/v_models/b.mdl", "sound/weapons/a.wav", "addoninfo.txt"]).Take(2));
        Assert.Empty(ModPresentation.GroupsOf(["addoninfo.txt", "readme.md"]));
    }

    [Fact]
    public void MapsAreLockedOutOfThePackageEvenWithAVersusMode()
    {
        var mod = Mod(Verdict(VersusVerdict.Compatible,
            new VersusFinding(VersusTag.Map, "Mapa nuevo con modo Versus.", "missions/x.txt"),
            new VersusFinding(VersusTag.Warning, "Es un mapa: para jugarlo, el servidor y todos los jugadores deben tenerlo instalado.", "missions/x.txt")));

        var status = ModPresentation.Status(mod, hasConflict: false);

        Assert.True(mod.IsMap);
        Assert.False(mod.VersusCompatible);
        Assert.False(ModPresentation.IsSelectable(status));
        Assert.Contains("mapa", ModPresentation.LockReason(mod), StringComparison.Ordinal);
    }

    [Fact]
    public void ABspInsideMapsIsAMapEvenWhenTheAnalysisCouldNotTell()
    {
        var mod = Mod(Verdict(VersusVerdict.Unknown), content: AddonContent.Map);

        Assert.True(mod.IsMap);
        Assert.False(mod.VersusCompatible);
        Assert.Equal(CompatStatus.CampaignOnly, ModPresentation.Status(mod, hasConflict: false));
    }

    [Fact]
    public void BlockedModsExplainTheConcreteReasonFromTheirFiles()
    {
        var reason = "Su script controla los bots (director_no_survivor_bots): es una función de campaña.";
        var mod = Mod(Verdict(VersusVerdict.CampaignOnly,
            new VersusFinding(VersusTag.VScript, "Trae 1 VScript: se ejecutan solo en el equipo que aloja la partida.", "scripts/vscripts/a.nut"),
            new VersusFinding(VersusTag.CampaignOnly, reason, "scripts/vscripts/a.nut")));

        var status = ModPresentation.Status(mod, false);
        var points = ModPresentation.Points(mod, null);

        Assert.Equal("Solo campaña", ModPresentation.Label(status));
        Assert.Contains(reason, ModPresentation.Explanation(mod, status, null), StringComparison.Ordinal);
        Assert.Contains(points, p => p.Text == reason && p.File == "scripts/vscripts/a.nut" && p.Tone == Tone.Campaign);
        Assert.Contains(ModPresentation.Problems(mod, null), p => p.Text == reason);
    }

    [Fact]
    public void ConflictsAreNamedAndCompatibleModsStateWhatWasChecked()
    {
        var mod = Mod(Verdict(VersusVerdict.Compatible, new VersusFinding(VersusTag.Compatible, "Solo contenido del jugador (modelos).")));

        var points = ModPresentation.Points(mod, "Zoey Gothic");
        var explanation = ModPresentation.Explanation(mod, ModPresentation.Status(mod, true), "Zoey Gothic");

        Assert.Contains("Zoey Gothic", explanation, StringComparison.Ordinal);
        Assert.Contains(points, p => p.Tone == Tone.Warn && p.Text.Contains("Zoey Gothic", StringComparison.Ordinal));
        Assert.Contains(points, p => p.Tone == Tone.Good && p.Text.StartsWith("Comprobado en sus archivos", StringComparison.Ordinal));
    }

    [Fact]
    public void IncompatibleModsNeverClaimTheyWereCheckedClean()
    {
        var mod = Mod(Verdict(VersusVerdict.Incompatible, new VersusFinding(VersusTag.Gameplay, "Cambia el daño del arma.", "scripts/weapon_rifle.txt")));

        var points = ModPresentation.Points(mod, null);

        Assert.DoesNotContain(points, p => p.Tone == Tone.Good);
        Assert.Contains("Cambia el daño del arma.", ModPresentation.Explanation(mod, CompatStatus.Incompatible, null), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AddonContent.Weapon | AddonContent.Model | AddonContent.Material, "Cambia modelos y texturas de armas.")]
    [InlineData(AddonContent.Sound, "Cambia sonidos.")]
    [InlineData(AddonContent.Survivor | AddonContent.Model | AddonContent.Material | AddonContent.Sound, "Cambia modelos, texturas y sonidos de supervivientes.")]
    [InlineData(AddonContent.Map | AddonContent.Campaign, "Añade una campaña o mapas propios.")]
    [InlineData(AddonContent.None, "No sabemos qué cambia.")]
    public void WhatItDoesDescribesTheFoldersInsideTheVpk(AddonContent content, string expected) =>
        Assert.Equal(expected, ModPresentation.WhatItDoes(content));

    [Theory]
    [InlineData(ModCategory.Visual, AddonContent.Model | AddonContent.Material, ModGroup.Models)]
    [InlineData(ModCategory.Visual, AddonContent.Particle | AddonContent.Material, ModGroup.Effects)]
    [InlineData(ModCategory.Visual, AddonContent.Material, ModGroup.Textures)]
    [InlineData(ModCategory.Campaign, AddonContent.Map, ModGroup.Maps)]
    [InlineData(ModCategory.Survivor, AddonContent.Model, ModGroup.Characters)]
    [InlineData(ModCategory.Other, AddonContent.None, ModGroup.Other)]
    public void EveryModFallsInExactlyOneLibraryCategory(ModCategory category, AddonContent content, ModGroup expected) =>
        Assert.Equal(expected, ModPresentation.Group(category, content));

    private static ModRecord Named(string id, VersusAssessment? versus, bool mounted = false, bool? enabled = null, ModSource source = ModSource.Workshop) =>
        Mod(versus) with { Id = id, Mounted = mounted, EnabledInAddonList = enabled, Source = source };

    [Fact]
    public void SelectAllCompatibleNeverTicksBlockedModsAndLeavesWarningsAside()
    {
        var mods = new[]
        {
            Named("ok", Verdict(VersusVerdict.Compatible)),
            Named("mute", Verdict(VersusVerdict.Compatible, new VersusFinding(VersusTag.Warning, "Silencia sonidos."))),
            Named("host", Verdict(VersusVerdict.Compatible, new VersusFinding(VersusTag.Gameplay, "Cambia el daño."))),
            Named("conflict", Verdict(VersusVerdict.Compatible)),
            Named("unknown", Verdict(VersusVerdict.Unknown)),
            Named("campaign", Verdict(VersusVerdict.CampaignOnly)),
            Named("bad", Verdict(VersusVerdict.Incompatible)),
        };

        var pick = PackageGuide.SelectAllCompatible(mods, new HashSet<string> { "conflict" });

        Assert.Equal(["ok", "mute"], pick.Automatic.Select(m => m.Id));
        Assert.Equal(["host", "conflict", "unknown"], pick.NeedConfirmation.Select(m => m.Id));
        Assert.Equal(2, pick.Blocked);
    }

    [Fact]
    public void LocalModsAndMapsCannotBeAddedFromTheLibrary()
    {
        var workshop = Named("w", Verdict(VersusVerdict.Compatible));
        var local = Named("l", Verdict(VersusVerdict.Compatible), source: ModSource.Local);

        Assert.True(ModPresentation.CanPackage(workshop));
        Assert.Null(ModPresentation.LockReason(workshop));
        Assert.False(ModPresentation.CanPackage(local));

        // «Paquetes» can take it: once in the game it is seen ticked, and saving does not throw it out.
        Assert.True(ModPresentation.CanPackage(local with { Mounted = true }));
        Assert.Contains("suelto", ModPresentation.LockReason(local), StringComparison.Ordinal);
    }

    [Fact]
    public void FilePathsAreDescribedInPlayerTerms()
    {
        var areas = ModPresentation.DescribeFiles(
        [
            "models/weapons/arms/v_arms_coach.mdl", "models/weapons/arms/v_arms_coach.vvd", "materials/models/weapons/shared/arms.vtf",
            "sound/player/survivor/voice/coach/reloading01.wav", "addoninfo.txt",
        ]);

        Assert.Equal("los brazos de los personajes", areas[0]);
        Assert.Contains("las voces de los supervivientes", areas);
        Assert.Contains("las texturas de las armas", areas);
        Assert.Equal(3, areas.Count);
    }

    [Fact]
    public void InstallStateTellsWhereTheModLoadsFrom()
    {
        Assert.Equal("Ya está puesto en el juego.", ModPresentation.InstallState(Named("a", null, mounted: true)));
        Assert.Contains("ya está instalado en tu carpeta del juego", ModPresentation.InstallState(Named("b", null, enabled: true, source: ModSource.Local)), StringComparison.Ordinal);
        Assert.Contains("no se está usando", ModPresentation.InstallState(Named("c", null)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CompatStatus.Compatible, false, "Funciona en Versus y en campaña.")]
    [InlineData(CompatStatus.CompatibleWithWarnings, true, "Funciona, pero choca con otro.")]
    [InlineData(CompatStatus.CampaignOnly, false, "Solo funciona en campaña.")]
    [InlineData(CompatStatus.Unknown, false, "No sabemos si funciona en Versus.")]
    public void HeadlinesUsePlainLanguage(CompatStatus status, bool conflict, string expected) =>
        Assert.Equal(expected, ModPresentation.Headline(status, conflict));

    [Fact]
    public void InicioAndModLoaderCountTheSameModsAsWorkingInVersus()
    {
        var clean = Mod(Verdict(VersusVerdict.Compatible));
        var withWarning = Mod(Verdict(VersusVerdict.Compatible, new VersusFinding(VersusTag.Gameplay, "Cambia valores de juego.", "scripts/x.txt")));
        var map = Mod(Verdict(VersusVerdict.Compatible), content: AddonContent.Map);
        var damaged = Mod(Verdict(VersusVerdict.Compatible), valid: false);
        var mods = new[]
        {
            clean,
            withWarning,
            map,
            damaged,
            Mod(Verdict(VersusVerdict.Incompatible)),
            Mod(Verdict(VersusVerdict.CampaignOnly)),
            Mod(Verdict(VersusVerdict.Unknown)),
            Mod(null),
        };

        // Inicio: the shared count. ModLoader: the same rule applied to each status, with and without conflicts.
        Assert.Equal(2, ModPresentation.CountWorksInVersus(mods));
        Assert.Equal(2, mods.Count(m => ModPresentation.WorksInVersus(ModPresentation.Status(m, hasConflict: true))));
        Assert.Equal(CompatStatus.CompatibleWithWarnings, ModPresentation.Status(withWarning, hasConflict: false));
        Assert.False(ModPresentation.WorksInVersus(ModPresentation.Status(map, hasConflict: false)));
        Assert.False(ModPresentation.WorksInVersus(ModPresentation.Status(damaged, hasConflict: false)));
    }
}
