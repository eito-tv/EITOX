#:project ../../src/ModLoader.Vpk/ModLoader.Vpk.csproj
#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ModLoader.Vpk;

// Proof of concept (DU19): a fake L4D2 game folder with N generated addons, to measure the Library the same way on
// every branch. Same seed, same addons. Nothing from third parties: titles, files and thumbnails are generated here.
// Usage: dotnet run scripts/pruebas/generar-biblioteca.cs -- <gameinfo.txt de una copia del juego> <carpeta nueva> <N>
// Then: L4D2_DIR=<carpeta nueva> and a fresh EITOX_DATA. Never point it at the real game.
var gameinfo = args[0];
var root = Path.GetFullPath(args[1]);
var count = int.Parse(args[2], CultureInfo.InvariantCulture);
if (root.Contains(@"steamapps\common", StringComparison.OrdinalIgnoreCase) || (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any()))
{
    Console.Error.WriteLine("La carpeta debe ser nueva o estar vacía, y no estar dentro de steamapps\\common.");
    return 1;
}

var game = Path.Combine(root, "left4dead2");
var addons = Path.Combine(game, "addons");
var workshop = Path.Combine(addons, "workshop");
Directory.CreateDirectory(workshop);
File.Copy(gameinfo, Path.Combine(game, "gameinfo.txt"));

var rng = new Random(42);
string[] words = ["Tank", "Witch", "Hunter", "Smoker", "Boomer", "Charger", "Jockey", "Spitter", "Rifle", "Escopeta", "Coach", "Ellis",
    "Nick", "Rochelle", "Zoey", "Francis", "Louis", "Bill", "HUD", "Linterna", "Sonido", "Mapa", "Granada", "Katana", "Molotov", "Neón"];
string[] authors = ["Eito", "Rocha", "SurvivorFan", "MapMaker99", "Kaz", "zombie_lab", "Valentina R.", "TheLongAuthorNameThatKeepsGoing"];
string[] survivors = ["coach", "gambler", "mechanic", "producer", "namvet", "teenangst", "biker", "manager"];
Color[] palette = [Colors.SteelBlue, Colors.IndianRed, Colors.SeaGreen, Colors.DarkGoldenrod, Colors.SlateBlue, Colors.Teal, Colors.Sienna, Colors.DimGray];

// WPF draws the thumbnails, and it needs an STA thread.
var worker = new Thread(Generate);
worker.SetApartmentState(ApartmentState.STA);
worker.Start();
worker.Join();
Console.WriteLine($"{count} addons en {addons}");
return 0;

void Generate()
{
for (var i = 0; i < count; i++)
{
    var kind = i % 6; // skin, arma, sonido, script (advertencia), campaña (solo campaña), interfaz
    var title = string.Join(' ', Enumerable.Range(0, 2 + rng.Next(3)).Select(_ => words[rng.Next(words.Length)])) + $" #{i + 1}";
    if (i % 17 == 0)
    {
        title += " — edición extendida con texturas en alta resolución, sonidos nuevos y compatibilidad con Versus";
    }

    var files = new List<VpkSourceFile>
    {
        VpkSourceFile.FromBytes("addoninfo.txt", Encoding.UTF8.GetBytes(
            $"\"AddonInfo\"\n{{\n\taddontitle \"{title}\"\n\taddonauthor \"{authors[rng.Next(authors.Length)]}\"\n\taddondescription \"Mod generado para medir la Biblioteca.\"\n\taddonversion 1.0\n}}\n")),
    };
    var tag = $"m{i:0000}";
    var survivor = survivors[rng.Next(survivors.Length)];
    files.AddRange(kind switch
    {
        0 => [Blob($"models/survivors/survivor_{survivor}.mdl", 4096), Blob($"materials/models/survivors/{survivor}/{tag}.vtf", 32768)],
        1 => [Blob($"models/v_models/v_{tag}.mdl", 4096), Blob($"materials/models/v_models/{tag}.vtf", 32768)],
        2 => [Blob($"sound/weapons/{tag}/fire_1.wav", 65536)],
        3 => [Blob($"scripts/vscripts/{tag}.nut", 512)],
        4 => [Blob($"missions/{tag}.txt", 256), Blob($"maps/{tag}.bsp", 65536)],
        _ => [Blob($"materials/vgui/hud/{tag}.vtf", 16384)],
    });

    // One in five comes from the Workshop (ids far above any real one, so Steam finds nothing), the rest are local.
    var isWorkshop = i % 5 == 0;
    var baseName = isWorkshop ? Path.Combine(workshop, (9_000_000_000UL + (ulong)i).ToString(CultureInfo.InvariantCulture)) : Path.Combine(addons, tag);
    VpkWriter.Write(baseName + ".vpk", files);
    File.WriteAllBytes(baseName + ".jpg", Thumbnail(title, palette[i % palette.Length], i));
}
}

static VpkSourceFile Blob(string path, int size) => VpkSourceFile.FromBytes(path, new byte[size]);

// A plain 640x360 JPEG with the title, about the size of a Workshop preview.
static byte[] Thumbnail(string text, Color color, int seed)
{
    var visual = new DrawingVisual();
    using (var dc = visual.RenderOpen())
    {
        dc.DrawRectangle(new SolidColorBrush(color), null, new Rect(0, 0, 640, 360));
        // Busy shapes so the JPEG weighs about what a real preview does (a flat colour compresses to almost nothing).
        var dots = new Random(seed);
        for (var d = 0; d < 400; d++)
        {
            var brush = new SolidColorBrush(Color.FromArgb(160, (byte)dots.Next(256), (byte)dots.Next(256), (byte)dots.Next(256)));
            dc.DrawEllipse(brush, null, new Point(dots.Next(640), dots.Next(360)), 4 + dots.Next(30), 4 + dots.Next(30));
        }

        var label = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 34, Brushes.White, 1.0)
        { MaxTextWidth = 580 };
        dc.DrawText(label, new Point(30, 30));
    }

    var bmp = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
    bmp.Render(visual);
    var enc = new JpegBitmapEncoder { QualityLevel = 85 };
    enc.Frames.Add(BitmapFrame.Create(bmp));
    using var ms = new MemoryStream();
    enc.Save(ms);
    return ms.ToArray();
}
