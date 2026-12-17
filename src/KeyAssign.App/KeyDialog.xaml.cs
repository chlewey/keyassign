using System.Windows;
using System.Windows.Controls;
using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Editing;

namespace KeyAssign.App;

/// <summary>
/// The dialog a click on a key opens (R1.1): what it types normally, with Shift, with AltGr and
/// with AltGr+Shift, each entered by typing, pasting or a Unicode code, with a "dead key" tick
/// per level and the key's Caps Lock behaviour. The dead key table is edited elsewhere.
/// </summary>
public partial class KeyDialog : Window
{
    private static readonly (Level Level, string Label)[] LevelRows =
    {
        (Level.Normal, "Normal"),
        (Level.Shift, "Shift"),
        (Level.AltGr, "AltGr"),
        (Level.AltGrShift, "AltGr+Shift"),
    };

    private static readonly (CapsBehavior Value, string Label, string Hint)[] CapsChoices =
    {
        (CapsBehavior.Ignored, "Ignored", "Caps Lock changes nothing on this key, as for digits."),
        (CapsBehavior.InvertsShift, "Swaps Normal and Shift", "As for letters: with Caps Lock, the key types its Shift output."),
        (CapsBehavior.InvertsShiftAndAltGr, "Swaps Normal/Shift and AltGr/AltGr+Shift", "As above, and the same swap at the AltGr levels."),
    };

    private readonly KeyBinding _start;
    private readonly Dictionary<Level, (TextBox Text, CheckBox Dead)> _fields = new();

    /// <summary>The key as edited, after OK.</summary>
    public KeyBinding? Result { get; private set; }

    /// <summary>Set when the person chose "Edit table…": the accent whose table to open once the key is saved.</summary>
    public char? OpenTableFor { get; private set; }

    public KeyDialog(KeyBinding start)
    {
        InitializeComponent();
        _start = start;
        Heading.Text = $"Key {start.Code}";

        for (var i = 0; i < LevelRows.Length; i++)
        {
            var (level, label) = LevelRows[i];
            Rows_Add();
            var output = start[level];
            var text = new TextBox
            {
                Margin = new Thickness(0, 3, 6, 3),
                Padding = new Thickness(4, 3, 4, 3),
                FontSize = 15,
                Text = output.Kind == OutputKind.None ? "" : output.Text,
            };
            var dead = new CheckBox { Content = "Dead key", VerticalAlignment = VerticalAlignment.Center, IsChecked = output.Kind == OutputKind.Dead };
            var table = new Button { Content = "Edit table…", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(8, 0, 0, 0) };
            text.TextChanged += (_, _) => Validate();
            dead.Click += (_, _) => Validate();
            table.Click += (_, _) => Accept(level);
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(dead);
            right.Children.Add(table);
            dead.Checked += (_, _) => table.IsEnabled = true;
            dead.Unchecked += (_, _) => table.IsEnabled = false;
            table.IsEnabled = dead.IsChecked == true;

            var caption = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(caption, i);
            Grid.SetRow(text, i);
            Grid.SetColumn(text, 1);
            Grid.SetRow(right, i);
            Grid.SetColumn(right, 2);
            Rows_Children(caption, text, right);
            _fields[level] = (text, dead);
        }

        foreach (var choice in CapsChoices)
        {
            CapsBox.Items.Add(choice.Label);
        }

        CapsBox.SelectedIndex = Array.FindIndex(CapsChoices, c => c.Value == start.Caps);
        CapsBox.SelectionChanged += (_, _) => CapsHint.Text = CapsChoices[Math.Max(0, CapsBox.SelectedIndex)].Hint;
        CapsHint.Text = CapsChoices[Math.Max(0, CapsBox.SelectedIndex)].Hint;
        Validate();
    }

    // Small helpers so the loop above reads in order.
    private void Rows_Add() => LevelGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

    private void Rows_Children(params UIElement[] items)
    {
        foreach (var item in items)
        {
            LevelGrid.Children.Add(item);
        }
    }

    private bool TryRead(Level level, out KeyOutput output, out string error)
    {
        var (text, dead) = _fields[level];
        if (!OutputInput.TryParse(text.Text, out output, out error))
        {
            return false;
        }

        if (dead.IsChecked == true && output.Kind == OutputKind.Text)
        {
            if (output.Text.Length != 1 || char.IsSurrogate(output.Text[0]))
            {
                error = "A dead key's accent is one character.";
                return false;
            }

            output = KeyOutput.Dead(output.Text[0]);
        }

        return true;
    }

    private bool Validate()
    {
        foreach (var (level, label) in LevelRows)
        {
            if (!TryRead(level, out _, out var error))
            {
                ErrorText.Text = $"{label}: {error}";
                OkButton.IsEnabled = false;
                return false;
            }
        }

        ErrorText.Text = "";
        OkButton.IsEnabled = true;
        return true;
    }

    private void OnOk(object sender, RoutedEventArgs e) => Accept(null);

    // Saves the key and closes; with a level, the main window then opens that dead key's table.
    private void Accept(Level? editTableOf)
    {
        if (!Validate())
        {
            return;
        }

        var key = _start;
        foreach (var (level, _) in LevelRows)
        {
            TryRead(level, out var output, out _);
            key = key.With(level, output);
        }

        Result = key with { Caps = CapsChoices[Math.Max(0, CapsBox.SelectedIndex)].Value };
        if (editTableOf is { } tableLevel && Result[tableLevel].Kind == OutputKind.Dead)
        {
            OpenTableFor = Result[tableLevel].Accent;
        }

        DialogResult = true;
    }
}
