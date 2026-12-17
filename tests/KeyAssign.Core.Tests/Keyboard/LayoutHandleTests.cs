using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Reading;
using KeyAssign.Core.Tests.Fakes;

namespace KeyAssign.Core.Tests.Keyboard;

public class LayoutHandleTests
{
    private static readonly CatalogEntry[] Catalog =
    {
        new("00000409", null, "@us", "US"),
        new("00010409", 2, "@dvorak", "United States-Dvorak"),
        new("0000040A", null, "@es", "Spanish"),
        new("0000080A", null, "@esla", "Latin American"),
        new("0001040A", 3, "@esvar", "Spanish Variation"),
        new("00000804", null, "@zh", "Chinese (Simplified) - US"),
    };

    private static nint Hkl(uint value) => unchecked((nint)(int)value);

    [Theory]
    [InlineData(0x04090409u, "00000409")] // the language's default layout: device id = language
    [InlineData(0xF0020409u, "00010409")] // shares a language: the device id carries the Layout Id
    [InlineData(0xF003040Au, "0001040A")]
    [InlineData(0x040A040Au, "0000040A")]
    [InlineData(0x080A240Au, "0000080A")] // Colombian Spanish input, Latin American layout
    [InlineData(0x0409040Au, "00000409")] // input language differs from the layout's: the high word wins
    [InlineData(0xF002040Au, "00010409")] // a Layout Id is not tied to the handle's language
    public void Handle_resolves_to_its_registry_entry(uint hkl, string klid) =>
        Assert.Equal(klid, LayoutHandle.Resolve(Hkl(hkl), Catalog)?.Klid);

    [Fact]
    public void Unknown_handle_resolves_to_nothing() =>
        Assert.Null(LayoutHandle.Resolve(Hkl(0x0C0A0C0A), Catalog));

    [Fact]
    public void Unknown_layout_id_does_not_match_another_layout_of_the_language() =>
        Assert.Null(LayoutHandle.Resolve(Hkl(0xF0990409), Catalog));

    [Fact]
    public void A_64_bit_handle_with_its_upper_half_set_resolves_the_same()
    {
        var hkl = unchecked((nint)(long)0xFFFFFFFFF0020409UL);
        Assert.Equal("00010409", LayoutHandle.Resolve(hkl, Catalog)?.Klid);
    }

    [Theory]
    [InlineData(0xE0010804u, true)]
    [InlineData(0x04090409u, false)]
    [InlineData(0xF0020409u, false)]
    public void Ime_handles_are_recognised(uint hkl, bool ime) =>
        Assert.Equal(ime, LayoutHandle.IsIme(Hkl(hkl)));

    [Fact]
    public void Probing_an_ime_layout_reports_it()
    {
        var layout = new Layout("ime", LayoutKind.Layout, null, Array.Empty<KeyBinding>(), Array.Empty<DeadKey>());
        var result = new LayoutProber(new FakeKeyboardApi(layout), Hkl(0xE0010804)).Read("ime");

        Assert.True(result.Report.UsesIme);
        Assert.False(result.Report.IsLossless);
        Assert.Contains(result.Report.Notes, n => n.Contains("IME"));
    }

    [Fact]
    public void Probing_an_ordinary_layout_does_not_report_ime()
    {
        var layout = new Layout("plain", LayoutKind.Layout, null, Array.Empty<KeyBinding>(), Array.Empty<DeadKey>());
        var result = new LayoutProber(new FakeKeyboardApi(layout), Hkl(0x04090409)).Read("plain");

        Assert.False(result.Report.UsesIme);
        Assert.True(result.Report.IsLossless);
    }
}
