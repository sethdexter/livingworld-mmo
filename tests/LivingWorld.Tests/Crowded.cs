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

    /// <summary>
    /// A night in a bed mends. Where there are more of them than two to a bed, those left over sleep on the floor and are never quite rested:
    /// fed and well they come to nine tenths of their strength and stay there, while those with a bed come to all of it. The sick and the weak
    /// have a bed first, then the head of the house and whom they are married to, then the children from the youngest up.
    /// </summary>
    [Fact]
    public void WhoeverHasNoBedIsNeverQuiteRested()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(6 * World.DaysPerYear);
        int onFloor = 0, inBed = 0, atNineTenths = 0, sickInBed = 0; var frames = new RealmFrames(r);
        for (int d = 0; d < 60; d++)
        {
            var morning = new List<(Family F, int[] Members, Design Design, double Hunger, Dictionary<int, double> Health, HashSet<int> Floor)>();
            foreach (var f in r.Families)
            {
                var floor = r.WithoutABed(f);
                if (f.Gone || !Realm.Roofed(f) || f.Members.Count <= f.Home!.Beds * 2) { Assert.Empty(floor); continue; }
                // As many on the floor as there are too many, all of the household, and nobody twice.
                int beds = f.Home.Beds * 2; Assert.Equal(f.Members.Count - beds, floor.Count); Assert.Equal(floor.Count, floor.Distinct().Count()); Assert.All(floor, i => Assert.Contains(i, f.Members));
                var ailing = f.Members.Where(i => r.Souls[i].Sick || r.Souls[i].Health < 0.6).ToList(); var head = r.Head(f)!;
                // The sick and the weak have a bed while there are beds enough for them; then the head of the house and their spouse; and nobody older lies in a bed while a younger child lies on the floor.
                if (ailing.Count <= beds) { Assert.All(ailing, i => Assert.DoesNotContain(i, floor)); sickInBed += ailing.Count; if (ailing.Count + 2 <= beds) { Assert.DoesNotContain(head.Id, floor); if (head.Spouse >= 0) Assert.DoesNotContain(head.Spouse, floor); } }
                var rest = f.Members.Where(i => !ailing.Contains(i) && i != head.Id && i != head.Spouse).ToList();
                foreach (int low in rest.Where(floor.Contains)) foreach (int high in rest.Where(i => !floor.Contains(i))) Assert.True(r.Souls[high].BornDay >= r.Souls[low].BornDay, "an older child has the bed and a younger one the floor");
                // The screen says so of each of them, and of nobody else.
                foreach (int i in f.Members) Assert.Equal(floor.Contains(i), frames.Describe(i).Facts.Any(x => x.StartsWith("Sleeps on the floor")));
                if (ailing.Count == 0) morning.Add((f, f.Members.ToArray(), f.Home.Design, f.Hunger, f.Members.ToDictionary(i => i, i => r.Souls[i].Health), floor.ToHashSet()));
            }
            r.StepDay();
            foreach (var (f, members, design, hunger, health, floor) in morning)
            {
                // Only households the day left as they were, house and beds too, with enough to eat: then nothing but the night's rest moved anybody's health.
                if (f.Gone || !f.Members.SequenceEqual(members) || f.Home?.Design != design || r.WithoutABed(f).Count != floor.Count || Math.Abs(f.Hunger - 0.88 * hunger) > 1e-6) continue;
                foreach (int i in members)
                {
                    var p = r.Souls[i]; double was = health[i]; if (!p.Alive) continue;
                    // Whoever is away at a far market is rested by the bed they found there, or by none under the cart, not by the one at home.
                    bool lay = f.Trip is { Stays: >= 0, Homeward: false } away && away.Who == i ? away.BedDay != r.Day - 1 : floor.Contains(i);
                    if (lay) { onFloor++; Assert.Equal(was < Realm.RestedWithoutABed ? Math.Min(was + 0.02, Realm.RestedWithoutABed) : Math.Max(was - 0.01, Realm.RestedWithoutABed), p.Health, 9); if (Math.Abs(p.Health - Realm.RestedWithoutABed) < 1e-9) atNineTenths++; }
                    else { inBed++; Assert.Equal(Math.Min(1, was + 0.02), p.Health, 9); }
                }
            }
        }
        Assert.True(onFloor > 200, $"only {onFloor} nights on the floor were looked at"); Assert.True(inBed > 200, $"only {inBed} nights in a bed"); Assert.True(atNineTenths > onFloor / 2, $"{atNineTenths} of {onFloor} nights on the floor ended at nine tenths");
        Assert.Equal(0.9, Realm.RestedWithoutABed);
    }
}
