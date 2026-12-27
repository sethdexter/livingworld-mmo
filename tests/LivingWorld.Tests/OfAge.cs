using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Courting, marrying and having children are for those of eighteen and over, whoever they are. Work begins sooner; this does not.</summary>
public class OfAge
{
    [Theory, InlineData(2), InlineData(5)]
    public void NobodyUnderEighteenIsMarriedOrAParent(int seed)
    {
        var r = new Realm(new RealmOptions { Seed = seed }); int seen = 0, births = 0, wed = 0;
        for (int day = 0; day < 25 * World.DaysPerYear; day++)
        {
            r.StepDay();
            for (; seen < r.Souls.Count; seen++)
            {
                var child = r.Souls[seen]; if (child.Mother < 0 || child.BornDay < r.Day - 1) continue; births++;
                Assert.True(r.Souls[child.Mother].Years(child.BornDay) >= World.OfAge, $"a mother of {r.Souls[child.Mother].Years(child.BornDay):0.0} on day {r.Day}");
                if (child.Father >= 0) Assert.True(r.Souls[child.Father].Years(child.BornDay) >= World.OfAge, $"a father of {r.Souls[child.Father].Years(child.BornDay):0.0} on day {r.Day}");
            }
            if (day % 10 == 0) foreach (var p in r.Souls) if (p.Alive && p.Spouse >= 0) { wed++; Assert.True(p.Years(r.Day) >= World.OfAge, $"married at {p.Years(r.Day):0.0} on day {r.Day}"); }
        }
        Assert.True(births > 20 && wed > 100, $"{births} births and {wed} married people looked at");
    }
}
