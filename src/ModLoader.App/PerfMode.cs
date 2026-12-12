using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ModLoader.App.ViewModels;

namespace ModLoader.App;

/// <summary>
/// Proof of concept (DU19), branch poc/medicion only: the same Library measurements for main and for the new skin.
/// <c>EITOX --perf &lt;file.csv&gt;</c> shows the window, waits for the library, scrolls the list and the grid for 10 s each
/// at a fixed speed, times a search and «Seleccionar todos», writes one CSV line per measure and closes.
/// Memory and startup are measured from outside (scripts/medicion/medir-biblioteca.ps1).
/// </summary>
public static class PerfMode
{
    private const double ScrollSeconds = 10;
    private const double PixelsPerFrame = 60; // about a fast, continuous wheel

    public static async Task RunAsync(Window window, MainViewModel main, string csv)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(main);
        window.Show();
        await main.InitializeAsync();
        main.Current = main.Library;
        await WaitIdleAsync(main);
        await Task.Delay(3000); // thumbnails and the Workshop pass settle first

        var lines = new List<string> { "medida,valor,unidad" };
        var library = main.Library;
        lines.Add($"mods_visibles,{library.Items.Count},n");
        lines.Add(Line("memoria_privada_reposo", PrivateMb(), "MB"));
        foreach (var grid in new[] { false, true })
        {
            library.IsGridView = grid;
            await Task.Delay(1500);
            var name = grid ? "cuadricula" : "lista";
            var list = Find<ListBox>(window, l => AutomationProperties.GetName(l) == "Lista de mods")
                ?? throw new InvalidOperationException("No se encontró la lista de mods.");
            var scroller = Find<ScrollViewer>(list, _ => true) ?? throw new InvalidOperationException("La lista no tiene ScrollViewer.");
            var (frames, p95, slow, cpu) = await ScrollAsync(scroller);
            lines.Add(Line($"{name}_fotogramas", frames, "n"));
            lines.Add(Line($"{name}_p95_fotograma", p95, "ms"));
            lines.Add(Line($"{name}_fotogramas_mas_33ms", slow, "%"));
            lines.Add(Line($"{name}_cpu_media", cpu, "%"));
            scroller.ScrollToTop();
        }

        lines.Add(Line("memoria_privada_tras_desplazar", PrivateMb(), "MB"));

        library.IsGridView = false;
        await Task.Delay(1000);
        lines.Add(Line("busqueda", await TimeAsync(() => library.Query = "tank"), "ms"));
        lines.Add(Line("busqueda_borrar", await TimeAsync(() => library.Query = string.Empty), "ms"));
        lines.Add(Line("seleccionar_todos", await TimeAsync(() => library.SelectAllVisibleCommand.Execute(null)), "ms"));
        lines.Add(Line("deseleccionar_todos", await TimeAsync(() => library.SelectAllVisibleCommand.Execute(null)), "ms"));

        await File.WriteAllLinesAsync(csv, lines);
        window.Close();
    }

    private static double PrivateMb()
    {
        using var p = Process.GetCurrentProcess();
        return p.PrivateMemorySize64 / 1048576.0;
    }

    private static string Line(string name, double value, string unit) => string.Create(CultureInfo.InvariantCulture, $"{name},{value:0.##},{unit}");

    /// <summary>From the change until the list is laid out and drawn again.</summary>
    private static async Task<double> TimeAsync(Action change)
    {
        var sw = Stopwatch.StartNew();
        change();
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
        return sw.Elapsed.TotalMilliseconds;
    }

    private static async Task<(int Frames, double P95, double SlowPercent, double CpuPercent)> ScrollAsync(ScrollViewer scroller)
    {
        var intervals = new List<double>();
        TimeSpan? last = null;
        var down = true;
        var done = new TaskCompletionSource();
        var process = Process.GetCurrentProcess();
        var cpu0 = process.TotalProcessorTime;
        var wall = Stopwatch.StartNew();

        void OnRendering(object? sender, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime;
            if (last is { } previous && now != previous)
            {
                intervals.Add((now - previous).TotalMilliseconds);
            }

            if (last != now)
            {
                // Bounce between the ends so the 10 s always move content.
                var next = scroller.VerticalOffset + (down ? PixelsPerFrame : -PixelsPerFrame);
                if (next >= scroller.ScrollableHeight || next <= 0)
                {
                    down = !down;
                }

                scroller.ScrollToVerticalOffset(Math.Clamp(next, 0, scroller.ScrollableHeight));
            }

            last = now;
            if (wall.Elapsed.TotalSeconds >= ScrollSeconds)
            {
                CompositionTarget.Rendering -= OnRendering;
                done.TrySetResult();
            }
        }

        CompositionTarget.Rendering += OnRendering;
        await done.Task;
        process.Refresh();
        var cpu = (process.TotalProcessorTime - cpu0).TotalMilliseconds / wall.Elapsed.TotalMilliseconds / Environment.ProcessorCount * 100;
        intervals.Sort();
        var p95 = intervals.Count == 0 ? 0 : intervals[(int)Math.Ceiling(intervals.Count * 0.95) - 1];
        var slow = intervals.Count == 0 ? 0 : intervals.Count(i => i > 33) * 100.0 / intervals.Count;
        return (intervals.Count, p95, slow, cpu);
    }

    private static async Task WaitIdleAsync(MainViewModel main)
    {
        for (var i = 0; i < 240 && main.State.RunningOperations > 0; i++)
        {
            await Task.Delay(250);
        }
    }

    private static T? Find<T>(DependencyObject root, Func<T, bool> match)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t && match(t))
            {
                return t;
            }

            if (Find(child, match) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
