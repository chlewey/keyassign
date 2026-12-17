using System.Globalization;

namespace KeyAssign.Core.Layouts.Editing;

/// <summary>
/// Turns what a person enters for a key into a <see cref="KeyOutput"/> (R1.1): typed or pasted
/// text, or Unicode code points written <c>U+00E1</c>, <c>00E1</c> or <c>0x00E1</c>, one or
/// more separated by spaces. Empty input is no output.
/// </summary>
public static class OutputInput
{
    public static bool TryParse(string? input, out KeyOutput output, out string error)
    {
        output = KeyOutput.None;
        error = "";
        if (string.IsNullOrEmpty(input))
        {
            return true;
        }

        var text = TryCodePoints(input) ?? input;
        if (text.Any(char.IsControl))
        {
            error = "Control characters can't be assigned to a key.";
            return false;
        }

        if (text.Length > KeyOutput.MaxLength)
        {
            error = $"A key can type at most {KeyOutput.MaxLength} UTF-16 code units; this is {text.Length}.";
            return false;
        }

        try
        {
            output = KeyOutput.Chars(text);
            return true;
        }
        catch (ArgumentException e)
        {
            error = e.Message;
            return false;
        }
    }

    // Every space-separated word is a code point in hex, or the whole input is not codes at all.
    private static string? TryCodePoints(string input)
    {
        var words = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || !words.All(LooksLikeCode))
        {
            return null;
        }

        var text = new System.Text.StringBuilder();
        foreach (var word in words)
        {
            var hex = word[2..];
            if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var cp)
                || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF))
            {
                return null;
            }

            text.Append(char.ConvertFromUtf32(cp));
        }

        return text.ToString();
    }

    private static bool LooksLikeCode(string word) =>
        word.Length > 2
        && (word.StartsWith("U+", StringComparison.OrdinalIgnoreCase) || word.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        && word[2..].All(Uri.IsHexDigit);
}
