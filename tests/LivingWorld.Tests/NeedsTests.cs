using LivingWorld.Sim;
using Xunit;
namespace LivingWorld.Tests;

/// <summary>What people build, pay and fear follows from what happens to them, and not from how many they are or how long they have been there.</summary>
public class WhatPeopleNeed
{
    static Realm Land(int seed, bool trolls, int years) { var r = new Realm(new RealmOptions { Seed = seed, Trolls = trolls }); r.RunDays(years * World.DaysPerYear); return r; }

    [Fact]
    public void WithNothingToFearNobodyBuildsAWallOrATower()
    {
        var calm = Land(2, false, 7); var haunted = Land(2, true, 7);
        Assert.DoesNotContain(calm.Works, w => w.Plan is "wall" or "watchtower");
        Assert.Contains(haunted.Works, w => w.Plan == "wall");
    }

    [Fact]
    public void ADaysPayStaysInStepWithWhatPeopleHavePutBy()
    {
        foreach (int seed in new[] { 1, 4 })
        {
            var r = Land(seed, true, 8); Assert.Equal(r.CoinsBrought, r.CountCoins()); Assert.True(r.People > 100, $"{r.People} people");
            var pays = r.Markets.Where(m => r.Places[m.Seat].Living && r.Places[m.Seat].Market == m && r.Places[m.Seat].People > 30).Select(m => m.DaysPay).ToList();
            Assert.NotEmpty(pays); Assert.All(pays, p => Assert.InRange(p, 40, 2500));
            Assert.All(r.Places, s => Assert.InRange(s.Dues, 0, 0.25));
            Assert.All(r.Souls.Where(p => p.Alive && p.Calling == Job.Guard).GroupBy(g => r.Families[g.Family].Place), on => Assert.True(on.All(g => g.Pay > 0) || on.Count() == 1));     // whoever keeps the watch by turns does it alone and for nothing
        }
    }

    [Fact]
    public void PeopleWorkForOneAnotherAndAMarketComesToHaveItsDay()
    {
        var r = Land(3, false, 6); long coins = r.CountCoins(); int hired = r.Hired; Assert.True(hired > 100, $"{hired} days of hired work in six years");
        bool known = false; int plough = 0, harvest = 0;
        for (int d = 0; d < 2 * World.DaysPerYear; d++) { r.StepDay(); foreach (var p in r.Souls) if (p.Alive && p.For >= 0) { Assert.NotEqual(p.Family, p.For); if (r.Byname(p) is { } by) { known = true; if (by == "ploughman") plough++; if (by == "harvest hand") harvest++; } } }
        Assert.True(known, "nobody is known for working by the day"); Assert.Equal(r.CoinsBrought, r.CountCoins());
        Assert.Contains(r.Markets.Where(m => r.Places[m.Seat].Living), m => m.Crowd.Max() > 1.5 * m.Crowd.Average());
    }

    [Fact]
    public void VillagesFillInFieldsKeepOffTheBanksAndWoodsAreWorkToClear()
    {
        // Where a land's villages take their strips is its own history: in the first of these lands where one of them goes into the woods, the strip is more than a day's work.
        Realm r = null!; double most = 0;
        foreach (int seed in new[] { 2, 1, 3 })
        {
            r = Land(seed, false, 1); most = 0;
            for (int d = 0; d < 7 * World.DaysPerYear; d++) { r.StepDay(); foreach (var x in r.Fields) { most = Math.Max(most, x.Rough); if (x.Rough > 0) Assert.True(x.Sown <= 0, "sown before the trees were down"); } }
            if (most > 1) break;
        }
        Assert.True(most > 1, $"the hardest strip took {most:0.0} days to clear"); Assert.Contains(r.Fields, x => x.Sown > 0);
        foreach (var x in r.Fields) { Assert.False(r.Land.Wet(x.At)); foreach (var p in x.Edge) Assert.False(r.Land.Wet(p), $"a field runs into the water at {p}"); }
        // A house in a village stands against another, and the well is not left in the middle of a wide green.
        foreach (var s in r.Places.Where(s => s.Living && s.Streets.Built.Count >= 12))
            Assert.True(s.Streets.Built.Min(p => Map.Distance(p.Middle, s.Centre)) < 26, $"{s.Name} keeps away from its own well");
    }

