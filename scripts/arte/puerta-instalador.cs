#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:project ../../src/ModLoader.App/ModLoader.App.csproj
// Films the door of the safe room, the same one EITOX opens with, for the installer (installer/EITOX.iss draws the frames).
// Usage: dotnet run scripts/arte/puerta-instalador.cs -- <folder> [en]     then: python scripts/arte/instalador.py <folder>
// Writes raw BGRA frames of 300x270 (the right part of the room; the installer puts its panel on the left):
//   cerrada.raw  a loop with the red light       abre.raw  the green light and the door that swings
//   abierta.raw  a loop with The Parish outside
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Core;

const int Fps = 24, Left = 180, Width = PixelCanvas.Width - Left;
const double Loop = 4, OpenLoop = 3, Swings = 0.45, Wide = 1.35;

_ = Application.ResourceAssembly;                                 // wakes up WPF, or it does not know its own addresses
var folder = Directory.CreateDirectory(args[0]).FullName;
Lang.Use(args.Length > 1 ? args[1] : null);                       // the sign of the exit
var room = new SafeRoom();
room.Load();
var outside = LivingScenes.All[0];                                // The Parish, the one EITOX opens with
outside.Load();
PixelCanvas inside = new(), street = new();

Film("cerrada.raw", (int)(Loop * Fps), k => k / (double)Fps, Loop, (t, _) => Shot(t, false, 0, 1));
Film("abre.raw", (int)(1.6 * Fps), k => k / (double)Fps, 0, (t, _) =>
{
    var swing = Math.Clamp((t - Swings) / (Wide - Swings), 0, 1);
    return Shot(t, true, 1 - Math.Pow(1 - swing, 3), 1 - Math.Clamp((t - Swings - 0.1) / 0.9, 0, 1));
});
Film("abierta.raw", (int)(OpenLoop * Fps), k => 1.6 + (k / (double)Fps), OpenLoop, (t, _) => Shot(t, true, 1, 0));

uint[] Shot(double t, bool unlocked, double open, double daylight)
{
    outside.Render(street, t + 6);
    room.Render(inside, t + 4, unlocked, open, daylight, music: false);
    var shot = new uint[Width * PixelCanvas.Height];
    for (var i = 0; i < shot.Length; i++)
    {
        var at = (i / Width * PixelCanvas.Width) + Left + (i % Width);
        var over = inside.Pixels[at];
        var alpha = over >> 24;                                   // less than 255 only in the gap of the door
        shot[i] = alpha == 255 ? over : PixelCanvas.Mix(street.Pixels[at], 0xFFFFF0D0, (int)alpha);
    }

    return shot;
}

// A loop has no seam: its last moments melt into the ones before the first.
void Film(string name, int frames, Func<int, double> when, double loop, Func<double, int, uint[]> shot)
{
    const int Melt = 14;
    using var file = File.Create(Path.Combine(folder, name));
    for (var k = 0; k < frames; k++)
    {
        var picture = shot(when(k), k);
        if (loop > 0 && k >= frames - Melt)
        {
            var next = shot(when(k) - loop, k);
            var alpha = (k - (frames - Melt) + 1) * 256 / (Melt + 1);
            for (var i = 0; i < picture.Length; i++)
            {
                picture[i] = PixelCanvas.Mix(picture[i], next[i], alpha);
            }
        }

        file.Write(MemoryMarshal.AsBytes(picture.AsSpan()));
    }
}
