using KeyAssign.Core.Keys;

namespace KeyAssign.Core.Layouts.Editing;

/// <summary>One difference between two layouts, in words (R1.8).</summary>
public sealed record LayoutChange(string Description);

/// <summary>The changes needed to go from one layout to another. It only reads.</summary>
public static class LayoutDiff
{
    public static IReadOnlyList<LayoutChange> Between(Layout from, Layout to)
    {
        var changes = new List<LayoutChange>();

        var codes = from.Keys.Select(k => k.Code).Concat(to.Keys.Select(k => k.Code)).Distinct().OrderBy(c => c.Value);
        foreach (var code in codes)
        {
            var a = from.FindKey(code);
            var b = to.FindKey(code);
            foreach (var level in Enum.GetValues<Level>())
            {
                var before = a?[level] ?? KeyOutput.None;
                var after = b?[level] ?? KeyOutput.None;
                if (before != after)
                {
                    changes.Add(new($"Key {code} {level}: {before} → {after}"));
                }
            }

            if (a is not null && b is not null && a.Caps != b.Caps)
            {
                changes.Add(new($"Key {code} Caps Lock: {a.Caps} → {b.Caps}"));
            }
        }

        foreach (var accent in from.DeadKeys.Select(d => d.Accent).Concat(to.DeadKeys.Select(d => d.Accent)).Distinct())
        {
            var a = from.FindDeadKey(accent);
            var b = to.FindDeadKey(accent);
            if (a is null)
            {
                changes.Add(new($"Dead key '{accent}' added with {b!.Entries.Count} entries"));
            }
            else if (b is null)
            {
                changes.Add(new($"Dead key '{accent}' removed"));
            }
            else
            {
                foreach (var bc in a.Entries.Select(e => e.Base).Concat(b.Entries.Select(e => e.Base)).Distinct())
                {
                    var x = a.Lookup(bc);
                    var y = b.Lookup(bc);
                    if (x != y)
                    {
                        changes.Add(new($"Dead '{accent}' + '{bc}': {(x is null ? "none" : x.ToString())} → {(y is null ? "none" : y.ToString())}"));
                    }
                }
            }
        }

        return changes;
    }
}
