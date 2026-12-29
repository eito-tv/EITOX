using ModLoader.Library;
using ModLoader.Services;
using ModLoader.Vpk;

namespace ModLoader.Tests.Services;

/// <summary>What stays ticked in «Mis mods» when the mods are read again.</summary>
public class LibraryTicksTests
{
    [Fact]
    public void AnotherPackageBringsItsTicksAndTakesThoseOfTheOneThatLeft()
    {
        // «a» and «b» were in the game and «d» was waiting to be put; the player uses another package, of «b» and «c».
        var ticks = PackageGuide.Ticks(["a", "b", "d"], new HashSet<string> { "a", "b" }, [Mod("a"), Mod("b", mounted: true), Mod("c", mounted: true), Mod("d")]);

        Assert.Equal(["b", "c", "d"], ticks.Order());
    }

    [Fact]
    public void WhatIsGoneOrCannotGoInIsNotTicked() =>
        Assert.Equal(["a"], PackageGuide.Ticks(["a", "borrado", "local"], new HashSet<string>(), [Mod("a"), Mod("local", source: ModSource.Local)]));

    private static ModRecord Mod(string id, bool mounted = false, ModSource source = ModSource.Workshop) => new()
    {
        Id = id,
        FileName = $"{id}.vpk",
        FullPath = $"{id}.vpk",
        Source = source,
        SizeBytes = 1,
        ModifiedUtc = DateTime.UnixEpoch,
        IsValid = true,
        Mounted = mounted,
        Info = new AddonInfo(id, null, null, null, null, [], AddonContent.None, null),
        Versus = new VersusAssessment(VersusVerdict.Compatible, []),
    };
}
