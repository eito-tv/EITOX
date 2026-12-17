#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
// Lists what Narrator would announce on its own (LiveRegionChanged events) while one EITOX build runs.
// Usage, with EITOX_DATA, L4D2_DIR and EITOX_SCREENSHOT_SIZE pointing at the sandbox:
//   dotnet run scripts/pruebas/escuchar-avisos.cs -- <EITOX.exe> --screenshots <folder>
// --screenshots shows one toast; a build that announces notices prints it here.
using System.Diagnostics;
using System.Windows.Automation;

var events = new List<(int Pid, string Name)>();
Automation.AddAutomationEventHandler(AutomationElementIdentifiers.LiveRegionChangedEvent, AutomationElement.RootElement, TreeScope.Descendants,
    (s, _) => { var el = (AutomationElement)s; lock (events) events.Add((el.Current.ProcessId, el.Current.Name)); });

using var p = Process.Start(new ProcessStartInfo(args[0], args[1..]) { UseShellExecute = false })!;
p.WaitForExit();
Thread.Sleep(1000);
Automation.RemoveAllEventHandlers();

var mine = events.Where(e => e.Pid == p.Id).ToList();
Console.WriteLine($"Avisos anunciados: {mine.Count}");
foreach (var e in mine) Console.WriteLine($"  {e.Name}");
