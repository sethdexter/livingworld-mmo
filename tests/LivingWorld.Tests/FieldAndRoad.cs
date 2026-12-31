using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Weeding by the day, ploughing that is seen at once, and a horse before the cart.</summary>
public class FieldAndRoad
{
    static void Season(Realm r, int day) { while (r.Day % World.DaysPerYear != day) r.StepDay(); }

    [Fact]
    public void PeopleAreHiredToWeedOnlyInSummerAndForWhatItSaves()
    {
        int all = 0;
        foreach (int seed in new[] { 1, 2 })
        {
            var r = new Realm(new RealmOptions { Seed = seed, Trolls = false });
            for (int day = 0; day < 8 * World.DaysPerYear; day++) { int before = r.HiredToWeed; int season = r.Season; r.StepDay(); if (r.HiredToWeed > before) Assert.Equal(1, season); }
            all += r.HiredToWeed; Assert.Equal(r.CoinsBrought, r.CountCoins()); Assert.True(r.HiredToWeed < r.Hired);
        }
        Assert.True(all > 0);
    }

    [Fact]
    public void AStripIsWeededByHandsSomebodyPays()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(5 * World.DaysPerYear); Season(r, 1); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(900_000); Croft? x = null;
        for (int i = 0; i < 400 && x == null; i++) { double a = i * 2.4, q = 80 + i * 3; x = r.TakeGround(who, new(s.Centre.X + q * Math.Cos(a), s.Centre.Y + q * Math.Sin(a))); }
        Assert.NotNull(x); for (int i = 0; i < 40 && x!.Rough > 0; i++) if (!r.TillHere(who, x.At).Done) { who.Take(Ware.Bread, 3); r.StepDay(); }
        Assert.True(x!.Rough <= 0); Season(r, 20); x.Sown = 1; x.Tended = 0; Season(r, 50); Assert.Equal(0, x.Tended); r.FillPurse(who, 100_000); r.SeekHands(who, 2, r.HandsAsk(s) * 3); int came = 0; for (int i = 0; i < 5; i++) { r.StepDay(); came += r.HoldingOf(who)!.Came; }
        Assert.True(came > 0); Assert.True(x.Tended > 1, $"{x.Tended}"); Assert.True(r.HoldingOf(who)!.Purse < 100_000);
    }

    [Fact]
    public void PloughingIsSeenTheSameDay()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); var r = frames.Realm; frames.Skip(24 * 4 * World.DaysPerYear + 24 + 8); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(100_000); Croft? x = null;
        for (int i = 0; i < 400 && x == null; i++) { double a = i * 2.4, q = 80 + i * 3; x = r.TakeGround(who, new(s.Centre.X + q * Math.Cos(a), s.Centre.Y + q * Math.Sin(a))); }
        Assert.NotNull(x); for (int i = 0; i < 80 && x!.Rough > 0; i++) if (!r.TillHere(who, x.At).Done) { who.Take(Ware.Bread, 3); frames.Skip(24); }
        frames.Skip(24); Assert.True(x!.Rough <= 0); Assert.Equal(0, r.Season); var before = frames.Next(); Assert.Contains(before.Commons, c => c.Strips.Any(q => q.Family == -2 && q.State is 0 or 4)); who.Take(Ware.Grain, 60); who.Take(Ware.Hoe, 1);
        Assert.True(r.TillHere(who, x.At).Done); Assert.True(x.Sown > 0); var after = frames.Next(); Assert.Equal(before.Day, after.Day); Assert.Contains(after.Commons, c => c.Strips.Any(q => q.Family == -2 && q.State == 1)); Assert.Same(after.Commons, frames.Next().Commons);
    }

    [Fact]
    public void AHorseGoesBeforeTheCartAndEatsForIt()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); r.RunDays(2 * World.DaysPerYear); var s = r.Places.First(p => p.Living); var f = r.Families[s.Families.First(i => r.Families[i].Trip == null)]; f.Horses = 1; var who = r.Settle(500_000);
        Assert.True(r.BuyHorse(who, s.Centre, r.HorsesFor(who, s.Centre).First(x => x.Family == f.Id).Family)); Assert.False(r.HitchHorse(who)); who.Take(Ware.Plank, Realm.PlanksForACart); who.Take(Ware.Hammer, 1); Assert.True(r.MakeCart(who));
        int limit = who.Limit; Assert.True(r.HitchHorse(who)); Assert.Equal(limit + Settler.OnTheCart, who.Limit); Assert.False(r.Mount(who, true)); Assert.False(r.SellHorse(who, s.Centre)); who.Take(Ware.Bread, 5); who.Take(Ware.Grain, 100); int had = who.Has(Ware.Grain); r.StepDay(); Assert.Equal(had - 3, who.Has(Ware.Grain));
        Assert.True(r.Unhitch(who, new(0, 0)) || who.Weight > who.Limit - Settler.OnTheCart); Assert.True(who.HasHorse);
    }

    [Fact]
    public void ACartSaysWhatDrawsIt()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); var r = frames.Realm; frames.Skip(24 * 2 * World.DaysPerYear); int horse = 0, ox = 0;
        for (int day = 0; day < 30; day++) { foreach (var f in r.Families) f.Horses = !f.Gone && day < 15 ? 1 : 0; frames.Skip(11); var now = frames.Next(); frames.Skip(12); for (int i = 0; i < now.Count; i++) if (now.Walkers[i] is { Look: Look.Carter } w) { if (w.ByHorse) horse++; else ox++; } }
        Assert.True(horse > 0 && ox > 0, $"{horse} by horse, {ox} by ox");
    }

    [Fact]
    public void AHorseWantsWaterAsWellAsGrain()
    {
        // One stands in the driest spot there is, another beside a village's well. Both have grain enough.
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(60); var s = r.Places.First(p => p.Living && p.Works.Exists(w => w is { Plan: "well", Done: true })); Point? dry = null;
        for (int c = 0; c < r.Land.Kind.Length && dry == null; c += 97) { var at = Land.Middle(c); if (r.Land.Kind[c] is Terrain.Meadow or Terrain.Heath or Terrain.Forest && r.Places.All(p => Map.Distance(p.Centre, at) > 600) && !Land.Round(at, 400).Any(k => r.Land.Kind[k] is Terrain.Brook or Terrain.River)) dry = at; }
        Assert.NotNull(dry); Settler Rider() { var f = r.Families[s.Families.First(i => r.Families[i] is { Gone: false, Trip: null })]; f.Horses = 1; var who = r.Settle(900_000); Assert.True(r.BuyHorse(who, s.Centre, f.Id)); who.Take(Ware.Grain, 60); who.Take(Ware.Bread, 20); return who; }
        var led = Rider(); var kept = Rider();
        void Night() { r.Water(led, dry!.Value); r.Water(kept, s.Centre); r.StepDay(); }
        Night(); Night(); Assert.Equal(1, led.HorseDry); Assert.Contains("thirsty", led.HorseWord); Assert.Equal(0, kept.HorseDry); Assert.True(r.Mount(led, true) && r.Mount(kept, true)); Assert.True(led.Swifter < kept.Swifter * 0.8);
        Assert.False(r.Water(led, dry!.Value)); Assert.True(r.Water(led, s.Centre)); Assert.Equal(0, led.HorseDry); Assert.False(r.Water(led, s.Centre));
        for (int i = 0; i < 25 && led.HasHorse; i++) Night(); Assert.False(led.HasHorse); Assert.Contains("thirst", led.HorseWord);
    }
}
