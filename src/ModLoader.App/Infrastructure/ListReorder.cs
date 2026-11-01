using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Drag-and-drop reordering for a ListBox: drag a row (not its buttons or tick box) and drop it on another row. A violet line
/// shows where it will land; <c>moveTo(item, index)</c> applies the move in the view model.
/// </summary>
public static class ListReorder
{
    public static void Enable(ListBox list, Action<object, int> moveTo)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(moveTo);
        Point start = default;
        object? dragged = null;
        InsertionAdorner? adorner = null;
        list.AllowDrop = true;

        list.PreviewMouseLeftButtonDown += (_, e) =>
        {
            dragged = IsInteractive(e.OriginalSource as DependencyObject) ? null : ItemAt(list, e.OriginalSource as DependencyObject)?.DataContext;
            start = e.GetPosition(list);
        };

        list.PreviewMouseMove += (_, e) =>
        {
            if (dragged is null || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var delta = e.GetPosition(list) - start;
            if (Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            var item = dragged;
            dragged = null;
            DragDrop.DoDragDrop(list, new DataObject(typeof(ListReorder), item), DragDropEffects.Move);
            Clear(ref adorner);
        };

        list.DragOver += (_, e) =>
        {
            if (!e.Data.GetDataPresent(typeof(ListReorder)))
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            e.Effects = DragDropEffects.Move;
            var (target, after) = Target(list, e);
            Clear(ref adorner);
            if (target is not null)
            {
                adorner = new InsertionAdorner(target, after);
                AdornerLayer.GetAdornerLayer(target)?.Add(adorner);
            }

            e.Handled = true;
        };

        list.DragLeave += (_, _) => Clear(ref adorner);

        list.Drop += (_, e) =>
        {
            Clear(ref adorner);
            if (e.Data.GetData(typeof(ListReorder)) is not { } item)
            {
                return;
            }

            var (target, after) = Target(list, e);
            var from = list.Items.IndexOf(item);
            var to = target is null ? list.Items.Count - 1 : list.ItemContainerGenerator.IndexFromContainer(target) + (after ? 1 : 0);
            if (from >= 0 && to > from)
            {
                to--; // the item leaves its old place first
            }

            moveTo(item, to);
            e.Handled = true;
        };
    }

    private static (ListBoxItem? Target, bool After) Target(ListBox list, DragEventArgs e)
    {
        var target = ItemAt(list, e.OriginalSource as DependencyObject);
        return target is null ? (null, false) : (target, e.GetPosition(target).Y > target.ActualHeight / 2);
    }

    private static ListBoxItem? ItemAt(ListBox list, DependencyObject? source)
    {
        for (var d = source; d is not null && d != list; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
        {
            if (d is ListBoxItem item)
            {
                return item;
            }
        }

        return null;
    }

    private static bool IsInteractive(DependencyObject? source)
    {
        for (var d = source; d is not null and not ListBoxItem; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase or TextBox)
            {
                return true;
            }
        }

        return false;
    }

    private static void Clear(ref InsertionAdorner? adorner)
    {
        if (adorner is not null)
        {
            AdornerLayer.GetAdornerLayer(adorner.AdornedElement)?.Remove(adorner);
            adorner = null;
        }
    }

    private sealed class InsertionAdorner(UIElement element, bool after) : Adorner(element)
    {
        private static readonly Pen Line = CreatePen();

        protected override void OnRender(DrawingContext drawingContext)
        {
            var size = ((FrameworkElement)AdornedElement).ActualHeight;
            var y = after ? size - 1 : 1;
            var width = ((FrameworkElement)AdornedElement).ActualWidth;
            drawingContext.DrawLine(Line, new Point(4, y), new Point(width - 4, y));
            drawingContext.DrawEllipse(Line.Brush, null, new Point(4, y), 3.5, 3.5);
        }

        private static Pen CreatePen()
        {
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(0xA8, 0x55, 0xF7)), 3);
            pen.Freeze();
            return pen;
        }
    }
}
