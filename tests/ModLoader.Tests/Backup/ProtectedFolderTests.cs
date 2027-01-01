using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using ModLoader.Core;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Backup;

/// <summary>An antivirus, or a game installed by another user of the PC: Windows does not let EITOX write in the folder of the game.</summary>
[SupportedOSPlatform("windows")]
public class ProtectedFolderTests
{
    [Fact]
    public void AFolderThatCannotBeWrittenIsSaidBeforeTouchingAnything()
    {
        using var f = new Install.EngineFixture();
        f.AddInstalled("uno.vpk", b => b.AddText("a.txt", "a"));
        var asItCame = File.ReadAllText(f.Game.GameInfoPath);
        var folder = new DirectoryInfo(f.Game.GameDir);
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
        SetRule(folder, a => a.AddAccessRule(rule));
        try
        {
            var error = Assert.Throws<ModLoaderException>(() => f.Engine.Mount(f.Scan()));

            Assert.Equal(ErrorCode.AccessDenied, error.Code);
            Assert.Contains("«left4dead2»", error.Message, StringComparison.Ordinal);
        }
        finally
        {
            SetRule(folder, a => a.RemoveAccessRule(rule));
        }

        Assert.Equal(asItCame, File.ReadAllText(f.Game.GameInfoPath));
        Assert.Empty(f.Journal.FindInterrupted());
        Assert.Empty(f.Journal.FindRecentlyAbandoned()); // nothing to undo, so «Reparar» has nothing to say either

        f.Engine.Mount(f.Scan()); // and once it is allowed, it works
        Assert.True(f.Engine.GetMountState().IsMounted);
    }

    private static void SetRule(DirectoryInfo folder, Action<DirectorySecurity> change)
    {
        var access = folder.GetAccessControl();
        change(access);
        folder.SetAccessControl(access);
    }
}
