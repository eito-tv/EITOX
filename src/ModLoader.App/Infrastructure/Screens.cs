using System.Runtime.InteropServices;

namespace ModLoader.App.Infrastructure;

/// <summary>What Windows says about the main screen.</summary>
public static class Screens
{
    private const int CurrentSettings = -1;

    /// <summary>Images per second it shows; 60 when Windows does not say.</summary>
    public static int RefreshRate()
    {
        var mode = new DisplayMode { Size = (short)Marshal.SizeOf<DisplayMode>() };
        return EnumDisplaySettingsW(null, CurrentSettings, ref mode) && mode.Frequency > 1 ? mode.Frequency : 60; // 0 and 1: «the default one»
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettingsW(string? device, int mode, ref DisplayMode result);

    /// <summary>DEVMODEW, with the parts that are not used as blanks.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DisplayMode
    {
        [FieldOffset(68)]
        public short Size;

        [FieldOffset(184)]
        public int Frequency;
    }
}
