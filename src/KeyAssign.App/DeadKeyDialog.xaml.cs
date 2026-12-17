using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Editing;

namespace KeyAssign.App;

/// <summary>
/// The second keyboard of R3.3: it shows what every key types after one dead key and lets
/// you change the variants of the key you click. Each change is a step of the shared
/// <see cref="LayoutEditor"/>, so the main window's undo covers it.
/// </summary>
public partial class DeadKeyDialog : Window
{
    private readonly LayoutEditor _editor;
    private readonly char _accent;
    private ScanCode? _selected;

    public DeadKeyDialog(LayoutEditor editor, char accent, PhysicalShape shape)
    {
        InitializeComponent();
        _editor = editor;
        _accent = accent;
        Heading.Text = $"Dead key {KeyLegend.For(KeyOutput.Chars(accent.ToString()))}  (U+{(int)accent:X4})";
        Keyboard.DeadAccent = accent;
        Keyboard.Shape = shape;
        Keyboard.Layout = editor.Current;
        foreach (var preset in LayerBuilder.Presets)
        {
            PresetBox.Items.Add(preset.Name);
        }

        PresetBox.Items.Add("Custom pairs");
        PresetBox.SelectedIndex = 0;
        editor.Changed += OnEditorChanged;
        Closed += (_, _) => editor.Changed -= OnEditorChanged;
        Refresh();
    }

    private void OnPresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PresetBox.SelectedIndex is >= 0 && PresetBox.SelectedIndex < LayerBuilder.Presets.Count)
        {
            var preset = LayerBuilder.Presets[PresetBox.SelectedIndex];
            BasesBox.Text = preset.Bases;
            ResultsBox.Text = preset.Results;
        }
    }

    private void OnFillLayer(object sender, RoutedEventArgs e)
    {
        if (!LayerBuilder.TryPairs(BasesBox.Text, ResultsBox.Text, CapitalsBox.IsChecked == true, out var entries, out var error))
        {
            LayerMessage.Foreground = System.Windows.Media.Brushes.Firebrick;
            LayerMessage.Text = error;
            return;
        }

        var before = _editor.Current.FindDeadKey(_accent)?.Entries.Count ?? 0;
        _editor.SetDeadEntries(_accent, entries, OverwriteBox.IsChecked == true);
        var added = (_editor.Current.FindDeadKey(_accent)?.Entries.Count ?? 0) - before;
        LayerMessage.Foreground = System.Windows.Media.Brushes.Gray;
        LayerMessage.Text = $"{entries.Count} pair{(entries.Count == 1 ? "" : "s")} given, {added} new entr{(added == 1 ? "y" : "ies")} in the table. Undo takes it back in one step.";
    }

    private void OnEditorChanged(object? sender, EventArgs e) => Refresh();

    private void OnUndo(object sender, RoutedEventArgs e) => _editor.Undo();

    private void OnRedo(object sender, RoutedEventArgs e) => _editor.Redo();

    private void OnKeyClicked(object sender, ScanCode code)
    {
        _selected = code;
        ErrorText.Text = "";
        Refresh();
    }

    private void Refresh()
    {
        Keyboard.Layout = _editor.Current;
        UndoButton.IsEnabled = _editor.CanUndo;
        RedoButton.IsEnabled = _editor.CanRedo;

        var table = _editor.Current.FindDeadKey(_accent);
        SummaryText.Text = table is null
            ? "This dead key no longer has a table."
            : $"{table.Entries.Count} entr{(table.Entries.Count == 1 ? "y" : "ies")}."
              + (table.Entries.Count == 0 ? " An empty table types only the accent and the next character." : "");

        VariantRows.Items.Clear();
        if (_selected is not { } code || table is null)
        {
            SelectedText.Text = "No key selected";
            return;
        }

        var caption = PhysicalLayouts.Ansi.Find(code)?.Caption ?? PhysicalLayouts.Iso.Find(code)?.Caption ?? code.ToString();
        SelectedText.Text = $"Key {caption}";

        var key = _editor.Current.FindKey(code);
        var bases = new List<(string Label, char Base)>();
        if (key is not null)
        {
            foreach (var (level, label) in new[] { (Level.Normal, "Normal"), (Level.Shift, "Shift"), (Level.AltGr, "AltGr"), (Level.AltGrShift, "AltGr+Shift") })
            {
                var o = key[level];
                if (o.Kind == OutputKind.Text && o.Text.Length == 1 && !char.IsSurrogate(o.Text[0])
                    && bases.All(b => b.Base != o.Text[0]))
                {
                    bases.Add((label, o.Text[0]));
                }
            }
        }

        if (bases.Count == 0)
        {
            VariantRows.Items.Add(new TextBlock { Text = "This key types no single character, so nothing can follow the dead key on it.", Foreground = System.Windows.Media.Brushes.Gray });
            return;
        }

        foreach (var (level, baseChar) in bases)
        {
            VariantRows.Items.Add(Row(table, baseChar == ' ' ? "Space" : level, baseChar));
        }
    }

    private UIElement Row(DeadKey table, string label, char baseChar)
    {
        var current = table.Lookup(baseChar);
        var box = new TextBox
        {
            Width = 120,
            FontSize = 15,
            Padding = new Thickness(4, 3, 4, 3),
            Text = current?.ToString() ?? "",
        };
        void Commit() => CommitVariant(baseChar, box.Text, current);
        box.LostKeyboardFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
                e.Handled = true;
            }
        };

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
        panel.Children.Add(new TextBlock
        {
            Text = $"{label}  {KeyLegend.For(KeyOutput.Chars(baseChar.ToString()))}  →",
            Width = 170,
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(box);
        panel.Children.Add(new TextBlock
        {
            Text = baseChar == ' ' ? "  (empty types the accent itself)" : "  (empty: types the accent, then the character)",
            Foreground = System.Windows.Media.Brushes.Gray,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return panel;
    }

    private void CommitVariant(char baseChar, string input, char? current)
    {
        if (!OutputInput.TryParse(input.Trim(), out var output, out var error))
        {
            ErrorText.Text = error;
            return;
        }

        if (output.Kind == OutputKind.None)
        {
            ErrorText.Text = "";
            if (current is not null)
            {
                _editor.RemoveDeadEntry(_accent, baseChar);
            }

            return;
        }

        if (output.Text.Length != 1 || char.IsSurrogate(output.Text[0]))
        {
            ErrorText.Text = "A dead key table gives one BMP character per entry; a longer result needs a ligature on a key instead.";
            return;
        }

        ErrorText.Text = "";
        if (current != output.Text[0])
        {
            _editor.SetDeadEntry(_accent, baseChar, output.Text[0]);
        }
    }
}
