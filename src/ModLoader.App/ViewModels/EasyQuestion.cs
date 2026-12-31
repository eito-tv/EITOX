using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Core;

namespace ModLoader.App.ViewModels;

/// <summary>An answer to a question of «Autoexec». Pressing it moves the controls of its module, the same ones «Todas las opciones» shows.</summary>
public sealed partial class EasyOption(string label, string detail, Func<bool> isChosen, Action choose) : ObservableObject
{
    public string Label { get; } = label;
    public string Detail { get; } = detail;

    /// <summary>What it does is what the game has now.</summary>
    public bool IsChosen => isChosen();

    [RelayCommand]
    private void Choose() => choose();

    public void Refresh() => OnPropertyChanged(nameof(IsChosen));
}

/// <summary>A slider with words at its ends instead of numbers. A value beyond them widens it: opening the page never changes a value.</summary>
public sealed class EasySlider(SettingField field, string low, string high, double from, double to) : ObservableObject
{
    private double _from = from, _to = to;

    public SettingField Field { get; } = field;
    public string Low { get; } = low;
    public string High { get; } = high;
    public double From => _from = Math.Min(_from, Field.Value);
    public double To => _to = Math.Max(_to, Field.Value);

    public void Refresh()
    {
        OnPropertyChanged(nameof(From));
        OnPropertyChanged(nameof(To));
    }
}

/// <summary>Something a module asks in plain words. A new question only needs to be added to the list of its module.</summary>
public sealed class EasyQuestion(string text, params EasyOption[] options) : ObservableObject
{
    public string Text { get; } = text;
    public IReadOnlyList<EasyOption> Options { get; } = options;

    /// <summary>One line below the question, when it needs it.</summary>
    public string Help { get; init; } = string.Empty;

    public ColorChoice? Color { get; init; }
    public EasySlider? Slider { get; init; }

    /// <summary>Says the value when it is none of the answers.</summary>
    public Func<string>? Value { get; init; }

    /// <summary>False hides it: it only makes sense with another answer.</summary>
    public Func<bool>? Applies { get; init; }

    public bool IsAsked => Applies?.Invoke() ?? true;
    public string Own => Value is null || Options.Any(o => o.IsChosen) ? string.Empty : Lang.F($"Ahora está a tu gusto: {Value()}.");

    public void Refresh()
    {
        foreach (var option in Options)
        {
            option.Refresh();
        }

        Slider?.Refresh();
        OnPropertyChanged(nameof(Own));
        OnPropertyChanged(nameof(IsAsked));
    }
}
