namespace KeyAssign.Core.Keyboard;

/// <summary>
/// The few Windows calls needed to ask what a loaded keyboard layout types. Everything
/// that reads a layout goes through this interface, so tests use a fake and never touch
/// the real keyboard (R7.4). Nothing here changes the system.
/// </summary>
public interface IKeyboardApi
{
    /// <summary>The handle of the layout in use by the foreground window, or by this thread.</summary>
    nint ActiveLayout();

    /// <summary>The handles of the layouts loaded for the current user.</summary>
    IReadOnlyList<nint> LoadedLayouts();

    /// <summary>The virtual key a scan code produces in <paramref name="layout"/>, or 0 if none.</summary>
    uint MapScanToVirtualKey(nint layout, ushort scanCode);

    /// <summary>
    /// <c>ToUnicodeEx</c> with the "keep keyboard state" flag off, so a dead key stays pending
    /// until the next call. Returns the count of characters written to <paramref name="buffer"/>,
    /// negative for a dead key (the buffer then holds its accent), 0 for no character.
    /// </summary>
    int ToUnicode(nint layout, uint virtualKey, ushort scanCode, byte[] keyState, char[] buffer);
}
