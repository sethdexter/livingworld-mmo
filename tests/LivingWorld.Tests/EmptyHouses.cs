using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A house nobody lives in weathers with nobody to mend it, is worth what is sound of it to whoever moves in, and falls into ruin in the end.</summary>
public class EmptyHouses
{
    [Fact]
    public void AnEmptyHouseWeathersIsTakenAsItIsAndFallsIntoRuinInTheEnd()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); var worn = new Dictionary<int, double>(); var pieces = new Dictionary<int, int>(); int rose = 0, movedIn = 0, withWork = 0, fell = 0, rebuilt = 0, heard = 0; double mostTaken = 0;
        for (int d = 0; d < 24 * World.DaysPerYear && (fell == 0 || withWork == 0 || d < 9 * World.DaysPerYear); d++)
        {
            int ruins = r.RuinsTaken; r.StepDay(); var empty = r.Places.SelectMany(p => p.Vacant).ToDictionary(h => h.Id);
            foreach (var (id, was) in worn.ToList())
            {
                var h = r.Houses[id];
                if (empty.ContainsKey(id) && h.Complete) { Assert.True(h.Worn > was, $"house {id} stood empty a day and did not weather"); rose++; continue; }
                worn.Remove(id);
                if (h.Household >= 0)
                {
                    // Somebody moved in: what had spoiled is theirs to make good now (they may have begun the same day), and the house is as they keep it.
                    var f = r.Families[h.Household]; movedIn++; Assert.Equal(0, h.Worn); Assert.True(f.Worn >= was - f.Members.Count * Carpentry.PlanksPerDay - 1e-6 && f.Worn <= was + 1, $"house {id} had {was:0.0} planks spoiled and its new household of {f.Members.Count} has {f.Worn:0.0}"); if (was > 3) withWork++; mostTaken = Math.Max(mostTaken, was / Math.Max(1, h.Timber));
                }
                else
                {
                    // Nobody came in time: the roof is down. What stands is no home, and no more than a start.
                    fell++; Assert.False(h.Complete); Assert.Equal(r.Day - 1, h.FellOn); Assert.Equal(0, h.Worn); Assert.True(h.Stage < House.Finished); Assert.True(was >= h.Timber * 0.29, $"house {id} fell with only {was:0.0} of {h.Timber} planks spoiled");
                    Assert.True(h.Standing().Count < pieces[id], "nothing came down"); Assert.DoesNotContain(h.Standing(), x => Lots.PartOf(x.Piece)?.Role is Role.Roof or Role.Ridge || Lots.PartOf(x.Piece)?.Role == Role.Floor && x.Y > 1); Assert.True(h.Standing().Count > pieces[id] / 3, "nearly all of it came down"); var place = r.Places.Single(p => p.Vacant.Contains(h)); if (place.Living) { heard++; Assert.Contains(r.Events, e => e.Text.Contains(place.Name) && e.Text.Contains("has fallen into ruin")); }
                }
            }
            foreach (var h in empty.Values) if (h.Complete) { worn[h.Id] = h.Worn; pieces[h.Id] = h.Standing().Count; }
            rebuilt += r.RuinsTaken - ruins;
        }
        Assert.True(rose > 1000, $"only {rose} days of any house standing empty"); Assert.True(movedIn > 10, $"only {movedIn} empty houses were moved into"); Assert.True(withWork > 0, "nobody moved into a house that had weathered while empty");
        Assert.True(fell > 0, "no empty house fell into ruin"); Assert.True(fell <= r.HousesFallen); Assert.True(mostTaken < 0.3, $"a house was moved into with {mostTaken:P0} of its timber gone");
        Assert.Equal(rebuilt, r.RuinsTaken); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    /// <summary>
    /// A ruin nobody makes a home of does not stand for ever: after a year households of the village that are short of planks take it
    /// apart from the top and pay the village for the old timber, and what nobody carries off weathers away. Then the ground is free.
    /// </summary>
    [Fact]
    public void ARuinNobodyBuildsUpIsCarriedOffOrWeathersAwayAndTheGroundIsFree()
    {
        // Where ruins fall is a land's own history (in some every ruin stands in a village nobody lives in): the first of these lands where one is carried from and one is gone serves.
        int carried = 0, gone = 0;
        foreach (int seed in new[] { 4, 5, 3 })
        {
            var r = new Realm(new RealmOptions { Seed = seed }); int days = 0, homes = 0; carried = 0; gone = 0;
            for (int d = 0; d < 27 * World.DaysPerYear && (gone == 0 || carried == 0); d++)
            {
                if (r.HousesFallen == 0) { r.StepDay(); continue; }
                var ruins = r.Places.SelectMany(p => p.Vacant.Where(h => h.FellOn >= 0).Select(h => (House: h, Place: p, Stood: h.Standing().Count))).ToList(); int timber = r.TimberTaken, went = r.RuinsGone, today = r.Day;
                var timberIn = ruins.ToDictionary(x => x.House, x => x.House.Standing().Sum(y => Lots.PartOf(y.Piece)?.Planks ?? 0)); int cameDown = 0;
                // Whether a household is short of planks beside an old ruin is a land's own history. Until one has taken timber, those at work on a house in such a village start the day without a plank.
                if (carried == 0) foreach (var place in ruins.Where(x => x.Place.Living && today - x.House.FellOn >= Realm.RuinLeftAlone).Select(x => x.Place).Distinct())
                    foreach (int i in place.Families) if (r.Families[i] is { Gone: false, Home: { Complete: false } begun } f) { f.Stock[(int)Ware.Plank] = 0; begun.Planks = 0; }
                r.StepDay(); int taken = 0;
                foreach (var (h, place, stood) in ruins)
                {
                    if (place.Vacant.Contains(h))
                    {
                        // Still a ruin: nothing is put up on it, and if less stands somebody took timber, which nobody does in its first year.
                        Assert.True(h.FellOn >= 0 && !h.Gone && h.Household < 0); Assert.True(h.Standing().Count <= stood, "something was put up on a ruin nobody has taken");
                        if (h.Standing().Count < stood) { taken++; cameDown += timberIn[h] - h.Standing().Sum(y => Lots.PartOf(y.Piece)?.Planks ?? 0); Assert.True(today - h.FellOn >= Realm.RuinLeftAlone, $"a ruin was taken apart {today - h.FellOn} days after it fell"); Assert.True(place.Living); }
                    }
                    else if (h.Gone)
                    {
                        gone++; Assert.Empty(h.Standing()); Assert.True(h.Household < 0); Assert.DoesNotContain(h.Pitch, place.Streets.Built); Assert.True(place.Streets.Open(h.Pitch.Middle), "people still walk round ground where nothing stands");
                        if (stood > 0 && r.TimberTaken > timber) taken++;
                    }
                    // A ruin somebody took timber from can be a household's home by the evening of the same day.
                    else { homes++; Assert.True(h.Household >= 0 && h.FellOn < 0, "a ruin left the village's empty houses without a household or a trace"); if (r.TimberTaken > timber) taken++; }
                }
                Assert.Equal(went + ruins.Count(x => x.House.Gone), r.RuinsGone);
                if (r.TimberTaken > timber) { Assert.True(taken > 0, "timber was carried off and every ruin stands as it did"); carried += r.TimberTaken - timber; days++; }
                // A ruin comes down from the top, stone first: a day at it can bring down pieces with no timber in them, and then nobody has any.
                else Assert.True(taken == 0 || cameDown == 0 || ruins.Any(x => x.House.Gone), "less stands of a ruin and nobody has the timber");
            }
            Assert.Equal(carried, r.TimberTaken); Assert.Equal(r.CoinsBrought, r.CountCoins());
            if (gone > 0 && carried > 0) break;
        }
        Assert.True(gone > 0, "no ruin was ever gone"); Assert.True(carried > 0, "nobody ever took timber from a ruin");
    }

    /// <summary>Somebody played takes timber from a ruin as its neighbours do: after its year, with a tool, for what the village asks, as much as they can carry.</summary>
    [Fact]
    public void SomebodyPlayedTakesOldTimberFromARuinForWhatTheVillageAsks()
    {
        // A land in which a house of a village where people live has just fallen into ruin: the first of a few lands where one does.
        Realm r = null!; House first = null!;
        foreach (int seed in new[] { 1, 3, 2, 4 })
        {
            var land = new Realm(new RealmOptions { Seed = seed }); int fallen = 0; House? fresh = null;
            while (fresh == null && land.Day < 24 * World.DaysPerYear) { land.StepDay(); if (land.HousesFallen == fallen) continue; fallen = land.HousesFallen; fresh = land.Places.Where(p => p.Living).SelectMany(p => p.Vacant).FirstOrDefault(h => h.FellOn == land.Day - 1); }
            if (fresh != null) { r = land; first = fresh; break; }
        }
        Assert.True(first != null, "no house of a living village fell into ruin in four lands"); var who = r.Settle(5000); who.Lodges = true; if (who.Has(Ware.Crowbar) < 1) who.Take(Ware.Crowbar, 1);
        // Fresh fallen: its village leaves it a year for somebody to make a home of. Away from it there is nothing to take.
        Assert.Same(first, r.RuinBy(first.Pitch.Middle)); Assert.Null(r.RuinBy(new Point(first.Pitch.Middle.X + 60, first.Pitch.Middle.Y))); Assert.Contains("no ruin", r.WhyNotTakeTimber(who, new Point(first.Pitch.Middle.X + 60, first.Pitch.Middle.Y)));
        Assert.InRange(r.DaysUntilTimber(first), Realm.RuinLeftAlone - 1, Realm.RuinLeftAlone); Assert.Contains("a year", r.WhyNotTakeTimber(who, first.Pitch.Middle)); Assert.Equal((0, 0L, 0), r.TakeTimber(who, first.Pitch.Middle)); Assert.Equal(0, who.Has(Ware.Plank));
        // On until some ruin of a living village has stood its year and still has a good deal standing: in this land, or in the first of a few others where one does.
        House? ruin = null; Settlement? place = null;
        foreach (int seed in new[] { 0, 1, 3, 2, 5 })
        {
            var land = seed == 0 ? r : new Realm(new RealmOptions { Seed = seed }); int until = seed == 0 ? r.Day + 8 * World.DaysPerYear : 24 * World.DaysPerYear;
            while (ruin == null && land.Day < until) { land.StepDay(); foreach (var p in land.Places.Where(p => p.Living)) if (p.Vacant.FirstOrDefault(h => h.FellOn >= 0 && land.DaysUntilTimber(h) == 0 && h.Standing().Count >= 12) is { } h) { ruin = h; place = p; } }
            if (ruin == null) continue; if (land != r) { r = land; who = r.Settle(5000); if (who.Has(Ware.Crowbar) < 1) who.Take(Ware.Crowbar, 1); }
            break;
        }
        Assert.True(ruin != null, "no ruin of a living village stood its year in five lands"); var at = ruin!.Pitch.Middle; who.Lodges = false; int asks = r.OldTimberAsks(ruin); Assert.InRange(asks, 1, 100); Assert.True(place!.Living);
        // No tool, no coin: no timber.
        who.Spend(Ware.Crowbar, who.Has(Ware.Crowbar)); Assert.Contains("crowbar", r.WhyNotTakeTimber(who, at)); Assert.Equal((0, 0L, 0), r.TakeTimber(who, at)); who.Take(Ware.Crowbar, 1);
        var poor = r.Settle(0); poor.Take(Ware.Crowbar, 1); Assert.Contains("asks", r.WhyNotTakeTimber(poor, at)); Assert.Equal((0, 0L, 0), r.TakeTimber(poor, at));
        // A spell at it: pieces come down from the top (stone first, with no timber in it), sound planks go into the pack, the village is paid by the plank, and the spell is gone out of the day.
        Assert.Null(r.WhyNotTakeTimber(who, at)); int stood = ruin.Standing().Count, taken = r.TimberTaken; long coins = who.Coins, chest = place.Treasury; double day = who.DayLeft(r.Day);
        var got = r.TakeTimber(who, at); Assert.True(got.Down > 0); if (got.Planks == 0) { var more = r.TakeTimber(who, at); got = (more.Planks, more.Paid, got.Down + more.Down); } Assert.True(got.Planks > 0); Assert.Equal(stood - got.Down, ruin.Standing().Count); Assert.Equal(got.Planks, who.Has(Ware.Plank)); Assert.Equal((long)got.Planks * asks, got.Paid); Assert.Equal(coins - got.Paid, who.Coins); Assert.Equal(chest + got.Paid, place.Treasury);
        Assert.True(ruin.Standing().Count < stood); Assert.Equal(taken + got.Planks, r.TimberTaken); Assert.True(who.DayLeft(r.Day) < day - 0.2); Assert.Equal(r.CoinsBrought, r.CountCoins());
        Assert.DoesNotContain(ruin.Standing(), x => Lots.PartOf(x.Piece)?.Role is Role.Roof or Role.Ridge);
        // The day runs out; and no more goes into the pack than it holds.
        for (int k = 0; k < 6; k++) r.TakeTimber(who, at); Assert.True(ruin.Gone || r.WhyNotTakeTimber(who, at) is { } why && (why.Contains("day is done") || why.Contains("carry")), r.WhyNotTakeTimber(who, at));
        // Day after day until nothing stands: the ruin is gone and its ground is anybody's.
        int gone = r.RuinsGone;
        for (int d = 0; d < 60 && !ruin.Gone; d++) { who.Spend(Ware.Plank, who.Has(Ware.Plank)); if (who.Has(Ware.Bread) < 3) who.Take(Ware.Bread, 10); r.Drink(who, at); r.StepDay(); for (int k = 0; k < 4 && !ruin.Gone; k++) r.TakeTimber(who, at); }
        Assert.True(ruin.Gone, $"{ruin.Standing().Count} pieces still stand after sixty days at it: {r.WhyNotTakeTimber(who, at)}, health {who.Health}, hungry {who.DaysHungry}"); Assert.Empty(ruin.Standing()); Assert.True(r.RuinsGone > gone); Assert.NotSame(ruin, r.RuinBy(at)); Assert.DoesNotContain(ruin, place.Vacant); Assert.DoesNotContain(ruin.Pitch, place.Streets.Built);
        // Nothing to take where it stood, unless another house beside it has fallen meanwhile.
        if (r.RuinBy(at) == null) Assert.Contains("no ruin", r.WhyNotTakeTimber(who, at) ?? ""); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    /// <summary>
    /// A household still without a roof takes a finished house that stands empty rather than build: in its own village it leaves what it
    /// had begun as it stands; or it goes to another village of its market. Every time it happens in this land, day by day.
    /// </summary>
    [Fact]
    public void AHouseholdWithoutARoofTakesAFinishedHouseThatStandsEmpty()
    {
        // How often a household goes to another village for a house is a land's own history, once in ten or twenty years: these lands one after another, until it has happened once and three have left what they had begun.
        int moved = 0, gaveUp = 0;
        foreach (int seed in new[] { 8, 2 })
        {
            var r = new Realm(new RealmOptions { Seed = seed });
            for (int d = 0; d < 20 * World.DaysPerYear && (moved < 1 || gaveUp < 3); d++)
            {
                var roofless = r.Families.Where(f => !f.Gone && !Realm.Roofed(f)).ToDictionary(f => f.Id, f => (f.Place, Begun: f.Home));
                var empty = r.Places.ToDictionary(p => p.Id, p => p.Vacant.Where(h => h.Complete).ToList()); var lived = r.Families.Where(f => !f.Gone && f.Home is { Complete: true }).Select(f => (Family: f, Home: f.Home!)).ToList();
                int m = r.MovedForAHouse, g = r.GaveUpBuilding; r.StepDay(); if (r.MovedForAHouse == m && r.GaveUpBuilding == g) continue;
                // A house whose last people died or left during the day stands empty by the evening, and can be taken the same day.
                foreach (var (was, home) in lived) if (was.Gone && home.Complete && !empty[was.Place].Contains(home)) empty[was.Place].Add(home);
                int went = 0, left = 0;
                foreach (var f in r.Families)
                {
                    if (f.Gone || !roofless.TryGetValue(f.Id, out var was) || f.Home is not { Complete: true } home || home == was.Begun || !empty[f.Place].Contains(home)) continue;
                    // They live in a house that stood finished and empty this morning, and it is theirs alone.
                    Assert.Equal(f.Id, home.Household); Assert.DoesNotContain(home, r.Places[f.Place].Vacant); Assert.True(Realm.Roofed(f)); Assert.Equal(-1, f.LodgesWith);
                    // What they had begun stays where it is, as it stands, for whoever wants it: nobody is in it, unless another household without a roof has taken it on the same day.
                    if (was.Begun is { } begun)
                    {
                        Assert.False(begun.Complete); Assert.NotEqual(f.Id, begun.Household);
                        if (begun.Household < 0) Assert.Contains(begun, r.Places[was.Place].Vacant);
                        else { Assert.DoesNotContain(begun, r.Places[was.Place].Vacant); Assert.Same(begun, r.Families[begun.Household].Home); Assert.True(roofless.ContainsKey(begun.Household), "a household with a roof took what they left"); }
                    }
                    if (f.Place != was.Place)
                    {
                        // To another village only where they go to market together, and the land hears of it.
                        Assert.Same(r.Places[was.Place].Market, r.Places[f.Place].Market); Assert.True(r.Places[f.Place].Living); Assert.Contains(f.Id, r.Places[f.Place].Families); Assert.DoesNotContain(f.Id, r.Places[was.Place].Families);
                        Assert.Contains(r.Events, e => e.Kind == "moving" && e.Text.Contains(r.Places[was.Place].Name) && e.Text.Contains(r.Places[f.Place].Name)); went++;
                    }
                    else if (was.Begun != null) { if (was.Begun.Household < 0) Assert.Equal(0, was.Begun.Planks); left++; }      // the planks that lay on the plot went with them
                }
                // Nobody who had a roof went anywhere for a house, and nobody is counted who did not go.
                Assert.Equal(r.MovedForAHouse - m, went); Assert.Equal(r.GaveUpBuilding - g, left); moved += went; gaveUp += left;
                Assert.Equal(r.CoinsBrought, r.CountCoins());
            }
            // No house has two households, and no household lives in a house its village counts as empty.
            foreach (var f in r.Families) if (!f.Gone && f.Home is { } h) { Assert.Equal(f.Id, h.Household); Assert.DoesNotContain(h, r.Places[f.Place].Vacant); }
            if (moved >= 1 && gaveUp >= 3) break;
        }
        Assert.True(moved >= 1, $"{moved} households went to another village for a house in twenty years a land"); Assert.True(gaveUp >= 3, $"{gaveUp} households left a house they had begun for a finished one");
    }
}
