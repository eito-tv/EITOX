using ModLoader.Core;
using ModLoader.Services;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

/// <summary>EITOX follows the animations of Windows. When Windows has them off, it asks once whether EITOX should move anyway.</summary>
public sealed class MotionQuestionTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AsksOnlyWhenWindowsHasItsAnimationsOff(bool windowsAnimates, bool asks) =>
        Assert.Equal(asks, new AppSettings().ShouldAskMotion(windowsAnimates));

    [Theory]
    [InlineData(MotionPreference.Reduced)]
    [InlineData(MotionPreference.Full)]
    public void DoesNotAskWhoAlreadyChoseInAjustes(MotionPreference chosen) =>
        Assert.False(new AppSettings { Motion = chosen }.ShouldAskMotion(windowsAnimates: false));

    [Theory]
    [InlineData(true, MotionPreference.Full)]
    [InlineData(false, MotionPreference.FollowWindows)]
    public void TheAnswerIsRememberedAndNotAskedAgain(bool animate, MotionPreference expected)
    {
        using var tmp = new TempDir();
        var store = new SettingsStore(new AppDataPaths(tmp.Path));
        var settings = store.Load();

        settings.AnswerMotion(animate);
        store.Save(settings);

        var next = store.Load();
        Assert.Equal(expected, next.Motion);
        Assert.False(next.ShouldAskMotion(windowsAnimates: false));
    }
}
