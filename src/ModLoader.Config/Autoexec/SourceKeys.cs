namespace ModLoader.Config.Autoexec;

/// <summary>Key names the Source engine accepts in «bind» (inputsystem button names, lower case).</summary>
public static class SourceKeys
{
    private static readonly HashSet<string> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        "enter", "space", "backspace", "tab", "capslock", "numlock", "escape", "scrolllock", "ins", "del", "home", "end",
        "pgup", "pgdn", "pause", "shift", "rshift", "alt", "ralt", "ctrl", "rctrl", "lwin", "rwin", "app",
        "uparrow", "leftarrow", "downarrow", "rightarrow", "semicolon",
        "mouse1", "mouse2", "mouse3", "mouse4", "mouse5", "mwheelup", "mwheeldown",
        "kp_ins", "kp_end", "kp_downarrow", "kp_pgdn", "kp_leftarrow", "kp_5", "kp_rightarrow", "kp_home", "kp_uparrow",
        "kp_pgup", "kp_slash", "kp_multiply", "kp_minus", "kp_plus", "kp_enter", "kp_del",
        "[", "]", "'", "`", ",", ".", "/", "\\", "-", "=",
    };

    public static bool IsValid(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        var k = key.Trim();
        if (k.Length == 1 && char.IsAsciiLetterOrDigit(k[0]))
        {
            return true;
        }

        if (k.Length is 2 or 3 && (k[0] is 'f' or 'F') && int.TryParse(k[1..], out var f) && f is >= 1 and <= 12)
        {
            return true;
        }

        return Named.Contains(k);
    }

    public static string Normalize(string key) => key.Trim().ToLowerInvariant();

    /// <summary>How a key is shown on the key chip («B», «F9», «Ratón 4»).</summary>
    public static string Display(string key)
    {
        var k = Normalize(key);
        return k switch
        {
            "mouse1" => "Clic izq.",
            "mouse2" => "Clic der.",
            "mouse3" => "Rueda (clic)",
            "mouse4" => "Ratón 4",
            "mouse5" => "Ratón 5",
            "mwheelup" => "Rueda ↑",
            "mwheeldown" => "Rueda ↓",
            "space" => "Espacio",
            "uparrow" => "↑",
            "downarrow" => "↓",
            "leftarrow" => "←",
            "rightarrow" => "→",
            "semicolon" => ";",
            _ => k.ToUpperInvariant(),
        };
    }
}
