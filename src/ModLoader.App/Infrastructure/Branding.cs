using ModLoader.Core;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ModLoader.Services;
using ModLoader.Sprays;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Eito's public profiles, the same as on his page, and the donation page. Only real https addresses go here: a link left
/// null has no button, and filling it in shows its button with no other change.
/// </summary>
public static class Branding
{
    public const string Brand = "Eito";
    public const string Product = "EITOX";

    /// <summary>
    /// The first five are the main ones: «Inicio» has room for them. Steam is missing because its address is the number of
    /// his account, which does not go to git (DU35); his page has it.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, string? Url)> Socials =
    [
        ("YouTube", "https://www.youtube.com/@eito_ttv"),
        ("Twitch", "https://www.twitch.tv/eito_ttv"),
        ("TikTok", "https://www.tiktok.com/@eito_mvp"),
        ("X", "https://x.com/Lixy_TTV"),
        ("Discord", "https://discord.gg/ReUtMYvgrx"),
        ("Instagram", "https://www.instagram.com/edwin_eito"),
        ("GitHub", "https://github.com/eito-tv"),
        ("Spotify", "https://open.spotify.com/user/mwsxfj27v8s7nly1zycgg9m4a"),
        ("Xbox", "https://www.xbox.com/play/user/Eito%20TTV"),
        (Lang.T("Mi página"), "https://eito-tv.github.io"),
    ];

    private static readonly Lazy<RgbaImage> Picture = new(() => WicImageLoader.ToRgba(new BitmapImage(new Uri("pack://application:,,,/Assets/eito-rgb.png"))));

    /// <summary>The round logo, for the corner of what the player makes.</summary>
    public static RgbaImage Logo => Picture.Value;

    /// <summary>«Agradéceme aquí»: Eito's own page of PayPal (DU41). Null hides the buttons.</summary>
    public static string? DonationUrl => "https://paypal.me/javierhernandez1886";

    /// <summary>Public feedback channel (an https invite to the beta channel). Null: the Feedback page asks to send it to Eito directly.</summary>
    public static string? FeedbackUrl => null;

    /// <summary>The people behind EITOX, on the Feedback page (same text as CREDITOS.md). Eito goes first: he is the creator and original author.</summary>
    public static readonly IReadOnlyList<Contributor> Team =
    [
        new("Eito", Lang.T("Creador y autor original"), Lang.T("Idea, dirección, diseño, desarrollo, integración y pruebas."), Socials),
        new("Juan Manuel Velasco Duque", Lang.T("Codesarrollador"),
            Lang.T("Desarrollo de correcciones y mejoras, coordinación del equipo, auditorías de código y de seguridad, revisión de cambios y diseño UI/UX: auditoría de la interfaz, propuesta de la 0.7 y accesibilidad."),
            [("GitHub", "https://github.com/JuanVelasco-tsx"), ("Instagram", "https://www.instagram.com/juanvelasco.tsx"), ("TikTok", "https://www.tiktok.com/@juanvelasco.tsx"), ("Steam", "https://steamcommunity.com/id/JuanVelasco-tsx")]),
    ];

