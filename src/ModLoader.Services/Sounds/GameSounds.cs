namespace ModLoader.Services.Sounds;

/// <summary>The moments of the interface that make a sound. Each one has a sound of the game with the same meaning.</summary>
public enum UiSound
{
    /// <summary>The pointer enters a big button or a section of the menu.</summary>
    Hover,

    /// <summary>An ordinary button.</summary>
    Click,

    /// <summary>Another section of the menu.</summary>
    Navigate,

    /// <summary>A switch, a tab or a filter.</summary>
    Switch,

    /// <summary>The main button of a page.</summary>
    Confirm,

    /// <summary>Close, cancel or go back.</summary>
    Back,

    /// <summary>A mod goes into the package.</summary>
    Load,

    /// <summary>A mod goes out of the package.</summary>
    Unload,

    /// <summary>Something goes to the trash or is undone.</summary>
    Discard,

    /// <summary>A notice: information, done, or attention.</summary>
    Notice,
    Success,
    Warning,

    /// <summary>The package is in the game.</summary>
    PackageReady,

    /// <summary>A spray is on.</summary>
    Spray,

    /// <summary>The check-up starts, and something has been repaired.</summary>
    Checkup,
    Heal,

    /// <summary>«Jugar».</summary>
    Play,

    /// <summary>The safe room door, when EITOX opens: the bar comes off, then the door swings.</summary>
    DoorUnlock,
    Door,
}

/// <summary>
/// EITOX plays the sounds of the player's own Left 4 Dead 2, read from its folder: nothing of the game travels with EITOX.
/// Where the game itself has a sound for the same thing (scripts/game_sounds*.txt), that is the one used.
/// Without the game, or without a file, there is no sound and nothing fails.
/// </summary>
public static class GameSounds
{
    /// <summary>Folders of the game with loose sounds, in order: the base game, then what the updates added.</summary>
    private static readonly string[] Folders = ["left4dead2", "update", "left4dead2_dlc3", "left4dead2_dlc2", "left4dead2_dlc1"];

    /// <summary>No sound of the interface is bigger than this; anything larger is not the file we expect.</summary>
    private const long MaxBytes = 4 * 1024 * 1024;

    /// <summary>Files for a sound, relative to a «sound» folder, best first.</summary>
    public static IReadOnlyList<string> Candidates(UiSound sound) => sound switch
    {
        UiSound.Hover => ["ui/menu_focus.wav", "ui/buttonrollover.wav"],
        UiSound.Click => ["ui/buttonclick.wav", "ui/menu_click04.wav"],
        UiSound.Navigate => ["ui/menu_click04.wav", "ui/buttonclick.wav"], // Menu.Scroll
        UiSound.Switch => ["buttons/lightswitch2.wav", "items/flashlight1.wav"],
        UiSound.Confirm => ["ui/menu_accept.wav", "ui/buttonclick.wav"],
        UiSound.Back => ["ui/menu_back.wav", "ui/buttonclickrelease.wav"],
        UiSound.Load => ["weapons/shotgun/gunother/shotgun_load_shell_2.wav", "weapons/shotgun/gunother/shotgun_load_shell_4.wav"],
        UiSound.Unload => ["weapons/pistol/gunother/pistol_clip_out_1.wav", "ui/buttonclickrelease.wav"],
        UiSound.Discard => ["physics/cardboard/cardboard_box_impact_soft6.wav", "physics/cardboard/cardboard_box_impact_hard6.wav"],
        UiSound.Notice => ["ui/alert_clink.wav", "ui/beepclear.wav"],
        UiSound.Success => ["ui/littlereward.wav", "ui/bigreward.wav"],
        UiSound.Warning => ["ui/beep_error01.wav", "ui/menu_invalid.wav"],
        UiSound.PackageReady => ["weapons/rifle/gunother/rifle_clip_in_1.wav", "ui/bigreward.wav"],
        UiSound.Spray => ["player/sprayer.wav"], // SprayCan.Paint
        UiSound.Checkup => ["doors/medkit_doors_open.wav", "ui/buttonclick.wav"],
        UiSound.Heal => ["player/items/pain_pills/pills_deploy_2.wav", "player/items/pain_pills/pills_deploy_3.wav"], // PainPills.Deploy
        UiSound.Play => ["weapons/shotgun/gunother/shotgun_pump_1.wav", "ui/menu_accept.wav"],
        UiSound.DoorUnlock => ["doors/checkpointbarremove.wav", "doors/latchunlocked1.wav"], // Doors.Checkpoint.Unlock
        UiSound.Door => ["doors/door_metal_large_open1.wav", "doors/door_metal_medium_open1.wav"], // Doors.Checkpoint.FullOpen1
        _ => throw new ArgumentOutOfRangeException(nameof(sound), sound, null),
    };

    /// <summary>How loud each one is next to the others (1 = the loudest): what repeats a lot stays in the background.</summary>
    public static double Level(UiSound sound) => sound switch
    {
        UiSound.Hover => 0.25,
        UiSound.DoorUnlock or UiSound.Door => 0.18, // they come by themselves, and in the game they are among the loudest
        UiSound.Switch or UiSound.Unload or UiSound.Notice or UiSound.Play => 0.5,
        UiSound.Click or UiSound.Navigate or UiSound.Back or UiSound.Load or UiSound.Discard => 0.6,
        UiSound.PackageReady => 1,
        _ => 0.8,
    };

    /// <summary>The first file of the list that this game folder has, or null.</summary>
    public static string? Find(string? gameRoot, UiSound sound) =>
        string.IsNullOrEmpty(gameRoot) ? null : Candidates(sound).Select(file => FindFile(gameRoot, file)).FirstOrDefault(path => path is not null);

    /// <summary>Where this game has a loose sound («ui/buttonclick.wav»), or null.</summary>
    internal static string? FindFile(string gameRoot, string file) =>
        Folders.Select(folder => Path.Combine(gameRoot, folder, "sound", file.Replace('/', Path.DirectorySeparatorChar))).FirstOrDefault(File.Exists);

    /// <summary>Finds and reads a sound; null when the game does not have it or the file cannot be used.</summary>
    public static WavClip? Load(string? gameRoot, UiSound sound)
    {
        if (Find(gameRoot, sound) is not { } path)
        {
            return null;
        }

        try
        {
            return new FileInfo(path).Length > MaxBytes ? null : WavClip.TryRead(File.ReadAllBytes(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null; // decoration only: the interface goes on in silence
        }
    }
}
