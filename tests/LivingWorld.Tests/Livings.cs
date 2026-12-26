using LivingWorld.Sim;
namespace LivingWorld.Tests;

/// <summary>What a craft would bring somebody, and being led from the first day at a bench to one of their own.</summary>
public class Livings
{
    static Realm Grown(int seed, int years) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(years * World.DaysPerYear); return r; }

    [Fact]
    public void What_a_craft_would_bring_is_what_the_households_would_give_and_asking_changes_nothing()
    {
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var land = new RealmFrames(Grown(seed, 8)); var r = land.Realm; var me = r.Settle(500); string was = Keeping.Write(new Kept { Land = land, You = me }).ToString()!; int said = 0;
            foreach (var s in r.Places.Where(p => p.Living)) foreach (var l in r.LivingsHere(me, s))
            {
                said++; Assert.InRange(l.Share, 0.25, 1); Assert.Equal(l.Sells - l.Stuff - l.Hire, l.Gain, 1.01); Assert.True(l.Stuff + l.Hire <= me.Coins);
                if (l.Family >= 0) Assert.Contains(r.BenchesToHire(me, s.Centre), b => b.Job == l.Job && b.Price == l.Hire);
            }
            Assert.True(said > 0); Assert.Equal(was, Keeping.Write(new Kept { Land = land, You = me }).ToString());
        }
    }

    [Fact]
    public void Another_of_what_somebody_has_plenty_of_brings_them_less()
    {
        int less = 0; foreach (int seed in new[] { 1, 2, 3 })
        {
            var r = Grown(seed, 8);
            foreach (var s in r.Places.Where(p => p.Living))
            {
                var bare = r.Settle(500); foreach (var l in r.LivingsHere(bare, s)) { var full = r.Settle(500); foreach (var (w, _) in Callings.Of(l.Job)!.Makes) full.Take(w, 200); long now = r.LivingsHere(full, s).Where(x => x.Job == l.Job).Select(x => x.Sells).DefaultIfEmpty(0).Max(); Assert.True(now <= l.Sells); if (now < l.Sells) less++; }
            }
        }
        Assert.True(less > 5);
    }

    [Fact]
    public void Nobody_is_led_into_gear_they_cannot_pay_for_and_eat()
    {
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var r = Grown(seed, 8); foreach (var s in r.Places.Where(p => p.Living)) { var me = r.Settle(60); r.SetHeart(me, "trade"); Assert.DoesNotContain(r.Prospects(me, s.Centre, 9), p => p.Why.Contains("of your own. They ask")); }
        }
    }

    [Fact]
    public void Trolls_on_their_way_to_a_village_stand_on_the_list_there()
    {
        int seen = 0; foreach (int seed in new[] { 1, 2, 3, 4 })
        {
            var r = Grown(seed, 14); for (int d = 0; d < 200 && seen < 3; d++) { r.StepDay(); foreach (var s in r.Places.Where(p => p.Living).ToList()) if (r.RaidOn(s.Id) is { } raid) { seen++; Assert.Contains(r.Prospects(r.Settle(100), s.Centre, 9), p => p.Id == $"raid.{s.Id}" && p.Why.StartsWith($"{raid.Trolls} of them")); } }
            if (seen >= 3) break;
        }
        Assert.True(seen > 0);
    }
}
