using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Keys;

namespace KeyAssign.Core.Layouts.Reading;

/// <summary>What probing found that the layout model cannot say, so the editor can warn about it.</summary>
public sealed class ProbeReport
{
    /// <summary>Keys that type more than one character.</summary>
    public int LigatureKeys { get; internal set; }

    /// <summary>Outputs longer than <see cref="KeyOutput.MaxLength"/>, cut to fit.</summary>
    public int TruncatedOutputs { get; internal set; }

    /// <summary>Dead keys whose result is another dead key (R3.5), skipped.</summary>
    public int ChainedDead { get; internal set; }

    /// <summary>Dead key results that are neither one character nor accent plus base.</summary>
    public int ForeignDeadResults { get; internal set; }

    /// <summary>Keys where Caps Lock gives a value that is neither Normal nor Shift (decision D5).</summary>
    public int UnrepresentableCaps { get; internal set; }

    /// <summary>The layout types through an input method (IME), so its tables are only the base layout.</summary>
    public bool UsesIme { get; internal set; }

    public List<string> Notes { get; } = new();

    public bool IsLossless => ChainedDead + ForeignDeadResults + UnrepresentableCaps + TruncatedOutputs == 0 && !UsesIme;
}

public sealed record ProbeResult(Layout Layout, ProbeReport Report);

/// <summary>
/// Reads a loaded layout by asking Windows what each key types (spike S2, R4.1), which needs
/// no knowledge of the layout DLL. Dead key tables come from pressing the dead key and then
/// every key that types one character. It only calls <see cref="IKeyboardApi"/>.
/// </summary>
public sealed class LayoutProber
{
    private const byte VkShift = 0x10, VkControl = 0x11, VkMenu = 0x12, VkCapital = 0x14;
    private const byte VkLShift = 0xA0, VkLControl = 0xA2, VkRMenu = 0xA5;
    private const ushort SpaceScan = 0x39;

    /// <summary>The scan codes probed: the main block plus the ISO, ABNT and JIS extra keys.</summary>
    public static IReadOnlyList<ushort> ScanCodes { get; } = BuildScanCodes();

    private static readonly Level[] Levels = { Level.Normal, Level.Shift, Level.AltGr, Level.AltGrShift };

    private readonly IKeyboardApi _api;
    private readonly nint _layout;
    private readonly ProbeReport _report = new();

