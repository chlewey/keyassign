using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using KeyBinding = KeyAssign.Core.Layouts.KeyBinding;
using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts.Editing;
using KeyAssign.Core.Layouts.Reading;

namespace KeyAssign.App;

/// <summary>M3 and M4: read the layout in use, draw it on an ANSI or ISO keyboard and edit it in memory. Changes nothing on the machine.</summary>
public partial class MainWindow : Window
{
    private readonly IKeyboardApi _keyboard = new Win32KeyboardApi();
    private LayoutEditor? _editor;
    private Layout? _layout => _editor?.Current;
    private bool _userChoseShape;
    private bool _settingShape;
    private string _probeWarning = "";
    private string _editWarning = "";
    private readonly TypingSimulator _typing = new();
    private ScanCode _lastScan;

    public MainWindow()
    {
        InitializeComponent();
    }

    // WPF does not give a key's scan code, so the window's message hook keeps the last one (R1.7).
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(KeyHook);
    }

    private nint KeyHook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        const int WmKeyDown = 0x100, WmSysKeyDown = 0x104;
        if (msg is WmKeyDown or WmSysKeyDown)
        {
            var bits = lParam.ToInt64();
            var scan = (ushort)((bits >> 16) & 0xFF);
            _lastScan = new ScanCode((bits >> 24 & 1) == 1 ? (ushort)(0xE000 | scan) : scan);
        }

        return 0;
    }

    private void OnTestKeyDown(object sender, KeyEventArgs e)
    {
        if (_editor is null)
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var ctrl = System.Windows.Input.Keyboard.IsKeyDown(Key.LeftCtrl) || System.Windows.Input.Keyboard.IsKeyDown(Key.RightCtrl);
        var alt = System.Windows.Input.Keyboard.IsKeyDown(Key.LeftAlt) || System.Windows.Input.Keyboard.IsKeyDown(Key.RightAlt);
        var altGr = System.Windows.Input.Keyboard.IsKeyDown(Key.RightAlt) || (ctrl && alt);
        if ((ctrl || alt) && !altGr)
        {
            return; // Ctrl+C, Alt+F4 and the like stay with the system
        }

        var shift = System.Windows.Input.Keyboard.IsKeyDown(Key.LeftShift) || System.Windows.Input.Keyboard.IsKeyDown(Key.RightShift);
        var text = _typing.Press(_editor.Current, _lastScan, shift, altGr, System.Windows.Input.Keyboard.IsKeyToggled(Key.CapsLock));
        if (text is null)
        {
            if (key is not (Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                or Key.CapsLock or Key.LWin or Key.RWin))
            {
                _typing.Reset(); // Backspace, arrows and so on cancel a pending dead key
            }

            ShowPending();
            return;
        }

        e.Handled = true;
        var start = TestBox.SelectionStart;
        TestBox.SelectedText = text;
        TestBox.Select(start + text.Length, 0);
        ShowPending();
    }

    private void ShowPending() =>
        TestHint.Text = _typing.PendingDead is { } accent
            ? $"Dead key {accent} is waiting for the next character."
            : "Click here and type: the keys use the layout being edited, not the one Windows has. Right Alt acts as AltGr here.";

    private void OnTestFocusLost(object sender, KeyboardFocusChangedEventArgs e)
    {
        _typing.Reset();
        ShowPending();
    }

    private void OnClearTest(object sender, RoutedEventArgs e)
    {
        TestBox.Clear();
        _typing.Reset();
        ShowPending();
        TestBox.Focus();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ReadLayoutInUse();
    }

    private void OnReadClicked(object sender, RoutedEventArgs e)
    {
        if (_editor is { IsModified: true }
            && MessageBox.Show(this, "Reading the layout in use discards your edits. Continue?", "Key Assign",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        ReadLayoutInUse();
    }

    private void OnUndoClicked(object sender, RoutedEventArgs e) => _editor?.Undo();

    private void OnRedoClicked(object sender, RoutedEventArgs e) => _editor?.Redo();

    private void OnKeyClicked(object sender, ScanCode code)
    {
        if (_editor is null)
        {
            return;
        }

        var key = _editor.Current.FindKey(code) ?? new KeyBinding(code, KeyOutput.None, KeyOutput.None,
            KeyOutput.None, KeyOutput.None, CapsBehavior.Ignored);
        var dialog = new KeyDialog(key) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.Result is { } edited)
        {
            _editor.SetKey(edited);
            if (dialog.OpenTableFor is { } accent)
            {
                new DeadKeyDialog(_editor, accent, Keyboard.Shape) { Owner = this }.ShowDialog();
            }
        }
    }

    private void OnShapeChecked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _settingShape)
        {
            return;
        }

        _userChoseShape = true;
        ApplyShape();
    }

    private void ReadLayoutInUse()
    {
        var handle = _keyboard.ActiveLayout();
        var result = new LayoutProber(_keyboard, handle).Read(NameOf(handle));
        _editor = new LayoutEditor(result.Layout);
        _editor.Changed += (_, _) => RefreshEditor();
        _probeWarning = result.Report.IsLossless
            ? ""
            : "Some entries cannot be shown yet: " + string.Join("; ", result.Report.Notes.Distinct().Take(3))
              + (result.Report.Notes.Distinct().Count() > 3 ? "; and more." : ".");

        var suggested = PhysicalLayouts.Suggest(_editor.Current);
        SuggestionText.Text = $"(suggested for this layout: {suggested.ToString().ToUpperInvariant()})";
        if (!_userChoseShape)
        {
            _settingShape = true;
            (suggested == PhysicalShape.Iso ? IsoButton : AnsiButton).IsChecked = true;
            _settingShape = false;
        }

        ApplyShape();
        RefreshEditor();
    }

    // Everything that depends on the layout being edited: the drawing, undo and redo, the warnings and the diff.
    private void RefreshEditor()
    {
        if (_editor is null)
        {
            return;
        }

        var layout = _editor.Current;
        var dead = layout.DeadKeys.Count;
        StatusText.Text = $"{layout.Name}: {layout.Keys.Count} keys, {dead} dead key{(dead == 1 ? "" : "s")}"
            + (_editor.IsModified ? " (edited)." : ".")
            + (layout.UsesAltGr ? " Right Alt acts as AltGr." : " No AltGr level: Right Alt is a plain Alt.");
        _typing.Reset();
        ShowPending();
        UndoButton.IsEnabled = _editor.CanUndo;
        RedoButton.IsEnabled = _editor.CanRedo;

        var changes = LayoutDiff.Between(_editor.Original, layout);
        ChangesList.ItemsSource = changes.Select(c => c.Description).ToList();
        ChangesExpander.IsEnabled = changes.Count > 0;
        ChangesExpander.Header = changes.Count == 0 ? "Changes from the layout read" : $"Changes from the layout read ({changes.Count})";
        _editWarning = string.Join(" ", LayoutCheck.Run(_editor.Original, layout).Select(w => w.Message));
        ApplyShape();
    }

    private void ApplyShape()
    {
        Keyboard.Layout = _layout;
        Keyboard.Shape = IsoButton.IsChecked == true ? PhysicalShape.Iso : PhysicalShape.Ansi;

        var lost = Keyboard.Unplaced;
        var unplaced = "";
        if (lost.Count > 0 && _layout is not null)
        {
            var codes = string.Join(", ", lost.Select(k => k.Code.ToString()));
            unplaced = $"Keys with no place on {Keyboard.Shape.ToString().ToUpperInvariant()}: {codes}.";
        }

        WarningText.Text = string.Join(" ", new[] { _probeWarning, _editWarning, unplaced }.Where(t => t.Length > 0));
    }

    // The name Windows shows, from the registry; the language alone if the handle matches no installed layout.
    private string NameOf(nint handle)
    {
        var culture = "";
        try
        {
            culture = CultureInfo.GetCultureInfo(LayoutHandle.LanguageId(handle)).DisplayName;
        }
        catch (CultureNotFoundException)
        {
        }

        var name = new RegistryLayoutCatalog().NameOf(handle);
        return (name, culture) switch
        {
            ({ Length: > 0 }, { Length: > 0 }) => $"{name} ({culture})",
            ({ Length: > 0 }, _) => name,
            (_, { Length: > 0 }) => culture,
            _ => $"Layout 0x{handle:X8}",
        };
    }
}
