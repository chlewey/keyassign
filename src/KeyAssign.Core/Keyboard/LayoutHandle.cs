namespace KeyAssign.Core.Keyboard;

/// <summary>One installed layout as the registry lists it (read only): its KLID and names.</summary>
/// <param name="Klid">Eight hex digits, such as <c>0000040A</c>.</param>
/// <param name="LayoutId">The <c>Layout Id</c> value, which Windows puts in the handle of layouts that share a language.</param>
/// <param name="DisplayName">The <c>Layout Display Name</c> value, usually a resource reference such as <c>@%SystemRoot%\system32\input.dll,-5000</c>.</param>
/// <param name="Text">The <c>Layout Text</c> value, a plain name that is not always the one Windows shows.</param>
public sealed record CatalogEntry(string Klid, int? LayoutId, string? DisplayName, string? Text);

/// <summary>
/// What an <c>HKL</c> says about itself. The low word is the input language, which need not be
/// the layout's own (a Colombian Spanish user can use the Latin American layout, handle
/// <c>080A240A</c>). The high word, the device id, names the layout: <c>0xFxxx</c> carries its
/// <c>Layout Id</c>, <c>0xE0xx</c> marks a layout that types through an input method (IME), and
/// anything else is the KLID's low word (for KLIDs whose high word is zero) or its high word.
/// </summary>
public static class LayoutHandle
{
    public static int LanguageId(nint handle) => (int)(handle & 0xFFFF);

    public static int DeviceId(nint handle) => (int)((handle >> 16) & 0xFFFF);

    /// <summary>True for layouts that type through an input method, so the tables do not tell the whole story.</summary>
    public static bool IsIme(nint handle) => (DeviceId(handle) & 0xF000) == 0xE000;

    /// <summary>Finds the registry entry a handle came from, or null if none matches.</summary>
    public static CatalogEntry? Resolve(nint handle, IEnumerable<CatalogEntry> catalog)
    {
        var language = LanguageId(handle);
        var device = DeviceId(handle);
        var entries = catalog
            .Select(e => (Entry: e, Ok: uint.TryParse(e.Klid, System.Globalization.NumberStyles.HexNumber, null, out var k), Klid: k))
            .Where(x => x.Ok)
            .ToList();

        if ((device & 0xF000) == 0xF000)
        {
            // A Layout Id is not tied to one language: prefer the handle's, then take any.
            var byId = entries.Where(x => x.Entry.LayoutId == (device & 0x0FFF)).ToList();
            return (byId.FirstOrDefault(x => (x.Klid & 0xFFFF) == language).Entry
                    ?? byId.FirstOrDefault().Entry);
        }

        return entries.FirstOrDefault(x => (x.Klid >> 16) == 0 && (x.Klid & 0xFFFF) == device).Entry
               ?? entries.FirstOrDefault(x => (x.Klid >> 16) == device && device != 0).Entry;
    }
}
