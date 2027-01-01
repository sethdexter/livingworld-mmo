using LivingWorld.Sim;
using Xunit;
namespace LivingWorld.Net.Tests;

public class DesignDepth
{
    [Fact]
    public void PaperTracksSealAndFlagsMissingSealOnCompare()
    {
        var original = new Paper { Id = 1, Day = 0, Text = "Grant", Writer = 0, Hand = 0, Seal = 0 };
        var forged = new Paper { Id = 2, Day = 0, Text = "Grant", Writer = 1, Hand = 0, Seal = -1, Skill = 1f };
        Assert.False(original.Forged);
        Assert.True(forged.Forged);
        Assert.Equal(0, original.Seal);
        Assert.Equal(-1, forged.Seal);
        Assert.True((original.Seal == original.Hand) != (forged.Seal == forged.Hand));
    }

    [Fact]
    public void MarkKeepsVisibleBendDistinctFromHiddenFlawAndSource()
    {
        var m = new Mark { Arm = Arm.Axe, Maker = "Aldric", Place = 1, Source = 2, Day = 10, Flaw = 0.05f, Bend = 0.65f };
        Assert.Equal(2, m.Source);
        Assert.NotEqual(m.Place, m.Source);
        Assert.True(m.Bend > 0.5f && m.Flaw < 0.15f);
    }

    [Fact]
    public void CallingsLastsMarksWoolAsPerishable()
    {
        Assert.True(Callings.Lasts[(int)Ware.Wool] < 1.0);
        Assert.Equal(1.0, Callings.Lasts[(int)Ware.Iron]);
    }
}
