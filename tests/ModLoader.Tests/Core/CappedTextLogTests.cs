using ModLoader.Logging;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Core;

/// <summary>P-4 (revisión de Juan a #49): el registro de reserva en %TEMP% no crece sin límite.</summary>
public class CappedTextLogTests
{
    [Fact]
    public void AppendsBelowTheCap()
    {
        using var t = new TempDir();
        var log = Path.Combine(t.Path, "EITOX-errores.log");

        CappedTextLog.Append(log, "uno\n", maxBytes: 100);
        CappedTextLog.Append(log, "dos\n", maxBytes: 100);

        Assert.Equal("uno\ndos\n", File.ReadAllText(log));
        Assert.False(File.Exists(CappedTextLog.PreviousPath(log)));
    }

    [Fact]
    public void RotatesOnceTheCapIsReachedAndKeepsOnlyOnePreviousFile()
    {
        using var t = new TempDir();
        var log = Path.Combine(t.Path, "EITOX-errores.log");
        var previous = CappedTextLog.PreviousPath(log);
        Assert.Equal(Path.Combine(t.Path, "EITOX-errores.old.log"), previous);

        CappedTextLog.Append(log, new string('a', 10), maxBytes: 10);
        CappedTextLog.Append(log, "b", maxBytes: 10);
        Assert.Equal(new string('a', 10), File.ReadAllText(previous));
        Assert.Equal("b", File.ReadAllText(log));

        CappedTextLog.Append(log, new string('c', 9), maxBytes: 10);
        CappedTextLog.Append(log, "d", maxBytes: 10);
        Assert.Equal("b" + new string('c', 9), File.ReadAllText(previous));
        Assert.Equal("d", File.ReadAllText(log));
        Assert.Equal(2, Directory.GetFiles(t.Path).Length);
    }
}
