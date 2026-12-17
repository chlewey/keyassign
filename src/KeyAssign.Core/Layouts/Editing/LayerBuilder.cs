namespace KeyAssign.Core.Layouts.Editing;

/// <summary>
/// Builds the table of a layer (R3.4): a dead key whose table maps a whole alphabet, so that
/// the next character, and only that one, comes out in another script. It only makes entries;
/// <see cref="LayoutEditor.SetDeadEntries"/> puts them in a layout.
/// </summary>
public static class LayerBuilder
{
    /// <summary>A ready-made alphabet: each base character pairs, in order, with its result.</summary>
    public sealed record Preset(string Name, string Bases, string Results);

    public static IReadOnlyList<Preset> Presets { get; } = new[]
    {
        new Preset("Cyrillic (Russian, phonetic)", "abvgdezijklmnoprstufhcywqx", "абвгдезийклмнопрстуфхцышщж"),
        new Preset("Greek (phonetic)", "abgdezhqiklmnxoprstufcywj", "αβγδεζηθικλμνξοπρστυφχψως"),
    };

    /// <summary>
    /// Pairs <paramref name="bases"/> with <paramref name="results"/> character by character.
    /// Spaces are ignored (a space after a dead key types the accent). With <paramref name="withCapitals"/>,
    /// each pair whose two sides have a single-character capital gets a capital entry as well.
    /// </summary>
    public static bool TryPairs(string bases, string results, bool withCapitals, out IReadOnlyList<DeadEntry> entries, out string error)
    {
        entries = Array.Empty<DeadEntry>();
        var from = bases.Where(c => c != ' ').ToArray();
        var to = results.Where(c => c != ' ').ToArray();

        if (from.Length != to.Length)
        {
            error = $"There are {from.Length} base characters and {to.Length} results; they must pair one to one.";
            return false;
        }

        if (from.Concat(to).Any(c => char.IsSurrogate(c) || char.IsControl(c)))
        {
            error = "A table holds single BMP characters, with no control characters.";
            return false;
        }

        var list = new List<DeadEntry>();
        for (var i = 0; i < from.Length; i++)
        {
            list.Add(new DeadEntry(from[i], to[i]));
        }

        if (withCapitals)
        {
            for (var i = 0; i < from.Length; i++)
            {
                var upperBase = char.ToUpperInvariant(from[i]);
                var upperResult = char.ToUpperInvariant(to[i]);
                if (upperBase != from[i] && upperResult != to[i])
                {
                    list.Add(new DeadEntry(upperBase, upperResult));
                }
            }
        }

        var duplicate = list.GroupBy(e => e.Base).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            error = $"The base character '{duplicate.Key}' appears twice.";
            return false;
        }

        entries = list;
        error = "";
        return true;
    }

    public static bool TryPreset(Preset preset, out IReadOnlyList<DeadEntry> entries, out string error) =>
        TryPairs(preset.Bases, preset.Results, true, out entries, out error);
}
