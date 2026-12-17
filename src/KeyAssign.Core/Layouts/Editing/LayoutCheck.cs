namespace KeyAssign.Core.Layouts.Editing;

public enum CheckKind
{
    /// <summary>A character the starting layout could type that this one can't (R3.8).</summary>
    LostCharacter,

    /// <summary>A dead key with no entries, which types only its accent and the next character (R3.8).</summary>
    EmptyDeadTable,

    /// <summary>Two keys or levels make the same dead accent, so they share one table (R3.8).</summary>
    DuplicateDeadKey,

    /// <summary>A key is a dead key whose accent has no table, which a layout cannot be built from.</summary>
    MissingDeadTable,

    /// <summary>Right Alt starts or stops acting as AltGr because of the edit (R3.2).</summary>
    RightAltChange,
}

public sealed record CheckWarning(CheckKind Kind, string Message);

/// <summary>The conflict warnings of R3.8. It only reads the layouts.</summary>
public static class LayoutCheck
{
    /// <summary>Everything a layout can type: key text and dead key results, as UTF-16 characters and the accents themselves.</summary>
    public static HashSet<string> Typeable(Layout layout)
    {
        var set = new HashSet<string>();
        foreach (var key in layout.Keys)
        {
            foreach (var level in Enum.GetValues<Level>())
            {
                var output = key[level];
                if (output.Kind == OutputKind.Text)
                {
                    foreach (var element in Elements(output.Text))
                    {
                        set.Add(element);
                    }
                }
                else if (output.Kind == OutputKind.Dead)
                {
                    set.Add(output.Text); // space after a dead key types the accent
                }
            }
        }

        foreach (var dead in layout.DeadKeys)
        {
            foreach (var entry in dead.Entries)
            {
                set.Add(entry.Result.ToString());
            }
        }

        return set;
    }

    private static IEnumerable<string> Elements(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            yield return char.IsHighSurrogate(text[i]) && i + 1 < text.Length ? text.Substring(i++, 2) : text[i].ToString();
        }
    }

    public static IReadOnlyList<CheckWarning> Run(Layout original, Layout current)
    {
        var warnings = new List<CheckWarning>();

        var lost = Typeable(original).Except(Typeable(current)).OrderBy(c => c, StringComparer.Ordinal).ToList();
        if (lost.Count > 0)
        {
            var shown = string.Join(" ", lost.Take(12).Select(Describe));
            warnings.Add(new(CheckKind.LostCharacter,
                $"{lost.Count} character{(lost.Count == 1 ? "" : "s")} can no longer be typed: {shown}{(lost.Count > 12 ? " …" : "")}"));
        }

        if (!original.UsesAltGr && current.UsesAltGr)
        {
            warnings.Add(new(CheckKind.RightAltChange,
                "Right Alt will act as AltGr (Ctrl+Alt); shortcuts that use Right Alt as a plain Alt will stop working."));
        }
        else if (original.UsesAltGr && !current.UsesAltGr)
        {
            warnings.Add(new(CheckKind.RightAltChange, "Right Alt will no longer act as AltGr: no key has an AltGr output."));
        }

        var uses = current.Keys
            .SelectMany(k => Enum.GetValues<Level>().Select(l => (Key: k, Level: l, Output: k[l])))
            .Where(x => x.Output.Kind == OutputKind.Dead)
            .GroupBy(x => x.Output.Accent)
            .ToList();

        foreach (var group in uses)
        {
            if (group.Count() > 1)
            {
                var where = string.Join(", ", group.Select(x => $"{x.Key.Code} {x.Level}"));
                warnings.Add(new(CheckKind.DuplicateDeadKey,
                    $"Dead key '{group.Key}' is on {group.Count()} keys ({where}); they share one table."));
            }

            var table = current.FindDeadKey(group.Key);
            if (table is null)
            {
                warnings.Add(new(CheckKind.MissingDeadTable, $"Dead key '{group.Key}' has no table."));
            }
        }

        foreach (var table in current.DeadKeys.Where(t => t.Entries.Count == 0))
        {
            warnings.Add(new(CheckKind.EmptyDeadTable, $"Dead key '{table.Accent}' has an empty table."));
        }

        return warnings;
    }

    private static string Describe(string s) =>
        s.Length == 1 && !char.IsControl(s[0]) && !char.IsWhiteSpace(s[0]) && char.GetUnicodeCategory(s[0]) != System.Globalization.UnicodeCategory.NonSpacingMark
            ? s
            : "U+" + char.ConvertToUtf32(s, 0).ToString("X4");
}
