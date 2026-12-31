using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The cards of a list in rows: as many columns as fit, all of one size, and only the ones that can be seen exist. With
/// hundreds of mods a WrapPanel built every card before showing the first one, and the page froze meanwhile.
/// </summary>
public sealed class CardGrid : VirtualizingPanel, IScrollInfo
{
    private const double Line = 48, FirstGuess = 260;

    /// <summary>The narrowest a card can be; what is left over is shared out.</summary>
    public double MinCard { get; set; } = 230;

    private int _columns = 1;
    private double _card = 230, _row = FirstGuess, _offset;
    private Size _extent, _viewport;

    /// <summary>Cards side by side in a space this wide.</summary>
    internal static int Columns(double width, double minCard = 230) => Math.Max(1, (int)(width / minCard));

    protected override Size MeasureOverride(Size availableSize)
    {
        _ = InternalChildren; // the first time it is asked for, the panel gets its generator
        var count = ItemsControl.GetItemsOwner(this)?.Items.Count ?? 0;
        var width = double.IsInfinity(availableSize.Width) ? MinCard : availableSize.Width;
        var height = double.IsInfinity(availableSize.Height) ? _row * 3 : availableSize.Height;
        _columns = Columns(width, MinCard);
        _card = Math.Floor(width / _columns);

        // The cards say how tall a row is; if it was not what was thought, once more with the right one.
        for (var turn = 0; turn < 3; turn++)
        {
            var rows = (count + _columns - 1) / _columns;
            _extent = new Size(width, rows * _row);
            _viewport = new Size(width, height);
            _offset = Math.Clamp(_offset, 0, Math.Max(0, _extent.Height - height));
            if (count == 0)
            {
                PutAway(0, -1);
                break;
            }

            var first = (int)(_offset / _row) * _columns;
            var last = Math.Min(count - 1, ((int)Math.Ceiling((_offset + height) / _row) * _columns) - 1);
            PutAway(first, last);
            var tallest = Build(first, last);
            if (Math.Abs(tallest - _row) < 0.5)
            {
                break;
            }

            _row = tallest;
        }

        ScrollOwner?.InvalidateScrollInfo();
        return new Size(width, Math.Min(height, _extent.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (var at = 0; at < InternalChildren.Count; at++)
        {
            var index = ItemContainerGenerator.IndexFromGeneratorPosition(new GeneratorPosition(at, 0));
            InternalChildren[at].Arrange(new Rect(index % _columns * _card, (index / _columns * _row) - _offset, _card, _row));
        }

        return finalSize;
    }

    /// <summary>Makes the cards of a range that are missing, and says how tall the tallest is.</summary>
    private double Build(int first, int last)
    {
        double tallest = 1;
        var start = ItemContainerGenerator.GeneratorPositionFromIndex(first);
        var at = start.Offset == 0 ? start.Index : start.Index + 1;
        using (ItemContainerGenerator.StartAt(start, GeneratorDirection.Forward, allowStartAtRealizedItem: true))
        {
            for (var index = first; index <= last; index++, at++)
            {
                if (ItemContainerGenerator.GenerateNext(out _) is not UIElement card)
                {
                    break;
                }

                // Neither a new card nor a reused one is in its place yet.
                if (at >= InternalChildren.Count || InternalChildren[at] != card)
                {
                    if (at >= InternalChildren.Count)
                    {
                        AddInternalChild(card);
                    }
                    else
                    {
                        InsertInternalChild(at, card);
                    }

                    ItemContainerGenerator.PrepareItemContainer(card);
                }

                card.Measure(new Size(_card, double.PositiveInfinity));
                tallest = Math.Max(tallest, card.DesiredSize.Height);
            }
        }

        return tallest;
    }

    /// <summary>Keeps for later the cards out of a range, except the one that has the keyboard.</summary>
    private void PutAway(int first, int last)
    {
        for (var at = InternalChildren.Count - 1; at >= 0; at--)
        {
            var place = new GeneratorPosition(at, 0);
            var index = ItemContainerGenerator.IndexFromGeneratorPosition(place);
            if ((index < first || index > last) && !InternalChildren[at].IsKeyboardFocusWithin)
            {
                ((IRecyclingItemContainerGenerator)ItemContainerGenerator).Recycle(place, 1);
                RemoveInternalChildRange(at, 1);
            }
        }
    }

    protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Action is System.Collections.Specialized.NotifyCollectionChangedAction.Remove or System.Collections.Specialized.NotifyCollectionChangedAction.Replace
            or System.Collections.Specialized.NotifyCollectionChangedAction.Move && args.ItemUICount > 0)
        {
            RemoveInternalChildRange(args.Position.Index, args.ItemUICount);
        }

        InvalidateMeasure();
    }

