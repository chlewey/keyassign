using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Editing;

namespace KeyAssign.Core.Tests.Layouts;

public class LayoutEditorTests
{
    private static readonly ScanCode A = new(0x1E);
    private static readonly ScanCode B = new(0x30);

    private static KeyBinding Key(ScanCode code, string normal, string shift) =>
        new(code, KeyOutput.Chars(normal), KeyOutput.Chars(shift), KeyOutput.None, KeyOutput.None, CapsBehavior.InvertsShift);

    private static Layout Start() => new("t", LayoutKind.Layout, null,
        new[] { Key(A, "a", "A"), Key(B, "b", "B") },
        new[] { new DeadKey('´', new[] { new DeadEntry('a', 'á') }) });

    [Fact]
    public void Setting_an_output_changes_the_current_layout_only()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(A, Level.AltGr, KeyOutput.Chars("@"));

        Assert.Equal("@", editor.Current.FindKey(A)!.AltGr.Text);
        Assert.Equal(KeyOutput.None, editor.Original.FindKey(A)!.AltGr);
        Assert.True(editor.IsModified);
    }

    [Fact]
    public void Undo_and_redo_walk_the_history()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(A, Level.AltGr, KeyOutput.Chars("@"));
        editor.SetOutput(A, Level.AltGr, KeyOutput.Chars("#"));

        editor.Undo();
        Assert.Equal("@", editor.Current.FindKey(A)!.AltGr.Text);
        editor.Undo();
        Assert.False(editor.IsModified);
        Assert.False(editor.CanUndo);
        editor.Redo();
        editor.Redo();
        Assert.Equal("#", editor.Current.FindKey(A)!.AltGr.Text);
        Assert.False(editor.CanRedo);
    }

    [Fact]
    public void A_new_change_after_undo_drops_the_redo_branch()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(A, Level.AltGr, KeyOutput.Chars("@"));
        editor.Undo();
        editor.SetOutput(A, Level.AltGr, KeyOutput.Chars("#"));

        Assert.False(editor.CanRedo);
    }

    [Fact]
    public void A_change_that_changes_nothing_is_not_a_step()
    {
        var editor = new LayoutEditor(Start());
        var raised = 0;
        editor.Changed += (_, _) => raised++;
        editor.SetOutput(A, Level.Normal, KeyOutput.Chars("a"));

        Assert.False(editor.CanUndo);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void Changed_is_raised_by_edits_undo_and_redo()
    {
        var editor = new LayoutEditor(Start());
        var raised = 0;
        editor.Changed += (_, _) => raised++;
        editor.SetCaps(A, CapsBehavior.Ignored);
        editor.Undo();
        editor.Redo();

        Assert.Equal(3, raised);
    }

    [Fact]
    public void Making_a_key_dead_creates_an_empty_table_and_warns()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(B, Level.AltGr, KeyOutput.Dead('~'));

        Assert.NotNull(editor.Current.FindDeadKey('~'));
        Assert.Contains(LayoutCheck.Run(editor.Original, editor.Current), w => w.Kind == CheckKind.EmptyDeadTable);
    }

    [Fact]
    public void Dead_table_entries_can_be_added_changed_and_removed()
    {
        var editor = new LayoutEditor(Start());
        editor.SetDeadEntry('´', 'e', 'é');
        editor.SetDeadEntry('´', 'a', 'à');
        Assert.Equal('é', editor.Current.FindDeadKey('´')!.Lookup('e'));
        Assert.Equal('à', editor.Current.FindDeadKey('´')!.Lookup('a'));
        Assert.Equal(2, editor.Current.FindDeadKey('´')!.Entries.Count);

        editor.RemoveDeadEntry('´', 'a');
        Assert.Null(editor.Current.FindDeadKey('´')!.Lookup('a'));
    }

    [Fact]
    public void Editing_a_table_that_does_not_exist_is_refused() =>
        Assert.Throws<ArgumentException>(() => new LayoutEditor(Start()).SetDeadEntry('^', 'a', 'â'));

    [Fact]
    public void A_key_not_in_the_layout_is_added_with_a_default_caps_behaviour()
    {
        var editor = new LayoutEditor(Start());
        var code = new ScanCode(0x2C);
        editor.SetOutput(code, Level.Normal, KeyOutput.Chars("z"));
        editor.SetOutput(code, Level.Shift, KeyOutput.Chars("Z"));

        Assert.Equal(3, editor.Current.Keys.Count);
        Assert.Equal(CapsBehavior.Ignored, editor.Current.FindKey(code)!.Caps);
    }

    [Fact]
    public void Removing_the_only_way_to_type_a_character_warns()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(B, Level.Shift, KeyOutput.None);
        editor.RemoveDeadEntry('´', 'a');

        var warnings = LayoutCheck.Run(editor.Original, editor.Current);
        var lost = Assert.Single(warnings, w => w.Kind == CheckKind.LostCharacter);
        Assert.Contains("B", lost.Message);
        Assert.Contains("á", lost.Message);
    }

    [Fact]
    public void A_character_moved_to_another_key_is_not_lost()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(B, Level.AltGr, KeyOutput.Chars("a"));
        editor.SetOutput(A, Level.Normal, KeyOutput.None);

        Assert.DoesNotContain(LayoutCheck.Run(editor.Original, editor.Current), w => w.Kind == CheckKind.LostCharacter);
    }

    [Fact]
    public void The_same_accent_on_two_keys_warns()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(A, Level.AltGr, KeyOutput.Dead('´'));
        editor.SetOutput(B, Level.AltGr, KeyOutput.Dead('´'));

        Assert.Contains(LayoutCheck.Run(editor.Original, editor.Current), w => w.Kind == CheckKind.DuplicateDeadKey);
    }

    [Fact]
    public void An_untouched_layout_has_no_warnings()
    {
        var layout = Start();
        Assert.Empty(LayoutCheck.Run(layout, layout));
    }

    [Fact]
    public void Giving_a_layout_its_first_altgr_output_makes_right_alt_altgr_and_says_so()
    {
        var editor = new LayoutEditor(Start());
        Assert.False(editor.Current.UsesAltGr);
        Assert.DoesNotContain(LayoutCheck.Run(editor.Original, editor.Current), w => w.Kind == CheckKind.RightAltChange);

        editor.SetOutput(A, Level.AltGr, KeyOutput.Chars("@"));
        Assert.True(editor.Current.UsesAltGr);
        Assert.Single(LayoutCheck.Run(editor.Original, editor.Current), w => w.Kind == CheckKind.RightAltChange);

        editor.SetOutput(B, Level.AltGrShift, KeyOutput.Chars("#"));
        editor.SetOutput(A, Level.AltGr, KeyOutput.None);
        Assert.True(editor.Current.UsesAltGr); // AltGr+Shift still counts
        editor.SetOutput(B, Level.AltGrShift, KeyOutput.None);
        Assert.False(editor.Current.UsesAltGr);
        Assert.DoesNotContain(LayoutCheck.Run(editor.Original, editor.Current), w => w.Kind == CheckKind.RightAltChange);
    }

    [Fact]
    public void A_dead_key_at_the_altgr_level_counts_as_altgr()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(A, Level.AltGr, KeyOutput.Dead('^'));
        Assert.True(editor.Current.UsesAltGr);
    }

    [Fact]
    public void Removing_the_only_altgr_outputs_of_a_layout_that_had_them_warns()
    {
        var withAltGr = new Layout("t", LayoutKind.Layout, null,
            new[] { Key(A, "a", "A") with { AltGr = KeyOutput.Chars("@") } }, Array.Empty<DeadKey>());
        var editor = new LayoutEditor(withAltGr);
        editor.SetOutput(A, Level.AltGr, KeyOutput.None);

        Assert.Contains(LayoutCheck.Run(editor.Original, editor.Current),
            w => w.Kind == CheckKind.RightAltChange && w.Message.Contains("no longer"));
    }

    [Fact]
    public void The_diff_lists_output_caps_and_table_changes()
    {
        var editor = new LayoutEditor(Start());
        editor.SetOutput(A, Level.AltGr, KeyOutput.Chars("@"));
        editor.SetCaps(B, CapsBehavior.Ignored);
        editor.SetDeadEntry('´', 'e', 'é');
        editor.RemoveDeadEntry('´', 'a');

        var text = LayoutDiff.Between(editor.Original, editor.Current).Select(c => c.Description).ToList();
        Assert.Contains(text, t => t.Contains("0x001E AltGr: none → @"));
        Assert.Contains(text, t => t.Contains("0x0030 Caps Lock: InvertsShift → Ignored"));
        Assert.Contains(text, t => t.Contains("'´' + 'e': none → é"));
        Assert.Contains(text, t => t.Contains("'´' + 'a': á → none"));
        Assert.Equal(4, text.Count);
    }

    [Fact]
    public void Identical_layouts_have_an_empty_diff() =>
        Assert.Empty(LayoutDiff.Between(Start(), Start()));

    [Theory]
    [InlineData("a", "a")]
    [InlineData("ñ", "ñ")]
    [InlineData("U+00E1", "á")]
    [InlineData("u+00e1", "á")]
    [InlineData("0x00E1", "á")]
    [InlineData("U+0061 U+0301", "á")]
    [InlineData("U+1F600", "\U0001F600")]
    [InlineData("cafe", "cafe")]
    [InlineData("10", "10")]
    public void Input_becomes_the_text_typed(string input, string expected)
    {
        Assert.True(OutputInput.TryParse(input, out var output, out _));
        Assert.Equal(expected, output.Text);
    }

    [Fact]
    public void Empty_input_is_no_output()
    {
        Assert.True(OutputInput.TryParse("", out var output, out _));
        Assert.Equal(KeyOutput.None, output);
    }

    [Theory]
    [InlineData("abcde")]
    [InlineData("U+0009")]
    [InlineData("U+D800 U+0041")]
    public void Bad_input_is_refused_with_a_reason(string input)
    {
        Assert.False(OutputInput.TryParse(input, out _, out var error));
        Assert.NotEmpty(error);
    }
}
