using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ModLoader.Services;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Eito's public profiles and the donation page. Only real https addresses go here: a link left null has no button,
/// and filling it in shows its button with no other change.
/// </summary>
public static class Branding
{
    public const string Brand = "Eito";
    public const string Product = "EITOX";

    public static readonly IReadOnlyList<(string Name, string? Url)> Socials =
    [
        ("YouTube", "https://www.youtube.com/@eito_ttv"),
        ("Twitch", "https://www.twitch.tv/eito_ttv"),
        ("TikTok", "https://www.tiktok.com/@eito_mvp"),
        ("X", "https://x.com/Lixy_TTV"),
        ("Discord", "https://discord.gg/ReUtMYvgrx"),
    ];

    /// <summary>Donations are paused until Eito can receive payments (DU12): null keeps the button hidden.</summary>
    public static string? DonationUrl => null;

    /// <summary>Public feedback channel (an https invite to the beta channel). Null: the Feedback page asks to send it to Eito directly.</summary>
    public static string? FeedbackUrl => null;

    /// <summary>The people behind EITOX, on the Feedback page (same text as CREDITOS.md). Eito goes first: he is the creator and original author.</summary>
    public static readonly IReadOnlyList<Contributor> Team =
    [
        new("Eito", "Creador y autor original", "Idea, dirección, diseño, desarrollo, integración y pruebas.", Socials),
        new("Juan Manuel Velasco Duque", "Codesarrollador",
            "Desarrollo de correcciones y mejoras, coordinación del equipo, auditorías de código y de seguridad, revisión de cambios y diseño UI/UX: auditoría de la interfaz, propuesta de la 0.7 y accesibilidad.",
            [("GitHub", "https://github.com/JuanVelasco-tsx"), ("Instagram", "https://www.instagram.com/juanvelasco.tsx")]),
    ];

    /// <summary>The rest of the credits, under the team on the Feedback page (same text as CREDITOS.md).</summary>
    public static readonly IReadOnlyList<string> Credits =
    [
        "Herramientas de IA usadas durante el desarrollo: ChatGPT, Claude y DeepSeek, para investigar, programar, revisar y resolver problemas. Las decisiones, la integración y las pruebas se hicieron dentro del proyecto.",
        "Componentes de terceros: .NET y WPF (MIT), CommunityToolkit.Mvvm (MIT), ONNX Runtime (MIT) el modelo anime-segmentation de SkyTNT (Apache-2.0) y RAD Video Tools de Epic Games (para Fondos); estos dos se descargan aparte. Detalle en THIRD-PARTY-NOTICES.",
        "EITOX es un proyecto independiente: no es un producto oficial de Valve ni de Turtle Rock Studios. Left 4 Dead 2 y Steam son marcas de Valve Corporation.",
    ];

    /// <summary>The profiles that have an address, in the order above.</summary>
    public static IReadOnlyList<(string Name, string Url)> UsableSocials => PublicLink.Usable(Socials);

    public static bool CanDonate => PublicLink.IsUsable(DonationUrl);

    /// <summary>Opens a link from the list above in the default browser; anything that is not https is ignored.</summary>
    public static void Open(string? url)
    {
        if (PublicLink.IsUsable(url))
        {
            ExternalApps.OpenUrl(new Uri(url!));
        }
    }
}

/// <summary>One person in the credits. Links follow the same rule as <see cref="Branding.Socials"/>: only https ones get a button.</summary>
public sealed record Contributor(string Name, string Role, string Summary, IReadOnlyList<(string Name, string? Url)> Links);

/// <summary>Reads the icon embedded in the installed game's executable, so EITOX never ships Valve artwork.</summary>
public static class GameIconLoader
{
    public static ImageSource? Load(string exePath, int size = 64)
    {
        if (!File.Exists(exePath) || SHDefExtractIconW(exePath, 0, 0, out var large, out var small, (uint)(size | (16 << 16))) != 0)
        {
            return null;
        }

        try
        {
            if (large == IntPtr.Zero)
            {
                return null;
            }

            var source = Imaging.CreateBitmapSourceFromHIcon(large, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            if (large != IntPtr.Zero)
            {
                DestroyIcon(large);
            }

            if (small != IntPtr.Zero)
            {
                DestroyIcon(small);
            }
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHDefExtractIconW(string pszIconFile, int iIndex, uint uFlags, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIconSize);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}

/// <summary>Dark title bar in the EITOX base colour (Windows 11; ignored where unsupported).</summary>
public static class TitleBar
{
    public static void ApplyDark(Window window, Color caption)
    {
        ArgumentNullException.ThrowIfNull(window);
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        var on = 1;
        _ = DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));
        var colorRef = caption.R | (caption.G << 8) | (caption.B << 16);
        _ = DwmSetWindowAttribute(hwnd, 35, ref colorRef, sizeof(int));
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
