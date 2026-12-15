using System.Globalization;
using System.Windows;
using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Reading;

namespace KeyAssign.App;

/// <summary>M3: read the layout in use and draw it on an ANSI or ISO keyboard. Changes nothing.</summary>
public partial class MainWindow : Window
{
    private readonly IKeyboardApi _keyboard = new Win32KeyboardApi();
    private Layout? _layout;
    private bool _userChoseShape;
    private bool _settingShape;
    private string _probeWarning = "";

    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ReadLayoutInUse();
    }

    private void OnReadClicked(object sender, RoutedEventArgs e) => ReadLayoutInUse();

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
        _layout = result.Layout;

        var dead = _layout.DeadKeys.Count;
        StatusText.Text = $"{_layout.Name}: {_layout.Keys.Count} keys, {dead} dead key{(dead == 1 ? "" : "s")}.";
        _probeWarning = result.Report.IsLossless
            ? ""
            : "Some entries cannot be shown yet: " + string.Join("; ", result.Report.Notes.Distinct().Take(3))
              + (result.Report.Notes.Distinct().Count() > 3 ? "; and more." : ".");

        var suggested = PhysicalLayouts.Suggest(_layout);
        SuggestionText.Text = $"(suggested for this layout: {suggested.ToString().ToUpperInvariant()})";
        if (!_userChoseShape)
        {
            _settingShape = true;
            (suggested == PhysicalShape.Iso ? IsoButton : AnsiButton).IsChecked = true;
            _settingShape = false;
        }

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

        WarningText.Text = (_probeWarning.Length > 0 && unplaced.Length > 0 ? _probeWarning + " " : _probeWarning) + unplaced;
    }

    // The handle's low word is the language; the high word tells layouts of one language apart.
    private static string NameOf(nint handle)
    {
        var language = (int)(handle & 0xFFFF);
        try
        {
            return CultureInfo.GetCultureInfo(language).DisplayName + " (layout in use)";
        }
        catch (CultureNotFoundException)
        {
            return $"Layout in use (0x{handle:X8})";
        }
    }
}
