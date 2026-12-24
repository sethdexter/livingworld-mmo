using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A bed for the night is a real bed that stands empty.</summary>
public class Inns
{
    [Theory, InlineData(2), InlineData(4)]
    public void AnInnkeeperLetsOnlyBedsThatStandEmptyUnderTheirRoof(int seed)
    {
        var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(8 * World.DaysPerYear); var who = r.Settle(5_000); int inns = 0, let = 0;
        foreach (var s in r.Places.Where(p => p.Living))
        {
            var beds = r.Beds(who, s.Id);
            foreach (int i in s.Families)
            {
                var f = r.Families[i]; if (f.Gone || !f.Members.Exists(k => r.Souls[k].Calling == Job.Innkeeper)) continue; inns++; int spare = r.BedsToLet(f);
                Assert.True(spare >= 0); if (!Realm.Roofed(f) && !r.Works.Exists(w => w.Owner == f.Id && w.Done && w.Plan is "inn" or "waystation")) Assert.Equal(0, spare);
                if (Realm.Roofed(f)) Assert.True(spare <= Math.Max(0, f.Home!.Design.Beds * 2 - f.Members.Count) + (r.Works.Exists(w => w.Owner == f.Id && w.Done && w.Plan is "inn" or "waystation") ? Realm.InnBeds : 0));
                // They offer whoever plays a bed only while they have one.
                if (spare == 0) Assert.DoesNotContain(beds, b => b.Family == i && b.Inn); else { let++; if (!r.Shuns(f, who)) Assert.Contains(beds, b => b.Family == i && b.Inn); }
            }
        }
        Assert.True(inns > 0, "nobody keeps an inn"); Assert.True(let > 0, "no innkeeper has a bed to let"); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
