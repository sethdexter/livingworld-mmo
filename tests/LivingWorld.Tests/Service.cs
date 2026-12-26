using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A household without ground that cannot feed its children puts them out to neighbours who can, one an evening.</summary>
public class Service
{
    static List<Croft> Ground(Realm r, Family f) => r.Fields.Where(x => x.Family == f.Id).ToList();
    static void Empty(Family f) { for (int w = 0; w <= (int)Ware.Cheese; w++) f.Stock[w] = 0; }
    /// <summary>Places to sleep a farming household under its own roof has free.</summary>
    static int Free(Realm r, Family g) => g.Gone || !Realm.Roofed(g) || Ground(r, g).Count == 0 || !g.Members.Exists(i => r.Souls[i].Grown(r.Day)) ? 0 : Math.Max(0, g.Home!.Design.Beds * 2 - g.Members.Count - r.Families.Count(o => !o.Gone && o.LodgesWith == g.Id && !Realm.Roofed(o)) * 2);

    [Fact]
    public void AHouseholdWithoutGroundThatCannotFeedItsChildrenPutsThemOutOneAnEvening()
    {
        var r = new Realm(new RealmOptions { Seed = 1, Trolls = false }); r.RunDays(5 * World.DaysPerYear + 3 * World.DaysPerYear / 4 + 5); int G = (int)Ware.Grain;
        Family? poor = null; Settlement? s = null; List<Family> farms = new(); List<int> children = new(), grown = new(); int before = 0, free = 0, tried = 0;
        void Hungry() { if (poor!.Gone) return; Empty(poor); poor.Coins = 0; r.CoinsBrought = r.CountCoins(); poor.Hunger = Math.Max(poor.Hunger, 0.5f); }
        bool Fit(Family x) => !x.Gone && x.Trip == null && Ground(r, x).Count == 0 && x.Members.Count(i => !r.Souls[i].Grown(r.Day)) >= 2 && x.Members.Exists(i => r.Souls[i].Grown(r.Day));
        // Whoever finds a day's work or something in the woods every day is never short, and keeps their children. So one household after another is asked, until one's pot is short of an evening.
        var asked = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).SelectMany(p => p.Families.Select(i => r.Families[i]).Where(Fit).OrderByDescending(x => x.Members.Count).Select(x => (Poor: x, Place: p))).ToList();
        foreach (var (x, place) in asked)
        {
            if (tried >= 6) break; if (!Fit(x) || x.Place != place.Id) continue;
            var here = place.Families.Select(i => r.Families[i]).Where(o => !o.Gone && o != x).ToList(); if (here.Where(o => o.Trip == null).Sum(o => Free(r, o)) < 2) continue;
            // Every farm in the village has grain enough; the household has nothing, and has gone hungry for a while.
            tried++; poor = x; s = place; farms = here.Where(o => Ground(r, o).Count > 0).ToList(); foreach (var g in farms) if (g.Stock[G] < 3000) g.Stock[G] += 3000;
            children = x.Members.Where(i => !r.Souls[i].Grown(r.Day)).OrderBy(i => r.Souls[i].BornDay).ToList(); grown = x.Members.Except(children).ToList(); before = r.PutOut; free = farms.Sum(o => Free(r, o));
            // The first evening the pot is short, the eldest goes, and nobody else.
            for (int d = 0; d < 8 && r.Souls[children[0]].Family == x.Id && r.Souls[children[0]].Alive; d++) { Hungry(); r.StepDay(); }
            if (r.Souls[children[0]].Alive && r.Souls[children[0]].Family != x.Id) break;
        }
        Assert.True(poor != null && s != null, "no village with a household without ground that has two children, and two places to sleep free on its farms");
        var first = r.Souls[children[0]]; Assert.True(first.Alive && first.Family != poor!.Id, $"{first.Name}, the eldest of {children.Count}, is still at home; {free} places free in {s!.Name}; {tried} households asked"); Assert.True(r.PutOut > before);
        var host = r.Families[first.Family]; Assert.Equal(s.Id, host.Place); Assert.True(Ground(r, host).Count > 0 && Realm.Roofed(host)); Assert.True(host.Members.Count <= host.Home!.Design.Beds * 2, "taken in where there was no place to sleep");
        Assert.Equal(host.Id, first.Service); Assert.Equal(poor.Id, first.ServiceFrom); Assert.InRange(first.ServiceDay, r.Day - 1, r.Day - 1); Assert.Contains(first.Id, host.Members); Assert.DoesNotContain(first.Id, poor.Members);
        Assert.All(children.Skip(1), i => Assert.Equal(poor.Id, r.Souls[i].Family)); Assert.All(grown, i => Assert.Equal(poor.Id, r.Souls[i].Family)); Assert.False(poor.Gone); Assert.Equal(s.Id, poor.Place);
        Assert.Contains(r.Events, e => e.Kind == "service" && e.Text.Contains(first.Name)); Assert.Contains(new RealmFrames(r).Describe(first.Id).Facts, x => x.StartsWith("Has lived with") && x.Contains("could not feed them"));
        // After that the pot says how many go: on an evening it is short again the next eldest goes, never two, and while a farm has a place free they do not walk away from the village.
        for (int d = 0; d < 40 && !poor.Gone; d++)
        {
            int was = r.PutOut; var home = poor.Members.Where(i => !r.Souls[i].Grown(r.Day)).OrderBy(i => r.Souls[i].BornDay).ToList(); bool room = farms.Any(x => Free(r, x) > 0); Hungry(); r.StepDay(); if (poor.Gone) break;
            if (room) Assert.Equal(s.Id, poor.Place); else if (poor.Place != s.Id) break;
            // Other households of the land put children out too, so what counts is who left this one.
            var went = home.Where(i => r.Souls[i].Alive && r.Souls[i].Family != poor.Id).ToList(); Assert.True(went.Count <= 1, "more than one went in an evening"); Assert.True(r.PutOut - was >= went.Count);
            if (went.Count > 0) Assert.True(went[0] == home[0] || !r.Souls[home[0]].Alive, "a younger one went before the eldest at home");
        }
        // Every child that went and is alive lives on a farm of the village, with a place to sleep.
        foreach (int i in children.Where(i => r.Souls[i].Alive && r.Souls[i].Service >= 0)) { var g = r.Families[r.Souls[i].Family]; Assert.Equal(s.Id, g.Place); Assert.True(Ground(r, g).Count > 0); Assert.True(g.Members.Count <= g.Home!.Design.Beds * 2); }
        // If the household is no more and its grown are alive, they went into service together.
        if (poor.Gone && grown.Where(i => r.Souls[i].Alive).ToList() is { Count: > 0 } alive) { Assert.True(r.TakenIn > 0); Assert.Single(alive.Select(i => r.Souls[i].Family).Distinct()); Assert.All(alive, i => Assert.True(r.Souls[i].Service >= 0)); }
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void AHouseholdOnGroundKeepsItsChildrenHoweverHungry()
    {
        var r = new Realm(new RealmOptions { Seed = 1, Trolls = false }); r.RunDays(5 * World.DaysPerYear + 3 * World.DaysPerYear / 4 + 5); var kids = new List<(int Child, int Family, int Service)>(); int looked = 0;
        foreach (var s in r.Places.Where(p => p.Living))
            foreach (var f in s.Families.Select(i => r.Families[i]).Where(x => !x.Gone && x.Trip == null && Ground(r, x).Count > 0 && x.Members.Exists(i => !r.Souls[i].Grown(r.Day)) && x.Members.Count(i => r.Souls[i].Grown(r.Day)) > 1).Take(2))
            { Empty(f); f.Coins = 0; f.Hunger = 0.5f; looked++; kids.AddRange(f.Members.Where(i => !r.Souls[i].Grown(r.Day)).Select(i => (i, f.Id, r.Souls[i].Service))); }
        r.CoinsBrought = r.CountCoins(); Assert.True(looked > 5, $"{looked} households on ground with children"); int before = r.PutOut;
        r.StepDay(); Assert.All(kids.Where(k => r.Souls[k.Child].Alive), k => Assert.Equal(k.Family, r.Souls[k.Child].Family)); // A child already taken in from another household stays in that service: nobody new is put out.
        Assert.All(kids, k => Assert.Equal(k.Service, r.Souls[k.Child].Service));
    }
}
