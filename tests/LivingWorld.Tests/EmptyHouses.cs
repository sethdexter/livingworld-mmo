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
        var r = new Realm(new RealmOptions { Seed = 1 }); int carried = 0, days = 0, gone = 0, homes = 0;
        for (int d = 0; d < 27 * World.DaysPerYear && (gone == 0 || carried == 0); d++)
        {
            if (r.HousesFallen == 0) { r.StepDay(); continue; }
            var ruins = r.Places.SelectMany(p => p.Vacant.Where(h => h.FellOn >= 0).Select(h => (House: h, Place: p, Stood: h.Standing().Count))).ToList(); int timber = r.TimberTaken, went = r.RuinsGone, today = r.Day;
            r.StepDay(); int taken = 0;
            foreach (var (h, place, stood) in ruins)
            {
                if (place.Vacant.Contains(h))
                {
                    // Still a ruin: nothing is put up on it, and if less stands somebody took timber, which nobody does in its first year.
                    Assert.True(h.FellOn >= 0 && !h.Gone && h.Household < 0); Assert.True(h.Standing().Count <= stood, "something was put up on a ruin nobody has taken");
                    if (h.Standing().Count < stood) { taken++; Assert.True(today - h.FellOn >= Realm.RuinLeftAlone, $"a ruin was taken apart {today - h.FellOn} days after it fell"); Assert.True(place.Living); }
                }
                else if (h.Gone)
                {
                    gone++; Assert.Empty(h.Standing()); Assert.True(h.Household < 0); Assert.DoesNotContain(h.Pitch, place.Streets.Built); Assert.True(place.Streets.Open(h.Pitch.Middle), "people still walk round ground where nothing stands");
                    if (stood > 0 && r.TimberTaken > timber) taken++;
                }
                else { homes++; Assert.True(h.Household >= 0 && h.FellOn < 0, "a ruin left the village's empty houses without a household or a trace"); }
            }
            Assert.Equal(went + ruins.Count(x => x.House.Gone), r.RuinsGone);
            if (r.TimberTaken > timber) { Assert.True(taken > 0, "timber was carried off and every ruin stands as it did"); carried += r.TimberTaken - timber; days++; }
            else Assert.True(taken == 0 || ruins.Any(x => x.House.Gone), "less stands of a ruin and nobody has the timber");
        }
        Assert.True(gone > 0, "no ruin was ever gone"); Assert.True(carried > 0, "nobody ever took timber from a ruin"); Assert.Equal(carried, r.TimberTaken);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
