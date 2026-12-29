using ModLoader.Config.Autoexec;

namespace ModLoader.Tests.TestSupport;

/// <summary>
/// The part of the game's console a script depends on, as the public Source SDK describes it: «;» and line breaks outside
/// quotes separate commands, an alias puts its text in place of its name, and «wait N» delays the rest of the same text by N
/// frames unless the server switched it off. It also keeps the limits that make the real one ignore a command.
/// </summary>
internal sealed class GameConsole
{
    private const int CommandLimit = 511;
    private const int AliasLimit = 31;
    private readonly Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<(int Frame, CfgStatement Command)> _queue = new();
    private int _frame;

    /// <summary>What sv_allow_wait_command says.</summary>
    public bool AllowsWait { get; set; } = true;

    public Dictionary<string, string> Cvars { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Commands still waiting for their frame.</summary>
    public int Waiting => _queue.Count;

    public void Run(string text)
    {
        Insert(text);
        Execute();
    }

    public void Advance(int frames = 1)
    {
        for (var i = 0; i < frames; i++)
        {
            _frame++;
            Execute();
        }
    }

    private void Insert(string text)
    {
        var frame = _frame;
        var now = new List<CfgStatement>();
        foreach (var line in text.Split('\n'))
        {
            foreach (var command in CfgSyntax.ParseLine(line.TrimEnd('\r')).Statements)
            {
                if (command.Text.Trim().Length > CommandLimit)
                {
                    throw new InvalidOperationException($"The game ignores a command this long ({command.Text.Length}): {command.Text[..60]}…");
                }

                if (command.Name == "wait")
                {
                    frame += AllowsWait ? int.Parse(command.FirstArg ?? "1", System.Globalization.CultureInfo.InvariantCulture) : 0;
                }
                else if (frame == _frame)
                {
                    now.Add(command);
                }
                else
                {
                    var after = _queue.Last;
                    while (after is not null && after.Value.Frame > frame)
                    {
                        after = after.Previous;
                    }

                    _ = after is null ? _queue.AddFirst((frame, command)) : _queue.AddAfter(after, (frame, command));
                }
            }
        }

        foreach (var command in Enumerable.Reverse(now))
        {
            _queue.AddFirst((_frame, command));
        }
    }

    private void Execute()
    {
        for (var done = 0; _queue.First is { } next && next.Value.Frame <= _frame; done++)
        {
            if (done > 3000)
            {
                throw new InvalidOperationException("This script never ends: the game would freeze.");
            }

            _queue.RemoveFirst();
            var command = next.Value.Command;
            if (command.Name == "alias")
            {
                var name = command.Tokens[1].Value;
                if (name.Length > AliasLimit)
                {
                    throw new InvalidOperationException($"The game does not accept an alias name this long: {name}");
                }

                _aliases[name] = string.Join(' ', command.Tokens.Skip(2).Select(t => t.Value));
            }
            else if (_aliases.TryGetValue(command.Tokens[0].Value, out var body))
            {
                Insert(body);
            }
            else if (command.FirstArg is { } value)
            {
                Cvars[command.Name] = value;
            }
            else
            {
                throw new InvalidOperationException($"Unknown command: {command.Text}");
            }
        }
    }
}
