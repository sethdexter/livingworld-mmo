using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A bed and a hearth on a floor of one's own: what they take, and what a night at home is like by season, walls and fire.</summary>
public class Home
{
    static Realm Grown(int seed, int days) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(days); return r; }
    static readonly (Point A, Point B)[] None = Array.Empty<(Point, Point)>();
    static IEnumerable<Point> Round(Point p) => new[] { new Point(p.X + 2, p.Y), new Point(p.X - 2, p.Y), new Point(p.X, p.Y + 2), new Point(p.X, p.Y - 2) };
    /// <summary>Nine free squares in a block, as near the well as there is room and in nobody's way.</summary>
    static Point[] Nine(Realm r, Settler who, Settlement place)
    {
        for (int i = 0; i < 900; i++)
        {
            var p = new Point(place.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4));
            var all = Enumerable.Range(0, 9).Select(k => new Point(Math.Round(p.X / 2) * 2 + 1 + 2 * (k % 3), Math.Round(p.Y / 2) * 2 + 1 + 2 * (k / 3))).ToArray();
            if (all.All(c => r.WhyNotBuild(who, c) == null) && r.WouldBeInTheWay(who, all) == null) return all;
        }
        throw new Xunit.Sdk.XunitException("no room for nine squares");
    }
    /// <summary>A wall along every outer side of these squares but one: the doorway, on the south side of the second square.</summary>
    static (Point A, Point B)[] Hut(Point[] squares) => squares.SelectMany(p => Round(p).Where(q => !squares.Contains(q)).Select(q => (p, q))).Where(e => !(e.p == squares[1] && e.q.Y < e.p.Y)).ToArray();
    /// <summary>A land on a day of that season, somebody in its biggest village with nine squares of their own, a tool, and what a bed takes.</summary>
    static (Realm R, Settler Who, Point[] Patch) AtHome(int seed, int season)
    {
        var r = Grown(seed, 2 * World.DaysPerYear + season * 30 + 2); Assert.Equal(season, r.Season); var who = r.Settle(5000); var place = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var patch = Nine(r, who, place);
        r.SetBuilt(who, patch, None); who.Take(Ware.Plank, Realm.PlanksForABed); who.Take(Ware.Cloth, Realm.ClothForABed); if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1); who.Take(Ware.Bread, 30); return (r, who, patch);
    }
    static void Night(Realm r, Settler who, Point at) { r.Drink(who, at); r.StepDay(); }

    [Fact]
    public void ADaysBuildingOnAHouseIsSoManyPiecesPutUpOneByOne()
    {
        // A house going up somewhere that wants hands and has its timber by it: the work is on the board of its village.
        for (int seed = 1; seed <= 6; seed++)
        {
            var r = Grown(seed, 2 * World.DaysPerYear + 40);
            for (int more = 0; more < 60; more++, r.StepDay())
                foreach (var s in r.Places.Where(p => p.Living))
                {
                    if (r.Board(s.Id).FirstOrDefault(j => j.Kind == TaskKind.Build && j.Target < 0 && j.Client >= 0 && r.Families[j.Client].Home is { Complete: false } h && h.Quota().Count >= 2) is not { } job) continue;
                    var who = r.Settle(100); var house = r.Families[job.Client].Home!; var t = r.TakeJob(who, job); Assert.NotNull(t);
                    var given = r.PiecesWanted(t!).ToHashSet(); int marked = r.PiecesToday(t!), stood = house.Standing().Count; Assert.Equal(house.Quota(1, true).Count, marked); long all = r.CountCoins();
                    // Each time one of the pieces marked, aimed as on a house of one's own; the day counts with the last of them and not before.
                    for (int i = 1; i <= marked; i++)
                    {
                        var next = r.PiecesWanted(t!)[^1]; Assert.Subset(given, r.PiecesWanted(t!).ToHashSet()); string piece = Raising.InMenu(next.Piece); var spot = house.Pitch.On(next.X, next.Z); var from = house.Pitch.Door; int floor = Lots.FloorOf(next), needs = Lots.PartOf(piece)!.Planks; long had = who.Coins;
                        if (!r.CanPutUp(t!)) house.Planks = needs;      // with no timber for any of them the day would count as it stands
                        Assert.False(r.Work(t!, job.At).Moved, "the day counted with pieces still to put up"); Assert.False(r.PutUpFor(t!, piece, house.Pitch.On(next.X + 60, next.Z), floor, 0, from).Moved, "put up from far off");
                        Assert.False(r.PutUpFor(t!, "forge", spot, floor, 0, from).Moved, "a piece nobody marked went up"); int theirs = house.Planks;
                        // Of their planks, or of the builder's own where they have none, which they then pay for.
                        if (i >= 2 && needs > 0) { theirs = house.Planks = 0; Assert.False(Turned(i).Moved, "made of nothing"); who.Take(Ware.Plank, needs); }
                        var step = Turned(i); Assert.True(step.Moved, step.Say); Assert.Equal(stood + i, house.Standing().Count); Assert.Contains(next, house.Standing());
                        if (theirs >= needs) Assert.Equal(theirs - needs, house.Planks); else { Assert.Equal(0, who.Has(Ware.Plank)); Assert.True(who.Coins > had || r.Families[job.Client].Coins == 0, "nothing paid for the builder's own timber"); }
                        Assert.Equal(all, r.CountCoins()); Assert.Equal(marked - i, r.PiecesToday(t!)); Assert.Equal(i == marked ? 1 : 0, t!.Did);
                        JobStep Turned(int _) { JobStep last = default; for (int turns = 0; turns < 8; turns++) { last = r.PutUpFor(t!, piece, spot, floor, turns, from); if (last.Moved) break; } return last; }
                    }
                    Assert.False(r.Work(t!, job.At).Moved); return;
                }
        }
        throw new Xunit.Sdk.XunitException("no house going up that wanted a day's building, in six lands");
    }

    [Fact]
    public void AHouseFinishedBeforeTheJobIsThroughStillPaysTheDaysPutIn()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var r = Grown(seed, 2 * World.DaysPerYear + 40);
            for (int more = 0; more < 60; more++, r.StepDay())
                foreach (var s in r.Places.Where(p => p.Living))
                {
                    if (r.Board(s.Id).FirstOrDefault(j => j.Kind == TaskKind.Build && j.Target < 0 && j.Client >= 0 && j.Count > 1 && r.Families[j.Client].Home is { Complete: false } h && h.Quota().Count == 0) is not { } job) continue;
                    var who = r.Settle(100); var t = r.TakeJob(who, job)!; var house = r.Families[job.Client].Home!; house.Planks = 0; for (int i = 0; i < 9 && t.Did == 0; i++) r.Work(t, job.At); Assert.Equal(1, t.Did); long had = who.Coins, all = r.CountCoins() - r.CoinsBrought;
                    house.Planks = 9999; house.Build(999, true); Assert.True(house.Complete); r.StepDay(); Assert.Equal(JobState.Off, t.State); Assert.Equal(0, t.Held); Assert.Equal(had + job.Pay / job.Count, who.Coins); Assert.Equal(all, r.CountCoins() - r.CoinsBrought); return;
                }
        }
        Assert.Fail("no such job on any board");
    }

    [Fact]
    public void EveryPieceOfAVillagersHouseCanBeAimedByHandFromTheBuildMenu()
    {
        var r = Grown(1, 4 * World.DaysPerYear); int tried = 0;
        foreach (var d in r.Houses.Select(h => h.Design).Where(d => d.Drawn).DistinctBy(d => (d.Wide, d.Storeys, d.Behind, d.Ground, d.Slate, d.Hipped, d.Trade)).Take(80))
        {
            var plan = Architect.Draw(d, out _); var plot = new Plot(new(40, 70), 0.7, 0); var pitch = new Pitch(plot, 0, 0, 0); var up = new List<Laid>(); tried++;
            foreach (var p in plan)
            {
                var part = Lots.Parts.FirstOrDefault(x => x.Piece == Raising.InMenu(p.Piece)); Assert.True(part != null, $"{p.Piece} is not in the menu");
                Assert.True(Enumerable.Range(0, 8).Any(turns => Raising.Aim(plot, up.ToList(), new[] { p }, part!, pitch.On(p.X, p.Z), Lots.FloorOf(p), turns).Match == 0), $"{p} cannot be aimed, in {d}"); up.Add(p);
            }
        }
        Assert.True(tried > 5);
    }

    [Fact]
    public void WhoeverBuildsStandsByThePieceThatGoesUp()
    {
        var f = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); f.Skip(2 * World.DaysPerYear * 24); int by = 0, of = 0;
        for (int hour = 0; hour < 24 * 30; hour++)
        {
            var now = f.Next(); if (now.Hour is < 8 or > 14 or 12) continue;
            foreach (var h in now.Homes.Where(h => h.Today > 0 && h.Standing != null))
            {
                int next = h.Standing!.Length - h.StillToGoUp(now.Hour); if (next >= h.Standing.Length) continue; var p = h.Standing[next]; var spot = new Pitch(h.Place, 0, 0, 0).On(p.X, p.Z); of++;
                for (int i = 0; i < now.Count; i++) if (now.Walkers[i].At(0.1, out var at, out _, out _) && Map.Distance(at, spot) < 6) { by++; break; }
            }
        }
        Assert.True(of > 20 && by > of * 0.7, $"somebody by it {by} times of {of}");
    }

    [Fact]
    public void WhatTheVillagePutsUpInADayGoesUpThroughTheDay()
    {
        var r = Grown(1, 2 * World.DaysPerYear + 40);
        for (int more = 0; more < 200; more++)
        {
            r.StepDay(); int day = r.Day - 1;
            foreach (var h in r.Houses)
            {
                if (h.Complete) continue; var all = h.Standing(day, out int today); if (today < 2) continue;
                // The same pieces as stand, the day's own last; none of them before the builders are about, all of them by evening, and none the day after.
                Assert.Equal(h.Standing().OrderBy(p => p.ToString()), all.OrderBy(p => p.ToString())); var home = new LivingWorld.Sim.Home(h.Pitch.Place, h.Design, all.ToArray(), h.Version, false, today); const float from = (float)LivingWorld.Sim.Home.BuildsFrom, until = (float)LivingWorld.Sim.Home.BuildsUntil;
                Assert.Equal(today, home.StillToGoUp(from - 1)); Assert.Equal(0, home.StillToGoUp(until)); Assert.InRange(home.StillToGoUp(12), 1, today - 1);
                h.Standing(day + 1, out int after); Assert.Equal(0, after); return;
            }
        }
        throw new Xunit.Sdk.XunitException("nobody put up two pieces of a house in a day, in two hundred days");
    }

    [Fact]
    public void SleepLainDownToMendsBestInABedAndPoorlyOnTheBareGround()
    {
        var (r, who, patch) = AtHome(1, 1); var bed = r.MakeBed(who, patch[4]); Assert.NotNull(bed); r.Hurt(who, 60); int hurt = who.Health; Assert.InRange(hurt, 1, 60);
        // On the bare ground, away from the bed: two an hour, eight a day at most, and told as poor sleep.
        var field = new Point(patch[4].X + 40, patch[4].Y); double hour = r.Day * 24 + 9;
        Assert.Contains("bare ground", r.Rest(who, field, 0, hour)); Assert.False(who.LiesAtHome); Assert.Equal(field, who.LiesAt); Assert.Equal("", r.Rest(who, field, 0, hour));
        r.Resting(who, hour + 2); Assert.Equal(hurt + 4, who.Health); r.Resting(who, hour + 9); Assert.Equal(hurt + Realm.RoughMendsADay, who.Health);
        string up = r.Rise(who, hour + 9); Assert.Contains("Poor sleep", up); Assert.Contains("bare ground", up); Assert.Null(who.LiesAt); Assert.Equal(0, who.RestsFrom);
        // In the bed, from beside it: six an hour, and they are seen to lie on it.
        Assert.Contains("in a bed", r.Rest(who, new Point(bed!.At.X + 1, bed.At.Y), 0, hour + 10)); Assert.True(who.LiesAtHome); Assert.Equal(bed.Foot, who.LiesAt);
        r.Resting(who, hour + 12); Assert.Equal(hurt + Realm.RoughMendsADay + 12, who.Health); Assert.Contains("Good sleep", r.Rise(who, hour + 12));
        // The guide has seen both.
        var rest = r.Ambitions(who, field).First(a => a.Id == "rest"); Assert.True(rest.Whole, string.Join(", ", rest.Rungs.Where(x => !x.Done).Select(x => x.What)));
    }

    [Fact]
    public void SleepGivesBackADaysWorkMostInABedToPlayersAndVillagersAlike()
    {
        var (r, who, patch) = AtHome(1, 1); var bed = r.MakeBed(who, patch[4])!; var field = new Point(patch[4].X + 40, patch[4].Y); double hour = r.Day * 24 + 9;
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; typeof(Settler).GetField("WorkedOn", any)!.SetValue(who, r.Day); typeof(Settler).GetField("Worked", any)!.SetValue(who, Settler.ADay);
        Assert.Equal(0, who.DayLeft(r.Day), 6); r.Rest(who, field, 0, hour); r.Resting(who, hour + 0.3); Assert.Equal(0.3 * Realm.RoughEasesAnHour, who.DayLeft(r.Day), 6);
        // Up again, it wears off by itself, and as fast as their endurance has made it.
        r.Rise(who, hour + 0.3); var worked = typeof(Settler).GetField("Worked", any)!; worked.SetValue(who, Settler.ADay); r.Recovers(who, 1); Assert.Equal((1 + who.Endurance - Mastery.Least) * Realm.AwakeEasesAnHour, who.DayLeft(r.Day), 6);
        // Asleep in a bed all of it comes back, and a second sleep the same day does as much as the first.
        for (int k = 1; k <= 2; k++) { worked.SetValue(who, Settler.ADay); r.Rest(who, bed.At, 0, hour + 10 * k); r.Resting(who, hour + 10 * k + 1); Assert.Equal(Settler.ADay, who.DayLeft(r.Day), 6); Assert.Contains("off your exhaustion", r.Rise(who, hour + 10 * k + 1)); }
        // The land's own people lie down at noon for it, in bed and by the field, and are seen to.
        int naps = 0, abed = 0; for (int d = 0; d < World.DaysPerYear; d++) { r.StepDay(); foreach (var p in r.Souls) if (p.Alive && p.NapOn == r.Day - 1) { naps++; if (p.NapAbed) abed++; } }
        Assert.InRange(abed, 1, naps);
    }

    [Fact]
    public void ABedWantsAFloorPlanksClothAndATool()
    {
        var r = Grown(1, 2 * World.DaysPerYear); var who = r.Settle(5000); var place = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var patch = Nine(r, who, place); var at = patch[4];
        who.Take(Ware.Plank, Realm.PlanksForABed); who.Take(Ware.Cloth, 1); if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1);
        Assert.Contains("floor of your own", r.WhyNoBed(who, at)); Assert.Null(r.MakeBed(who, at)); r.SetBuilt(who, patch, None);
        who.Spend(Ware.Cloth, 1); Assert.Contains("cloth", r.WhyNoBed(who, at)); Assert.Null(r.MakeBed(who, at)); who.Take(Ware.Cloth, 1); Assert.Null(r.WhyNoBed(who, at)); double day = who.DayLeft(r.Day);
        var bed = r.MakeBed(who, at); Assert.NotNull(bed); Assert.Equal(0, who.Has(Ware.Plank)); Assert.Equal(0, who.Has(Ware.Cloth)); Assert.True(who.DayLeft(r.Day) < day); Assert.Same(bed, r.BedOf(who, at)); Assert.Single(r.OwnBeds);
        // One thing to a square: no second bed, no chest, no hearth where it stands. Nobody else's hands on it.
        who.Take(Ware.Plank, 9); who.Take(Ware.Cloth, 1); who.Take(Stuff.Block, Realm.BlocksForAHearth); Assert.Contains("already", r.WhyNoBed(who, at)); Assert.Contains("already", r.WhyNoChest(who, at)); Assert.Contains("already", r.WhyNoHearth(who, at));
        var other = r.Settle(0); Assert.False(r.BreakUpBed(other, at)); Assert.Null(r.BedOf(other, at));
        // A hearth beside it takes dressed blocks and a plank.
        int planks = who.Has(Ware.Plank); var hearth = r.MakeHearth(who, patch[5]); Assert.NotNull(hearth); Assert.Equal(0, who.Has(Stuff.Block)); Assert.Equal(planks - Realm.PlanksForAHearth, who.Has(Ware.Plank)); Assert.Same(hearth, r.HearthBy(bed!));
        // Both come apart again: the tick whole, a plank short; the blocks back.
        planks = who.Has(Ware.Plank); Assert.True(r.BreakUpBed(who, at)); Assert.Equal(planks + Realm.PlanksForABed - 1, who.Has(Ware.Plank)); Assert.Equal(2, who.Has(Ware.Cloth)); Assert.Empty(r.OwnBeds);
        Assert.True(r.BreakUpHearth(who, patch[5])); Assert.Equal(Realm.BlocksForAHearth, who.Has(Stuff.Block)); Assert.Empty(r.Hearths);
    }

    [Fact]
    public void ANightAtHomeMendsAndNobodyIsPaidForIt()
    {
        var (r, who, patch) = AtHome(1, 1); var bed = r.MakeBed(who, patch[4]); Assert.NotNull(bed); long all = r.CountCoins() - r.CoinsBrought;
        // Near the bed when night comes: they sleep in it, and a wound mends as in any bed. No coin is made or lost over it (a family come to the land that night brings its own).
        who.Restore(50); Night(r, who, patch[3]); Assert.Equal(LivingWorld.Sim.Night.Home, who.Slept); Assert.Equal(50 + 25, who.Health); Assert.Equal(r.Day - 1, who.SleptHomeOn); Assert.Contains("own bed", who.NightWord); Assert.Equal(-1, who.Bed); Assert.Equal(all, r.CountCoins() - r.CoinsBrought);
        // Far from it: under the sky, and nothing mends.
        int health = who.Health; Night(r, who, new Point(patch[4].X + 2 * Realm.HomeWithin, patch[4].Y)); Assert.Equal(LivingWorld.Sim.Night.Sky, who.Slept); Assert.Equal(health, who.Health);
        // Hungry, no bed mends.
        who.Spend(Ware.Bread, who.Has(Ware.Bread)); foreach (Ware w in Enum.GetValues<Ware>()) if (Callings.Feeds[(int)w] > 0) who.Spend(w, who.Has(w)); health = who.Health; Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Home, who.Slept); Assert.True(who.Health <= health);
    }

    [Fact]
    public void InWinterItIsAsWarmAsTheWallsAndTheFireMakeIt()
    {
        var (r, who, patch) = AtHome(2, 3); var bed = r.MakeBed(who, patch[4])!; who.Spend(Ware.Log, who.Has(Ware.Log));
        // A bed on a bare floor is out of doors: all the logs a fire in the open takes, and all the cold without them.
        Assert.Equal(0, r.Walled(who, bed.At)); Assert.Equal(Realm.FireLogs, r.LogsANight(bed)); who.Restore(90); Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Cold, who.Slept); Assert.Equal(90 - 8, who.Health); Assert.Contains("cold", who.NightWord);
        // Walls round the nine squares with a doorway: fewer logs, and less of the cold gets in where there are none.
        r.SetBuilt(who, patch, Hut(patch)); double walled = r.Walled(who, bed.At); Assert.InRange(walled, 0.6, 0.99); int need = r.LogsANight(bed); Assert.InRange(need, 1, Realm.FireLogs - 1);
        who.Restore(90); Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Cold, who.Slept); Assert.InRange(90 - who.Health, 1, 8 - 1);
        // With logs in the pack the fire burns just what the room takes, and the bed mends.
        who.Take(Ware.Log, 10); who.Restore(60); Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Home, who.Slept); Assert.Equal(10 - need, who.Has(Ware.Log)); Assert.Equal(60 + 25, who.Health); Assert.Contains("frost", who.NightWord);
        // A hearth in the room burns the logs put in it and nothing else. One behind a wall would not warm the bed: here the room is all nine squares.
        who.Take(Stuff.Block, Realm.BlocksForAHearth); who.Take(Ware.Plank, Realm.PlanksForAHearth); r.Drink(who, patch[8]); var hearth = r.MakeHearth(who, patch[8]); Assert.NotNull(hearth); Assert.Same(hearth, r.HearthBy(bed)); int by = r.LogsANight(bed); Assert.True(by < need);
        // With logs in the pack and none in the hearth the night is cold, and the logs are still in the pack.
        int logs = who.Has(Ware.Log); who.Restore(90); Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Cold, who.Slept); Assert.Equal(logs, who.Has(Ware.Log)); Assert.Contains("hearth", who.NightWord);
        // Two logs put in at eight in the evening burn into the morning, and the night is warm. Those two are gone and no others.
        Assert.False(r.Burns(hearth!, 20)); Assert.Equal(2, r.LogsToLast(hearth!, 20)); Assert.Equal(2, r.FeedHearth(who, hearth!, 20, 2)); Assert.True(r.Burns(hearth!, 23.9)); Assert.Equal(0, r.LogsToLast(hearth!, 20)); Assert.Equal(2, r.LogsIn(hearth!, 20));
        Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Home, who.Slept); Assert.Equal(logs - 2, who.Has(Ware.Log)); Assert.Equal(r.Day - 1, hearth!.LitOn); Assert.Contains("hearth", who.NightWord); Assert.True(r.Burns(hearth, 7)); Assert.False(r.Burns(hearth, 9));
        // It holds so many and no more, whoever brings them.
        who.Take(Ware.Log, 20); Assert.Equal(Realm.HearthHolds, r.FeedHearth(who, hearth, 9, 99)); Assert.Equal(0, r.FeedHearth(who, hearth, 9, 1)); Assert.NotNull(r.WhyNotFeed(who, hearth, 9)); who.Spend(Ware.Log, who.Has(Ware.Log));
        // Saved and read again, bed, hearth and last night are as they were.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var br = back.Land.Realm; var bedBack = Assert.Single(br.OwnBeds); Assert.Same(back.You, bedBack.Keeper); Assert.Equal(bed.At, bedBack.At);
        var hearthBack = Assert.Single(br.Hearths); Assert.Equal(hearth.LitOn, hearthBack.LitOn); Assert.Equal(hearth.Until, hearthBack.Until); Assert.Equal(by, br.LogsANight(bedBack)); Assert.Equal(who.SleptHomeOn, back.You!.SleptHomeOn); Assert.Equal(who.NightWord, back.You.NightWord);
        // A winter night away from home is a fire in the open, as before.
        who.Take(Ware.Log, Realm.FireLogs); Night(r, who, new Point(patch[4].X + 2 * Realm.HomeWithin, patch[4].Y)); Assert.Equal(LivingWorld.Sim.Night.Fire, who.Slept); Assert.Equal(0, who.Has(Ware.Log));
    }

    [Fact]
    public void WhoSleepsAtHomeMindsTheirChest()
    {
        var (r, who, patch) = AtHome(1, 1); var bed = r.MakeBed(who, patch[4]); Assert.NotNull(bed); who.Take(Ware.Plank, Realm.PlanksForAChest); r.StepDay(); r.Drink(who, patch[0]); var chest = r.MakeChest(who, patch[0]); Assert.NotNull(chest);
        // Seen by it today. Then two nights at home with nobody telling the land where they are by day: still about.
        Assert.True(r.KeeperAbout(chest!)); r.StepDay(); r.StepDay(); Assert.Equal(LivingWorld.Sim.Night.Home, who.Slept); Assert.True(r.KeeperAbout(chest!));
        // Two nights away: nobody minds it.
        var away = new Point(patch[4].X + 500, patch[4].Y); Night(r, who, away); Night(r, who, away); Assert.NotEqual(LivingWorld.Sim.Night.Home, who.Slept); Assert.False(r.KeeperAbout(chest!));
    }

    [Fact]
    public void ARoofIsOneMoreSideOfARoomAndWallsWithoutOneAreAYard()
    {
        var (r, who, patch) = AtHome(2, 3); var walls = Hut(patch); var bed = r.MakeBed(who, patch[4]); Assert.NotNull(bed); who.Take(Stuff.Block, Realm.BlocksForAHearth); who.Take(Ware.Plank, Realm.PlanksForAHearth + Realm.PlanksForAChest); Assert.NotNull(r.MakeHearth(who, patch[5]));
        // Nobody has said what is roofed: the room counts by its walls alone, as it always did. The square in the doorway is as good as outside, so the room is eight squares, eleven sides wall and three open.
        r.SetBuilt(who, patch, walls); Assert.Null(r.RoofOver(who, bed!.At)); Assert.Equal(11 / 14.0, r.Walled(who, bed.At), 9); Assert.Equal(1, r.LogsANight(bed));
        // Said, and nothing over it: the sky over each of the eight squares is an open side too. The same walls spare a log less.
        r.SetBuilt(who, patch, walls, null, Array.Empty<Point>()); Assert.Equal(0, r.RoofOver(who, bed.At)); Assert.Equal(11 / 22.0, r.Walled(who, bed.At), 9); Assert.Equal(2, r.LogsANight(bed));
        who.Restore(90); Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Cold, who.Slept); int bitten = 90 - who.Health; Assert.Contains("no roof", who.NightWord);
        // Half a roof is half the gain, and the page can say so. A whole one, and the room is shut but for its doorway.
        r.SetBuilt(who, patch, walls, null, patch.Take(5).ToArray()); Assert.Equal(4 / 8.0, r.RoofOver(who, bed.At)!.Value, 9); Assert.Equal(15 / 22.0, r.Walled(who, bed.At), 9);
        r.SetBuilt(who, patch, walls, null, patch); Assert.Equal(1, r.RoofOver(who, bed.At)); Assert.Equal(19 / 22.0, r.Walled(who, bed.At), 9); Assert.Equal(1, r.LogsANight(bed));
        who.Restore(90); Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Cold, who.Slept); Assert.InRange(90 - who.Health, 1, bitten - 1); Assert.DoesNotContain("no roof", who.NightWord);
        // With logs enough in the hearth the night under the roof is warm.
        who.Take(Ware.Log, 2); Assert.Equal(2, r.FeedHearth(who, r.Hearths[0], 20, 2)); who.Restore(90); Night(r, who, patch[4]); Assert.Equal(LivingWorld.Sim.Night.Home, who.Slept); Assert.Equal(0, who.Has(Ware.Log));
        // A door in the doorway stands before whoever comes for a chest only while there is a roof: over a wall with none, nobody needs the door.
        var doors = new[] { (patch[1], new Point(patch[1].X, patch[1].Y - 2)) }; if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1); r.StepDay(); var chest = r.MakeChest(who, patch[3]); Assert.NotNull(chest);
        r.SetBuilt(who, patch, walls, doors, patch); Assert.Single(r.DoorsBefore(who, chest!.At)); double roofed = r.Within(chest); Assert.Equal(1, roofed, 9);
        r.SetBuilt(who, patch, walls, doors, patch.Skip(1).ToArray()); Assert.Empty(r.DoorsBefore(who, chest.At)); Assert.True(r.Within(chest) < roofed);
        r.SetBuilt(who, patch, walls, doors); Assert.Single(r.DoorsBefore(who, chest.At)); Assert.Null(r.RoofOver(who, bed.At));
        // Saved and read again the roof is still there.
        r.SetBuilt(who, patch, walls, doors, patch.Take(5).ToArray()); var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); Assert.Equal(5 / 9.0, back.Land.Realm.RoofOver(back.You, bed.At)!.Value, 9);
    }

    [Fact]
    public void WhatIsRoofedIsReadOffThePieces()
    {
        // Two squares with a floor each. A slate slope over the first, a floor upstairs over the second, and a third square with only a ridge and a beam by it.
        var lot = new Lot { X = 10, Z = -20 }; foreach (float x in new[] { 1f, 3f, 5f }) lot.Pieces.Add(new Laid("floor_plank", x, 0, 1, 0));
        lot.Pieces.Add(new Laid("roof_slate_slope", 1, 3, 1, 0)); lot.Pieces.Add(new Laid("floor_plank", 3, 3, 1, 0)); lot.Pieces.Add(new Laid("roof_ridge", 5, 3, 0, 0)); lot.Pieces.Add(new Laid("beam_oak", 5, 3, 0, 0));
        var over = Realm.RoofsIn(new[] { lot }); Assert.Equal(new[] { new Point(11, 19), new Point(13, 19) }, over);
    }

    [Fact]
    public void WhatIsBuiltByHandWeathersAndWantsPlanksNowAndThen()
    {
        var (r, who, patch) = AtHome(2, 3); var walls = Hut(patch); var bed = r.MakeBed(who, patch[4]); Assert.NotNull(bed);
        // Nobody has said what timber is in it: nothing weathers, however long it stands.
        r.SetBuilt(who, patch, walls, null, patch); var st = r.SteadOf(who)!; for (int d = 0; d < 30; d++) r.StepDay(); Assert.Equal(0, st.Timber); Assert.Equal(0, st.Worn); Assert.Contains("Stand on what you have built", r.WhyNotPatch(who, patch[4]));
        // Two hundred planks in it: a twenty-fifth of them a year, day by day, like anybody's house. After one year the roof is still tight.
        r.SetBuilt(who, patch, walls, null, patch, 200); Assert.Equal(200, st.Timber); double shut = r.Walled(who, bed!.At); Assert.Equal(19 / 22.0, shut, 9); r.StepDay(); Assert.Equal(200 * 0.04 / World.DaysPerYear, st.Worn, 9);
        for (int d = 1; d < World.DaysPerYear; d++) r.StepDay(); Assert.Equal(8, st.Worn, 6); Assert.Equal(0, r.Leaks(who), 6); Assert.Equal(shut, r.Walled(who, bed.At), 6);
        // A second year unseen to, and it has begun to let the weather in: the roof shuts the room that much less.
        for (int d = 0; d < World.DaysPerYear; d++) r.StepDay(); Assert.Equal(16, st.Worn, 6); double leaks = r.Leaks(who); Assert.Equal((16 / 200.0 - 0.04) / 0.3, leaks, 6); Assert.Equal((11 + 8 * (1 - leaks)) / 22, r.Walled(who, bed.At), 6); Assert.Equal(1, r.RoofOver(who, bed.At));
        // Seeing to it takes planks, a tool and the day: off the building nothing, without planks nothing, and in a spell only what a builder sets in a quarter day.
        r.Drink(who, patch[4]); who.Spend(Ware.Plank, who.Has(Ware.Plank)); if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1); Assert.Contains("planks", r.WhyNotPatch(who, patch[4])); Assert.Equal(0, r.PatchUp(who, patch[4]));
        who.Take(Ware.Plank, 20); Assert.Contains("Stand on", r.WhyNotPatch(who, new Point(patch[4].X + 40, patch[4].Y))); Assert.Null(r.WhyNotPatch(who, patch[4])); double day = who.DayLeft(r.Day);
        int set = r.PatchUp(who, patch[4]); Assert.InRange(set, 1, 3); Assert.Equal(20 - set, who.Has(Ware.Plank)); Assert.Equal(16 - set, st.Worn, 6); Assert.True(who.DayLeft(r.Day) < day);
        // Over the days it is all made good, sixteen planks for sixteen spoiled, and the roof is tight again.
        for (int d = 0; d < 12 && st.Worn >= 1; d++) { while (r.PatchUp(who, patch[4]) > 0) { } r.StepDay(); }
        Assert.True(st.Worn < 1.5); Assert.InRange(who.Has(Ware.Plank), 3, 4); Assert.Equal(0, r.Leaks(who), 6); Assert.Equal(shut, r.Walled(who, bed.At), 6); Assert.Contains("Nothing of it wants", r.WhyNotPatch(who, patch[4]) ?? "");
        // Half of it taken down takes half the rot along; what is put up new is sound. Saved and read again, it is as it was.
        for (int d = 0; d < 60; d++) r.StepDay(); double worn = st.Worn; r.SetBuilt(who, patch, walls, null, patch, 100); Assert.Equal(worn / 2, st.Worn, 9); r.SetBuilt(who, patch, walls, null, patch, 300); Assert.Equal(worn / 2, st.Worn, 9);
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var bst = back.Land.Realm.SteadOf(back.You)!; Assert.Equal(300, bst.Timber); Assert.Equal(st.Worn, bst.Worn, 9);
    }

    [Fact]
    public void TheTimberInAHouseIsReadOffItsPieces()
    {
        var lot = new Lot { X = 0, Z = 0 }; lot.Pieces.Add(new Laid("wall_timber", 1, 0, 0, 0)); lot.Pieces.Add(new Laid("wall_timber_door", 3, 0, 0, 0)); lot.Pieces.Add(new Laid("roof_slate_slope", 1, 3, 1, 0)); lot.Pieces.Add(new Laid("wall_stone", 1, 0, 2, 0));
        Assert.Equal(4 + 5 + 1 + (Lots.PartOf("wall_stone")?.Planks ?? 0), Realm.TimberIn(new[] { lot }));
    }

    [Fact]
    public void SomebodyFromTheVillageSetsThePlanksForTheirDaysAsking()
    {
        var (r, who, patch) = AtHome(2, 3); var walls = Hut(patch); r.SetBuilt(who, patch, walls, null, patch, 200); var st = r.SteadOf(who)!; for (int d = 0; d < 2 * World.DaysPerYear; d++) r.StepDay(); Assert.Equal(16, st.Worn, 6);
        // Nobody comes where there are no planks to set, nor to somebody who does not stand on their building.
        r.Drink(who, patch[4]); who.Spend(Ware.Plank, who.Has(Ware.Plank)); Assert.Equal(0, r.PlanksBy(who, patch[4])); Assert.Null(r.PatchOffer(who, patch[4])); Assert.Equal(0, r.HavePatched(who, patch[4]));
        // Six planks in the pack and ten in a chest two steps off: both are at hand.
        if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1); who.Take(Ware.Plank, Realm.PlanksForAChest + 16); var chest = r.MakeChest(who, patch[3]); Assert.NotNull(chest); Assert.Equal(10, r.PutIn(who, patch[3], Ware.Plank, 10)); Assert.Equal(6, who.Has(Ware.Plank)); Assert.Equal(16, r.PlanksBy(who, patch[4]));
        Assert.Null(r.PatchOffer(who, new Point(patch[4].X + 40, patch[4].Y)));
        var offer = r.PatchOffer(who, patch[4]); Assert.NotNull(offer); var (id, planks, price) = offer!.Value; Assert.InRange(planks, 4, 16); Assert.True(price >= 1); var p = r.Souls[id]; var f = r.Families[p.Family]; long mine = who.Coins, theirs = f.Coins, all = r.CountCoins(); double day = who.DayLeft(r.Day);
        // They put their own work down and come: paid what they ask, the planks out of the pack first and then the chest, none of the keeper's own day spent, and no coin made or lost.
        Assert.Equal(planks, r.HavePatched(who, patch[4])); Assert.Equal(mine - price, who.Coins); Assert.Equal(theirs + price, f.Coins); Assert.Equal(all, r.CountCoins()); Assert.Equal(16 - planks, st.Worn, 6); Assert.Equal(day, who.DayLeft(r.Day));
        Assert.Equal(Math.Max(0, 6 - planks), who.Has(Ware.Plank)); Assert.Equal(16 - planks, r.PlanksBy(who, patch[4])); Assert.Equal(patch[4], p.At);
        // The same hands do not come twice in a day.
        Assert.NotEqual(id, r.PatchOffer(who, patch[4])?.Who ?? -1);
    }
    [Fact]
    public void ATentOfOnesOwnIsPitchedSleptInAndStruck()
    {
        var (r, who, patch) = AtHome(1, 1); r.Hurt(who, 60); int hurt = who.Health; double hour = r.Day * 24 + 9;
        // Free ground some way off, and at first nothing to pitch a tent with.
        Point? free = null; for (int i = 0; i < 900 && free == null; i++) { var p = new Point(patch[4].X + 30 + i % 30 * 3, patch[4].Y + 30 + i / 30 * 3); if (r.WhyNotBuild(who, p) == null) free = p; }
        var at = free!.Value; Assert.Contains("A tent takes", r.WhyNoTent(who, at)); Assert.Null(r.PitchTent(who, at, 1));
        who.Take(Ware.Cloth, 3); who.Take(Ware.Log, 2); int cloth = who.Has(Ware.Cloth), logs = who.Has(Ware.Log);
        var tent = r.PitchTent(who, at, 1); Assert.NotNull(tent); Assert.Equal(cloth - Realm.ClothForATent, who.Has(Ware.Cloth)); Assert.Equal(logs - Realm.PolesForATent, who.Has(Ware.Log)); Assert.Single(r.OwnTents);
        // One tent each, and nobody builds where it stands.
        Assert.Contains("Strike that one first", r.WhyNoTent(who, new Point(at.X + 20, at.Y))); Assert.Contains("tent", r.WhyNotBuild(who, at));
        // Beside it they lie in it: fair sleep, four an hour and sixteen a day, between the bare ground and a bed.
        Assert.Contains("your tent", r.Rest(who, new Point(at.X + 1, at.Y), 0, hour)); Assert.True(who.LiesInATent); Assert.False(who.LiesAtHome); Assert.InRange(Map.Distance(at, who.LiesAt!.Value), 0.5, 1.2); Assert.Equal(1, who.LiesFacing);
        r.Resting(who, hour + 2); Assert.Equal(hurt + 8, who.Health); r.Resting(who, hour + 9); Assert.Equal(hurt + Realm.TentMendsADay, who.Health);
        string up = r.Rise(who, hour + 9); Assert.Contains("in a tent", up); Assert.Contains("Fair sleep", up); Assert.False(who.LiesInATent); Assert.Null(who.LiesAt);
        // Night finds them by it: the night gives a tent's rest, and not again what lying down gave that day.
        int was = who.Health; Night(r, who, new Point(at.X + 1, at.Y)); Assert.Equal(LivingWorld.Sim.Night.Tent, who.Slept); Assert.Contains("tent", who.NightWord); Assert.Equal(was, who.Health);
        who.Restore(50); Night(r, who, new Point(at.X + 1, at.Y)); Assert.Equal(50 + Realm.TentMendsADay, who.Health);
        // A kept land has the tent again.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var kept = Assert.Single(back.Land.Realm.OwnTents); Assert.Equal(at, kept.At); Assert.Same(back.You, kept.Keeper);
        // Struck from beside it, the cloth and the poles are in the pack again; from afar it stays up.
        Assert.False(r.StrikeTent(who, new Point(at.X + 30, at.Y))); Assert.True(r.StrikeTent(who, at)); Assert.Empty(r.OwnTents); Assert.Equal(cloth, who.Has(Ware.Cloth)); Assert.Equal(logs, who.Has(Ware.Log));
        var goal = r.Ambitions(who, at).First(a => a.Id == "tent"); Assert.True(goal.Whole, string.Join(", ", goal.Rungs.Where(x => !x.Done).Select(x => x.What)));
    }
}
