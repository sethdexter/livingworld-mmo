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
        for (int d = 0; d < 16 * World.DaysPerYear && (fell == 0 || withWork == 0 || d < 9 * World.DaysPerYear); d++)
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
                    Assert.True(h.Standing().Count < pieces[id], "nothing came down"); Assert.True(h.Standing().Count > pieces[id] / 3, "nearly all of it came down"); var place = r.Places.Single(p => p.Vacant.Contains(h)); if (place.Living) { heard++; Assert.Contains(r.Events, e => e.Text.Contains(place.Name) && e.Text.Contains("has fallen into ruin")); }
                }
            }
            foreach (var h in empty.Values) if (h.Complete) { worn[h.Id] = h.Worn; pieces[h.Id] = h.Standing().Count; }
            rebuilt += r.RuinsTaken - ruins;
        }
        Assert.True(rose > 1000, $"only {rose} days of any house standing empty"); Assert.True(movedIn > 10, $"only {movedIn} empty houses were moved into"); Assert.True(withWork > 0, "nobody moved into a house that had weathered while empty");
        Assert.True(fell > 0, "no empty house fell into ruin"); Assert.Equal(fell, r.HousesFallen); Assert.True(mostTaken < 0.3, $"a house was moved into with {mostTaken:P0} of its timber gone");
        Assert.Equal(rebuilt, r.RuinsTaken); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
