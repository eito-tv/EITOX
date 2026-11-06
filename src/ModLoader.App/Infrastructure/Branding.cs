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
        ("YouTube", null),
        ("Twitch", null),
        ("TikTok", null),
        ("X", null),
        ("Discord", null),
    ];

    public static string? DonationUrl => null;

    /// <summary>The profiles that have an address, in the order above.</summary>
    public static IReadOnlyList<(string Name, string Url)> UsableSocials => PublicLink.Usable(Socials);

    public static bool CanDonate => PublicLink.IsUsable(DonationUrl);

    /// <summary>Opens a link from the list above in the default browser; anything that is not https is ignored.</summary>
    public static void Open(string? url)
    {
        if (PublicLink.IsUsable(url))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(new Uri(url!).AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
    }
}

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
