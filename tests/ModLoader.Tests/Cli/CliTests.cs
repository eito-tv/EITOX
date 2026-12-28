using ModLoader.Cli;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Cli;

public class CliTests
{
    [Fact]
    public void AFileAnotherProgramKeepsOpenEndsWithAMessageAndExitCodeTwo()
    {
        using var dir = new TempDir();
        var vpk = new RawVpkBuilder().AddText("scripts/a.txt", "contenido").Build(dir.Combine("abierto.vpk"));
        Assert.Equal(0, Program.Main(["inspect", vpk]));

        using var keepOpen = new FileStream(vpk, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Equal(2, Program.Main(["inspect", vpk]));
    }
}
