using KeyAssign.Core.Layouts;

namespace KeyAssign.Core.Tests.Layouts;

public class KeyLegendTests
{
    [Theory]
    [InlineData("a", "a")]
    [InlineData("ñ", "ñ")]
    [InlineData("€", "€")]
    [InlineData("ab", "ab")]
    [InlineData(" ", "␣")]
    [InlineData("́", "◌́")]
    [InlineData("​", "U+200B")]
    [InlineData(" ", "U+00A0")]
    [InlineData("\U0001F600", "\U0001F600")]
    public void Text_shows_itself_or_something_readable(string text, string legend) =>
        Assert.Equal(legend, KeyLegend.For(KeyOutput.Chars(text)));

    [Fact]
    public void None_is_empty_and_a_dead_key_shows_its_accent()
    {
        Assert.Equal("", KeyLegend.For(KeyOutput.None));
        Assert.Equal("´", KeyLegend.For(KeyOutput.Dead('´')));
        Assert.True(KeyLegend.IsDead(KeyOutput.Dead('´')));
        Assert.False(KeyLegend.IsDead(KeyOutput.Chars("a")));
    }

    [Fact]
    public void A_dead_key_that_is_a_combining_mark_gets_a_base_to_sit_on() =>
        Assert.Equal("◌́", KeyLegend.For(KeyOutput.Dead('́')));
}