    protected override void BringIndexIntoView(int index) => Reveal(index);

    /// <summary>Scrolls just enough for the row of a card to be whole.</summary>
    private void Reveal(int index)
    {
        var top = index / _columns * _row;
        if (top < _offset)
        {
            SetVerticalOffset(top);
        }
        else if (top + _row > _offset + _viewport.Height)
        {
            SetVerticalOffset(top + _row - _viewport.Height);
        }
    }

    // ---------- What the scroll viewer asks ----------

    public ScrollViewer? ScrollOwner { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public bool CanHorizontallyScroll { get; set; }
    public double ExtentWidth => _extent.Width;
    public double ExtentHeight => _extent.Height;
    public double ViewportWidth => _viewport.Width;
    public double ViewportHeight => _viewport.Height;
    public double HorizontalOffset => 0;
    public double VerticalOffset => _offset;

    public void SetVerticalOffset(double offset)
    {
        var to = Math.Clamp(offset, 0, Math.Max(0, _extent.Height - _viewport.Height));
        if (to != _offset)
        {
            _offset = to;
            InvalidateMeasure();
        }
    }

    public Rect MakeVisible(Visual visual, Rect rectangle)
    {
        for (var at = 0; at < InternalChildren.Count; at++)
        {
            if (InternalChildren[at] == visual || InternalChildren[at].IsAncestorOf(visual))
            {
                Reveal(ItemContainerGenerator.IndexFromGeneratorPosition(new GeneratorPosition(at, 0)));
                break;
            }
        }

        return rectangle;
    }

    public void LineUp() => SetVerticalOffset(_offset - Line);
    public void LineDown() => SetVerticalOffset(_offset + Line);
    public void PageUp() => SetVerticalOffset(_offset - _viewport.Height);
    public void PageDown() => SetVerticalOffset(_offset + _viewport.Height);
    public void MouseWheelUp() => SetVerticalOffset(_offset - (2 * Line));
    public void MouseWheelDown() => SetVerticalOffset(_offset + (2 * Line));

    // The cards always fit across.
    public void SetHorizontalOffset(double offset)
    {
    }

    public void LineLeft()
    {
    }

    public void LineRight()
    {
    }

    public void PageLeft()
    {
    }

    public void PageRight()
    {
    }

    public void MouseWheelLeft()
    {
    }

    public void MouseWheelRight()
    {
    }
}

/// <summary>Cards still without a mod, while the first reading of the library goes on: a light goes over them.</summary>
public sealed class CardOutlines : PixelElement
{
    private const double Tall = 250, Picture = 116;
    private static readonly Brush Card = PixelArt.Paint("#0C111B"), Part = PixelArt.Paint("#182132"), Edge = PixelArt.Paint("#232D3F"), Light = PixelArt.Paint("#2A3852");

    private int _tick;

    protected override bool Moves => true;

    protected override void Advance()
    {
        _tick++;
        InvalidateVisual();
    }

    protected override void Still()
    {
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var columns = CardGrid.Columns(ActualWidth);
        var card = Math.Floor(ActualWidth / columns);
        for (var n = 0; n / columns * Tall < ActualHeight; n++)
        {
            double x = (n % columns * card) + 3, y = (n / columns * Tall) + 3, width = card - 9;
            drawingContext.DrawRectangle(Edge, null, new Rect(x, y, width, Tall - 8));
            drawingContext.DrawRectangle(Card, null, new Rect(x + 2, y + 2, width - 4, Tall - 12));
            var inside = width - 24;
            var sweep = (((_tick - (n * 2)) % 24) + 24) % 24 * inside / 16;
            foreach (var (top, part, tall) in new[] { (10d, 1d, Picture), (136, 0.8, 14), (158, 0.5, 10), (200, 0.36, 28) })
            {
                drawingContext.DrawRectangle(Part, null, new Rect(x + 12, y + top, inside * part, tall));
                double from = Math.Max(0, sweep - 32), to = Math.Min(inside * part, sweep);
                if (to > from)
                {
                    drawingContext.DrawRectangle(Light, null, new Rect(x + 12 + from, y + top, to - from, tall));
                }
            }
        }
    }
}
