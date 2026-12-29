namespace ModLoader.Config.Autoexec;

public enum ModuleState
{
    /// <summary>The file has nothing for this module.</summary>
    NotConfigured,

    /// <summary>The file sets some of its commands (written by hand or by another tool), EITOX has not applied it yet.</summary>
    Configured,

    /// <summary>What the file says is what EITOX last applied.</summary>
    Applied,

    /// <summary>EITOX applied it, and its commands were changed afterwards outside EITOX.</summary>
    ModifiedManually,

    /// <summary>Its lines are switched off (commented by EITOX).</summary>
    Disabled,
}

/// <summary>What one module found in the file.</summary>
public sealed record ModuleAnalysis(AutoexecModule Module, ModuleReading Reading, ModuleState State, IReadOnlyList<int> Lines, int DisabledLines);

/// <summary>A command nobody in EITOX manages (kept as it is).</summary>
public sealed record ForeignCommand(int Line, string Name, string Text, bool ExistsInGame);

public sealed record AutoexecAnalysis(
    IReadOnlyList<ModuleAnalysis> Modules,
    IReadOnlyList<ForeignCommand> Foreign,
    IReadOnlyList<ForeignCommand> NotInGame,
    IReadOnlyList<(string Name, IReadOnlyList<int> Lines)> Duplicates)
{
    public ModuleAnalysis this[string id] => Modules.First(m => m.Module.Id == id);
}

/// <summary>
/// The modules, in the order the UI lists them, and the rules that decide which module owns each command.
/// To add a module: create an <see cref="AutoexecModule"/> subclass and add it to <see cref="Modules"/>.
/// </summary>
public sealed class AutoexecCatalog
{
    /// <summary>Commands that are part of almost every cfg and never worth flagging.</summary>
    private static readonly HashSet<string> Structural = new(StringComparer.OrdinalIgnoreCase)
    {
        "echo", "alias", "exec", "clear", "toggle", "incrementvar", "unbind", "unbindall", "host_writeconfig", "wait",
    };

    public AutoexecCatalog()
    {
        Glows = new GlowsModule();
        Crosshair = new CrosshairModule();
        Lerp = new LerpModule();
        Binds = new BindsModule();
        Fps = new FpsModule();
        Controls = new ControlsModule();
        Image = new ImageModule();
        Audio = new AudioModule();
        Modules = [Glows, Crosshair, Lerp, Binds, Fps, Controls, Image, Audio];

        // Ownership is decided by specificity: null movement binds belong to Controls before Binds takes the rest.
        OwnershipOrder = [Controls, Glows, Crosshair, Lerp, Fps, Image, Audio, Binds];
    }

    public GlowsModule Glows { get; }
    public CrosshairModule Crosshair { get; }
    public LerpModule Lerp { get; }
    public BindsModule Binds { get; }
    public FpsModule Fps { get; }
    public ControlsModule Controls { get; }
    public ImageModule Image { get; }
    public AudioModule Audio { get; }

    public IReadOnlyList<AutoexecModule> Modules { get; }
    private IReadOnlyList<AutoexecModule> OwnershipOrder { get; }

    public AutoexecModule Get(string id) => Modules.FirstOrDefault(m => m.Id == id)
        ?? throw new ArgumentException($"Módulo desconocido: {id}", nameof(id));

    public AutoexecModule? OwnerOf(CfgCommand command) =>
        command.Line.Block is { } block && block.StartsWith(AutoexecDocument.EitoxPrefix, StringComparison.Ordinal)
            ? Modules.FirstOrDefault(m => AutoexecDocument.EitoxPrefix + m.Id == block) ?? OwnershipOrder.FirstOrDefault(m => m.Owns(command))
            : OwnershipOrder.FirstOrDefault(m => m.Owns(command));

    /// <param name="applied">Settings EITOX wrote last time, per module (null when never applied).</param>
    /// <param name="gameCommands">Names that exist in the installed game, or null when unknown.</param>
    public AutoexecAnalysis Analyze(AutoexecDocument doc, Func<string, IReadOnlyDictionary<string, string>?> applied, GameCommandCatalog? gameCommands)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(applied);
        var lines = Modules.ToDictionary(m => m.Id, _ => new SortedSet<int>());
        var disabled = Modules.ToDictionary(m => m.Id, _ => 0);
        var foreign = new List<ForeignCommand>();
        var aliases = doc.AliasNames();
        foreach (var c in doc.Commands(includeDisabled: true))
        {
            var owner = OwnerOf(c);
            if (owner is not null)
            {
                if (c.IsActive)
                {
                    lines[owner.Id].Add(c.Line.Index);
                }
                else
                {
                    disabled[owner.Id]++;
                }
            }
            else if (c.IsActive && !c.Line.IsProtected)
            {
                foreign.Add(new ForeignCommand(c.Line.Index, c.Name, c.Line.Text.Trim(), Exists(c.Name, aliases, gameCommands)));
            }
        }

        var modules = new List<ModuleAnalysis>();
        foreach (var m in Modules)
        {
            var reading = m.Read(doc);
            ModuleState state;
            if (reading.Values.Count == 0)
            {
                state = disabled[m.Id] > 0 ? ModuleState.Disabled : ModuleState.NotConfigured;
            }
            else if (applied(m.Id) is not { } last)
            {
                state = ModuleState.Configured;
            }
            else
            {
                state = SameSettings(last, reading.Values) ? ModuleState.Applied : ModuleState.ModifiedManually;
            }

            modules.Add(new ModuleAnalysis(m, reading, state, [.. lines[m.Id]], disabled[m.Id]));
        }

        var duplicates = doc.Commands()
            .Where(c => c.IsSimple && c.Value is not null && c.Name is not ("bind" or "alias" or "echo" or "exec" or "unbind"))
            .GroupBy(c => c.Name)
            .Where(g => g.Count() > 1)
            .Select(g => (g.Key, (IReadOnlyList<int>)[.. g.Select(c => c.Line.Index)]))
            .ToList();

        return new AutoexecAnalysis(modules, foreign, [.. foreign.Where(f => !f.ExistsInGame)], duplicates);
    }

    /// <summary>False only for a name that is neither an alias of the file nor anything the installed game knows.</summary>
    internal static bool Exists(string name, IReadOnlySet<string> aliases, GameCommandCatalog? gameCommands) =>
        gameCommands is null || Structural.Contains(name) || aliases.Contains(name) || gameCommands.Contains(name);

    public static bool SameSettings(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b) =>
        a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);
}