    /// <summary>The rest of the credits, under the team on the Feedback page (same text as CREDITOS.md).</summary>
    public static readonly IReadOnlyList<string> Credits =
    [
        Lang.T("Herramientas de IA usadas durante el desarrollo: ChatGPT, Claude y DeepSeek, para investigar, programar, revisar y resolver problemas. Las decisiones, la integración y las pruebas se hicieron dentro del proyecto."),
        Lang.T("Componentes de terceros: .NET y WPF (MIT), CommunityToolkit.Mvvm (MIT), NAudio (MIT), fuentes Rubik y Silkscreen (SIL OFL 1.1), ONNX Runtime (MIT) el modelo anime-segmentation de SkyTNT (Apache-2.0) y RAD Video Tools de Epic Games (para Fondos); estos dos se descargan aparte. Detalle en THIRD-PARTY-NOTICES."),
        Lang.T("EITOX es un proyecto independiente: no es un producto oficial de Valve ni de Turtle Rock Studios. Left 4 Dead 2 y Steam son marcas de Valve Corporation."),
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

/// <summary>
/// Icon and colour of each social network, by the name used in <see cref="Branding"/>. Paths: Simple Icons 16.41 (CC0;
/// Xbox, from 12.4), 24×24; the one of his page is drawn here. Each brand's own colour; black logos (TikTok, X, GitHub, Steam) go
/// white, as their guidelines allow on dark backgrounds. Every colour keeps 3:1 against the cards. A name not listed gets no icon.
/// </summary>
public static class SocialIcons
{
    private static readonly Dictionary<string, (string Color, string Path)> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["YouTube"] = ("#FF0000", "M23.498 6.186a3.016 3.016 0 0 0-2.122-2.136C19.505 3.545 12 3.545 12 3.545s-7.505 0-9.377.505A3.017 3.017 0 0 0 .502 6.186C0 8.07 0 12 0 12s0 3.93.502 5.814a3.016 3.016 0 0 0 2.122 2.136c1.871.505 9.376.505 9.376.505s7.505 0 9.377-.505a3.015 3.015 0 0 0 2.122-2.136C24 15.93 24 12 24 12s0-3.93-.502-5.814zM9.545 15.568V8.432L15.818 12l-6.273 3.568z"),
        ["Twitch"] = ("#9146FF", "M11.571 4.714h1.715v5.143H11.57zm4.715 0H18v5.143h-1.714zM6 0L1.714 4.286v15.428h5.143V24l4.286-4.286h3.428L22.286 12V0zm14.571 11.143l-3.428 3.428h-3.429l-3 3v-3H6.857V1.714h13.714Z"),
        ["TikTok"] = ("#FFFFFF", "M12.525.02c1.31-.02 2.61-.01 3.91-.02.08 1.53.63 3.09 1.75 4.17 1.12 1.11 2.7 1.62 4.24 1.79v4.03c-1.44-.05-2.89-.35-4.2-.97-.57-.26-1.1-.59-1.62-.93-.01 2.92.01 5.84-.02 8.75-.08 1.4-.54 2.79-1.35 3.94-1.31 1.92-3.58 3.17-5.91 3.21-1.43.08-2.86-.31-4.08-1.03-2.02-1.19-3.44-3.37-3.65-5.71-.02-.5-.03-1-.01-1.49.18-1.9 1.12-3.72 2.58-4.96 1.66-1.44 3.98-2.13 6.15-1.72.02 1.48-.04 2.96-.04 4.44-.99-.32-2.15-.23-3.02.37-.63.41-1.11 1.04-1.36 1.75-.21.51-.15 1.07-.14 1.61.24 1.64 1.82 3.02 3.5 2.87 1.12-.01 2.19-.66 2.77-1.61.19-.33.4-.67.41-1.06.1-1.79.06-3.57.07-5.36.01-4.03-.01-8.05.02-12.07z"),
        ["X"] = ("#FFFFFF", "M14.234 10.162 22.977 0h-2.072l-7.591 8.824L7.251 0H.258l9.168 13.343L.258 24H2.33l8.016-9.318L16.749 24h6.993zm-2.837 3.299-.929-1.329L3.076 1.56h3.182l5.965 8.532.929 1.329 7.754 11.09h-3.182z"),
        ["Discord"] = ("#5865F2", "M20.317 4.3698a19.7913 19.7913 0 00-4.8851-1.5152.0741.0741 0 00-.0785.0371c-.211.3753-.4447.8648-.6083 1.2495-1.8447-.2762-3.68-.2762-5.4868 0-.1636-.3933-.4058-.8742-.6177-1.2495a.077.077 0 00-.0785-.037 19.7363 19.7363 0 00-4.8852 1.515.0699.0699 0 00-.0321.0277C.5334 9.0458-.319 13.5799.0992 18.0578a.0824.0824 0 00.0312.0561c2.0528 1.5076 4.0413 2.4228 5.9929 3.0294a.0777.0777 0 00.0842-.0276c.4616-.6304.8731-1.2952 1.226-1.9942a.076.076 0 00-.0416-.1057c-.6528-.2476-1.2743-.5495-1.8722-.8923a.077.077 0 01-.0076-.1277c.1258-.0943.2517-.1923.3718-.2914a.0743.0743 0 01.0776-.0105c3.9278 1.7933 8.18 1.7933 12.0614 0a.0739.0739 0 01.0785.0095c.1202.099.246.1981.3728.2924a.077.077 0 01-.0066.1276 12.2986 12.2986 0 01-1.873.8914.0766.0766 0 00-.0407.1067c.3604.698.7719 1.3628 1.225 1.9932a.076.076 0 00.0842.0286c1.961-.6067 3.9495-1.5219 6.0023-3.0294a.077.077 0 00.0313-.0552c.5004-5.177-.8382-9.6739-3.5485-13.6604a.061.061 0 00-.0312-.0286zM8.02 15.3312c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9555-2.4189 2.157-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.9555 2.4189-2.1569 2.4189zm7.9748 0c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9554-2.4189 2.1569-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.946 2.4189-2.1568 2.4189Z"),
        ["GitHub"] = ("#FFFFFF", "M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61C4.422 18.07 3.633 17.7 3.633 17.7c-1.087-.744.084-.729.084-.729 1.205.084 1.838 1.236 1.838 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.22 0 1.606-.015 2.896-.015 3.286 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12"),
        ["Instagram"] = ("#FF0069", "M7.0301.084c-1.2768.0602-2.1487.264-2.911.5634-.7888.3075-1.4575.72-2.1228 1.3877-.6652.6677-1.075 1.3368-1.3802 2.127-.2954.7638-.4956 1.6365-.552 2.914-.0564 1.2775-.0689 1.6882-.0626 4.947.0062 3.2586.0206 3.6671.0825 4.9473.061 1.2765.264 2.1482.5635 2.9107.308.7889.72 1.4573 1.388 2.1228.6679.6655 1.3365 1.0743 2.1285 1.38.7632.295 1.6361.4961 2.9134.552 1.2773.056 1.6884.069 4.9462.0627 3.2578-.0062 3.668-.0207 4.9478-.0814 1.28-.0607 2.147-.2652 2.9098-.5633.7889-.3086 1.4578-.72 2.1228-1.3881.665-.6682 1.0745-1.3378 1.3795-2.1284.2957-.7632.4966-1.636.552-2.9124.056-1.2809.0692-1.6898.063-4.948-.0063-3.2583-.021-3.6668-.0817-4.9465-.0607-1.2797-.264-2.1487-.5633-2.9117-.3084-.7889-.72-1.4568-1.3876-2.1228C21.2982 1.33 20.628.9208 19.8378.6165 19.074.321 18.2017.1197 16.9244.0645 15.6471.0093 15.236-.005 11.977.0014 8.718.0076 8.31.0215 7.0301.0839m.1402 21.6932c-1.17-.0509-1.8053-.2453-2.2287-.408-.5606-.216-.96-.4771-1.3819-.895-.422-.4178-.6811-.8186-.9-1.378-.1644-.4234-.3624-1.058-.4171-2.228-.0595-1.2645-.072-1.6442-.079-4.848-.007-3.2037.0053-3.583.0607-4.848.05-1.169.2456-1.805.408-2.2282.216-.5613.4762-.96.895-1.3816.4188-.4217.8184-.6814 1.3783-.9003.423-.1651 1.0575-.3614 2.227-.4171 1.2655-.06 1.6447-.072 4.848-.079 3.2033-.007 3.5835.005 4.8495.0608 1.169.0508 1.8053.2445 2.228.408.5608.216.96.4754 1.3816.895.4217.4194.6816.8176.9005 1.3787.1653.4217.3617 1.056.4169 2.2263.0602 1.2655.0739 1.645.0796 4.848.0058 3.203-.0055 3.5834-.061 4.848-.051 1.17-.245 1.8055-.408 2.2294-.216.5604-.4763.96-.8954 1.3814-.419.4215-.8181.6811-1.3783.9-.4224.1649-1.0577.3617-2.2262.4174-1.2656.0595-1.6448.072-4.8493.079-3.2045.007-3.5825-.006-4.848-.0608M16.953 5.5864A1.44 1.44 0 1 0 18.39 4.144a1.44 1.44 0 0 0-1.437 1.4424M5.8385 12.012c.0067 3.4032 2.7706 6.1557 6.173 6.1493 3.4026-.0065 6.157-2.7701 6.1506-6.1733-.0065-3.4032-2.771-6.1565-6.174-6.1498-3.403.0067-6.156 2.771-6.1496 6.1738M8 12.0077a4 4 0 1 1 4.008 3.9921A3.9996 3.9996 0 0 1 8 12.0077"),
        ["Spotify"] = ("#1ED760", "M12 0C5.4 0 0 5.4 0 12s5.4 12 12 12 12-5.4 12-12S18.66 0 12 0zm5.521 17.34c-.24.359-.66.48-1.021.24-2.82-1.74-6.36-2.101-10.561-1.141-.418.122-.779-.179-.899-.539-.12-.421.18-.78.54-.9 4.56-1.021 8.52-.6 11.64 1.32.42.18.479.659.301 1.02zm1.44-3.3c-.301.42-.841.6-1.262.3-3.239-1.98-8.159-2.58-11.939-1.38-.479.12-1.02-.12-1.14-.6-.12-.48.12-1.021.6-1.141C9.6 9.9 15 10.561 18.72 12.84c.361.181.54.78.241 1.2zm.12-3.36C15.24 8.4 8.82 8.16 5.16 9.301c-.6.179-1.2-.181-1.38-.721-.18-.601.18-1.2.72-1.381 4.26-1.26 11.28-1.02 15.721 1.621.539.3.719 1.02.419 1.56-.299.421-1.02.599-1.559.3z"),
        ["Steam"] = ("#FFFFFF", "M11.979 0C5.678 0 .511 4.86.022 11.037l6.432 2.658c.545-.371 1.203-.59 1.912-.59.063 0 .125.004.188.006l2.861-4.142V8.91c0-2.495 2.028-4.524 4.524-4.524 2.494 0 4.524 2.031 4.524 4.527s-2.03 4.525-4.524 4.525h-.105l-4.076 2.911c0 .052.004.105.004.159 0 1.875-1.515 3.396-3.39 3.396-1.635 0-3.016-1.173-3.331-2.727L.436 15.27C1.862 20.307 6.486 24 11.979 24c6.627 0 11.999-5.373 11.999-12S18.605 0 11.979 0zM7.54 18.21l-1.473-.61c.262.543.714.999 1.314 1.25 1.297.539 2.793-.076 3.332-1.375.263-.63.264-1.319.005-1.949s-.75-1.121-1.377-1.383c-.624-.26-1.29-.249-1.878-.03l1.523.63c.956.4 1.409 1.5 1.009 2.455-.397.957-1.497 1.41-2.454 1.012H7.54zm11.415-9.303c0-1.662-1.353-3.015-3.015-3.015-1.665 0-3.015 1.353-3.015 3.015 0 1.665 1.35 3.015 3.015 3.015 1.663 0 3.015-1.35 3.015-3.015zm-5.273-.005c0-1.252 1.013-2.266 2.265-2.266 1.249 0 2.266 1.014 2.266 2.266 0 1.251-1.017 2.265-2.266 2.265-1.253 0-2.265-1.014-2.265-2.265z"),
        ["Xbox"] = ("#2BD65A", "M4.102 21.033C6.211 22.881 8.977 24 12 24c3.026 0 5.789-1.119 7.902-2.967 1.877-1.912-4.316-8.709-7.902-11.417-3.582 2.708-9.779 9.505-7.898 11.417zm11.16-14.406c2.5 2.961 7.484 10.313 6.076 12.912C23.002 17.48 24 14.861 24 12.004c0-3.34-1.365-6.362-3.57-8.536 0 0-.027-.022-.082-.042-.063-.022-.152-.045-.281-.045-.592 0-1.985.434-4.805 3.246zM3.654 3.426c-.057.02-.082.041-.086.042C1.365 5.642 0 8.664 0 12.004c0 2.854.998 5.473 2.661 7.533-1.401-2.605 3.579-9.951 6.08-12.91-2.82-2.813-4.216-3.245-4.806-3.245-.131 0-.223.021-.281.046v-.002zM12 3.551S9.055 1.828 6.755 1.746c-.903-.033-1.454.295-1.521.339C7.379.646 9.659 0 11.984 0H12c2.334 0 4.605.646 6.766 2.085-.068-.046-.615-.372-1.52-.339C14.946 1.828 12 3.545 12 3.545v.006z"),
        [Lang.T("Mi página")] = ("#00E5FF", "M0 2H24V22H0Z M2 9H22V20H2Z M3 4H6V7H3Z M8 4H11V7H8Z M13 4H21V7H13Z M4 11H12V18H4Z M14 11H20V13H14Z M14 15H20V17H14Z"),
    };

    public static Geometry? Icon(string name)
    {
        if (!Known.TryGetValue(name, out var known))
        {
            return null;
        }

        var geometry = Geometry.Parse(known.Path);
        geometry.Freeze();
        return geometry;
    }

    public static Brush? Brand(string name) => Known.TryGetValue(name, out var known) ? Paint(known.Color) : null;

    /// <summary>The colour of the edge of its button: the brand's, also for the ones with a white logo.</summary>
    public static Brush? Edge(string name) => name switch
    {
        "TikTok" => Paint("#25F4EE"),
        "X" => Paint("#000000"),
        _ => Brand(name),
    };

    /// <summary>A second line inside the edge, for the two brands that are black; none for the rest.</summary>
    public static Brush Inner(string name) => name switch
    {
        "TikTok" => Paint("#000000"),
        "X" => Paint("#5A5A66"),
        _ => Brushes.Transparent,
    };

    private static SolidColorBrush Paint(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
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
