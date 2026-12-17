using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace KeyAssign.Core.Keyboard;

/// <summary>
/// Lists the installed layouts from <c>HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layouts</c>
/// and gives the name Windows shows for a handle. It only reads (R4.1); it is not used from tests (R7.4).
/// </summary>
public sealed class RegistryLayoutCatalog
{
    private const string KeyPath = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";

    public IReadOnlyList<CatalogEntry> Read()
    {
        var entries = new List<CatalogEntry>();
        using var root = Registry.LocalMachine.OpenSubKey(KeyPath);
        if (root is null)
        {
            return entries;
        }

        foreach (var klid in root.GetSubKeyNames())
        {
            using var key = root.OpenSubKey(klid);
            int? layoutId = int.TryParse(key?.GetValue("Layout Id") as string,
                System.Globalization.NumberStyles.HexNumber, null, out var id) ? id : null;
            entries.Add(new CatalogEntry(klid, layoutId,
                key?.GetValue("Layout Display Name") as string, key?.GetValue("Layout Text") as string));
        }

        return entries;
    }

    /// <summary>The layout's name as Windows shows it, or null if the handle matches no installed layout.</summary>
    public string? NameOf(nint handle)
    {
        var entry = LayoutHandle.Resolve(handle, Read());
        if (entry is null)
        {
            return null;
        }

        if (entry.DisplayName is { Length: > 0 } reference)
        {
            var text = new StringBuilder(256);
            if (SHLoadIndirectString(reference, text, (uint)text.Capacity, 0) == 0 && text.Length > 0)
            {
                return text.ToString();
            }
        }

        return entry.Text;
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int SHLoadIndirectString(string source, StringBuilder output, uint outputSize, nint reserved);
}