    [Fact]
    public void TrollsWeighSomebodyUpAndAPlacePaysForWhatItFears()
    {
        var r = Land(1, true, 2); var who = r.Settle(5000); var clan = r.Clans.Where(c => c.Living).OrderByDescending(c => c.Members.Count).First(); int one = clan.Members.First(i => r.Souls[i].Years(r.Day) >= 14); var away = new Point(clan.Camp.X + 500, clan.Camp.Y);
        double food = clan.Food; clan.Food = 0; double hungry = r.Nerve(one, 1, 0, who, Arm.Spear, 0, away); clan.Food = clan.Members.Count * 40; double fed = r.Nerve(one, 1, 0, who, Arm.Spear, 0, away);
        Assert.True(hungry > fed, "hunger does not drive it on"); Assert.True(r.Nerve(one, 1, 3, who, Arm.Spear, 0, away) > fed); Assert.True(r.Nerve(one, 0.2, 0, who, Arm.Spear, 0, away) < fed); Assert.True(r.Nerve(one, 1, 0, who, Arm.Spear, 4, away) < fed); Assert.True(r.Nerve(one, 1, 0, who, Arm.Spear, 0, clan.Camp) > fed);
        // Some would come for a lone stranger and some would not.
        clan.Food = food; int n = clan.Members.Count; Give(1000); clan.Coins += 1000;
        Assert.True(r.Slay(who, one) >= 1000 / n); Assert.Equal(-1, r.Slay(who, one)); Assert.Equal(n - 1, clan.Members.Count); Assert.Equal(1, who.Trophies); Assert.Equal(r.CoinsBrought, r.CountCoins());
        if (clan.Living) Assert.True(clan.Fears[who] > 0);
        var s = r.Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, clan.Camp)).First(); Give(2000); s.Treasury += 2000; s.Dread = 0.1; long calm = r.RewardIn(who, s.Id); s.Dread = 0.9; long afraid = r.RewardIn(who, s.Id);
        if (Map.Distance(s.Centre, clan.Camp) < 10_000) { Assert.True(afraid > calm); long before = who.Coins; Assert.Equal(afraid, r.ClaimReward(who, s.Id)); Assert.Equal(before + afraid, who.Coins); Assert.Equal(0, who.Trophies); Assert.True(s.Dread < 0.9); }
        // Beaten, they lose food and coin to whoever was hungry.
        if (clan.Living) { who.Take(Ware.Fish, 10); clan.Food = 0; long coins = who.Coins; who.Restore(1); int foe = clan.Members[0]; var fray = new Fray(who); fray.Join(foe, new(1.5, 0), Math.PI); for (int i = 0; i < 400 && who.Health > 0; i++) fray.Step(0.05, new(0, 0), 0, false); Assert.Equal(0, who.Health); var b = r.Beaten(who, foe, away); Assert.Equal(10, b.Food); Assert.True(clan.Food > 0); Assert.Equal(coins - b.Coins, who.Coins); Assert.Equal(Combat.WakesWith, who.Health); }
        Assert.Equal(r.CoinsBrought, r.CountCoins());
        // A smith makes a spear out of what they have, for what it is worth to them.
        foreach (var f in r.Families.Where(f => !f.Gone)) f.Stock[(int)Ware.Hammer] += 5; var made = r.Families.SelectMany(f => r.Forges(who, f.Id).Select(x => (f.Id, x))).FirstOrDefault(x => x.x.Arm == Arm.Spear);
        if (made.x.Price > 0 && made.x.Price <= who.Coins) { Assert.False(who.Owns(Arm.Spear)); Assert.True(r.Forge(who, made.Id, Arm.Spear)); Assert.True(who.Owns(Arm.Spear)); }

        // Coin out of the richest purse, so that none is made.
        void Give(long coins) { foreach (var f in r.Families.Where(f => !f.Gone).OrderByDescending(f => f.Coins)) { long n = Math.Min(coins, Math.Max(0, f.Coins)); f.Coins -= n; coins -= n; } Assert.Equal(0, coins); }
    }

    [Fact]
    public void PeopleComeToHelpWhenTheyHaveReasonTo()
    {
        var r = Land(1, true, 3); var who = r.Settle(500); var none = Array.Empty<int>();
        double H(Soul p, int trolls, double whole = 1, int[]? beside = null, Point? at = null, int about = 0) => r.Heart(p.Id, whole, trolls, beside ?? none, about, who, Arm.Spear, at ?? r.HomeOf(r.Families[p.Family]));
        var grown = r.Souls.Where(p => p.Alive && p.Clan < 0 && !p.Sick && p.Years(r.Day) is >= 18 and <= 55).ToList(); Assert.NotEmpty(grown);
        foreach (var p in grown.Take(60))
        {
            Assert.True(H(p, 1) > H(p, 3)); Assert.True(H(p, 1) > H(p, 1, 0.3)); Assert.True(H(p, 2, about: 6) > H(p, 2), "a crowd gives no heart"); var home = r.HomeOf(r.Families[p.Family]); Assert.True(H(p, 1) > H(p, 1, 1, null, new(home.X + 900, home.Y)), "their own door means nothing to them");
            var kin = r.Families[p.Family].Members.FirstOrDefault(i => i != p.Id && r.Souls[i].Years(r.Day) >= 18, -1); if (kin >= 0) Assert.True(H(p, 2, 1, new[] { kin }) > H(p, 2) + 0.2);
        }
        Assert.All(r.Souls.Where(p => p.Alive && p.Clan < 0 && p.Years(r.Day) < 14).Take(20), p => Assert.Equal(0, H(p, 1)));
        int come = grown.Count(p => r.StandsBy(p.Id, 1, 1, none, 4, who, Arm.Spear, r.HomeOf(r.Families[p.Family]))); Assert.InRange(come, 1, grown.Count - 1);       // not all alike
        Assert.True(come > grown.Count(p => r.StandsBy(p.Id, 1, 3, none, 0, who, Arm.None, new(r.HomeOf(r.Families[p.Family]).X + 900, 0))));
    }

    [Fact]
    public void ThoseWhoHelpStrikeAndAreStruck()
    {
        var who = Land(1, false, 0).Settle(0); int killed = 0, down = 0, hitPlayer = 0;
        for (int go = 0; go < 6; go++)
        {
            who.Restore(100); var fray = new Fray(who); Assert.True(fray.Join(900, new(6, 0), Math.PI)); if (go % 2 == 1) Assert.True(fray.Join(901, new(6, 3), Math.PI));
            fray.Stand(1, new(3, 1), 0, Arm.Axe, 0.6, 1.4, false); if (go % 2 == 0) fray.Stand(2, new(2, -2), 0, Arm.SwordAndShield, 1, 0.8, false); var runs = fray.Stand(3, new(5, 2), 0, Arm.Axe, 0.6, 1.4, true)!; double far = 0;
            for (int i = 0; i < 1800 && fray.Foes.Count > 0; i++) { foreach (var n in fray.Step(1 / 30.0, new(-4, 0), 0, false)) { if (n.What == FrayNews.FoeKilled) { killed++; Assert.True(n.By > 0); } if (n.What == FrayNews.AllyDown) down++; if (n.What == FrayNews.StruckDown) hitPlayer++; } far = Math.Max(far, Map.Distance(runs.At, new(5, 2))); }
            Assert.True(far > 8, "whoever runs does not get away");
        }
        Assert.True(killed > 0, "nobody brings a troll down"); Assert.True(down > 0, "nobody is hurt helping");
    }

    [Fact]
    public void ARaidEndsAsItsHourEnds()
    {
        // Two lands alike to the day of a raid that the trolls win. In one, somebody cuts the band down before it gets there.
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var a = new Realm(new RealmOptions { Seed = seed }); var b = new Realm(new RealmOptions { Seed = seed });
            for (int day = 0; day < 1400; day++)
            {
                a.StepDay(); b.StepDay(); if (a.Fights.Count == 0 || a.Fights[^1] is not { } x || x.Day != a.Day - 1) continue; int told = a.Events.Count(e => e.Kind == "raid"); a.StrikesBy(24);
                if (a.Events.Count(e => e.Kind == "raid") == told) continue;
                if (!x.TrollsWon) { b.StrikesBy(14); b.StrikesBy(x.Hour); b.StrikesBy(24); Assert.Equal(a.CountCoins(), b.CountCoins()); Assert.Equal(a.Events[^1].Text, b.Events[^1].Text); continue; }
                // The households that were there when the band came, wherever they are after: robbed people may flee the place.
                var homes = b.Places[x.Place].Families.ToList(); double Grain(Realm r) => homes.Sum(i => (double)r.Families[i].Stock[0]);
                if (Grain(b) < 10) { b.StrikesBy(24); continue; }       // a village with next to no grain in the house shows nothing either way
                var who = b.Settle(0); double before = Grain(b); var same = b.Fights[^1]; Assert.Empty(same.Fallen);
                foreach (int t in same.Trolls.Take(same.Trolls.Count * 2 / 3 + 1)) b.Slay(who, t);
                b.StrikesBy(24); Assert.False(same.TrollsWon); Assert.Equal(before, Grain(b), 1); Assert.True(Grain(a) < before - 1); Assert.Equal(b.CoinsBrought, b.CountCoins());
                // In the other the haul is on its way. Whoever is brought down with it gives up their share.
                double left = Grain(a); var me = a.Settle(0); foreach (int t in x.Trolls) a.Slay(me, t); Assert.True(Grain(a) > left + 1, "nothing comes back"); Assert.Equal(a.CoinsBrought, a.CountCoins()); return;
            }
        }
        Assert.Fail("no raid that the trolls won");
    }

    [Fact]
    public void WhatStandsHasToBeKeptUp()
    {
        var r = Land(1, false, 3); var f = r.Families.First(f => !f.Gone && f.Home is { Complete: true } && f.Members.Any(i => r.Souls[i].Years(r.Day) is >= 18 and < 60)); var h = f.Home!; Assert.True(h.Timber > 20);
        // A bad roof is mended out of what they have, and what they used is gone.
        f.Worn = h.Timber * 0.3; f.Stock[(int)Ware.Plank] = 60; double worn = f.Worn; r.RunDays(8); Assert.True(f.Worn < worn - 5, $"{worn} and then {f.Worn}"); Assert.True(f.Stock[(int)Ware.Plank] < 60);
        // A building nobody sees to comes down in the end.
        // (A well is everybody's and the village sees to it whoever dug it, so not a well. Those who need the thing may have made it good again by the evening, so go by the word of its fall.)
        var w = r.Works.First(w => w.Done && w.NeedPlanks > 0 && w.Plan != "well" && r.Places[w.Settlement].Living); int Fallen() => r.Events.Count(e => e.Text.Contains("has fallen into ruin")); int fallen = Fallen();
        for (int i = 0; i < 12 && Fallen() == fallen; i++) { w.Rotten = w.NeedPlanks * 0.95; w.Owner = -1; r.StepDay(); } Assert.True(Fallen() > fallen, $"the {w.Plan} of {r.Places[w.Settlement].Name} still stands");
    }

    [Fact]
    public void NothingIsSownWithoutSeed()
    {
        var r = Land(2, false, 3); while (r.Day % World.DaysPerYear != 0) r.StepDay();
        foreach (var f in r.Families) f.Stock[0] = 0; foreach (var m in r.Markets) m.Stalls.Clear(); r.StepDay(); Assert.All(r.Fields, x => Assert.True(x.Sown < 0.02));
        foreach (var f in r.Families) f.Stock[0] = 400; for (int i = 0; i < 20; i++) r.StepDay(); Assert.Contains(r.Fields, x => x.Sown > 0.5);
    }

    [Fact]
    public void ASettlerEatsOrWeakens()
    {
        var r = Land(1, false, 0); var who = r.Settle(0); who.Take(Ware.Grain, 6); r.RunDays(5); Assert.Equal(0, who.DaysHungry); Assert.True(who.Has(Ware.Grain) < 6); Assert.Equal(100, who.Health);
        for (int d = 0; d < 20 && who.DaysHungry == 0; d++) r.StepDay(); Assert.Equal(0, who.Has(Ware.Grain)); r.RunDays(3); Assert.Equal(4, who.DaysHungry); Assert.True(who.Health < 100); int low = who.Health; who.Rest(48); Assert.Equal(low, who.Health);
        r.RunDays(40); Assert.InRange(who.Health, 1, 15); who.Take(Ware.Fish, 4); r.StepDay(); Assert.Equal(0, who.DaysHungry); who.Rest(24); Assert.True(who.Health > 15);
        who.Lodges = true; r.RunDays(10); Assert.Equal(0, who.DaysHungry);
    }
}
