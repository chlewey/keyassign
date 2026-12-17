using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Editing;

namespace KeyAssign.Core.Tests.Layouts;

public class LayerBuilderTests
{
    [Fact]
    public void Pairs_map_each_base_to_its_result_with_capitals()
    {
        Assert.True(LayerBuilder.TryPairs("ab", "аб", true, out var entries, out _));
        Assert.Equal(new[] { new DeadEntry('a', 'а'), new DeadEntry('b', 'б'), new DeadEntry('A', 'А'), new DeadEntry('B', 'Б') }, entries);
    }

    [Fact]
    public void Without_capitals_only_the_given_pairs_are_made()
    {
        Assert.True(LayerBuilder.TryPairs("ab", "аб", false, out var entries, out _));
        Assert.Equal(2, entries.Count);
    }

    [Fact]
    public void Spaces_are_ignored_so_groups_can_be_typed_apart()
    {
        Assert.True(LayerBuilder.TryPairs("a b", "а б", false, out var entries, out _));
        Assert.Equal(2, entries.Count);
    }

    [Theory]
    [InlineData("abc", "аб")]      // different lengths
    [InlineData("aa", "аб")]       // repeated base
    [InlineData("a", "\U0001F600")] // outside the BMP
    [InlineData("a", "\t")]        // control character
    public void Bad_pairs_are_refused_with_a_reason(string bases, string results)
    {
        Assert.False(LayerBuilder.TryPairs(bases, results, true, out var entries, out var error));
        Assert.Empty(entries);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void A_capital_is_not_made_when_a_side_has_none()
    {
        Assert.True(LayerBuilder.TryPairs("1", "а", true, out var entries, out _));
        Assert.Single(entries);
    }

    [Fact]
    public void Every_preset_builds_without_clashes_and_covers_its_letters()
    {
        foreach (var preset in LayerBuilder.Presets)
        {
            Assert.True(LayerBuilder.TryPreset(preset, out var entries, out var error), preset.Name + ": " + error);
            Assert.Equal(preset.Bases.Length * 2, entries.Count);
            Assert.All(entries, e => Assert.NotEqual(e.Base, e.Result));
        }
    }

    [Fact]
    public void The_cyrillic_preset_covers_the_whole_latin_alphabet()
    {
        var cyrillic = LayerBuilder.Presets.First(p => p.Name.StartsWith("Cyrillic"));
        Assert.Equal("abcdefghijklmnopqrstuvwxyz", new string(cyrillic.Bases.OrderBy(c => c).ToArray()));
    }

    private static readonly ScanCode K = new(0x25);
    private static readonly ScanCode A = new(0x1E);

    private static LayoutEditor Editor() => new(new Layout("t", LayoutKind.Layout, null,
        new[]
        {
            new KeyBinding(K, KeyOutput.Chars("k"), KeyOutput.Chars("K"), KeyOutput.Dead('Ђ'), KeyOutput.None, CapsBehavior.InvertsShift),
            new KeyBinding(A, KeyOutput.Chars("a"), KeyOutput.Chars("A"), KeyOutput.None, KeyOutput.None, CapsBehavior.InvertsShift),
        },
        new[] { new DeadKey('Ђ', new[] { new DeadEntry('a', 'x') }) }));

    [Fact]
    public void Filling_a_layer_is_one_undoable_step_and_keeps_existing_entries_by_default()
    {
        var editor = Editor();
        LayerBuilder.TryPreset(LayerBuilder.Presets[0], out var entries, out _);
        editor.SetDeadEntries('Ђ', entries, overwrite: false);

        var table = editor.Current.FindDeadKey('Ђ')!;
        Assert.Equal('x', table.Lookup('a'));       // kept
        Assert.Equal('Б', table.Lookup('B'));       // added
        Assert.Equal(entries.Count, table.Entries.Count);

        editor.Undo();
        Assert.Single(editor.Current.FindDeadKey('Ђ')!.Entries);
        Assert.False(editor.CanUndo);
    }

    [Fact]
    public void Overwrite_replaces_the_existing_line_in_place()
    {
        var editor = Editor();
        LayerBuilder.TryPreset(LayerBuilder.Presets[0], out var entries, out _);
        editor.SetDeadEntries('Ђ', entries, overwrite: true);

        var table = editor.Current.FindDeadKey('Ђ')!;
        Assert.Equal('а', table.Lookup('a'));
        Assert.Equal('a', table.Entries[0].Base);
    }

    [Fact]
    public void A_layer_types_only_the_first_character_in_the_other_script()
    {
        var editor = Editor();
        LayerBuilder.TryPreset(LayerBuilder.Presets[0], out var entries, out _);
        editor.SetDeadEntries('Ђ', entries, overwrite: true);

        var sim = new TypingSimulator();
        Assert.Equal("", sim.Press(editor.Current, K, false, true, false));
        Assert.Equal("А", sim.Press(editor.Current, A, true, false, false));
        Assert.Equal("A", sim.Press(editor.Current, A, true, false, false)); // the layer was one-shot
    }

    [Fact]
    public void Filling_a_table_that_does_not_exist_is_refused() =>
        Assert.Throws<ArgumentException>(() => Editor().SetDeadEntries('^', new[] { new DeadEntry('a', 'b') }, false));
}
