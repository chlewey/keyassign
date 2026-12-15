using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Layouts;

namespace KeyAssign.App;

/// <summary>
/// Draws a keyboard from <see cref="PhysicalLayout"/> and fills every key cap with what the
/// <see cref="Layout"/> types at its four levels (R1.1, R2.1): Shift above Normal on the left,
/// AltGr+Shift above AltGr on the right, as on a European keycap. Read-only for now (M3).
/// </summary>
public sealed class KeyboardView : Canvas
{
    private const double Unit = 56;
    private const double Gap = 3;

    private static readonly Brush Cap = new SolidColorBrush(Color.FromRgb(0xF3, 0xF3, 0xF1));
    private static readonly Brush Inert = new SolidColorBrush(Color.FromRgb(0xE3, 0xE3, 0xE0));
    private static readonly Brush Edge = new SolidColorBrush(Color.FromRgb(0xB8, 0xB8, 0xB2));
    private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x1F, 0x23, 0x28));
    private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x56, 0x5D, 0x66));
    private static readonly Brush Dead = new SolidColorBrush(Color.FromRgb(0xB5, 0x2D, 0x33));

    private PhysicalShape _shape = PhysicalShape.Ansi;
    private Layout? _layout;

    public PhysicalShape Shape
    {
        get => _shape;
        set
        {
            _shape = value;
            Redraw();
        }
    }

    public Layout? Layout
    {
        get => _layout;
        set
        {
            _layout = value;
            Redraw();
        }
    }

    /// <summary>Keys of the layout the current shape has no place for, listed by the window.</summary>
    public IReadOnlyList<KeyBinding> Unplaced { get; private set; } = Array.Empty<KeyBinding>();

    private void Redraw()
    {
        Children.Clear();
        var shape = PhysicalLayouts.Get(_shape);
        Width = (shape.Width * Unit) + 2;
        Height = (shape.Height * Unit) + 2;
        Unplaced = _layout is null ? Array.Empty<KeyBinding>() : shape.KeysWithoutPlace(_layout);

        foreach (var key in shape.Keys)
        {
            var binding = _layout?.FindKey(key.Code);
            AddKey(key, binding);
        }
    }

    private void AddKey(PhysicalKey key, KeyBinding? binding)
    {
        var rects = key.Rects;
        var outline = rects.Count == 1 ? Rectangle(rects[0]) : Union(rects);
        var hasOutput = binding is not null;
        var path = new System.Windows.Shapes.Path
        {
            Data = outline,
            Fill = key.IsCharacterKey ? (hasOutput ? Cap : Inert) : Inert,
            Stroke = Edge,
            StrokeThickness = 1,
        };
        SetLeft(path, 0);
        SetTop(path, 0);
        Children.Add(path);

        var main = key.Main;
        if (!key.IsCharacterKey || binding is null)
        {
            if (!key.IsCharacterKey)
            {
                AddText(key.Caption, main, 11, Muted, HorizontalAlignment.Center, VerticalAlignment.Center);
            }

            return;
        }

        AddText(KeyLegend.For(binding.Shift), main, 15, Colour(binding.Shift), HorizontalAlignment.Left, VerticalAlignment.Top);
        AddText(KeyLegend.For(binding.Normal), main, 15, Colour(binding.Normal), HorizontalAlignment.Left, VerticalAlignment.Bottom);
        AddText(KeyLegend.For(binding.AltGrShift), main, 12, Colour(binding.AltGrShift), HorizontalAlignment.Right, VerticalAlignment.Top);
        AddText(KeyLegend.For(binding.AltGr), main, 12, Colour(binding.AltGr), HorizontalAlignment.Right, VerticalAlignment.Bottom);
    }

    private static Brush Colour(KeyOutput output) => KeyLegend.IsDead(output) ? Dead : Ink;

    private void AddText(string text, KeyRect rect, double size, Brush brush, HorizontalAlignment h, VerticalAlignment v)
    {
        if (text.Length == 0)
        {
            return;
        }

        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = brush,
            Width = (rect.Width * Unit) - (2 * Gap) - 2,
            TextAlignment = h switch { HorizontalAlignment.Left => TextAlignment.Left, HorizontalAlignment.Right => TextAlignment.Right, _ => TextAlignment.Center },
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Padding = new Thickness(0),
            FontFamily = new FontFamily("Segoe UI, Segoe UI Symbol, Cambria Math, Nirmala UI, Leelawadee UI, Gadugi, Ebrima, Microsoft YaHei UI, Yu Gothic UI"),
        };
        var holder = new Grid { Width = block.Width, Height = (rect.Height * Unit) - (2 * Gap) - 2 };
        block.VerticalAlignment = v;
        holder.Children.Add(block);
        SetLeft(holder, (rect.X * Unit) + Gap + 1);
        SetTop(holder, (rect.Y * Unit) + Gap + 1);
        Children.Add(holder);
    }

    private static Geometry Rectangle(KeyRect r, double extraHeight = 0) =>
        new RectangleGeometry(new Rect((r.X * Unit) + 1, (r.Y * Unit) + 1, (r.Width * Unit) - Gap, (r.Height * Unit) - Gap + extraHeight), 5, 5);

    private static Geometry Union(IReadOnlyList<KeyRect> rects)
    {
        // The parts of an L stack vertically: the upper one reaches over the gap to join the lower one.
        Geometry result = Rectangle(rects[0], Gap);
        foreach (var r in rects.Skip(1))
        {
            result = Geometry.Combine(result, Rectangle(r), GeometryCombineMode.Union, null);
        }

        return result;
    }
}
