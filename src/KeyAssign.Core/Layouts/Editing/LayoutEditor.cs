using KeyAssign.Core.Keys;

namespace KeyAssign.Core.Layouts.Editing;

/// <summary>
/// The editing session for one layout (M4): every change makes a new immutable
/// <see cref="Layout"/>, so undo and redo (R1.8) are a walk along a list, and the layout
/// the session started from is always at hand for the diff. It has no UI and touches nothing
/// on the machine.
/// </summary>
public sealed class LayoutEditor
{
    private readonly List<Layout> _history;
    private int _position;

    public LayoutEditor(Layout start)
    {
        ArgumentNullException.ThrowIfNull(start);
        _history = new List<Layout> { start };
    }

    /// <summary>The layout the session started from.</summary>
    public Layout Original => _history[0];

    public Layout Current => _history[_position];

    public bool CanUndo => _position > 0;

    public bool CanRedo => _position < _history.Count - 1;

    /// <summary>True when the current layout differs from the original.</summary>
    public bool IsModified => !Current.Equals(Original);

    /// <summary>Raised after any change, undo or redo.</summary>
    public event EventHandler? Changed;

    public void Undo()
    {
        if (CanUndo)
        {
            _position--;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Redo()
    {
        if (CanRedo)
        {
            _position++;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Sets what a key types at a level. A new dead accent gets an empty table (R3.8 then warns).</summary>
    public void SetOutput(ScanCode code, Level level, KeyOutput output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var key = Current.FindKey(code) ?? new KeyBinding(code, KeyOutput.None, KeyOutput.None, KeyOutput.None,
            KeyOutput.None, CapsBehavior.Ignored);
        var updated = key.With(level, output);

        // A key that was never given a Caps Lock behaviour gets the default for its new outputs (R2.3).
        if (Current.FindKey(code) is null)
        {
            updated = updated with { Caps = KeyBinding.DefaultCaps(updated.Normal, updated.Shift) };
        }

        var dead = Current.DeadKeys.ToList();
        if (output.Kind == OutputKind.Dead && dead.All(d => d.Accent != output.Accent))
        {
            dead.Add(new DeadKey(output.Accent, Array.Empty<DeadEntry>()));
        }

        Commit(WithKey(updated), dead);
    }

    /// <summary>Replaces a whole key in one step, as the key dialog does; new dead accents get empty tables.</summary>
    public void SetKey(KeyBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        var dead = Current.DeadKeys.ToList();
        foreach (var level in Enum.GetValues<Level>())
        {
            var output = binding[level];
            if (output.Kind == OutputKind.Dead && dead.All(d => d.Accent != output.Accent))
            {
                dead.Add(new DeadKey(output.Accent, Array.Empty<DeadEntry>()));
            }
        }

        Commit(WithKey(binding), dead);
    }

    /// <summary>Sets what Caps Lock does to a key (R2.3).</summary>
    public void SetCaps(ScanCode code, CapsBehavior caps)
    {
        var key = Current.FindKey(code) ?? throw new ArgumentException($"No key {code} in the layout.", nameof(code));
        Commit(WithKey(key with { Caps = caps }), Current.DeadKeys);
    }

    /// <summary>Adds or changes one line of a dead key's table (R3.3).</summary>
    public void SetDeadEntry(char accent, char baseChar, char result)
    {
        var table = Current.FindDeadKey(accent) ?? throw new ArgumentException($"No dead key '{accent}'.", nameof(accent));
        var entries = table.Entries.Where(e => e.Base != baseChar).ToList();
        var index = table.Entries.ToList().FindIndex(e => e.Base == baseChar);
        entries.Insert(index < 0 ? entries.Count : index, new DeadEntry(baseChar, result));
        ReplaceTable(table, entries);
    }

    /// <summary>
    /// Adds many lines to a dead key's table in one step, as when filling a layer (R3.4). A base that is
    /// already listed keeps its line unless <paramref name="overwrite"/> is set.
    /// </summary>
    public void SetDeadEntries(char accent, IEnumerable<DeadEntry> entries, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var table = Current.FindDeadKey(accent) ?? throw new ArgumentException($"No dead key '{accent}'.", nameof(accent));
        var merged = table.Entries.ToList();
        foreach (var entry in entries)
        {
            var i = merged.FindIndex(e => e.Base == entry.Base);
            if (i < 0)
            {
                merged.Add(entry);
            }
            else if (overwrite)
            {
                merged[i] = entry;
            }
        }

        ReplaceTable(table, merged);
    }

    public void RemoveDeadEntry(char accent, char baseChar)
    {
        var table = Current.FindDeadKey(accent) ?? throw new ArgumentException($"No dead key '{accent}'.", nameof(accent));
        if (table.Lookup(baseChar) is null)
        {
            return;
        }

        ReplaceTable(table, table.Entries.Where(e => e.Base != baseChar));
    }

    /// <summary>Removes a dead key's whole table. Keys that still use the accent stay dead and warn.</summary>
    public void RemoveDeadKey(char accent)
    {
        if (Current.FindDeadKey(accent) is null)
        {
            return;
        }

        Commit(Current.Keys, Current.DeadKeys.Where(d => d.Accent != accent));
    }

    private void ReplaceTable(DeadKey table, IEnumerable<DeadEntry> entries) =>
        Commit(Current.Keys, Current.DeadKeys.Select(d => d.Accent == table.Accent ? new DeadKey(d.Accent, entries) : d));

    private IReadOnlyList<KeyBinding> WithKey(KeyBinding updated)
    {
        var keys = Current.Keys.ToList();
        var i = keys.FindIndex(k => k.Code == updated.Code);
        if (i < 0)
        {
            keys.Add(updated);
        }
        else
        {
            keys[i] = updated;
        }

        return keys;
    }

    private void Commit(IEnumerable<KeyBinding> keys, IEnumerable<DeadKey> dead)
    {
        var next = new Layout(Current.Name, Current.Kind, Current.BaseLayout, keys, dead);
        if (next.Equals(Current))
        {
            return;
        }

        _history.RemoveRange(_position + 1, _history.Count - _position - 1);
        _history.Add(next);
        _position++;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
