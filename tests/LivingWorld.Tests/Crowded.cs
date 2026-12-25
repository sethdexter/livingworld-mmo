using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>More people in a house than it has beds for, and what the household does about it.</summary>
public class Crowded
{
    static double Eats(Realm r, Family f) => Math.Max(0.3, f.Members.Sum(i => r.Souls[i].Years(r.Day) is var y && y < 3 ? 0.3 : y < 14 ? 0.65 : 1));
    static double Larder(Family f) { double sum = 0; for (int w = 0; w <= (int)Ware.Cheese; w++) sum += f.Stock[w] * Callings.Feeds[w]; return sum; }
    /// <summary>What they would add to their house, as the land reckons their means: coin, and what their own hands are worth.</summary>
    static Design? Larger(Realm r, Family f)
    {
        var s = r.Places[f.Place]; int adults = f.Members.Count(i => r.Souls[i].Grown(r.Day));
        long purse = (long)(Math.Max(0, f.Coins - 4 * s.Market.DaysPay) * 0.8 / s.Market.Level) + 9000 + 4500 * Math.Min(3, adults);
        return Architect.Larger(f.Home!.Design, new Needs(r.Souls[f.Members[0]].Seed, f.Members.Count, f.Members.Select(i => r.Souls[i].Calling).FirstOrDefault(j => Callings.Of(j)?.Bench != null), purse), f.Home.Pitch);
    }

    [Fact]
    public void ACrowdedHouseholdWithFoodLaidByAndNoCoinToSpeakOfAddsToItsHouse()
    {
        int picked = 0, grew = 0;
        foreach (int seed in new[] { 3, 1, 2 })
        {
            var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(6 * World.DaysPerYear);
            // Households in a finished house too small for them, with neither ten days' pay in the purse nor ten days' food in the larder, who could add to it.
            var poor = new List<(Family F, Design Was)>();
            foreach (var f in r.Families)
            {
                if (f.Gone || !Realm.Roofed(f) || !f.Home!.Complete || f.Members.Count <= f.Home.Design.Beds * 2) continue; var s = r.Places[f.Place];
                if (f.Coins > 10 * s.Market.DaysPay || Larder(f) > 10 * Eats(r, f) || Larger(r, f) == null) continue; poor.Add((f, f.Home.Design));
            }
            if (poor.Count == 0) continue; picked += poor.Count;
            // A month's food is put in their larder and kept there. Within sixty days every household thinks about its house once.
            for (int d = 0; d < 61; d++) { foreach (var (f, _) in poor) if (!f.Gone) f.Stock[(int)Ware.Grain] = Math.Max(f.Stock[(int)Ware.Grain], (float)(30 * Eats(r, f) / Callings.Feeds[(int)Ware.Grain])); r.StepDay(); }
            foreach (var (f, was) in poor)
            {
                if (f.Gone || f.Home == null) continue;
                if (f.Home.Design != was) { grew++; Assert.True(f.Home.Design.Beds > was.Beds, "the house was drawn again with no more beds"); continue; }
                // Left as it was only where they are crowded no longer, where their coin has run so low that nothing larger is within their means, or where they have moved house since.
                Assert.True(f.Members.Count <= was.Beds * 2 || Larger(r, f) == null || !f.Home.Complete, $"the {r.NameOf(f)} family, {f.Members.Count} of them with {was.Beds} beds and a month's food, left their house as it was");
            }
            if (grew > 0) break;
        }
        Assert.True(picked > 0, "no crowded household without coin or food in three lands"); Assert.True(grew > 0, $"none of {picked} crowded households added to its house");
    }
}
