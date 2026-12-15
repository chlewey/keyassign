using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Layouts;

namespace KeyAssign.Core.Tests.Fakes;

/// <summary>
/// A keyboard that behaves like Windows' <c>ToUnicodeEx</c> for a <see cref="Layout"/>:
/// shift and AltGr from the key state, Caps Lock from each key's behaviour, and a pending
/// dead key that composes with the next character. It touches nothing on the machine.
/// </summary>
internal sealed class FakeKeyboardApi : IKeyboardApi
{
    private const nint Handle = 0x1234;
    private const uint VkSpace = 0x20;

    private readonly Layout _layout;
    private char? _pendingDead;

    public FakeKeyboardApi(Layout layout) => _layout = layout;

    public int ToUnicodeCalls { get; private set; }

    public nint ActiveLayout() => Handle;

    public IReadOnlyList<nint> LoadedLayouts() => new[] { Handle };

    // The fake's virtual key is the scan code plus 0x100, so every key has a distinct non-zero one.
    public uint MapScanToVirtualKey(nint layout, ushort scanCode) =>
        scanCode == 0x39 ? VkSpace : _layout.FindKey(new(scanCode)) is null ? 0 : 0x100u + scanCode;

    public int ToUnicode(nint layout, uint virtualKey, ushort scanCode, byte[] keyState, char[] buffer)
    {
        ToUnicodeCalls++;
        var shift = (keyState[0x10] & 0x80) != 0;
        var altGr = (keyState[0x11] & 0x80) != 0 && (keyState[0x12] & 0x80) != 0;
        var caps = (keyState[0x14] & 1) != 0;

        KeyOutput output;
        if (virtualKey == VkSpace)
        {
            output = KeyOutput.Chars(" ");
        }
        else
        {
            var key = _layout.FindKey(new((ushort)(virtualKey - 0x100)));
            if (key is null)
            {
                return 0;
            }

            if (caps)
            {
                // Caps Lock swaps Shift for the keys that say so, as in the model.
                shift ^= key.Caps != CapsBehavior.Ignored && (!altGr || key.Caps == CapsBehavior.InvertsShiftAndAltGr);
            }

            var level = (shift, altGr) switch
            {
                (false, false) => Level.Normal,
                (true, false) => Level.Shift,
                (false, true) => Level.AltGr,
                _ => Level.AltGrShift,
            };
            output = key[level];
        }

        if (output.Kind == OutputKind.None)
        {
            return 0;
        }

        if (_pendingDead is { } accent)
        {
            _pendingDead = null;
            if (output.Kind == OutputKind.Dead)
            {
                // A dead key after a dead key: the model has no chains, so type both accents.
                output.Text.CopyTo(0, buffer, 1, 1);
                buffer[0] = accent;
                return 2;
            }

            var table = _layout.FindDeadKey(accent);
            var composed = output.Text.Length == 1 ? table?.Lookup(output.Text[0]) : null;
            if (composed is { } c)
            {
                buffer[0] = c;
                return 1;
            }

            if (output.Text == " ")
            {
                buffer[0] = accent;
                return 1;
            }

            buffer[0] = accent;
            output.Text.CopyTo(0, buffer, 1, output.Text.Length);
            return 1 + output.Text.Length;
        }

        if (output.Kind == OutputKind.Dead)
        {
            _pendingDead = output.Accent;
            buffer[0] = output.Accent;
            return -1;
        }

        output.Text.CopyTo(0, buffer, 0, output.Text.Length);
        return output.Text.Length;
    }
}
