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
    public void ANewMapWithVersusModeIsCompatibleWithAWarningNotBlocked()
    {
        var mod = Mod(Verdict(VersusVerdict.Compatible, new VersusFinding(VersusTag.Map, "Mapa con modo Versus.", "missions/x.txt")));

        var status = ModPresentation.Status(mod, hasConflict: false);

        Assert.Equal(CompatStatus.CompatibleWithWarnings, status);
        Assert.True(ModPresentation.IsSelectable(status));
        Assert.Contains("todos los jugadores", ModPresentation.Explanation(mod, status, null), StringComparison.Ordinal);
    }

    [Fact]
    public void BlockedModsExplainTheConcreteReasonFromTheirFiles()
    {
        var reason = "Trae 1 VScript. Solo se ejecutan en el servidor que aloja la partida: en Versus online no hacen nada.";
        var mod = Mod(Verdict(VersusVerdict.CampaignOnly,
            new VersusFinding(VersusTag.CampaignOnly, "Funciona solo cuando tú alojas la partida (campaña local)."),
            new VersusFinding(VersusTag.VScript, reason, "scripts/vscripts/a.nut")));

        var status = ModPresentation.Status(mod, false);
        var points = ModPresentation.Points(mod, null);

        Assert.Equal("Solo campaña", ModPresentation.Label(status));
        Assert.Contains(reason, ModPresentation.Explanation(mod, status, null), StringComparison.Ordinal);
        Assert.Contains(points, p => p.Text == reason && p.File == "scripts/vscripts/a.nut" && p.Tone == Tone.Campaign);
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
    [InlineData(AddonContent.Weapon | AddonContent.Model | AddonContent.Material, "Modifica modelos y texturas de armas.")]
    [InlineData(AddonContent.Sound, "Modifica sonidos.")]
    [InlineData(AddonContent.Survivor | AddonContent.Model | AddonContent.Material | AddonContent.Sound, "Modifica modelos, texturas y sonidos de supervivientes.")]
    [InlineData(AddonContent.Map | AddonContent.Campaign, "Añade una campaña o mapas propios.")]
    [InlineData(AddonContent.None, "No se pudo identificar qué modifica.")]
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
}
