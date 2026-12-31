using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using ModLoader.Config.Autoexec;
using ModLoader.Core;

namespace ModLoader.App.Infrastructure;

/// <summary>What the margin of the editor says of a line.</summary>
/// <param name="IsOurs">EITOX keeps it: it changes with the themes.</param>
/// <param name="IsUnknown">The game does not know its command.</param>
public readonly record struct CfgMark(bool IsOurs, bool IsUnknown);

/// <summary>
/// Reads and writes a cfg, with its lines numbered and in colour. Underneath it is an ordinary text box (selection, undo,
/// keyboard, screen readers) with see-through letters: the ones that are seen are drawn above it, only for the lines on screen.
/// </summary>
public sealed class CfgEditor : Grid
{
    /// <summary>Room for the numbers.</summary>
    private const double Gutter = 52;

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(CfgEditor),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty MarksProperty = DependencyProperty.Register(nameof(Marks), typeof(IReadOnlyList<CfgMark>), typeof(CfgEditor),
        new PropertyMetadata(Array.Empty<CfgMark>(), (d, _) => ((CfgEditor)d).DrawSoon()));

    /// <summary>Line the player is on, from 0.</summary>
    public static readonly DependencyProperty CaretLineProperty = DependencyProperty.Register(nameof(CaretLine), typeof(int), typeof(CfgEditor),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private static readonly Typeface Mono = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly SolidColorBrush Note = Fixed(Color.FromRgb(0x7F, 0xA3, 0x8A));
    private static readonly SolidColorBrush Band = Fixed(Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF));

    private readonly TextBox _box = new()
    {
        AcceptsReturn = true,
        AcceptsTab = true,
        TextWrapping = TextWrapping.NoWrap,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalContentAlignment = VerticalAlignment.Top,
        FontFamily = Mono.FontFamily,
        FontSize = 14,
        Padding = new Thickness(Gutter, 8, 4, 4),
        BorderThickness = new Thickness(0),
        Background = Brushes.Transparent,
        Foreground = Brushes.Transparent,
        // Only the text and its bars: the frame is around the whole editor.
        Template = new ControlTemplate(typeof(TextBox)) { VisualTree = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost") },
    };

    private readonly Ink _ink = new();
    private bool _waiting;

    public CfgEditor()
    {
        ClipToBounds = true;
        Children.Add(_box);
        Children.Add(_ink);
        AutomationProperties.SetName(_box, Lang.T("Tu autoexec"));
        // The corner where both bars meet is white in Windows.
        _box.Resources[SystemColors.ControlBrushKey] = Brushes.Transparent;
        _box.SetBinding(TextBox.TextProperty, new Binding(nameof(Text)) { Source = this, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        _box.TextChanged += (_, _) => DrawSoon();
        _box.SelectionChanged += (_, _) =>
        {
            SetCurrentValue(CaretLineProperty, Math.Max(0, _box.GetLineIndexFromCharacterIndex(_box.CaretIndex)));
            DrawSoon();
        };
        _box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => DrawSoon()));
        SizeChanged += (_, _) => DrawSoon();
        IsVisibleChanged += (_, _) => DrawSoon();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public IReadOnlyList<CfgMark> Marks
    {
        get => (IReadOnlyList<CfgMark>)GetValue(MarksProperty);
        set => SetValue(MarksProperty, value);
    }

    public int CaretLine
    {
        get => (int)GetValue(CaretLineProperty);
        set => SetValue(CaretLineProperty, value);
    }

    /// <summary>Once per frame, whatever changed.</summary>
    private void DrawSoon()
    {
        if (!_waiting && IsVisible)
        {
            _waiting = true;
            Dispatcher.BeginInvoke(Draw, DispatcherPriority.Render);
        }
    }

    private void Draw()
    {
        _waiting = false;
        _box.UpdateLayout(); // the places of the letters are asked below
        using var ink = _ink.Open();
        int first = _box.GetFirstVisibleLineIndex(), last = _box.GetLastVisibleLineIndex();
        if (!IsVisible || first < 0 || _box.ViewportWidth <= 0)
        {
            return;
        }

        var page = new Rect(0, _box.Padding.Top, Gutter + _box.ViewportWidth, _box.ViewportHeight);
        var letters = new List<(string Text, Brush Color, Point At)>();
        ink.PushClip(new RectangleGeometry(page));
        for (var line = first; line <= last; line++)
        {
            var start = _box.GetCharacterIndexFromLineIndex(line);
            var place = start < 0 ? Rect.Empty : _box.GetRectFromCharacterIndex(start);
            if (place.IsEmpty)
            {
                continue;
            }

            var mark = line < Marks.Count ? Marks[line] : default;
            if (line == CaretLine)
            {
                ink.DrawRectangle(Band, null, new Rect(0, place.Top, page.Width, place.Height));
            }

            if (mark.IsOurs || mark.IsUnknown)
            {
                ink.DrawRectangle(Theme(mark.IsUnknown ? "Warn" : "Accent"), null, new Rect(0, place.Top, 4, place.Height));
            }

            var number = Letters($"{line + 1}", Theme("TextFaint"));
            ink.DrawText(number, new Point(Gutter - 12 - number.Width, place.Top));
            letters.AddRange(Pieces(_box.GetLineText(line).TrimEnd('\r', '\n'), mark).Select(p => (p.Text, p.Color, _box.GetRectFromCharacterIndex(start + p.Start).TopLeft)));
        }

        ink.Pop();
        ink.PushClip(new RectangleGeometry(new Rect(Gutter, page.Top, _box.ViewportWidth, page.Height)));
        foreach (var (text, color, at) in letters)
        {
            ink.DrawText(Letters(text, color), at);
        }

        ink.Pop();
    }

    /// <summary>The line in pieces of one colour: the command, what it takes and the note at the end.</summary>
    private static IEnumerable<(string Text, int Start, Brush Color)> Pieces(string line, CfgMark mark)
    {
        var (statements, note) = CfgSyntax.ParseLine(line);
        var at = 0;
        foreach (var name in statements.Where(s => s.Tokens.Count > 0).Select(s => s.Tokens[0]))
        {
            if (name.Start > at)
            {
                yield return (line[at..name.Start], at, Theme("Text"));
            }

            yield return (line.Substring(name.Start, name.Length), name.Start, Theme(mark.IsUnknown ? "Warn" : "Accent"));
            at = name.Start + name.Length;
        }

        var end = note < 0 ? line.Length : note;
        if (end > at)
        {
            yield return (line[at..end], at, Theme("Text"));
        }

        if (note >= 0)
        {
            yield return (line[note..], note, Note);
        }
    }

    private FormattedText Letters(string text, Brush color) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, _box.FontSize, color, null, TextOptions.GetTextFormattingMode(_box), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static Brush Theme(string key) => (Brush)Application.Current.FindResource(key);

    private static SolidColorBrush Fixed(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>The letters that are seen. The pointer goes through them to the text box.</summary>
    private sealed class Ink : FrameworkElement
    {
        private readonly DrawingVisual _drawing = new();

        public Ink()
        {
            IsHitTestVisible = false;
            AddVisualChild(_drawing);
        }

        protected override int VisualChildrenCount => 1;

        protected override Visual GetVisualChild(int index) => _drawing;

        public DrawingContext Open() => _drawing.RenderOpen();
    }
}
