using System.Globalization;

namespace ModLoader.Config.Autoexec;

public enum GlowMotion
{
    /// <summary>Goes from its own colour to another one and back.</summary>
    Blink,

    /// <summary>Goes through a list of colours.</summary>
    Rainbow,
}

public enum GlowPace
{
    Slow,
    Normal,
    Fast,
}

/// <summary>
/// What a contour does while you play, besides having a colour. Colours are 0xRRGGBB. <see cref="Text"/> is how the autoexec keeps
/// it: «parpadeo rapido 000000» (black: it goes out), «arcoiris normal FF0000 FFFF00 00FF00».
/// </summary>
public sealed class GlowEffect : IEquatable<GlowEffect>
{
    public const int MostColors = 8;

    /// <summary>
    /// The console counts frames, so a game that runs faster than the player said also blinks faster. No colour stays less than
    /// this: the fastest pace at the 300 FPS the game brings as its limit.
    /// shortcut: with that limit taken off and more than 335 FPS it can pass three a second; tie it to fps_max if that matters.
    /// </summary>
    private const int LeastFrames = 56;

    private static readonly (GlowPace Pace, string Word, double Seconds)[] Paces =
    [
        (GlowPace.Slow, "lento", 0.75),
        (GlowPace.Normal, "normal", 0.375),
        (GlowPace.Fast, "rapido", 0.1875), // on and off 2.7 times a second: three or more can harm people with photosensitive epilepsy
    ];

    private GlowEffect(GlowMotion motion, GlowPace pace, IReadOnlyList<int> colors)
    {
        Motion = motion;
        Pace = pace;
        Colors = colors;
        Text = string.Join(' ', colors.Select(c => c.ToString("X6", CultureInfo.InvariantCulture))
            .Prepend(Paces.First(p => p.Pace == pace).Word)
            .Prepend(motion == GlowMotion.Blink ? "parpadeo" : "arcoiris"));
    }

    public GlowMotion Motion { get; }
    public GlowPace Pace { get; }

    /// <summary>The colours of the rainbow, or the other colour of the blink.</summary>
    public IReadOnlyList<int> Colors { get; }

    public string Text { get; }
    public double SecondsPerColor => Paces.First(p => p.Pace == Pace).Seconds;

    /// <summary>The colours it shows, in order (null: its own).</summary>
    public IReadOnlyList<int?> Steps => Motion == GlowMotion.Blink ? [null, Colors[0]] : [.. Colors.Select(c => (int?)c)];

    public static GlowEffect Blink(GlowPace pace, int other = 0) => new(GlowMotion.Blink, pace, [other]);

    public static GlowEffect Rainbow(GlowPace pace, IEnumerable<int> colors)
    {
        int[] list = [.. colors];
        return list.Length is >= 2 and <= MostColors ? new(GlowMotion.Rainbow, pace, list)
            : throw new ArgumentException($"Un arcoíris lleva de 2 a {MostColors} colores.", nameof(colors));
    }

    /// <summary>Null when the text is not an effect.</summary>
    public static GlowEffect? Parse(string? text)
    {
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 3 || !Paces.Any(p => p.Word == words[1]))
        {
            return null;
        }

        var colors = new List<int>();
        foreach (var word in words.Skip(2))
        {
            if (word.Length != 6 || !int.TryParse(word, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var color))
            {
                return null;
            }

            colors.Add(color);
        }

        var pace = Paces.First(p => p.Word == words[1]).Pace;
        return words[0] switch
        {
            "parpadeo" when colors.Count == 1 => Blink(pace, colors[0]),
            "arcoiris" when colors.Count is >= 2 and <= MostColors => Rainbow(pace, colors),
            _ => null,
        };
    }

    /// <summary>Frames each colour stays in a game that runs at <paramref name="fps"/>.</summary>
    public int FramesPerColor(int fps) => Math.Max(LeastFrames, (int)Math.Round(fps * SecondsPerColor));

    /// <summary>The colour on screen at a moment, for the preview.</summary>
    public int ColorAt(int own, double seconds, int fps)
    {
        var steps = Steps;
        return steps[(int)(seconds * fps / FramesPerColor(fps) % steps.Count)] ?? own;
    }

    public bool Equals(GlowEffect? other) => other is not null && Text == other.Text;

    public override bool Equals(object? obj) => Equals(obj as GlowEffect);

    public override int GetHashCode() => Text.GetHashCode(StringComparison.Ordinal);
}

/// <summary>
/// The console script that makes contours move. The game has no option for it, so each colour is an alias that sets it, waits some
/// frames and calls the next one.
/// <para>
/// A server can switch «wait» off, and then a loop that only waits would run without end and freeze the game. That is why each step
/// calls the next one through «_ir», which points to the fixed colour («_fijo») until the step has finished: with «wait», the jump
/// happens later, when «_ir» already points to the next step; without it, it happens at once, puts the fixed colour and ends.
/// </para>
/// </summary>
internal static class GlowScript
{
    public const int DefaultFps = 120;
    public const int LeastFps = 30;
    public const int MostFps = 500;
    private const string Name = "eitox_luz_";
    private const string Data = Name + "datos";

    /// <summary>The console ignores commands of 512 characters or more.</summary>
    private const int LongestLine = 500;

