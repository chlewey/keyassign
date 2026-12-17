using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Editing;

namespace KeyAssign.Core.Tests.Layouts;

public class TypingSimulatorTests
{
    private static readonly ScanCode A = new(0x1E);
    private static readonly ScanCode Five = new(0x06);
    private static readonly ScanCode Quote = new(0x28);
    private static readonly ScanCode Space = new(0x39);
    private static readonly ScanCode Tilde = new(0x29);

    private static KeyBinding Key(ScanCode c, string n, string s, string altGr = "", string altGrShift = "", CapsBehavior caps = CapsBehavior.Ignored) =>
        new(c, KeyOutput.Chars(n), KeyOutput.Chars(s),
            altGr == "" ? KeyOutput.None : KeyOutput.Chars(altGr),
            altGrShift == "" ? KeyOutput.None : KeyOutput.Chars(altGrShift), caps);

    private static Layout Sample() => new("t", LayoutKind.Layout, null,
        new[]
        {
            Key(A, "a", "A", "@", "Å", CapsBehavior.InvertsShift),
            Key(Five, "5", "%"),
            Key(Space, " ", " "),
            new KeyBinding(Quote, KeyOutput.Dead('´'), KeyOutput.Dead('¨'), KeyOutput.None, KeyOutput.None, CapsBehavior.Ignored),
            new KeyBinding(Tilde, KeyOutput.Chars("`"), KeyOutput.Chars("~"), KeyOutput.Dead('´'), KeyOutput.None, CapsBehavior.Ignored),
        },
        new[]
        {
            new DeadKey('´', new[] { new DeadEntry('a', 'á'), new DeadEntry('A', 'Á') }),
            new DeadKey('¨', new[] { new DeadEntry('a', 'ä') }),
        });

    private static string? Type(TypingSimulator sim, ScanCode code, bool shift = false, bool altGr = false, bool caps = false) =>
        sim.Press(Sample(), code, shift, altGr, caps);

    [Theory]
    [InlineData(false, false, "a")]
    [InlineData(true, false, "A")]
    [InlineData(false, true, "@")]
    [InlineData(true, true, "Å")]
    public void Each_level_types_its_output(bool shift, bool altGr, string expected) =>
        Assert.Equal(expected, Type(new TypingSimulator(), A, shift, altGr));

    [Fact]
    public void An_unbound_key_is_left_to_the_system() =>
        Assert.Null(Type(new TypingSimulator(), new ScanCode(0x10)));

    [Fact]
    public void A_bound_key_with_no_output_at_the_level_types_nothing() =>
        Assert.Equal("", Type(new TypingSimulator(), Five, altGr: true));

    [Fact]
    public void Caps_Lock_swaps_shift_only_where_the_key_says_so()
    {
        var sim = new TypingSimulator();
        Assert.Equal("A", Type(sim, A, caps: true));
        Assert.Equal("a", Type(sim, A, shift: true, caps: true));
        Assert.Equal("5", Type(sim, Five, caps: true));
        Assert.Equal("%", Type(sim, Five, shift: true, caps: true));
    }

    [Fact]
    public void Caps_Lock_does_not_touch_the_altgr_level_of_a_shift_only_key() =>
        Assert.Equal("@", Type(new TypingSimulator(), A, altGr: true, caps: true));

    [Fact]
    public void A_dead_key_types_nothing_and_composes_with_the_next_character()
    {
        var sim = new TypingSimulator();
        Assert.Equal("", Type(sim, Quote));
        Assert.Equal('´', sim.PendingDead);
        Assert.Equal("á", Type(sim, A));
        Assert.Null(sim.PendingDead);
        Assert.Equal("a", Type(sim, A));
    }

    [Fact]
    public void Composition_uses_the_levels_of_the_second_key()
    {
        var sim = new TypingSimulator();
        Type(sim, Quote);
        Assert.Equal("Á", Type(sim, A, shift: true));
    }

    [Fact]
    public void An_unlisted_character_types_the_accent_and_itself()
    {
        var sim = new TypingSimulator();
        Type(sim, Quote);
        Assert.Equal("´5", Type(sim, Five));
    }

    [Fact]
    public void Space_after_a_dead_key_types_the_accent_alone()
    {
        var sim = new TypingSimulator();
        Type(sim, Quote);
        Assert.Equal("´", Type(sim, Space));
        Assert.Null(sim.PendingDead);
    }

    [Fact]
    public void Two_different_dead_keys_type_both_accents()
    {
        var sim = new TypingSimulator();
        Type(sim, Quote);
        Assert.Equal("´¨", Type(sim, Quote, shift: true));
        Assert.Null(sim.PendingDead);
    }

    [Fact]
    public void The_same_dead_key_twice_types_the_accent_twice_unless_the_table_lists_it()
    {
        var sim = new TypingSimulator();
        Type(sim, Quote);
        Assert.Equal("´´", Type(sim, Tilde, altGr: true));
    }

    [Fact]
    public void A_dead_key_listed_in_its_own_table_composes()
    {
        var layout = new Layout("t", LayoutKind.Layout, null,
            new[] { new KeyBinding(Quote, KeyOutput.Dead('´'), KeyOutput.None, KeyOutput.None, KeyOutput.None, CapsBehavior.Ignored) },
            new[] { new DeadKey('´', new[] { new DeadEntry('´', '˝') }) });
        var sim = new TypingSimulator();
        sim.Press(layout, Quote, false, false, false);
        Assert.Equal("˝", sim.Press(layout, Quote, false, false, false));
    }

    [Fact]
    public void An_empty_key_keeps_the_pending_dead_key()
    {
        var sim = new TypingSimulator();
        Type(sim, Quote);
        Assert.Equal("", Type(sim, Five, altGr: true));
        Assert.Equal('´', sim.PendingDead);
    }

    [Fact]
    public void Reset_forgets_the_pending_dead_key()
    {
        var sim = new TypingSimulator();
        Type(sim, Quote);
        sim.Reset();
        Assert.Equal("a", Type(sim, A));
    }

    [Fact]
    public void The_simulator_follows_the_layout_being_edited()
    {
        var editor = new LayoutEditor(Sample());
        var sim = new TypingSimulator();
        editor.SetOutput(A, Level.Normal, KeyOutput.Chars("ñ"));
        Assert.Equal("ñ", sim.Press(editor.Current, A, false, false, false));
        editor.Undo();
        Assert.Equal("a", sim.Press(editor.Current, A, false, false, false));
    }
}
