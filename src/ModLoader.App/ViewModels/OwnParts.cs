using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>A slider of an editor. <see cref="Show"/> moves it without telling, for what is undone or opened.</summary>
public sealed class Dial(string label, int from, int to, string unit, Action<int> changed) : ObservableObject
{
    private int _value;

    public string Label { get; } = label;
    public int From { get; } = from;
    public int To { get; } = to;

    public int Value
    {
        get => _value;
        set
        {
            if (value != _value)
            {
                Show(value);
                changed(value);
            }
        }
    }

    public string Unit { get; } = unit;

    public void Show(int value)
    {
        _value = value;
        OnPropertyChanged(nameof(Value));
    }
}

/// <summary>A row of «Mis linternas» or «Mis miras»: one made here, the one of a mod or the game's own.</summary>
public sealed partial class OwnRow(string name, string detail, BitmapSource? thumb) : ObservableObject
{
    public string Name { get; } = name;
    public string Detail { get; } = detail;
    public BitmapSource? Thumb { get; } = thumb;

    /// <summary>Over the first of its kind: «De tus mods».</summary>
    public string? Heading { get; init; }

    public OwnDesign? Design { get; init; }
    public ModPart? Mod { get; init; }

    /// <summary>Of a mod or the game, as the player sees it.</summary>
    public RgbaImage? Picture { get; init; }

    public uint? Crc { get; init; }

    public bool IsMine => Design is not null;
    public bool IsGame => Design is null && Mod is null;

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Its picture is not shown in EITOX; the game has it all the same.</summary>
    [ObservableProperty]
    private bool _isCovered;

    /// <summary>«En uso», or that what the game has is how it was before the last changes; null when it is not in use.</summary>
    [ObservableProperty]
    private string? _use;
}

/// <summary>A drawing ready to put, or a quick touch.</summary>
public sealed class QuickTouch(string name, string hint, BitmapSource? thumb, Action apply)
{
    public string Name { get; } = name;
    public string Hint { get; } = hint;
    public BitmapSource? Thumb { get; } = thumb;
    public IRelayCommand ApplyCommand { get; } = new RelayCommand(apply);
}