    public LayoutProber(IKeyboardApi api, nint layout)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _layout = layout;
    }

    private static ushort[] BuildScanCodes()
    {
        var codes = new List<ushort>();
        codes.AddRange(Enumerable.Range(0x02, 0x0D - 0x02 + 1).Select(i => (ushort)i));
        codes.AddRange(Enumerable.Range(0x10, 0x1B - 0x10 + 1).Select(i => (ushort)i));
        codes.AddRange(Enumerable.Range(0x1E, 0x29 - 0x1E + 1).Select(i => (ushort)i));
        codes.AddRange(Enumerable.Range(0x2B, 0x35 - 0x2B + 1).Select(i => (ushort)i));
        codes.AddRange(new ushort[] { SpaceScan, 0x56, 0x73, 0x7D });
        return codes.ToArray();
    }

    // One cell of the grid: what a key types at a level, with or without Caps Lock.
    private readonly record struct Cell(string Text, bool Dead, int Count);

    private static byte[] State(Level level, bool caps)
    {
        var s = new byte[256];
        if (level is Level.Shift or Level.AltGrShift)
        {
            s[VkShift] = 0x80;
            s[VkLShift] = 0x80;
        }

        if (level is Level.AltGr or Level.AltGrShift)
        {
            s[VkControl] = 0x80;
            s[VkLControl] = 0x80;
            s[VkMenu] = 0x80;
            s[VkRMenu] = 0x80;
        }

        if (caps)
        {
            s[VkCapital] = 0x01;
        }

        return s;
    }

    private Cell Press(ushort scan, Level level, bool caps)
    {
        var vk = _api.MapScanToVirtualKey(_layout, scan);
        if (vk == 0)
        {
            return new Cell("", false, 0);
        }

        var buffer = new char[16];
        var n = _api.ToUnicode(_layout, vk, scan, State(level, caps), buffer);
        return n < 0 ? new Cell(buffer[0].ToString(), true, n) : new Cell(new string(buffer, 0, n), false, n);
    }

    // A space with no modifiers consumes a pending dead key. Twice covers a chain.
    private void Flush()
    {
        var buffer = new char[16];
        for (var i = 0; i < 2; i++)
        {
            _api.ToUnicode(_layout, 0x20, SpaceScan, new byte[256], buffer);
        }
    }

    private Cell Probe(ushort scan, Level level, bool caps = false)
    {
        Flush();
        var cell = Press(scan, level, caps);
        Flush();
        return cell;
    }

    private KeyOutput ToOutput(Cell cell)
    {
        if (cell.Text.Length == 0)
        {
            return KeyOutput.None;
        }

        if (cell.Dead)
        {
            return KeyOutput.Dead(cell.Text[0]);
        }

        var text = cell.Text;
        if (text.Length > 1)
        {
            _report.LigatureKeys++;
        }

        if (text.Length > KeyOutput.MaxLength)
        {
            _report.TruncatedOutputs++;
            text = text[..KeyOutput.MaxLength];
        }

        // Control characters (Ctrl+letter results) are not text a layout assigns.
        return text.Any(char.IsControl) ? KeyOutput.None : KeyOutput.Chars(text);
    }

    public ProbeResult Read(string name)
    {
        if (LayoutHandle.IsIme(_layout))
        {
            _report.UsesIme = true;
            _report.Notes.Add("this layout types through an input method (IME); only its base keys are shown");
        }

        var keys = new List<KeyBinding>();
        var typeable = new List<(ushort Scan, Level Level, char Char)>();
        var accents = new Dictionary<char, (ushort Scan, Level Level)>();

        foreach (var scan in ScanCodes)
        {
            var cells = Levels.Select(l => Probe(scan, l)).ToArray();
            var outputs = cells.Select(ToOutput).ToArray();
            if (outputs.All(o => o.Kind == OutputKind.None))
            {
                continue;
            }

            for (var i = 0; i < 4; i++)
            {
                if (cells[i].Dead)
                {
                    accents.TryAdd(cells[i].Text[0], (scan, Levels[i]));
                }
                else if (cells[i].Text.Length == 1 && !char.IsControl(cells[i].Text[0]))
                {
                    typeable.Add((scan, Levels[i], cells[i].Text[0]));
                }
            }

            keys.Add(new KeyBinding(new ScanCode(scan), outputs[0], outputs[1], outputs[2], outputs[3],
                ReadCaps(scan, outputs)));
        }

        var dead = accents.Select(a => ReadDeadTable(a.Key, a.Value, typeable)).ToList();
        return new ProbeResult(new Layout(name, LayoutKind.Layout, null, keys, dead), _report);
    }

    private CapsBehavior ReadCaps(ushort scan, KeyOutput[] outputs)
    {
        var normalCaps = ToOutput(Probe(scan, Level.Normal, true));
        var altGrCaps = ToOutput(Probe(scan, Level.AltGr, true));
        var inverts = normalCaps == outputs[1] && outputs[0] != outputs[1];
        var altInverts = altGrCaps == outputs[3] && outputs[2] != outputs[3];
        var normalSame = normalCaps == outputs[0];
        var altSame = altGrCaps == outputs[2];

        if (inverts && altInverts)
        {
            return CapsBehavior.InvertsShiftAndAltGr;
        }

        if (inverts && altSame)
        {
            return CapsBehavior.InvertsShift;
        }

        if (normalSame && altSame)
        {
            return CapsBehavior.Ignored;
        }

        // Caps Lock gives a value the model cannot say (AltGr only, or a third output).
        _report.UnrepresentableCaps++;
        _report.Notes.Add($"Caps Lock on key {new ScanCode(scan)} gives a value that is neither Normal nor Shift");
        return inverts ? CapsBehavior.InvertsShift : CapsBehavior.Ignored;
    }

    private DeadKey ReadDeadTable(char accent, (ushort Scan, Level Level) via,
        List<(ushort Scan, Level Level, char Char)> typeable)
    {
        var entries = new Dictionary<char, char>();
        foreach (var (scan, level, baseChar) in typeable)
        {
            if (entries.ContainsKey(baseChar))
            {
                continue;
            }

            Flush();
            Press(via.Scan, via.Level, false);
            var second = Press(scan, level, false);
            Flush();

            if (second.Dead)
            {
                _report.ChainedDead++;
                _report.Notes.Add($"chained: dead '{accent}' then dead '{second.Text}'");
            }
            else if (second.Count == 1 && second.Text[0] != baseChar)
            {
                entries[baseChar] = second.Text[0];
            }
            else if (second.Count == 2 && second.Text[0] == accent && second.Text[1] == baseChar)
            {
                // No composition: Windows types the accent, then the character.
            }
            else if (second.Count >= 1 && second.Text != baseChar.ToString())
            {
                _report.ForeignDeadResults++;
                _report.Notes.Add($"dead '{accent}' + '{baseChar}' gave {second.Text.Length} chars");
            }
        }

        return new DeadKey(accent, entries.Select(e => new DeadEntry(e.Key, e.Value)).OrderBy(e => e.Base));
    }
}
