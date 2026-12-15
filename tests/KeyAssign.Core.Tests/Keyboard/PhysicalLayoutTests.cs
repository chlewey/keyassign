using KeyAssign.Core.Keyboard;
using KeyAssign.Core.Keys;
using KeyAssign.Core.Layouts;
using KeyAssign.Core.Layouts.Format;

namespace KeyAssign.Core.Tests.Keyboard;

public class PhysicalLayoutTests
{
    private static Layout Sample(string name) =>
        LayoutFormat.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", name))).Layout!;

    [Fact]
    public void Iso_has_one_key_more_than_ansi_the_one_between_left_shift_and_Z()
    {
        Assert.Equal(61, PhysicalLayouts.Ansi.Keys.Count);
        Assert.Equal(62, PhysicalLayouts.Iso.Keys.Count);
        Assert.Null(PhysicalLayouts.Ansi.Find(new ScanCode(0x56)));
        Assert.NotNull(PhysicalLayouts.Iso.Find(new ScanCode(0x56)));
    }

    [Theory]
    [InlineData(PhysicalShape.Ansi)]
    [InlineData(PhysicalShape.Iso)]
    public void No_two_keys_overlap_and_the_block_is_15_by_5(PhysicalShape shape)
    {
        var layout = PhysicalLayouts.Get(shape);
        var rects = layout.Keys.SelectMany(k => k.Rects.Select(r => (k.Code, r))).ToList();

        for (var i = 0; i < rects.Count; i++)
        {
            for (var j = i + 1; j < rects.Count; j++)
            {
                if (rects[i].Code == rects[j].Code)
                {
                    continue;
                }

                Assert.False(rects[i].r.Overlaps(rects[j].r), $"{rects[i].Code} overlaps {rects[j].Code}");
            }
        }

        Assert.Equal(15, layout.Width);
        Assert.Equal(5, layout.Height);
    }

    [Theory]
    [InlineData(PhysicalShape.Ansi)]
    [InlineData(PhysicalShape.Iso)]
    public void Every_row_is_filled_edge_to_edge(PhysicalShape shape)
    {
        var rects = PhysicalLayouts.Get(shape).Keys.SelectMany(k => k.Rects).ToList();

        for (var row = 0; row < 5; row++)
        {
            Assert.Equal(15, rects.Where(r => (int)r.Y == row).Sum(r => r.Width), 6);
        }
    }

    [Fact]
    public void The_iso_enter_is_an_L_of_two_rectangles_and_the_ansi_enter_is_one()
    {
        Assert.Equal(2, PhysicalLayouts.Iso.Find(new ScanCode(0x1C))!.Rects.Count);
        Assert.Single(PhysicalLayouts.Ansi.Find(new ScanCode(0x1C))!.Rects);
    }

    [Fact]
    public void Iso_has_a_place_for_every_character_key_and_ansi_for_all_but_the_extra_one()
    {
        var missingInIso = PhysicalLayouts.CharacterScanCodes.Where(c => PhysicalLayouts.Iso.Find(new ScanCode(c)) is null);
        var missingInAnsi = PhysicalLayouts.CharacterScanCodes.Where(c => PhysicalLayouts.Ansi.Find(new ScanCode(c)) is null);

        Assert.Empty(missingInIso);
        Assert.Equal(new ushort[] { 0x56 }, missingInAnsi.ToArray());
    }

    [Fact]
    public void A_key_the_shape_lacks_is_listed_not_dropped()
    {
        var iso = new Layout("iso", LayoutKind.Layout, null, new[]
        {
            new KeyBinding(new ScanCode(0x56), KeyOutput.Chars("<"), KeyOutput.Chars(">"), KeyOutput.None, KeyOutput.None, CapsBehavior.Ignored),
            new KeyBinding(new ScanCode(0x1E), KeyOutput.Chars("a"), KeyOutput.Chars("A"), KeyOutput.None, KeyOutput.None, CapsBehavior.InvertsShift),
        }, Array.Empty<DeadKey>());

        var lost = PhysicalLayouts.Ansi.KeysWithoutPlace(iso);

        Assert.Equal(new ScanCode(0x56), Assert.Single(lost).Code);
        Assert.Empty(PhysicalLayouts.Iso.KeysWithoutPlace(iso));
    }

    [Fact]
    public void The_suggestion_follows_the_extra_key_and_the_user_can_still_choose()
    {
        Assert.Equal(PhysicalShape.Ansi, PhysicalLayouts.Suggest(Sample("us.kal")));
        Assert.Equal(PhysicalShape.Iso, PhysicalLayouts.Suggest(Sample("es.kal")));
    }

    [Fact]
    public void Only_character_keys_are_editable()
    {
        Assert.True(PhysicalLayouts.Ansi.Find(new ScanCode(0x1E))!.IsCharacterKey);
        Assert.False(PhysicalLayouts.Ansi.Find(ScanCode.Tab)!.IsCharacterKey);
        Assert.False(PhysicalLayouts.Ansi.Find(ScanCode.LeftShift)!.IsCharacterKey);
    }
}
