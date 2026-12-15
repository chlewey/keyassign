using System.Globalization;
using System.Text;

namespace KeyAssign.Core.Layouts;

/// <summary>
/// What to write on a key cap for an output (R1.1): the character itself where it can be
/// seen, and something readable where it cannot.
/// </summary>
public static class KeyLegend
{
    private const string DottedCircle = "◌";

    public static string For(KeyOutput output) => output.Kind switch
    {
        OutputKind.None => "",
        OutputKind.Dead => Visible(output.Text),
        _ => string.Concat(TextElements(output.Text).Select(Visible)),
    };

    /// <summary>True for a dead key, which the view draws in another colour.</summary>
    public static bool IsDead(KeyOutput output) => output.Kind == OutputKind.Dead;

    private static IEnumerable<string> TextElements(string text)
    {
        var e = StringInfo.GetTextElementEnumerator(text);
        while (e.MoveNext())
        {
            yield return (string)e.Current;
        }
    }

    private static string Visible(string element)
    {
        if (element == " ")
        {
            return "␣";
        }

        var first = element[0];
        if (char.IsControl(first) || char.GetUnicodeCategory(first) is UnicodeCategory.Format or UnicodeCategory.PrivateUse
            or UnicodeCategory.OtherNotAssigned or UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator)
        {
            return string.Concat(Runes(element).Select(r => $"U+{r.Value:X4}"));
        }

        // A combining mark on its own needs something to sit on.
        return char.GetUnicodeCategory(first) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
            ? DottedCircle + element
            : element;
    }

    private static IEnumerable<Rune> Runes(string s) => s.EnumerateRunes();
}
