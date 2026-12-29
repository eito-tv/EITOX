using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ModLoader.App.ViewModels;
using ModLoader.Services.Sounds;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The sounds of the interface, from the player's own game (<see cref="GameSounds"/>). Every button sounds by itself; a style
/// or a button picks another sound with <c>inf:Sfx.Click</c>, and <c>inf:Sfx.Hover="True"</c> makes it answer to the pointer.
/// Silent when Ajustes says so, while the game is open, and when the game or its files are missing.
/// </summary>
public static class Sfx
{
    public static readonly DependencyProperty ClickProperty = DependencyProperty.RegisterAttached("Click", typeof(UiSound?), typeof(Sfx), new PropertyMetadata(null));
    public static readonly DependencyProperty HoverProperty = DependencyProperty.RegisterAttached("Hover", typeof(bool), typeof(Sfx), new PropertyMetadata(false));

    private static readonly Lock Gate = new();
    private static readonly Dictionary<UiSound, WavClip?> Clips = [];
    private static readonly Dictionary<UiSound, long> LastPlayed = [];
    private static AppState? _state;
    private static string? _root;

    public static UiSound? GetClick(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (UiSound?)element.GetValue(ClickProperty);
    }

    public static void SetClick(DependencyObject element, UiSound? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(ClickProperty, value);
    }

    public static bool GetHover(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(HoverProperty);
    }

    public static void SetHover(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(HoverProperty, value);
    }

    /// <summary>Once, when the app starts. Reading the files happens in the background.</summary>
    public static void Start(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        state.Sound += Play;
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler((sender, e) =>
        {
            if (ReferenceEquals(sender, e.OriginalSource))
            {
                Play(SoundOf((ButtonBase)sender));
            }
        }));
        EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.MouseEnterEvent, new MouseEventHandler((sender, _) =>
        {
            if (GetHover((ButtonBase)sender))
            {
                Play(UiSound.Hover);
            }
        }));
        // A tab or a picture of a list: only when the player picks it, not when the page fills the list.
        EventManager.RegisterClassHandler(typeof(ListBoxItem), ListBoxItem.SelectedEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is ListBoxItem { IsMouseOver: true } or ListBoxItem { IsKeyboardFocusWithin: true } && GetClick((ListBoxItem)sender) is { } sound)
            {
                Play(sound);
            }
        }));
        _ = Task.Run(() =>
        {
            foreach (var sound in Enum.GetValues<UiSound>())
            {
                Clip(sound);
            }
        });
    }

    /// <summary>Plays now, over whatever is already sounding. The same sound twice at the same moment is played once.</summary>
    public static void Play(UiSound sound)
    {
        if (_state is not { GameRunning: false } state || !state.Context.Settings.Sounds)
        {
            return;
        }

        var now = Environment.TickCount64;
        if (LastPlayed.TryGetValue(sound, out var last) && now - last < 60)
        {
            return;
        }

        LastPlayed[sound] = now;
        var volume = state.Context.Settings.SoundVolumeOrDefault() / 100d * GameSounds.Level(sound);
        _ = Task.Run(() =>
        {
            if (volume > 0 && Clip(sound) is { } clip)
            {
                WaveOut.Play(clip.ToPcm(volume), clip.Channels, clip.SampleRate);
            }
        });
    }

    private static UiSound SoundOf(ButtonBase button) => (GetClick(button), button) switch
    {
        (UiSound.Load, ToggleButton { IsChecked: not true }) => UiSound.Unload,
        ({ } chosen, _) => chosen,
        (_, ToggleButton) => UiSound.Switch,
        (_, Button { IsCancel: true }) => UiSound.Back,
        _ => UiSound.Click,
    };

    private static WavClip? Clip(UiSound sound)
    {
        var root = _state?.Context.GameServices?.Game.Root;
        lock (Gate)
        {
            if (_root != root)
            {
                _root = root;
                Clips.Clear();
            }

            return Clips.TryGetValue(sound, out var clip) ? clip : Clips[sound] = GameSounds.Load(root, sound);
        }
    }
}

/// <summary>Plays 16-bit samples through Windows (waveOut). Windows mixes the voices; each call waits for its own to finish.</summary>
internal static class WaveOut
{
    private const int MaxVoices = 8;
    private const uint Mapper = 0xFFFFFFFF;
    private const uint CallbackEvent = 0x00050000;
    private const uint Done = 1;
    private static int _voices;

    /// <summary>Call it from a background thread. Without a sound card, or with too many voices, nothing sounds.</summary>
    public static void Play(byte[] pcm, int channels, int sampleRate)
    {
        if (Interlocked.Increment(ref _voices) > MaxVoices)
        {
            Interlocked.Decrement(ref _voices);
            return;
        }

        var format = new WaveFormat
        {
            Tag = 1,
            Channels = (ushort)channels,
            SamplesPerSec = (uint)sampleRate,
            AvgBytesPerSec = (uint)(sampleRate * channels * 2),
            BlockAlign = (ushort)(channels * 2),
            BitsPerSample = 16,
        };
        using var signal = new AutoResetEvent(false);
        var device = IntPtr.Zero;
        var header = IntPtr.Zero;
        var data = GCHandle.Alloc(pcm, GCHandleType.Pinned);
        var size = Marshal.SizeOf<WaveHeader>();
        try
        {
            if (waveOutOpen(out device, Mapper, ref format, signal.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CallbackEvent) != 0)
            {
                device = IntPtr.Zero;
                return;
            }

            header = Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(new WaveHeader { Data = data.AddrOfPinnedObject(), BufferLength = (uint)pcm.Length }, header, false);
            if (waveOutPrepareHeader(device, header, (uint)size) != 0 || waveOutWrite(device, header, (uint)size) != 0)
            {
                return;
            }

            // No clip lasts more than a few seconds: the limit only covers a sound card that disappears halfway.
            for (var waited = 0; waited < 40 && (Marshal.PtrToStructure<WaveHeader>(header).Flags & Done) == 0; waited++)
            {
                signal.WaitOne(250);
            }
        }
        finally
        {
            if (device != IntPtr.Zero)
            {
                _ = waveOutReset(device);
                if (header != IntPtr.Zero)
                {
                    _ = waveOutUnprepareHeader(device, header, (uint)size);
                }

                _ = waveOutClose(device);
            }

            Marshal.FreeHGlobal(header);
            data.Free();
            Interlocked.Decrement(ref _voices);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        public ushort Tag;
        public ushort Channels;
        public uint SamplesPerSec;
        public uint AvgBytesPerSec;
        public ushort BlockAlign;
        public ushort BitsPerSample;
        public ushort Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public uint BufferLength;
        public uint BytesRecorded;
        public IntPtr User;
        public uint Flags;
        public uint Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutOpen(out IntPtr device, uint id, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, uint size);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutWrite(IntPtr device, IntPtr header, uint size);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, uint size);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutReset(IntPtr device);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutClose(IntPtr device);
}