    public static bool Owns(CfgCommand command) =>
        (command.AliasName ?? command.Name).StartsWith(Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>What the file says about effects: by situation, and the frames per second they were written for.</summary>
    public static (Dictionary<string, GlowEffect> Effects, int? Fps) Read(AutoexecDocument doc)
    {
        var effects = new Dictionary<string, GlowEffect>(StringComparer.OrdinalIgnoreCase);
        int? fps = null;
        foreach (var command in doc.Commands().Where(c => c.AliasName?.StartsWith(Data, StringComparison.Ordinal) == true))
        {
            var body = string.Join(' ', command.Statement.Tokens.Skip(2).Select(t => t.Value));
            if (command.AliasName == Data)
            {
                fps = int.TryParse(body.Split(' ')[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
            }
            else if (GlowEffect.Parse(body) is { } effect)
            {
                effects[command.AliasName![(Data.Length + 1)..]] = effect;
            }
        }

        return (effects, fps);
    }

    /// <param name="value">What a variable of the module is worth, written as the autoexec writes it.</param>
    public static List<string> Write(IReadOnlyDictionary<string, GlowEffect> effects, int fps, Func<string, string> value)
    {
        var lines = new List<string>();
        if (effects.Count == 0)
        {
            return lines;
        }

        var moving = GlowsModule.Colors.Where(c => effects.ContainsKey(c.Id)).ToList();
        lines.Add(Alias(Data, $"fps {fps}"));
        lines.AddRange(moving.Select(c => Alias($"{Data}_{c.Id}", effects[c.Id].Text)));

        // The situations with the same rhythm share one chain of steps.
        var letter = 'a';
        foreach (var chain in moving.GroupBy(c => (effects[c.Id].Pace, effects[c.Id].Steps.Count)))
        {
            var targets = chain.SelectMany(c => Targets(c, effects[c.Id], value)).ToList();
            WriteChain(lines, Name + letter++, targets, chain.Key.Count, effects[chain.First().Id].FramesPerColor(fps));
        }

        return lines;
    }

    private static void WriteChain(List<string> lines, string chain, List<Target> targets, int steps, int wait)
    {
        lines.Add(Alias(chain + "_ir", string.Empty)); // if the autoexec runs again, the chain already going stops here
        lines.Add(Alias(chain + "_pausa", $"wait {wait}; {chain}_ir"));
        Add(lines, chain + "_fijo", [.. targets.SelectMany(t => t.Set(t.Own))], []);
        for (var i = 0; i < steps; i++)
        {
            // The first step says every channel; the others, only what changes.
            var colors = targets.SelectMany(t => t.Set(t.Steps[i], i == 0 ? null : t.Steps[i - 1])).ToList();
            Add(lines, $"{chain}{i + 1}", colors,
                [$"alias {chain}_ir {chain}_fijo", chain + "_pausa", $"alias {chain}_ir {chain}{(i + 1) % steps + 1}"]);
        }

        lines.Add(Alias(chain + "_inicio", $"wait {wait * 2}; {chain}1"));
        lines.Add(chain + "_inicio");
    }

    /// <summary>One alias with these commands; when they do not fit in a line, the colours go to aliases of their own.</summary>
    private static void Add(List<string> lines, string name, List<string> colors, List<string> then)
    {
        var whole = Alias(name, string.Join("; ", colors.Concat(then)));
        if (whole.Length <= LongestLine)
        {
            lines.Add(whole);
            return;
        }

        var parts = new List<string>();
        while (colors.Count > 0)
        {
            var part = $"{name}_{parts.Count + 1}";
            var fits = Enumerable.Range(1, colors.Count).TakeWhile(n => Alias(part, string.Join("; ", colors.Take(n))).Length <= LongestLine).Last();
            lines.Add(Alias(part, string.Join("; ", colors.Take(fits))));
            colors.RemoveRange(0, fits);
            parts.Add(part);
        }

        lines.Add(Alias(name, string.Join("; ", parts.Concat(then))));
    }

    private static string Alias(string name, string body) => $"alias {name} {CfgSyntax.Quote(body)}";

    /// <summary>The variables of a situation; its colour-blind twin too when it wears the same colour.</summary>
    private static IEnumerable<Target> Targets(GlowColor color, GlowEffect effect, Func<string, string> value)
    {
        var own = Channels(color.BaseName);
        List<string[]> steps = [.. effect.Steps.Select(s => s is { } rgb ? [Channel(rgb >> 16), Channel(rgb >> 8), Channel(rgb)] : own)];
        yield return new Target(color.BaseName, own, steps);
        if (color.HasColorblind && Channels(color.BaseName + "_colorblind").SequenceEqual(own))
        {
            yield return new Target(color.BaseName + "_colorblind", own, steps);
        }

        string[] Channels(string name) => [value(name + "_r"), value(name + "_g"), value(name + "_b")];
    }

    private static string Channel(int value) => CfgSyntax.FormatNumber((value & 0xFF) / 255.0, 3);

    private sealed record Target(string Name, string[] Own, List<string[]> Steps)
    {
        public IEnumerable<string> Set(string[] color, string[]? before = null)
        {
            for (var i = 0; i < 3; i++)
            {
                if (before is null || before[i] != color[i])
                {
                    yield return $"{Name}_{"rgb"[i]} {color[i]}";
                }
            }
        }
    }
}
