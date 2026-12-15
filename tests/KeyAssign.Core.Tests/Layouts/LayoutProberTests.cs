using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Format;
using KeyAssign.Core.Layouts.Reading;
using KeyAssign.Core.Tests.Fakes;

namespace KeyAssign.Core.Tests.Layouts;

public class LayoutProberTests
{
    private static Layout Sample(string name) =>
        LayoutFormat.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", name))).Layout!;

    // The probe lists the space key, which sample files leave out, and orders dead entries by base.
    private static Layout Comparable(Layout l) => new(
        l.Name,
        LayoutKind.Layout,
        null,
        l.Keys.Where(k => k.Code.Value != 0x39).OrderBy(k => k.Code.Value),
        l.DeadKeys.OrderBy(d => d.Accent).Select(d => new DeadKey(d.Accent, d.Entries.OrderBy(e => e.Base))));

    private static ProbeResult Probe(Layout layout, out FakeKeyboardApi api)
    {
        api = new FakeKeyboardApi(layout);
        return new LayoutProber(api, api.ActiveLayout()).Read(layout.Name);
    }

    [Theory]
    [InlineData("us.kal")]
    [InlineData("es.kal")]
    public void Probing_a_fake_of_a_layout_gives_the_layout_back(string file)
    {
        var layout = Sample(file);

        var result = Probe(layout, out _);

        Assert.Equal(Comparable(layout), Comparable(result.Layout));
        Assert.True(result.Report.IsLossless);
    }

    [Fact]
    public void Dead_key_tables_include_space_giving_the_accent()
    {
        var layout = Sample("es.kal");

        var acute = Probe(layout, out _).Layout.FindDeadKey('´');

        Assert.NotNull(acute);
        Assert.Equal('á', acute!.Lookup('a'));
        Assert.Equal('´', acute.Lookup(' '));
    }

    [Fact]
    public void Caps_Lock_is_read_key_by_key()
    {
        var layout = Sample("us.kal");

        var probed = Probe(layout, out _).Layout;

        Assert.Equal(CapsBehavior.InvertsShift, probed.FindKey(new ScanCode(0x1E))!.Caps);   // [A]
        Assert.Equal(CapsBehavior.Ignored, probed.FindKey(new ScanCode(0x06))!.Caps);        // [5]
    }

    [Fact]
    public void Probing_never_leaves_a_dead_key_pending_for_the_next_read()
    {
        var layout = Sample("es.kal");
        var api = new FakeKeyboardApi(layout);
        var prober = new LayoutProber(api, api.ActiveLayout());

        var first = prober.Read("a").Layout;
        var second = new LayoutProber(api, api.ActiveLayout()).Read("a").Layout;

        Assert.Equal(Comparable(first), Comparable(second));
    }

    [Fact]
    public void A_ligature_key_is_read_whole_and_reported()
    {
        var key = new KeyBinding(new ScanCode(0x1E), KeyOutput.Chars("ab"), KeyOutput.Chars("AB"),
            KeyOutput.None, KeyOutput.None, CapsBehavior.Ignored);
        var layout = new Layout("lig", LayoutKind.Layout, null, new[] { key }, Array.Empty<DeadKey>());

        var result = Probe(layout, out _);

        Assert.Equal("ab", result.Layout.FindKey(new ScanCode(0x1E))!.Normal.Text);
        Assert.True(result.Report.LigatureKeys > 0);
    }

    // Key 1E is dead `, key 1F types a, and a after the dead key gives another dead key (¨).
    private sealed class ChainingKeyboard : IKeyboardApi
    {
        private bool _pending;

        public nint ActiveLayout() => 1;

        public IReadOnlyList<nint> LoadedLayouts() => new nint[] { 1 };

        public uint MapScanToVirtualKey(nint layout, ushort scanCode) =>
            scanCode switch { 0x1E => 0x41, 0x1F => 0x42, 0x39 => 0x20, _ => 0 };

        public int ToUnicode(nint layout, uint virtualKey, ushort scanCode, byte[] keyState, char[] buffer)
        {
            var plain = keyState[0x10] == 0 && keyState[0x11] == 0 && keyState[0x14] == 0;
            if (virtualKey == 0x20)
            {
                _pending = false;
                buffer[0] = ' ';
                return 1;
            }

            if (!plain)
            {
                return 0;
            }

            if (virtualKey == 0x41)
            {
                _pending = true;
                buffer[0] = '`';
                return -1;
            }

            if (_pending)
            {
                buffer[0] = '¨';
                return -1;
            }

            buffer[0] = 'a';
            return 1;
        }
    }

    [Fact]
    public void A_chained_dead_key_is_reported_not_dropped_silently()
    {
        var api = new ChainingKeyboard();

        var report = new LayoutProber(api, api.ActiveLayout()).Read("chain").Report;

        Assert.Equal(1, report.ChainedDead);
        Assert.False(report.IsLossless);
        Assert.Contains(report.Notes, n => n.StartsWith("chained"));
    }
}
