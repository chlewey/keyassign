using KeyAssign.Core.Keys;

namespace KeyAssign.Core.Layouts.Editing;

/// <summary>
/// Types with a <see cref="Layout"/> without installing it (R1.7): given the physical key and the
/// modifiers, it says what the layout would type, with a pending dead key that composes with
/// the next character as Windows does (R3.3). It touches nothing on the machine.
/// </summary>
public sealed class TypingSimulator
{
    /// <summary>The accent of a dead key waiting for the next character, or null.</summary>
    public char? PendingDead { get; private set; }

    /// <summary>Forgets a pending dead key, as when the focus leaves the test area or the layout changes.</summary>
    public void Reset() => PendingDead = null;

    /// <summary>
    /// Presses a key. Returns the text typed (possibly empty, as for a dead key or an unbound key),
    /// or null when the layout does not bind the key at all, so the caller can leave it to the system.
    /// </summary>
    public string? Press(Layout layout, ScanCode code, bool shift, bool altGr, bool capsLock)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var key = layout.FindKey(code);
        if (key is null)
        {
            return null;
        }

        if (capsLock)
        {
            shift ^= key.Caps != CapsBehavior.Ignored && (!altGr || key.Caps == CapsBehavior.InvertsShiftAndAltGr);
        }

        var level = (shift, altGr) switch
        {
            (false, false) => Level.Normal,
            (true, false) => Level.Shift,
            (false, true) => Level.AltGr,
            _ => Level.AltGrShift,
        };
        var output = key[level];

        if (output.Kind == OutputKind.None)
        {
            return "";
        }

        if (PendingDead is not { } accent)
        {
            if (output.Kind == OutputKind.Dead)
            {
                PendingDead = output.Accent;
                return "";
            }

            return output.Text;
        }

        PendingDead = null;
        var table = layout.FindDeadKey(accent);

        if (output.Kind == OutputKind.Dead)
        {
            // Another dead key: its accent may be in the table, otherwise both accents are typed.
            return table?.Lookup(output.Accent) is { } joined ? joined.ToString() : accent.ToString() + output.Accent;
        }

        if (output.Text.Length == 1 && table?.Lookup(output.Text[0]) is { } composed)
        {
            return composed.ToString();
        }

        // Space after a dead key types the accent itself; any other unlisted character types both (R3.3).
        return output.Text == " " ? accent.ToString() : accent + output.Text;
    }
}
