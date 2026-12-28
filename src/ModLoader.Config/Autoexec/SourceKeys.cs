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

    /// <summary>Easy to reach without leaving WASD first. Not F12: Steam takes its screenshots with it.</summary>
    private static readonly string[] Comfortable =
    [
        "f3", "f4", "b", "v", "n", "g", "f6", "f7", "f8", "f9", "f10", "f11", "j", "k", "l", "o", "p", "i", "h",
        "mouse4", "mouse5", "kp_ins", "kp_end", "kp_downarrow", "kp_pgdn", "kp_leftarrow", "kp_5", "kp_rightarrow", "kp_home", "kp_uparrow", "kp_pgup",
    ];

    /// <summary>The keys the game brings (cfg/config_default.cfg).</summary>
    private static readonly Dictionary<string, string> Uses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["+forward"] = "avanzar", ["+back"] = "retroceder", ["+moveleft"] = "ir a la izquierda", ["+moveright"] = "ir a la derecha",
        ["+mfwd"] = "avanzar", ["+mback"] = "retroceder", ["+mleft"] = "ir a la izquierda", ["+mright"] = "ir a la derecha",
        ["+jump"] = "saltar", ["+duck"] = "agacharte", ["+speed"] = "caminar", ["+use"] = "usar y recoger", ["+reload"] = "recargar",
        ["+attack"] = "disparar", ["+attack2"] = "empujar", ["+zoom"] = "la mira telescópica", ["lastinv"] = "cambiar de arma",
        ["invnext"] = "cambiar de arma", ["invprev"] = "cambiar de arma", ["slot1"] = "sacar el arma principal", ["slot2"] = "sacar la secundaria",
        ["slot3"] = "sacar lo que lanzas", ["slot4"] = "sacar el botiquín", ["slot5"] = "sacar las pastillas", ["impulse 100"] = "la linterna",
        ["impulse 201"] = "poner tu spray", ["+voicerecord"] = "hablar", ["messagemode"] = "escribir a todos", ["messagemode2"] = "escribir a tu equipo",
        ["+showscores"] = "ver los puntos", ["chooseteam"] = "cambiar de equipo", ["Vote Yes"] = "votar que sí", ["Vote No"] = "votar que no",
        ["+mouse_menu QA"] = "las frases del juego", ["+mouse_menu Orders"] = "las órdenes del juego", ["motd"] = "ver el mensaje del servidor",
        ["jpeg"] = "tomar una captura", ["toggleconsole"] = "abrir la consola", ["cancelselect"] = "abrir el menú",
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

    /// <summary>A comfortable key nobody uses; null when they are all taken.</summary>
    public static string? FirstFree(IEnumerable<string> used)
    {
        var taken = used.Select(Normalize).ToHashSet(StringComparer.Ordinal);
        return Comfortable.FirstOrDefault(k => !taken.Contains(k));
    }

    /// <summary>What a command does, in plain words that follow «se usa para»; null for the ones only their owner knows.</summary>
    public static string? DescribeUse(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var entry = BindEntry.FromCommand(string.Empty, command.Trim());
        return entry.Action is BindAction.TeamMessage or BindAction.AllMessage ? $"decir «{entry.Text}»" : Uses.GetValueOrDefault(command.Trim());
    }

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
