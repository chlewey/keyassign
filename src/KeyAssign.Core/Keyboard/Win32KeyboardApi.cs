using System.Runtime.InteropServices;

namespace KeyAssign.Core.Keyboard;

/// <summary>The real <see cref="IKeyboardApi"/>, over user32. It only reads.</summary>
public sealed class Win32KeyboardApi : IKeyboardApi
{
    private const uint MapVkVscToVkEx = 3;

    public nint ActiveLayout()
    {
        var thread = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), 0);
        return NativeMethods.GetKeyboardLayout(thread);
    }

    public IReadOnlyList<nint> LoadedLayouts()
    {
        var count = NativeMethods.GetKeyboardLayoutList(0, null);
        var list = new nint[count];
        var got = NativeMethods.GetKeyboardLayoutList(count, list);
        return list.Take(got).ToArray();
    }

    public uint MapScanToVirtualKey(nint layout, ushort scanCode) =>
        NativeMethods.MapVirtualKeyExW(scanCode, MapVkVscToVkEx, layout);

    public int ToUnicode(nint layout, uint virtualKey, ushort scanCode, byte[] keyState, char[] buffer) =>
        NativeMethods.ToUnicodeEx(virtualKey, scanCode, keyState, buffer, buffer.Length, 0, layout);

    private static class NativeMethods
    {
        [DllImport("user32.dll")]
        public static extern nint GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(nint window, nint processId);

        [DllImport("user32.dll")]
        public static extern nint GetKeyboardLayout(uint threadId);

        [DllImport("user32.dll")]
        public static extern int GetKeyboardLayoutList(int size, [Out] nint[]? list);

        [DllImport("user32.dll")]
        public static extern uint MapVirtualKeyExW(uint code, uint mapType, nint layout);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ToUnicodeEx(uint virtualKey, uint scanCode, byte[] keyState,
            [Out] char[] buffer, int bufferSize, uint flags, nint layout);
    }
}
