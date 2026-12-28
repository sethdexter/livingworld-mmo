using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class Signs
{
    static bool Hangs(Laid p) => p.Piece.StartsWith("sign_") || p.Piece == "hanging_sign";

    [Fact]
    public void ASignTakesAPlankAndHangsOverTheStreetOnEveryShapeOfHouse()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var d = Architect.For(new Needs(seed, 1 + seed % 8, Job.Smith, 3000 + seed * 400), new Pitch(new Plot(default, 0, 0), -2, 4, 4)); var signed = d with { Sign = Job.Smith };
            var h = new House { Stage = House.Finished, Design = d }; h.Redraw(signed);
            Assert.False(h.Complete); Assert.False(h.TakesDownNext); Assert.Equal(1, h.PlanksWanted(9)); h.Build(9, true); Assert.False(h.Complete);
            h.Planks = 1; h.Build(9, true); Assert.True(h.Complete); Assert.Equal(0, h.Planks); Assert.Equal(House.Finished, h.Stage);
            var sign = Assert.Single(h.Standing(), Hangs); Assert.Equal("sign_hammer", sign.Piece); Assert.Equal(4, sign.Z); Assert.Equal(0, sign.Turn); Assert.Equal(2.5f, sign.Y);
            h.Redraw(d); Assert.True(h.TakesDownNext); h.Build(9, true); Assert.True(h.Complete); Assert.Equal(1, h.Planks); Assert.DoesNotContain(h.Standing(), Hangs);
        }
    }

    [Fact]
    public void ShopkeepersHangSignsAndTakeThemDownWhenTheTradeIsGone()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); int up = 0, down = 0; var was = new Dictionary<House, Job>();
        for (int day = 0; day < 8 * World.DaysPerYear; day++)
        {
            r.StepDay();
            foreach (var h in r.Houses)
            {
                var now = h.Design.Sign; var before = was.GetValueOrDefault(h); was[h] = now; if (now == before) continue;
                if (now == Job.None) { down++; continue; }
                up++; Assert.Contains(r.Families[h.Household].Members, i => r.Souls[i].Calling == now);
            }
        }
        Assert.True(up > 5, $"{up} signs hung in eight years"); Assert.True(down > 0, "no sign ever came down");
        Assert.All(r.Houses.Where(h => h.Complete && h.Household >= 0), h => Assert.Equal(h.Design.Sign != Job.None, h.Standing().Any(Hangs)));
        var hang = r.Houses.Where(h => h.Household >= 0 && h.Standing().Any(Hangs)).ToList(); Assert.True(hang.Count > 3, $"{hang.Count} signs hang");
    }
}
