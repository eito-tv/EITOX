using System.Text.RegularExpressions;
using ModLoader.Library;

namespace ModLoader.Modpacks;

public enum DependencySource
{
    AddonInfo,
    WorkshopDescription,
    Manual,
}

public sealed record Dependency(ulong From, ulong On, DependencySource Source);

public sealed record DependencyReport(
    IReadOnlyList<ulong> Closure,
    IReadOnlyList<Dependency> MissingFromSelection,
    IReadOnlyList<ulong> NotInstalled,
    IReadOnlyList<IReadOnlyList<ulong>> Cycles);

/// <summary>Builds the dependency graph between Workshop items and resolves what a selection really needs.</summary>
public static partial class DependencyResolver
{
    /// <summary>Workshop links or "id=" references in free text (descriptions). Only explicit links count.</summary>
    public static IReadOnlyList<ulong> ExtractFromText(string? text, ulong? self = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        return [.. LinkRegex().Matches(text)
            .Select(m => ulong.TryParse(m.Groups["id"].Value, out var id) ? id : 0)
            .Where(id => id != 0 && id != self)
            .Distinct()];
    }

    public static IReadOnlyList<Dependency> BuildGraph(IEnumerable<ModRecord> library, IEnumerable<Dependency>? manual = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        var edges = new List<Dependency>();
        foreach (var mod in library.Where(m => m.WorkshopId is not null))
        {
            var from = mod.WorkshopId!.Value;
            foreach (var on in mod.Info?.DeclaredDependencies ?? [])
            {
                if (on != from)
                {
                    edges.Add(new Dependency(from, on, DependencySource.AddonInfo));
                }
            }

            foreach (var on in ExtractFromText(mod.Workshop?.Description, from))
            {
                edges.Add(new Dependency(from, on, DependencySource.WorkshopDescription));
            }
        }

        edges.AddRange(manual ?? []);
        return [.. edges.DistinctBy(e => (e.From, e.On))];
    }

    public static DependencyReport Resolve(IReadOnlyCollection<ulong> selection, IReadOnlyList<Dependency> graph, IReadOnlySet<ulong> installed)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(installed);
        var byFrom = graph.GroupBy(e => e.From).ToDictionary(g => g.Key, g => g.ToList());
        var closure = new List<ulong>();
        var seen = new HashSet<ulong>();
        var stack = new Stack<ulong>(selection.Reverse());
        while (stack.Count > 0)
        {
            var id = stack.Pop();
            if (!seen.Add(id))
            {
                continue;
            }

            closure.Add(id);
            foreach (var e in byFrom.GetValueOrDefault(id) ?? [])
            {
                stack.Push(e.On);
            }
        }

        var selected = selection.ToHashSet();
        var missing = graph.Where(e => seen.Contains(e.From) && !selected.Contains(e.On)).DistinctBy(e => e.On).ToList();
        var notInstalled = closure.Where(id => !installed.Contains(id)).ToList();
        return new DependencyReport(closure, missing, notInstalled, FindCycles(byFrom, seen));
    }

    private static List<IReadOnlyList<ulong>> FindCycles(Dictionary<ulong, List<Dependency>> byFrom, HashSet<ulong> nodes)
    {
        var cycles = new List<IReadOnlyList<ulong>>();
        var state = new Dictionary<ulong, int>();
        var path = new List<ulong>();

        void Visit(ulong n)
        {
            state[n] = 1;
            path.Add(n);
            foreach (var e in byFrom.GetValueOrDefault(n) ?? [])
            {
                if (state.GetValueOrDefault(e.On) == 1)
                {
                    cycles.Add([.. path.SkipWhile(x => x != e.On), e.On]);
                }
                else if (state.GetValueOrDefault(e.On) == 0)
                {
                    Visit(e.On);
                }
            }

            path.RemoveAt(path.Count - 1);
            state[n] = 2;
        }

        foreach (var n in nodes.Where(n => state.GetValueOrDefault(n) == 0))
        {
            Visit(n);
        }

        return cycles;
    }

    [GeneratedRegex(@"steamcommunity\.com/(?:sharedfiles|workshop)/filedetails/\?(?:[^\s""'<>]*&)?id=(?<id>\d{6,12})", RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();
}
