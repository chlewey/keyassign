using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts;

namespace KeyAssign.Core.Keyboard;

/// <summary>A rectangle in key units: 1 is the width and height of a letter key.</summary>
public readonly record struct KeyRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;

    public bool Overlaps(KeyRect other) =>
        X < other.Right - 1e-9 && other.X < Right - 1e-9 && Y < other.Bottom - 1e-9 && other.Y < Bottom - 1e-9;
}

/// <summary>
/// One key of a physical keyboard: its scan code (R2.5) and its outline. Most keys are one
/// rectangle; the ISO Enter is two, joined into an L, and the first is where the label goes.
/// </summary>
public sealed record PhysicalKey(ScanCode Code, string Caption, IReadOnlyList<KeyRect> Rects)
{
    public KeyRect Main => Rects[0];

    /// <summary>True for keys that type characters, the ones a layout assigns (R1.1).</summary>
    public bool IsCharacterKey => LayoutShapeData.CharacterScanCodes.Contains(Code.Value);
}

public enum PhysicalShape
{
    Ansi,
    Iso,
}

/// <summary>The outline of a keyboard's main block, drawn from one table of positions (R2.1).</summary>
public sealed class PhysicalLayout
{
    public PhysicalShape Shape { get; }

    public string Name { get; }

    public IReadOnlyList<PhysicalKey> Keys { get; }

    /// <summary>Width and height of the whole block, in key units.</summary>
    public double Width { get; }

    public double Height { get; }

    internal PhysicalLayout(PhysicalShape shape, string name, IReadOnlyList<PhysicalKey> keys)
    {
        Shape = shape;
        Name = name;
        Keys = keys;
        Width = keys.SelectMany(k => k.Rects).Max(r => r.Right);
        Height = keys.SelectMany(k => k.Rects).Max(r => r.Bottom);
    }

    public PhysicalKey? Find(ScanCode code) => Keys.FirstOrDefault(k => k.Code == code);

    /// <summary>
    /// The keys of <paramref name="layout"/> that this shape has no place for, such as the ISO
    /// extra key on ANSI. They are listed, never dropped (R2.5).
    /// </summary>
    public IReadOnlyList<KeyBinding> KeysWithoutPlace(Layout layout) =>
        layout.Keys.Where(k => Find(k.Code) is null).ToArray();
}

/// <summary>The shapes Key Assign draws, and a suggestion for which one fits a layout (R2.4).</summary>
public static class PhysicalLayouts
{
    public static PhysicalLayout Ansi { get; } = LayoutShapeData.Build(PhysicalShape.Ansi);

    public static PhysicalLayout Iso { get; } = LayoutShapeData.Build(PhysicalShape.Iso);

    /// <summary>The scan codes of the keys that type characters, the ones a layout assigns.</summary>
    public static IReadOnlySet<ushort> CharacterScanCodes => LayoutShapeData.CharacterScanCodes;

    public static PhysicalLayout Get(PhysicalShape shape) => shape == PhysicalShape.Iso ? Iso : Ansi;

    /// <summary>
    /// Windows cannot say what keyboard is plugged in, so this is only a suggestion: ISO if the
    /// layout types something on the extra key between Left Shift and Z (scan code 56), else ANSI.
    /// </summary>
    public static PhysicalShape Suggest(Layout layout) =>
        layout.FindKey(new ScanCode(0x56)) is not null ? PhysicalShape.Iso : PhysicalShape.Ansi;
}

internal static class LayoutShapeData
{
    /// <summary>The scan codes that type characters: the ones the layout assigns.</summary>
    public static readonly IReadOnlySet<ushort> CharacterScanCodes = new HashSet<ushort>(
        Enumerable.Range(0x02, 0x0D - 0x02 + 1).Select(i => (ushort)i)
            .Concat(Enumerable.Range(0x10, 0x1B - 0x10 + 1).Select(i => (ushort)i))
            .Concat(Enumerable.Range(0x1E, 0x29 - 0x1E + 1).Select(i => (ushort)i))
            .Concat(Enumerable.Range(0x2B, 0x35 - 0x2B + 1).Select(i => (ushort)i))
            .Concat(new ushort[] { 0x39, 0x56 }));

    public static PhysicalLayout Build(PhysicalShape shape)
    {
        var iso = shape == PhysicalShape.Iso;
        var keys = new List<PhysicalKey>();

        void Add(ushort code, string caption, double x, double y, double width) =>
            keys.Add(new PhysicalKey(new ScanCode(code), caption, new[] { new KeyRect(x, y, width, 1) }));

        // The caption is the US legend, to tell a key apart before the layout fills it in.
        void Run(ushort first, string captions, double x, double y)
        {
            for (var i = 0; i < captions.Length; i++)
            {
                Add((ushort)(first + i), captions[i].ToString(), x + i, y, 1);
            }
        }

        // Row 0: ` 1 2 ... 0 - = Backspace
        Add(0x29, "`", 0, 0, 1);
        Run(0x02, "1234567890-=", 1, 0);
        Add(0x0E, "Backspace", 13, 0, 2);

        // Row 1: Tab Q ... ] and then \ (ANSI) or the top of Enter (ISO)
        Add(0x0F, "Tab", 0, 1, 1.5);
        Run(0x10, "QWERTYUIOP[]", 1.5, 1);

        // Row 2: Caps A ... ' and then Enter (ANSI) or # and the foot of Enter (ISO)
        Add(0x3A, "Caps Lock", 0, 2, 1.75);
        Run(0x1E, "ASDFGHJKL;'", 1.75, 2);

        if (iso)
        {
            Add(0x2B, "#", 12.75, 2, 1);
            keys.Add(new PhysicalKey(new ScanCode(0x1C), "Enter", new[]
            {
                new KeyRect(13.5, 1, 1.5, 1),
                new KeyRect(13.75, 2, 1.25, 1),
            }));
        }
        else
        {
            Add(0x2B, "\\", 13.5, 1, 1.5);
            Add(0x1C, "Enter", 12.75, 2, 2.25);
        }

        // Row 3: Left Shift [extra key on ISO] Z ... / Right Shift
        if (iso)
        {
            Add(0x2A, "Shift", 0, 3, 1.25);
            Add(0x56, "\\", 1.25, 3, 1);
            Run(0x2C, "ZXCVBNM,./", 2.25, 3);
            Add(0x36, "Shift", 12.25, 3, 2.75);
        }
        else
        {
            Add(0x2A, "Shift", 0, 3, 2.25);
            Run(0x2C, "ZXCVBNM,./", 2.25, 3);
            Add(0x36, "Shift", 12.25, 3, 2.75);
        }

        // Row 4: Ctrl Win Alt Space AltGr Win Menu Ctrl
        Add(0x1D, "Ctrl", 0, 4, 1.25);
        Add(0xE05B, "Win", 1.25, 4, 1.25);
        Add(0x38, "Alt", 2.5, 4, 1.25);
        Add(0x39, "Space", 3.75, 4, 6.25);
        Add(0xE038, "AltGr", 10, 4, 1.25);
        Add(0xE05C, "Win", 11.25, 4, 1.25);
        Add(0xE05D, "Menu", 12.5, 4, 1.25);
        Add(0xE01D, "Ctrl", 13.75, 4, 1.25);

        return new PhysicalLayout(shape, iso ? "ISO" : "ANSI", keys);
    }
}
