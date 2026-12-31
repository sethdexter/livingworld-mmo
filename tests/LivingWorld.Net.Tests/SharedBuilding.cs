using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedFights;
using static SharedLand;

public class SharedBuilding
{
    static bool Pieces(Visit v, int n) => v.Built.Values.Sum(b => b.Lot.Pieces.Count) == n;
    /// <summary>Two players in open country with planks and blocks in their packs, and a corner of the grid between them that may be built on.</summary>
    static (Host Host, Visit A, Visit B, Visit[] Both, Settler Ann, Settler Bob, int X, int Z) Site()
    {
        var (host, a, b, both, ann, bob) = Pair(); int x = 0, z = 0; var c = a.At;
        // Leave to build has a test of its own: here no village asks for it.
        foreach (var s in host.Realm.Places) typeof(Settlement).GetProperty("BuildAsk")!.SetValue(s, 0);
        for (int i = 0; ; i++) { x = (int)Math.Round((c.X + i % 40 * 6) / 2) * 2; z = (int)Math.Round((-c.Y + i / 40 * 6) / 2) * 2; bool free = true; for (int dx = -5; dx <= 5 && free; dx++) for (int dz = -5; dz <= 5 && free; dz++) free = host.Realm.WhyNotBuild(ann, new(x + dx, -(z + dz))) == null; if (free) break; Assert.True(i < 1600); }
        Place(host, a, new(x + 1, -(z + 5))); Place(host, b, new(x + 3, -(z + 5))); ann.Take(Stuff.Plank, 30); bob.Take(Stuff.Plank, 30); Assert.True(Until(host, both, () => a.Stands.Planks == ann.Has(Stuff.Plank) && b.Stands.Planks > 0)); return (host, a, b, both, ann, bob, x, z);
    }

    static void Speak(Host host, Visit v, int id)
    {
        var guest = Guest(host, v);
        SharedDealings.SpeakAtPost((Dealings)guest.GetType().GetField("Deals")!.GetValue(guest)!, host.Realm.Souls[id]);
    }
    static void Keeper(Host host, Visit[] both, Visit v, string page)
    {
        string? Button() => v.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Id.StartsWith(page + ":")).Id;
        Assert.True(Until(host, both, () => Button() != null));
        Assert.Null(v.Page!.Box);
        v.Do(Button()!);
    }
    static bool Offers(Visit v, string id) => v.Page?.Box?.Pledges.Any(p => p.Id.StartsWith(id) && !p.Put) == true;
    /// <summary>Picks the one thing of that kind in the box that is open, and shakes hands on it.</summary>
    static void Agree(Host host, Visit[] both, Visit v, string id)
    {
        v.Do("want:" + v.Page!.Box!.Pledges.First(p => p.Id.StartsWith(id)).Id); if (!v.Page.Box.Named) v.Do("even"); Assert.True(Until(host, both, () => v.Page?.Box?.Can == true, 3), v.Page?.Box?.Says); v.Do($"shake:{v.Page!.Box!.Stamp}");
    }

    [Fact]
    public void WhatOneBuildsStandsForEverybodyAndIsPaidFor()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; int had = ann.Has(Stuff.Plank); var told = new List<string>(); b.Told += told.Add;
        a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0); a.PutUp(a.Who, "wall_timber", x + 1, z, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 2) && Pieces(b, 2)));
        Assert.Equal(had - 7, ann.Has(Stuff.Plank)); Assert.True(a.Built.Values.Single().May); Assert.False(b.Built.Values.Single().May); Assert.Equal(ann, host.Realm.BuiltBy(new(x + 1, -(z + 1))));
        a.PutUp(a.Who, "wall_timber", x + 1, z, 0, 0); Until(host, both, () => false, 0.5); Assert.Equal(had - 7, ann.Has(Stuff.Plank));       // something stands there
        a.PutUp(a.Who, "floor_plank", x + 41, z + 1, 0, 0); a.PutUp(a.Who, "wall_stone", x + 1, z + 2, 0, 0); Until(host, both, () => false, 0.5); Assert.True(Pieces(a, 2));        // out of reach; no blocks
        // A stranger cannot build against it or pull it down, not even by saying that the yard is theirs.
        foreach (int yard in new[] { a.Who, b.Who }) { b.PutUp(yard, "floor_plank", x + 3, z + 1, 0, 0); b.TakeDown(yard, x + 1, z, 0); } b.TakeBack(); Assert.True(Until(host, both, () => told.Any(t => t.Contains("Somebody else has built there")))); Assert.True(Pieces(b, 2));
        string? why = null; b.Site += (_, _, w, _) => why = w; b.AskSite(b.Who, x + 3, z + 1); Assert.True(Until(host, both, () => why != null)); Assert.Equal("Somebody else has built there.", why);
        a.TakeDown(a.Who, x + 1, z, 0); Assert.True(Until(host, both, () => Pieces(a, 1) && Pieces(b, 1))); Assert.Equal(had - 3, ann.Has(Stuff.Plank)); a.TakeBack(); Assert.True(Until(host, both, () => a.Marks.Length == 0)); /* the outline of the stone wall goes first */ a.TakeBack(); Assert.True(Until(host, both, () => a.Built.Count == 0 && b.Built.Count == 0)); Assert.Equal(had, ann.Has(Stuff.Plank)); Assert.Null(host.Realm.BuiltBy(new(x + 1, -(z + 1))));
    }

    /// <summary>A hut is marked out from a plan and goes up piece by piece while they stand at it, stops when they walk off or the planks run out, and goes on from there; logs are split for the rest.</summary>
    [Fact]
    public void AHutIsRaisedFromAPlan()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var told = new List<string>(); a.Told += told.Add; ann.Spend(Stuff.Plank, ann.Has(Stuff.Plank)); ann.Take(Stuff.Plank, 11); ann.Spend(Ware.Log, ann.Has(Ware.Log)); int all = HousePlan.Hut.Pieces.Count, takes = HousePlan.Hut.Planks; bool Says(string what) => told.Any(t => t.Contains(what)); int n = 0;
        a.Do("raise"); a.MarkOut(a.Who, HousePlan.Hut, x + 61, z + 1, 0); Assert.True(Until(host, both, () => Says("Too far away"), 3)); Assert.Equal(0, a.Stands.Chalk.Plan);
        a.MarkOut(a.Who, HousePlan.Hut, x + 1, z + 1, 0); Assert.True(Until(host, both, () => a.Stands.Chalk.House == HousePlan.Hut, 3)); Assert.Equal((x + 1f, z + 1f), (a.Stands.Chalk.X, a.Stands.Chalk.Z)); Assert.Equal(11, ann.Has(Stuff.Plank)); Assert.True(Pieces(b, 0));
        Place(host, b, new(x + 9, -(z + 3))); Place(host, a, new(x + 1, -(z + 3.5))); a.Do("use"); Assert.True(Until(host, both, () => a.Stands.Doing == Busy.Raise && b.About.Values.Any(s => s.Does == Does.Hammer), 3)); Assert.True(Until(host, both, () => Pieces(a, 1) && Pieces(b, 1), 4)); Assert.Contains($"1 of {all} pieces up", a.Stands.Prompt);
        Place(host, a, new(x + 1, -(z + 4.5))); Until(host, both, () => false, 2.5); Assert.Equal(Busy.None, a.Stands.Doing); Assert.True(Pieces(a, 1)); Place(host, a, new(x + 1, -(z + 3.5)));       // walked off
        a.Do("raise"); Assert.True(Until(host, both, () => Says("still to go for the whole house") || Says("You carry nothing it wants"), 12)); n = a.Built.Values.Sum(l => l.Lot.Pieces.Count); Assert.InRange(n, 2, all - 1); Assert.Equal(0, ann.Has(Stuff.Plank)); Assert.Equal(11 - HousePlan.Hut.Pieces.Take(n).Sum(k => Lots.PartOf(k.Piece)!.Planks), a.Marks.Sum(m => m.Planks)); Assert.Equal(HousePlan.Hut, a.Stands.Chalk.House);
        int had = ann.Has(Stuff.Plank); ann.Take(Ware.Log, 2); a.Do("split"); Assert.True(Until(host, both, () => b.About.Values.Any(s => s.Does == Does.Chop), 3)); Assert.True(Until(host, both, () => Says("2 planks split"), 6)); Assert.Equal((had + 2, 0), (ann.Has(Stuff.Plank), ann.Has(Ware.Log)));
        ann.Take(Stuff.Plank, takes); Turn(host, a, new(x + 1, -(z + 1))); a.Do("raise"); Assert.True(Until(host, both, () => Says("of your own stands"), 14)); Assert.True(Until(host, both, () => Pieces(b, all) && a.Stands.Chalk.Plan == 0, 3)); Assert.Equal(11 + 2 + takes - takes, ann.Has(Stuff.Plank)); Assert.StartsWith("F  open the door", a.Stands.Prompt);
    }

    [Fact]
    public void AFriendBuildsOnItOnceTheyAreLet()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; int his = bob.Has(Stuff.Plank), hers = ann.Has(Stuff.Plank);
        a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => Pieces(b, 1)));
        a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == "help:" + b.Me)) == true)); a.Do("help:" + b.Me); Assert.True(Until(host, both, () => b.Built.Values.Single().May));
        b.PutUp(a.Who, "floor_plank", x + 3, z + 1, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 2) && Pieces(b, 2))); Assert.Single(a.Built); Assert.Equal(his - 3, bob.Has(Stuff.Plank)); Assert.Equal(hers - 3, ann.Has(Stuff.Plank));
        b.TakeDown(a.Who, x + 1, z + 1, 0); Until(host, both, () => false, 0.5); Assert.True(Pieces(b, 2)); b.TakeDown(a.Who, x + 3, z + 1, 0); Assert.True(Until(host, both, () => Pieces(a, 1))); Assert.Equal(his, bob.Has(Stuff.Plank));       // their own only
        a.Do("nohelp:" + b.Me); Assert.True(Until(host, both, () => !b.Built.Values.Single().May)); b.PutUp(a.Who, "floor_plank", x + 3, z + 1, 0, 0); Until(host, both, () => false, 0.5); Assert.True(Pieces(a, 1));
    }

    [Fact]
    public void ABuiltWallStopsFeetAndBlowsAndADoorDoesUntilItIsOpened()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var backs = 0; a.Put += _ => backs++;
        for (int i = -1; i <= 1; i++) a.PutUp(a.Who, "wall_timber", x + 1 + 2 * i, z, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 3))); Assert.Equal(3, host.Realm.SteadOf(ann)!.Shut.Count);
        Place(host, a, new(x + 1, -z + 0.8)); Place(host, b, new(x + 1, -z - 0.8)); Until(host, both, () => false, 0.4); a.Strike((float)-Math.PI / 2); Until(host, both, () => false, 1.2); Assert.Equal(100, bob.Health);
        backs = 0; a.Stand(new(x + 1, -z - 0.6), 0, 0, Gait.Walk); Assert.True(Until(host, both, () => backs > 0)); Assert.True(a.At.Y > -z);
        Place(host, b, new(x + 1, -z + 6)); a.TakeDown(a.Who, x + 1, z, 0); a.PutUp(a.Who, "wall_timber_door", x + 1, z, 0, 0); Assert.True(Until(host, both, () => a.Built.Values.Any(l => l.Lot.Pieces.Any(k => k.Piece == "wall_timber_door")))); Assert.Equal(2, host.Realm.SteadOf(ann)!.Shut.Count); Until(host, both, () => false, 0.3);
        // Shut, it is a wall. F opens it, for all to see and walk through, and F shuts it again.
        DoorIs Is(Visit v) { var l = v.Built.Values.First(l => l.Lot.Pieces.Any(k => k.Piece == "wall_timber_door")).Lot; return v.Door(l, l.Pieces.First(k => k.Piece == "wall_timber_door")); }
        backs = 0; a.Stand(new(x + 1, -z - 0.8), 0, 0, Gait.Walk); Assert.True(Until(host, both, () => backs > 0)); Turn(host, a, new(x + 1, -z)); Assert.True(Until(host, both, () => a.Stands.Prompt.StartsWith("F  open the door")), a.Stands.Prompt); int moved = b.DoorsMoved; a.Do("use"); Assert.True(Until(host, both, () => Is(a) == DoorIs.Open && Is(b) == DoorIs.Open && b.DoorsMoved > moved, 3));
        Assert.True(Until(host, both, () => a.Stands.Prompt.StartsWith("F  shut the door"))); a.Do("use"); Assert.True(Until(host, both, () => Is(b) == DoorIs.Opens, 3)); a.Do("use"); Assert.True(Until(host, both, () => Is(b) == DoorIs.Open, 3));
        backs = 0; a.Stand(new(x + 1, -z - 0.8), 0, 0, Gait.Walk); Until(host, both, () => false, 0.6); Assert.Equal(0, backs); Place(host, b, new(x + 1, -z + 0.8)); Until(host, both, () => false, 0.3); a.Strike((float)Math.PI / 2); Assert.True(Until(host, both, () => bob.Health < 100, 3));
        // Locked, it still opens to its keeper, who then walks through.
        var door = Assert.Single(host.Realm.SteadOf(ann)!.Doors); Place(host, b, new(x + 1, -z + 6)); Place(host, a, new(x + 1, -z - 0.8)); Turn(host, a, new(x + 1, -z)); a.Do("use"); Assert.True(Until(host, both, () => !door.Open, 3)); typeof(Door).GetProperty("Locked")!.SetValue(door, true); Assert.True(Until(host, both, () => a.Stands.Prompt.StartsWith("F  unlock and open the door")), a.Stands.Prompt); a.Do("use"); Assert.True(Until(host, both, () => Is(a) == DoorIs.Open, 3)); backs = 0; a.Stand(new(x + 1, -z - 0.4), 0, 0, Gait.Walk); Until(host, both, () => false, 0.3); a.Stand(new(x + 1, -z + 0.4), 0, 0, Gait.Walk); Until(host, both, () => false, 0.6); Assert.Equal(0, backs);
        // Nobody is walled in through their own body.
        Place(host, b, new(x + 1, -(z + 4))); Until(host, both, () => false, 0.3); a.PutUp(a.Who, "wall_timber", x + 1, z + 4, 0, 0); Until(host, both, () => false, 0.5); Assert.True(Pieces(a, 3));
    }

    [Fact]
    public void ABarrelHoldsFoodAndACrateHoldsTheRest()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; bool Can(Visit v, string id) => v.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id.StartsWith(id) && k.Can)) == true;
        a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0); a.PutUp(a.Who, "wall_timber", x + 1, z, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 2))); ann.Take(Ware.Hammer, 1); ann.Take(Ware.Bread, 5); Place(host, a, new(x + 1.5, -(z + 1.5)));
        int planks = ann.Has(Ware.Plank); a.Do("here"); Assert.True(Until(host, both, () => Can(a, "holdmake:1"))); a.Do("holdmake:1");
        Assert.True(Until(host, both, () => a.Things.Any(t => t.Own == Own.Barrel) && b.Things.Any(t => t.Own == Own.Barrel))); Assert.Equal("barrel", Thing.Kit[(int)Own.Barrel]); Assert.Equal(planks - 2, ann.Has(Ware.Plank));
        var barrel = Assert.Single(host.Realm.Chests); Assert.Equal(Vessel.Barrel, barrel.Kind);
        // Food goes in, planks and coins do not: a barrel does not shut.
        Assert.Equal(5, host.Realm.PutIn(barrel, ann, Ware.Bread, 5)); Assert.Equal(0, host.Realm.PutIn(barrel, ann, Ware.Plank, 1)); Assert.Equal(0, host.Realm.MoveCoins(barrel, ann, 10)); Assert.Null(host.Realm.LockOffer(ann, barrel.At));
        // A crate beside it, on the same square, takes the planks.
        Place(host, a, new(x + 0.5, -(z + 0.5))); Until(host, both, () => Can(a, "holdmake:2"), 1.5); if (!Can(a, "holdmake:2")) a.Do("here"); Assert.True(Until(host, both, () => Can(a, "holdmake:2")), host.Realm.WhyNoChest(ann, a.At, Vessel.Crate) + " | " + string.Join(" / ", a.Page?.Lines.Select(l => l.Text[..Math.Min(60, l.Text.Length)]) ?? Array.Empty<string>())); a.Do("holdmake:2"); Assert.True(Until(host, both, () => host.Realm.Chests.Count == 2)); var crate = host.Realm.Chests[1];
        Assert.Equal(Vessel.Crate, crate.Kind); Assert.Equal(1, host.Realm.PutIn(crate, ann, Ware.Plank, 1)); Assert.True(Until(host, both, () => b.Things.Any(t => t.Own == Own.Crate)));
    }

    [Fact]
    public void AChestIsItsKeepersUntilSomebodyGetsAtIt()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var told = new List<string>(); b.Told += told.Add; bool Can(Visit v, string id) => v.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id.StartsWith(id) && k.Can)) == true;
        a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0); a.PutUp(a.Who, "wall_timber", x + 1, z, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 2))); ann.Take(Ware.Hammer, 1); ann.Take(Ware.Bread, 5); Place(host, a, new(x + 1, -(z + 1)));
        int planks = ann.Has(Ware.Plank); a.Do("here"); Assert.True(Until(host, both, () => Can(a, "chestmake"))); a.Do("chestmake"); Assert.True(Until(host, both, () => a.Things.Any(t => t.Own == Own.Chest && host.Realm.Chests.Any(c => Math.Abs(c.At.X - t.X) < 0.1 && Math.Abs(c.At.Y - t.Y) < 0.1)) && b.Things.Any(t => t.Own == Own.Chest && host.Realm.Chests.Any(c => Math.Abs(c.At.X - t.X) < 0.1 && Math.Abs(c.At.Y - t.Y) < 0.1)))); Assert.Equal(planks - Realm.PlanksForAChest, ann.Has(Ware.Plank)); var chest = Assert.Single(host.Realm.Chests);
        a.Do("here"); Assert.True(Until(host, both, () => a.Page == null && a.Stands.Prompt.Contains("your chest"))); a.Do("use"); Assert.True(Until(host, both, () => a.Bag?.Open is { Whose: 0 } && a.Page!.Title == "Your chest"));
        long all = host.Realm.CountCoins(), hers = ann.Coins, his = bob.Coins; Assert.True(hers > 0); a.Do("bag:incoins:" + hers); a.Do($"bag:in:{(int)Ware.Bread}:5"); Assert.True(Until(host, both, () => chest.Coins == hers && chest.Has(Ware.Bread) == 5)); Assert.Equal(0, ann.Coins);
        // From the far side of the wall it is out of reach, however near. Round it, it is not.
        a.Do("close"); Place(host, a, new(x + 1, -(z + 12))); Place(host, b, new(x + 1, -z + 0.7)); Until(host, both, () => false, 0.8); Assert.DoesNotContain("chest", b.Stands.Prompt); b.Do("chestrob:" + chest.Id); Until(host, both, () => false, 0.4); Assert.Equal(hers, chest.Coins);
        Place(host, b, new(x + 1, -(z + 2.2)), chest.At); Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("not yours")));
        // A lock keeps out whoever has no tool. What is inside is not told.
        typeof(Chest).GetProperty("Locked")!.SetValue(chest, true); if (bob.Has(Ware.Crowbar) > 0) bob.Spend(Ware.Crowbar, bob.Has(Ware.Crowbar)); b.Do("use"); Assert.True(Until(host, both, () => b.Page?.Title == "A chest")); Assert.False(Can(b, "chestrob")); Assert.DoesNotContain(b.Page!.Lines, l => l.Text.Contains("bread") || l.Text.Contains("coins"));
        Assert.Null(b.Bag!.Open); b.Do("chestrob:" + chest.Id); b.Do("bag:outcoins:40"); Until(host, both, () => false, 0.5); Assert.Equal(hers, chest.Coins); Assert.True(chest.Locked);
        bob.Take(Ware.Crowbar, 1); Assert.True(Until(host, both, () => Can(b, "chestrob"))); b.Do("chestrob:" + chest.Id); Assert.True(Until(host, both, () => bob.Coins == his + hers && told.Any(t => t.Contains("The lock gives")))); Assert.Equal(5, bob.Has(Ware.Bread)); Assert.False(chest.Locked); Assert.Equal(all, host.Realm.CountCoins());
        foreach (var kind in new[] { CrimeKind.Theft, CrimeKind.BreakingIn }) Assert.Single(host.Realm.Wrongs, w => w.Kind == kind && w.By == bob && w.Harmed == ann);
        // Its keeper finds it empty, and may take it apart.
        Place(host, b, new(x + 1, -(z + 12))); Place(host, a, new(x + 1, -(z + 1))); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("your chest"))); a.Do("use"); Assert.True(Until(host, both, () => Can(a, "chestbreak"))); Assert.Contains(a.Page!.Lines, l => l.Text.Contains("been through your chest")); a.Do("chestbreak"); Assert.True(Until(host, both, () => !a.Things.Any(t => t.Own == Own.Chest && host.Realm.Chests.Any(c => Math.Abs(c.At.X - t.X) < 0.1 && Math.Abs(c.At.Y - t.Y) < 0.1)))); Assert.Empty(host.Realm.Chests);
        // The one in the build menu is the same chest, on their own floor and on no other, and no piece of the building.
        a.Do("close"); a.PutUp(a.Who, "chest_ironbound", x + 7, z + 1, 0, 0); Until(host, both, () => false, 0.5); Assert.Empty(host.Realm.Chests); ann.Take(Ware.Plank, 8); int before = ann.Has(Ware.Plank); a.PutUp(a.Who, "chest_ironbound", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => b.Things.Any(t => t.Own == Own.Chest && host.Realm.Chests.Any(c => Math.Abs(c.At.X - t.X) < 0.1 && Math.Abs(c.At.Y - t.Y) < 0.1)))); Assert.Equal(before - Realm.PlanksForAChest, ann.Has(Ware.Plank)); Assert.True(Pieces(b, 2));
        a.TakeDown(a.Who, x + 1, z + 1, 0, "chest_ironbound"); Assert.True(Until(host, both, () => !b.Things.Any(t => t.Own == Own.Chest && host.Realm.Chests.Any(c => Math.Abs(c.At.X - t.X) < 0.1 && Math.Abs(c.At.Y - t.Y) < 0.1)))); Assert.True(Pieces(b, 2));
    }

    /// <summary>A chest is a friend's to use only while its keeper shares it and lets them build there. The keeper hears what goes out of it.</summary>
    [Fact]
    public void AChestIsSharedWithThoseWhoBuildThereAndWithNobodyElse()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var r = host.Realm; bool Can(Visit v, string id) => v.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id.StartsWith(id) && k.Can)) == true;
        a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 1))); ann.Take(Ware.Hammer, 1); ann.Take(Ware.Bread, 5); Place(host, a, new(x + 1, -(z + 1))); a.PutUp(a.Who, "chest_ironbound", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => r.Chests.Count == 1)); var chest = r.Chests[0]; r.PutIn(ann, chest.At, Ware.Bread, 5); r.MoveCoins(ann, chest.At, 40); typeof(Chest).GetProperty("Locked")!.SetValue(chest, true); long all = r.CountCoins(), his = bob.Coins;
        // A lock opens to its key: the keeper has one, and has had a second cut for the friend.
        typeof(Chest).GetProperty("Key")!.SetValue(chest, 7); foreach (var holds in new[] { ann, bob }) typeof(Settler).GetMethod("TakeKey", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(holds, new object[] { 7 });
        // With nobody let in there is nobody to share it with. Shared, it is still shut to whoever may not build there.
        a.Do("use"); Assert.True(Until(host, both, () => a.Bag?.Open?.Coins == 40)); Assert.False(Can(a, "chestshare")); r.Share(ann, chest.At, true); Place(host, b, new(x + 1, -(z + 2.2)), chest.At); Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("not yours")));
        b.Do("bag:outcoins:40"); Until(host, both, () => false, 0.5); Assert.Equal(40, chest.Coins); r.Share(ann, chest.At, false);
        // Let in to build, but not to the chest, until its keeper says so.
        var yards = (Yards)typeof(Host).GetField("_yards", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; yards.Of(a.Who).Helpers.Add(b.Who); Assert.True(Until(host, both, () => Can(a, "chestshare:1"))); Assert.Contains("not yours", b.Stands.Prompt); a.Do("chestshare:1");
        Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("friend's chest"))); b.Do("use"); Assert.True(Until(host, both, () => b.Page?.Title == "A friend's chest" && b.Bag?.Open is { Whose: 1, Coins: 40 })); Assert.False(Can(b, "chestshare")); Assert.False(Can(b, "chestbreak")); Assert.False(Can(b, "chestrob"));
        b.Do("bag:outcoins:40"); b.Do($"bag:out:{(int)Ware.Bread}:5"); Assert.True(Until(host, both, () => bob.Coins == his + 40 && bob.Has(Ware.Bread) == 5)); Assert.True(Until(host, both, () => a.Page!.Lines.Any(l => l.Text.Contains("A friend took 40 ") && l.Text.Contains("5 bread")))); Assert.True(chest.Locked); Assert.Empty(r.Wrongs); Assert.Equal(all, r.CountCoins());
        // They put some back, and no more is to be had once it is the keeper's alone.
        b.Do($"bag:in:{(int)Ware.Bread}:5"); Assert.True(Until(host, both, () => chest.Has(Ware.Bread) == 5)); a.Do("chestshare:0"); Assert.True(Until(host, both, () => !chest.Shared)); Assert.True(Until(host, both, () => b.Page?.Title != "A friend's chest"));
        // With its key they can still open it. What they lift out of it now, one loaf, is stolen, and nothing of theirs goes in.
        if (b.Page == null) b.Do("use"); Assert.True(Until(host, both, () => b.Bag?.Open is { Whose: 2 } o && o.Goods[(int)Ware.Bread] == 5)); b.Do($"bag:out:{(int)Ware.Bread}:1"); Assert.True(Until(host, both, () => chest.Has(Ware.Bread) == 4 && bob.Has(Ware.Bread) == 1 && r.Wrongs.Any(w => w.Kind == CrimeKind.Theft && w.By == bob))); b.Do($"bag:in:{(int)Ware.Bread}:1"); Until(host, both, () => false, 0.5); Assert.Equal(4, chest.Has(Ware.Bread));
    }

    /// <summary>A chest in the way of a household that has taken the ground into use: its keeper reads whose and how long, near it and from afar, and afterwards who has it.</summary>
    [Fact]
    public void AKeeperIsWarnedOfAChestInSomebodysWay()
    {
        var (host, a, b, both, ann, _, x, z) = Site(); using var h = host; using var p = a; using var q = b; var r = host.Realm; bool Says(Visit v, string what) => v.Page?.Lines.Any(l => l.Text.Contains(what)) == true;
        a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 1))); ann.Take(Ware.Hammer, 1); Place(host, a, new(x + 1, -(z + 1))); a.PutUp(a.Who, "chest_ironbound", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => r.Chests.Count == 1)); var chest = r.Chests[0];
        a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Title.StartsWith("Your ") == true), $"page '{a.Page?.Title}', prompt '{a.Stands.Prompt}'"); Assert.False(Says(a, "in their way")); void Set(object on, string what, object to) => on.GetType().GetProperty(what)!.SetValue(on, to); var f = r.Families.First(k => !k.Gone);
        Set(chest, "InWaySince", r.Day - 10); Set(chest, "InWayOf", f.Id); string warns = $"The {r.NameOf(f)} family use the ground"; Assert.True(Until(host, both, () => Says(a, warns) && Says(a, $"In {r.DaysToClear(chest)} days"))); a.Do("close"); Place(host, a, new(x + 1, -(z + 12))); Until(host, both, () => false, 0.4); a.Do("here"); Assert.True(Until(host, both, () => Says(a, "You have a chest") && Says(a, warns)));
        b.Do("here"); Assert.True(Until(host, both, () => b.Page != null)); Assert.False(Says(b, "in their way")); Set(ann, "ChestLost", "Broken up by somebody."); Set(ann, "ChestLostOn", r.Day); Assert.True(Until(host, both, () => Says(a, "Broken up by somebody."))); Assert.False(Says(b, "Broken up"));
    }

    /// <summary>A bed from the page and a hearth from the build menu, seen by both. Night finds its keeper in it, and nobody else may take it apart.</summary>
    [Fact]
    public void ABedAndAHearthOfOnesOwnAreSleptBy()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var told = new List<string>(); a.Told += told.Add; bool Can(string id) => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == id && k.Can)) == true; bool Seen(Visit v, Own own) => v.Things.Any(t => t.Own == own);
        foreach (int dx in new[] { 1, 3 }) a.PutUp(a.Who, "floor_plank", x + dx, z + 1, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 2))); ann.Take(Ware.Hammer, 1); ann.Take(Ware.Cloth, 1); ann.Take(Stuff.Block, 8); Place(host, a, new(x + 1, -(z + 1))); Place(host, b, new(x + 3, -(z + 4)));
        a.PutUp(a.Who, "bed", x + 9, z + 1, 0, 0); a.Do("here"); Assert.True(Until(host, both, () => Can("bedmake"))); Assert.Empty(host.Realm.OwnBeds); a.Do("bedmake"); Assert.True(Until(host, both, () => Seen(a, Own.Bed) && Seen(b, Own.Bed) && Can("bedbreak"))); Assert.Equal(0, ann.Has(Ware.Cloth));
        a.PutUp(a.Who, "fireplace_stone", x + 3, z + 1, 0, 0); Assert.True(Until(host, both, () => Seen(b, Own.Hearth))); Assert.Equal(0, ann.Has(Stuff.Block)); Assert.True(Pieces(b, 2)); a.Do("here"); Assert.True(Until(host, both, () => a.Page == null && a.Stands.Prompt.Contains("your bed")));
        // Anybody's wood burns in it: Bob steps up to Ann's hearth and puts a log of his own in, and both see it burn.
        bob.Take(Ware.Log, 2 - bob.Has(Ware.Log)); Assert.DoesNotContain(a.Things, t => t.Own == Own.Hearth && t.Logs > 0); var hearth = host.Realm.Hearths.Single().At; Place(host, b, new(hearth.X, hearth.Y - 1.2), hearth); Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("cold hearth")), b.Stands.Prompt); b.Do("use");
        Assert.True(Until(host, both, () => b.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == "hearthfeed:1" && k.Can)) == true), b.Page?.Title); b.Do("hearthfeed:1");
        Assert.True(Until(host, both, () => a.Things.Any(t => t.Own == Own.Hearth && t.Logs == 1) && bob.Has(Ware.Log) == 1 && b.Stands.Prompt.Contains("fire on the hearth"))); b.Do("close"); Place(host, b, new(x + 3, -(z + 4)));
        b.TakeDown(a.Who, x + 1, z + 1, 0, "bed"); b.TakeDown(b.Who, x + 1, z + 1, 0, "bed"); Until(host, both, () => false, 0.6); Assert.Single(host.Realm.OwnBeds);
        var pace = (HostOptions)typeof(Host).GetField("_o", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; pace.SecondsPerHour = 0.4; Assert.True(Until(host, both, () => ann.Slept is Night.Home or Night.Cold, 30)); string word = ann.NightWord; Assert.NotEqual("", word); Assert.True(Until(host, both, () => told.Any(t => t.Contains(word)), 5), $"not told '{word}': {string.Join(" / ", told)}"); pace.SecondsPerHour = 600; Assert.True(bob.Slept is not (Night.Home or Night.Cold));
        a.TakeDown(a.Who, x + 3, z + 1, 0, "fireplace_stone"); a.TakeDown(a.Who, x + 1, z + 1, 0, "bed"); Assert.True(Until(host, both, () => !Seen(b, Own.Bed) && !Seen(b, Own.Hearth))); Assert.Equal(1, ann.Has(Ware.Cloth)); Assert.Equal(8, ann.Has(Stuff.Block)); Assert.True(Pieces(b, 2));
    }

    /// <summary>A bed is lent to those let in to build and to nobody else. A friend sleeps in it for nothing, and its keeper elsewhere that night.</summary>
    [Fact]
    public void ABedIsLentToAFriendForTheNight()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var r = host.Realm; bool Can(Visit v, string id) => v.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == id && k.Can)) == true; bool Says(Visit v, string what) => v.Page?.Lines.Any(l => l.Text.Contains(what)) == true;
        foreach (int dx in new[] { 1, 3 }) a.PutUp(a.Who, "floor_plank", x + dx, z + 1, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 2))); ann.Take(Ware.Hammer, 1); ann.Take(Ware.Cloth, 1); Place(host, a, new(x + 1, -(z + 1))); a.PutUp(a.Who, "bed", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => r.OwnBeds.Count == 1)); var bed = r.OwnBeds[0]; long all = r.CountCoins(), his = bob.Coins;
        // Lent, but not to somebody who has not been let in.
        a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Title == "Your bed")); Assert.False(Can(a, "bedshare:1")); r.Lend(ann, bed.At, true); Place(host, b, new(x + 1, -(z + 2.2)), bed.At); Until(host, both, () => false, 0.6); Assert.DoesNotContain("friend's bed", b.Stands.Prompt); b.Do("bunk"); Until(host, both, () => false, 0.4); Assert.Null(bed.Guest); r.Lend(ann, bed.At, false);
        var yards = (Yards)typeof(Host).GetField("_yards", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; yards.Of(a.Who).Helpers.Add(b.Who); Assert.True(Until(host, both, () => Can(a, "bedshare:1"))); Assert.DoesNotContain("friend's bed", b.Stands.Prompt); a.Do("bedshare:1");
        Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("friend's bed"))); b.Do("use"); Assert.True(Until(host, both, () => Can(b, "bunk"))); Assert.False(Can(b, "bedbreak")); b.Do("bunk"); Assert.True(Until(host, both, () => bed.Guest == bob && Says(b, "It is yours for tonight") && Says(a, "A friend has it tonight"))); Assert.False(Can(b, "bunk")); Assert.Null(r.SleepsAt(ann));
        var told = new List<string>(); b.Told += told.Add; var pace = (HostOptions)typeof(Host).GetField("_o", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; pace.SecondsPerHour = 0.4; Assert.True(Until(host, both, () => told.Any(t => t.Contains("You slept in a friend's bed")), 30), string.Join(" / ", told)); pace.SecondsPerHour = 600;
        Assert.True(ann.Slept is not (Night.Home or Night.Cold)); Assert.Null(bed.Guest); Assert.Equal(bed, r.SleepsAt(ann)); Assert.Equal(his, bob.Coins); a.Do("use"); Assert.True(Until(host, both, () => Can(b, "bunk") || Can(a, "bedshare:0")));
    }

    /// <summary>The keeper's side of a bed let to travellers: its price, the box, and somebody hired. Another player finds none of these buttons there, but may pay for a night and sleep in it.</summary>
    [Fact]
    public void ABedIsLetFromItsPageByItsKeeperOnly()
    {
        var (host, a, b, both, ann, bob, _, _) = Site(); using var h = host; using var p = a; using var q = b; var r = host.Realm; Knob? On(Visit v, string id) => v.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Id == id).Cast<Knob?>().FirstOrDefault(); bool Can(string id) => On(a, id) is { Can: true };
        Point? spot = null; foreach (var s in r.Places.Where(s => s.Living && s.Market.Seat == s.Id)) for (int i = 0; i < 4000 && spot == null; i++) { var c = new Point(Math.Round((s.Centre.X + (9 + i * 0.02) * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Round((s.Centre.Y + (9 + i * 0.02) * Math.Sin(i * 2.4)) / 2) * 2 + 1); if (r.WhyNotBuild(ann, c) == null && r.PlaceAt(c) == s) spot = c; } Assert.True(spot != null, "no ground by a market"); var at = spot!.Value;
        Place(host, a, at); a.PutUp(a.Who, "floor_plank", (float)at.X, (float)-at.Y, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 1))); ann.Take(Ware.Hammer, 1); ann.Take(Ware.Cloth, 1); a.PutUp(a.Who, "bed", (float)at.X, (float)-at.Y, 0, 0); Assert.True(Until(host, both, () => r.OwnBeds.Count == 1));
        long all = r.CountCoins(); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("your bed"))); a.Do("use"); Assert.True(Until(host, both, () => Can("bedlet:1") && a.Page!.Title == "Your bed")); a.Do("bedlet:1"); Assert.True(Until(host, both, () => Can("bedprice:1") && Can("bedbox:1"))); Assert.Contains(a.Page!.Lines, l => l.Text.Contains("no lodging to a traveller")); var inn = Assert.Single(r.Hostels); int asks = inn.Asks; a.Do("bedprice:1"); Assert.True(Until(host, both, () => inn.Asks > asks)); a.Do("bedbox:1"); Assert.True(Until(host, both, () => inn.Till == 100));
        Place(host, b, new(at.X + 0.6, at.Y)); b.Do("here"); Assert.True(Until(host, both, () => b.Page != null)); Assert.Null(On(b, "bedbox:-1")); b.Do("bedbox:-1"); b.Do("bedlet:0"); Until(host, both, () => false, 0.5); Assert.Equal(100, inn.Till); Assert.Equal(1, r.BedsLet(inn));
        var hire = r.Said(ann, inn.Place, Talk.Hands, at).First(t => t.Id.StartsWith("host.")); Speak(host, a, hire.Worker); Assert.True(Until(host, both, () => Offers(a, hire.Id))); a.Do($"want:{hire.Id}"); Assert.True(Until(host, both, () => a.Page?.Box?.Can == true), a.Page?.Box?.Says); a.Do($"shake:{a.Page!.Box!.Stamp}"); Assert.True(Until(host, both, () => inn.Host >= 0)); a.Do("close"); a.Do("use"); Assert.True(Until(host, both, () => inn.Host >= 0 && Can("bedhost:0")), "nobody to hire"); a.Do("bedhost:0"); Assert.True(Until(host, both, () => inn.Host < 0)); Assert.True(Until(host, both, () => Can("bedbox:-1"))); a.Do("bedbox:-1"); Assert.True(Until(host, both, () => inn.Till == 0)); a.Do("bedlet:0"); Assert.True(Until(host, both, () => r.BedsLet(inn) == 0)); Assert.Equal(all, r.CountCoins());
        // Let again, another player pays for the night, once, and has the coins back if the keeper changes their mind.
        a.Do("bedlet:1"); Assert.True(Until(host, both, () => r.BedsLet(inn) == 1)); b.Do("close"); Place(host, b, new(at.X + 0.6, at.Y)); Assert.True(Until(host, both, () => b.Page == null && b.Stands.Prompt.Contains("to let"))); b.Do("use"); Keeper(host, both, b, "lodge"); string night = $"guestbed.{inn.Asks}"; Assert.True(Until(host, both, () => Offers(b, night)), b.Page?.Lines[0].Text);
        long his = bob.Coins; int price = inn.Asks; b.Do("want:" + night); Assert.True(Until(host, both, () => b.Page?.Box?.Can == true)); string hand = $"shake:{b.Page!.Box!.Stamp}"; b.Do(hand); b.Do(hand); Assert.True(Until(host, both, () => bob.Coins == his - price)); Assert.True(Until(host, both, () => !Offers(b, night))); Assert.Equal(his - price, bob.Coins); a.Do("bedlet:0"); Assert.True(Until(host, both, () => bob.Coins == his)); Assert.Equal(0, r.BedsLet(inn));
        // A price that has changed since is not paid. Paid for, night finds them in it.
        a.Do("bedlet:1"); Assert.True(Until(host, both, () => r.BedsLet(inn) == 1)); Until(host, both, () => false, 1.2); if (b.Page == null) { b.Do("use"); Keeper(host, both, b, "lodge"); } Assert.True(Until(host, both, () => Offers(b, night))); b.Do("want:" + night); Assert.True(Until(host, both, () => b.Page?.Box?.Can == true)); hand = $"shake:{b.Page!.Box!.Stamp}"; a.Do("bedprice:1"); Assert.True(Until(host, both, () => inn.Asks > price)); b.Do(hand); Until(host, both, () => false, 0.6); Assert.Equal(his, bob.Coins); Assert.True(Until(host, both, () => Offers(b, $"guestbed.{inn.Asks}"))); Agree(host, both, b, "guestbed."); Assert.True(Until(host, both, () => bob.Coins == his - inn.Asks)); var told = new List<string>(); b.Told += told.Add;
        var pace = (HostOptions)typeof(Host).GetField("_o", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; pace.SecondsPerHour = 0.4; Assert.True(Until(host, both, () => told.Any(t => t.Contains("You slept in the bed you paid for")), 30), string.Join(" / ", told)); pace.SecondsPerHour = 600; Assert.True(inn.Guests >= 1); Assert.Equal(inn.Id, bob.SleptUnder);
    }

    /// <summary>A bar put up from the build menu, finished over some days, and cheer served over it out of the ale in a chest beside it.</summary>
    [Fact]
    public void ASeatInAPassengerWagonIsAskedForPaidAndSatIn()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 10, Seed = 3, Island = true, Wolves = true, Travel = true }); using var a = new Visit("127.0.0.1", host.Port); var all = new[] { a }; Assert.True(Until(host, all, () => a.Now != null && a.Stands.Purse != "", 60));
        var r = host.Realm; var ann = r.Settlers[0]; Coach? wagon = null;
        lock (Lock(host)) for (int d = 0; d < 6 * World.DaysPerYear && wagon == null; d++) { wagon = r.CoachList.FirstOrDefault(c => !c.OnTheRoad && c.At == c.Home && r.CoachAt(c.Stand, 0.1) == c && r.CoachGoes(c).Any()); if (wagon == null) r.StepDay(); }
        Assert.True(wagon != null, "nobody has a wagon on the road"); var goes = r.CoachGoes(wagon!).First(); long whole = Math.Max(goes.Whole, goes.Seat); r.Bring(ann, whole + 50); long had = ann.Coins;
        Place(host, a, new(wagon!.Stand.X + 2, wagon.Stand.Y), wagon.Stand); Assert.True(Until(host, all, () => a.Stands.Prompt.Contains("wagon")), a.Stands.Prompt);
        Assert.True(Until(host, all, () => a.Things.Any(t => t.Own == Own.Wagon && Map.Distance(new(t.X, t.Y), wagon.Stand) < 0.5)), "the standing wagon is not told to the player");
        a.Do("use"); Assert.True(Until(host, all, () => a.Page?.Title.Contains("wagon") == true && a.Page.Lines.Any(l => l.Knobs.Any(k => k.Id == $"wagon:{goes.To}" && k.Can))), a.Page?.Title);
        a.Do($"wagon:{goes.To}"); Assert.True(Until(host, all, () => ann.Coins == had - whole && a.Page!.Lines.Any(l => l.Knobs.Any(k => k.Id == "board"))), $"{ann.Coins} of {had}, less {whole}");
        a.Do("board"); Assert.True(Until(host, all, () => a.Stands.Doing == Busy.Ride)); Assert.True(r.SeatOf(ann)!.Aboard);
        // Another with a seat has a bench of their own, and each sees the other on it.
        var ben = r.Settle(goes.Seat); lock (Lock(host)) Assert.Null(r.TakeSeat(ben, wagon, goes.To, false)); Assert.NotEqual(r.BenchOf(r.SeatOf(ann)!), r.BenchOf(r.SeatOf(ben)!)); Assert.Equal(r.BenchOf(r.SeatOf(ann)!), a.Stands.Bench);
        a.Do("alight"); Assert.True(Until(host, all, () => a.Stands.Doing == Busy.None)); Assert.True(Until(host, all, () => Map.Distance(ann_(), wagon.Stand) > 1.5));
        Point ann_() => (Point)SharedFights.Guest(host, a).GetType().GetField("At")!.GetValue(SharedFights.Guest(host, a))!;
    }
    /// <summary>The owner of a wagon takes people and goods up, drives them to another market and lets go. Another player sees them on the box, with the wagon and whoever rides.</summary>
    [Fact]
    public void AnOwnerDrivesTheirOwnWagonAndIsSeenOnTheBox()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 6, Seed = 3, Island = true, Travel = true, Company = true }); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => a.Now != null && b.Now != null && a.Stands.Purse != "", 60)); var r = host.Realm; var ann = r.Settlers[a.Who]; var c = r.CoachesOf(ann).Single(); long till = c.Till;
        Place(host, a, new(c.Stand.X + 1, c.Stand.Y + 1), c.Stand); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("your wagon"), 10), a.Stands.Prompt);
        a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Title == "Your wagon")); var o = r.Offers(c).OrderByDescending(x => x.Riders.Count).First(); Assert.True(o.Riders.Count > 0);
        // Those who wait are here for the test's sake; in the land they are called and walk over.
        string go = $"wg.go:{o.To}"; Assert.Contains(a.Page!.Lines, l => l.Knobs.Any(k => k.Id == go && k.Can)); a.Do(go); Assert.True(Until(host, both, () => a.Stands.Doing == Busy.Drive)); Assert.Same(ann, c.Held); Assert.Equal(o.To, c.Bound); Assert.Equal(6, a.Stands.Bench);
        Assert.True(Until(host, both, () => b.About.Values.Any(p => p.Figure == Figure.Coach && p.Does == Does.Seated) && b.About.Values.Any(p => p.Does == Does.Seated && Folk.BenchTold(p.Up) == 6)), "the other player does not see them drive"); Assert.DoesNotContain(a.About.Values, p => p.Figure == Figure.Coach && Map.Distance(new(p.X, p.Y), c.Stand) < 1);
        // It goes where they go, and comes to an end by the other market.
        var was = c.Stand; Place(host, a, new(was.X + 3, was.Y), new(was.X + 9, was.Y)); Assert.True(Until(host, both, () => Map.Distance(c.Stand, was) > 2)); var there = r.Places[o.To].Centre; Place(host, a, there, new(there.X + 9, there.Y)); Assert.True(Until(host, both, () => c.At == o.To && c.Bound == null)); Assert.True(c.Till >= till);
        a.Do("alight"); Assert.True(Until(host, both, () => a.Stands.Doing == Busy.None && c.Held == null)); Assert.True(Until(host, both, () => a.Things.Any(t => t.Own == Own.Wagon && Map.Distance(new(t.X, t.Y), c.Stand) < 0.5)), "it does not stand where they left it");
    }
    [Fact]
    public void ABenchIsToldInTheHeightOfWhoeverSitsOnIt()
    {
        for (int i = 0; i < 7; i++) Assert.Equal(i, Folk.BenchTold((short)(Dealings.BenchAt(default, 0, i).Up * 100) / 100f)); Assert.Equal(-1, Folk.BenchTold(0)); Assert.Equal(-1, Folk.BenchTold(0.25f)); Assert.Equal(-1, Folk.BenchTold(3));
    }

    [Fact]
    public void CheerIsServedOverABarOfOnesOwn()
    {
        var (host, a, b, both, ann, bob, _, _) = Site(); using var h = host; using var p = a; using var q = b; var r = host.Realm; bool Can(string id) => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == id && k.Can)) == true; Point? spot = null;
        foreach (var s in r.Places.Where(s => s.Living && s.Market.Seat == s.Id)) for (int i = 0; i < 4000 && spot == null; i++) { var c = new Point(Math.Round((s.Centre.X + (9 + i * 0.02) * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Round((s.Centre.Y + (9 + i * 0.02) * Math.Sin(i * 2.4)) / 2) * 2 + 1); if (new[] { 0, 2 }.All(d => r.WhyNotBuild(ann, new(c.X + d, c.Y)) == null && r.PlaceAt(new(c.X + d, c.Y)) == s)) spot = c; } Assert.True(spot != null, "no ground by a market"); var at = spot!.Value;
        Place(host, a, at); foreach (int d in new[] { 0, 2 }) a.PutUp(a.Who, "floor_plank", (float)at.X + d, (float)-at.Y, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 2))); ann.Take(Ware.Hammer, 1); while (ann.Has(Ware.Plank) < Realm.PlanksForABar + Realm.PlanksForAChest) ann.Take(Ware.Plank, 1); ann.Take(Ware.Pot, Realm.PotsForABar); ann.Take(Ware.Bread, 12);
        a.PutUp(a.Who, "chest_ironbound", (float)at.X + 2, (float)-at.Y, 0, 0); a.PutUp(a.Who, "bar_counter", (float)at.X, (float)-at.Y, 0, 0); Assert.True(Until(host, both, () => a.Things.Any(t => t.Own == Own.Bar && t.Built < 1))); var bar = Assert.Single(r.Bars); Assert.False(bar.Ready); Assert.Equal(0, ann.Has(Ware.Pot));
        Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("your bar"))); a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Title == "Your bar")); Assert.False(Can("barserve:1"));
        // Days of work, each as the day allows.
        lock (Lock(host)) for (int d = 0; d < 8 && !bar.Ready; d++) { r.Drink(ann, at); r.StepDay(); r.WorkOnBar(ann, at); } Assert.True(bar.Ready); Assert.True(Until(host, both, () => Can("barserve:1") && b.Things.Any(t => t.Own == Own.Bar && t.Built >= 1)));
        a.Do("barserve:1"); Assert.True(Until(host, both, () => Can("cheerprice:1"))); var inn = Assert.Single(r.Hostels); int asks = inn.CheerAsks; a.Do("cheerprice:-1"); Assert.True(Until(host, both, () => inn.CheerAsks < asks || asks == 1)); Assert.Equal(0, r.CheerToServe(inn));
        ann.Take(Ware.Ale, 20); int ale = ann.Has(Ware.Ale); lock (Lock(host)) r.PutIn(ann, new(at.X + 2, at.Y), Ware.Ale, ale); Assert.True(Until(host, both, () => a.Page!.Lines.Any(l => l.Text.Contains($"{ale} ale laid by")))); lock (Lock(host)) for (int d = 0; d < 12 && inn.Served < 1; d++) { ann.Take(Ware.Bread, 2); r.Drink(ann, at); r.StepDay(); }
        Assert.True(inn.Served >= 1, "nobody came in twelve days"); Assert.True(Until(host, both, () => Can("bedbox:-1"))); long had = ann.Coins, box = inn.Till; a.Do("bedbox:-1"); Assert.True(Until(host, both, () => ann.Coins == had + box)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Another player sits down at it, for the price on the page and once a day. It goes into the box, less the village's dues.
        bob.Take(Ware.Bread, 4); r.Bring(bob, 200); ann.Take(Ware.Ale, 10); r.PutIn(ann, new(at.X + 2, at.Y), Ware.Ale, 10); Place(host, a, new(at.X, at.Y - 9)); Place(host, b, new(at.X, at.Y - 0.8), bar.At); Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("the bar, which is")), b.Stands.Prompt);
        b.Do("use"); Assert.True(Until(host, both, () => b.Page?.Title == "A bar")); Assert.False(Offers(b, "cheer."));
        Place(host, a, new(at.X, at.Y + 0.8)); Keeper(host, both, b, "evening"); Assert.True(Until(host, both, () => Offers(b, "cheer."))); long his = bob.Coins, till = inn.Till; b.Do("want:cheer." + (inn.CheerAsks + 1)); Until(host, both, () => false, 0.4); Assert.Equal(his, bob.Coins); Agree(host, both, b, "cheer.");
        Assert.True(Until(host, both, () => bob.Coins == his - inn.CheerAsks && !Offers(b, "cheer."))); Assert.InRange(inn.Till, till + 1, till + inn.CheerAsks); Assert.Equal(r.Day, bob.CheeredOn); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // And at a village inn, in the box with those who keep it.
        var inns = r.PlaceAt(at)!.Families.Select(i => r.Families[i]).First(f => !f.Gone && f.Home is { Complete: true } home && home.Household == f.Id && f.Members.Any(k => r.Souls[k] is { Sick: false, Spouse: >= 0 }) && Map.Distance(r.HomeOf(f), at) > 12); r.Souls[inns.Members.First(k => r.Souls[k] is { Sick: false, Spouse: >= 0 })].Calling = Job.Innkeeper; inns.Stock[(int)Ware.Ale] = 10;
        typeof(Settler).GetProperty("CheeredOn")!.SetValue(bob, -1); b.Do("close"); Place(host, b, inns.Home!.Pitch.Door); Until(host, both, () => false, 0.4); var guest = SharedFights.Guest(host, b); var deals = guest.GetType().GetField("Deals")!.GetValue(guest)!; deals.GetType().GetField("_page", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(deals, $"trade:{inns.Id}");
        Assert.True(Until(host, both, () => b.Page?.Box != null)); Assert.False(Offers(b, "evening"));
        Speak(host, b, inns.Members.First(i => r.Souls[i].Calling == Job.Innkeeper));
        Assert.True(Until(host, both, () => b.Page?.Box?.Pledges.Any(p => p.Id == "evening") == true)); his = bob.Coins; b.Do("want:evening"); b.Do("even"); Assert.True(Until(host, both, () => b.Page!.Box!.Can), b.Page!.Box!.Says); b.Do($"shake:{b.Page!.Box!.Stamp}"); Assert.True(Until(host, both, () => bob.Coins < his)); Assert.True(inns.Stock[(int)Ware.Ale] < 10);
        Place(host, b, new(at.X, at.Y - 9)); Place(host, a, at); a.TakeDown(a.Who, (float)at.X, (float)-at.Y, 0, "bar_counter"); Assert.True(Until(host, both, () => b.Things.All(t => t.Own != Own.Bar))); Assert.Equal(Realm.PotsForABar, ann.Has(Ware.Pot)); Assert.True(Pieces(b, 2));
    }

    /// <summary>A game that says it is high up is believed where a floor could bear it and stairs lead there, and nowhere else.</summary>
    [Fact]
    public void NobodyFloatsOverAWallOrOutOfReach()
    {
        var (host, a, b, both, ann, _, x, z) = Site(); using var h = host; using var p = a; using var q = b; int backs = 0; b.Put += _ => backs++; ann.Take(Stuff.Plank, 60); float Up() => (float)typeof(Host).GetNestedType("Guest", BindingFlags.NonPublic)!.GetField("Up")!.GetValue(SharedFights.Guest(host, b))!;
        void Goes(Point to, float up, double seconds = 0.5) { b.Stand(to, up, 0, Gait.Walk); Until(host, both, () => false, seconds); }
        // In the open nothing bears them, so a wall stops them as it stops anybody.
        for (int i = -1; i <= 1; i++) a.PutUp(a.Who, "wall_timber", x + 1 + 2 * i, z, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 3))); Place(host, b, new(x + 1, -(z - 0.8))); Until(host, both, () => false, 0.4); backs = 0;
        Goes(new(x + 1, -(z - 0.8)), 6); Assert.InRange(Up(), 0, 0.7f); Assert.Equal(0, backs); Goes(new(x + 1, -(z + 0.8)), 6); Assert.Equal(1, backs);
        // With a floor over there and stairs to it behind the wall, they still do not get up from this side of it.
        a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0); a.PutUp(a.Who, "ladder_plank", x + 1, z + 1, 0, 0); a.PutUp(a.Who, "floor_plank_hatch", x + 1, z + 1, 1, 0); Assert.True(Until(host, both, () => Pieces(a, 6)), string.Join(" ", a.Built.Values.SelectMany(l => l.Lot.Pieces).Select(k => k.Piece)));
        Goes(new(x + 1, -(z - 0.8)), 3.2f); Assert.InRange(Up(), 0, 0.7f); Goes(new(x + 1, -(z + 0.8)), 3.2f); Assert.Equal(2, backs);
        // From within they climb it, are up there, and come down again, and nobody puts them back.
        Place(host, b, new(x + 1, -(z + 1.2))); Until(host, both, () => false, 0.4); backs = 0; for (int i = 1; i <= 8; i++) Goes(new(x + 1, -(z + 1.2)), i * 0.4f, 0.15); Assert.Equal(3.2f, Up(), 1); Goes(new(x + 1.4, -(z + 1)), 3.2f); Assert.Equal(3.2f, Up(), 1); Goes(new(x + 1, -(z + 1.2)), 0); Assert.Equal(0, Up()); Assert.Equal(0, backs);
    }

    /// <summary>Four walls round somebody, and they can climb out into the open. With a way out on foot, or from outside, there is nothing to climb.</summary>
    [Fact]
    public void WhoeverIsWalledInClimbsOutAndNobodyClimbsIn()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var told = new List<string>(); b.Told += told.Add; bool Offered(Visit v) => v.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == "climbout")) == true;
        var inside = new Point(x + 1, -(z + 1)); Place(host, b, inside); Place(host, a, new(x + 1, -(z + 6))); Until(host, both, () => false, 0.3); var backs = 0; b.Put += _ => backs++;
        a.PutUp(a.Who, "wall_timber", x + 1, z, 0, 0); a.PutUp(a.Who, "wall_timber", x + 1, z + 2, 0, 0); a.PutUp(a.Who, "wall_timber", x, z + 1, 0, 2); Assert.True(Until(host, both, () => Pieces(b, 3)), string.Join(" / ", told));
        b.Do("mine"); Assert.True(Until(host, both, () => b.Page != null)); Until(host, both, () => false, 2.5); Assert.False(Offered(b)); b.Do("climbout"); Until(host, both, () => false, 0.5); Assert.Equal(0, backs); if (b.Page == null) b.Do("mine");
        // A door in the last wall is a way out. A wall in its place is not.
        a.PutUp(a.Who, "wall_timber_door", x + 2, z + 1, 0, 2); Assert.True(Until(host, both, () => Pieces(b, 4))); Until(host, both, () => false, 2.5); Assert.NotNull(b.Page); Assert.False(Offered(b)); a.TakeDown(a.Who, x + 2, z + 1, 0); Assert.True(Until(host, both, () => Pieces(b, 3)));
        a.PutUp(a.Who, "wall_timber", x + 2, z + 1, 0, 2); Assert.True(Until(host, both, () => Pieces(b, 4))); Assert.True(Until(host, both, () => Offered(b), 6)); a.Do("mine"); Assert.True(Until(host, both, () => a.Page != null)); Assert.False(Offered(a));
        b.Do("climbout"); Assert.True(Until(host, both, () => backs == 1)); Assert.InRange(Map.Distance(b.At, inside), 1, 6); Assert.True(b.At.X < x || b.At.X > x + 2 || -b.At.Y < z || -b.At.Y > z + 2); Assert.True(Until(host, both, () => told.Any(t => t.Contains("over the wall")))); Assert.True(Pieces(a, 4));
        // From out there the same page has nothing of the kind, and the asking does not put them back in.
        b.Do("mine"); Assert.True(Until(host, both, () => b.Page != null)); Until(host, both, () => false, 2.5); Assert.False(Offered(b)); var spot = b.At; b.Do("climbout"); Until(host, both, () => false, 0.5); Assert.Equal(1, backs); Assert.Equal(spot, b.At);
    }

    /// <summary>What nobody sets a plank in falls in, for everybody who sees it. The keeper is warned on the page, and is told of it as a fall.</summary>
    [Fact]
    public void WhatNobodySeesToFallsInForEverybody()
    {
        var (host, a, b, both, ann, _, x, z) = Site(); using var h = host; using var p = a; using var q = b; var r = host.Realm; var told = new List<string>(); a.Told += told.Add; bool Says(string what) => a.Page?.Lines.Any(l => l.Text.Contains(what)) == true;
        foreach (int i in new[] { 1, 3 }) { a.PutUp(a.Who, "floor_plank", x + i, z + 1, 0, 0); a.PutUp(a.Who, "wall_timber", x + i, z, 0, 0); } Assert.True(Until(host, both, () => Pieces(a, 4) && Pieces(b, 4))); ann.Take(Ware.Hammer, 1); ann.Take(Ware.Cloth, 1); Place(host, a, new(x + 1, -(z + 1))); a.PutUp(a.Who, "bed", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => b.Things.Any(t => t.Own == Own.Bed))); var stead = r.SteadOf(ann)!; int timber = stead.Timber; Assert.True(timber > 0);
        // Half a day's weather short of it: the page says how long is left, and the next day it is down.
        double limit = stead.Worn + r.DaysToFallIn(ann)!.Value * timber * 0.04 / World.DaysPerYear; typeof(Stead).GetProperty("Worn")!.SetValue(stead, limit - timber * 0.02 / World.DaysPerYear); a.Do("here"); Assert.True(Until(host, both, () => Says("falls in within the year")));
        var pace = (HostOptions)typeof(Host).GetField("_o", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; pace.SecondsPerHour = 0.4; Assert.True(Until(host, both, () => a.Built.Values.All(l => l.Lot.Pieces.Count == 0) && b.Built.Values.All(l => l.Lot.Pieces.Count == 0), 30), "it still stands"); pace.SecondsPerHour = 600;
        Assert.True(Until(host, both, () => told.Any(t => t.Contains("has fallen in")))); Assert.DoesNotContain(told, t => t.Contains("People have pulled down")); Assert.False(r.FellIn(ann)); Assert.Empty(r.PulledDown(ann)); Assert.InRange(r.Spills.Where(s => s.Of == ann).Sum(s => s.Has(Ware.Plank)), 1, timber - 1 + Realm.PlanksForABed);
        // The bed came apart with it, and both see it gone. What is left of it lies there for its keeper.
        Assert.Contains(told, t => t.Contains("One thing that stood inside came apart")); Assert.True(Until(host, both, () => !a.Things.Any(t => t.Own == Own.Bed) && !b.Things.Any(t => t.Own == Own.Bed)), "the bed is still shown"); Assert.True(Until(host, both, () => Says("came down with what it stood in")), $"day {r.Day}, broke on {ann.BrokeOn}, page {a.Page?.Title}: {string.Join(" / ", told)}"); Assert.True(Until(host, both, () => a.Page == null || a.Stands.Prompt.Contains("yours here")), $"prompt {a.Stands.Prompt}, at {a.At}, health {ann.Health}, lies {string.Join(", ", r.Spills.Select(s => $"{s.At} {s.Of == ann} {s.Free}"))}"); Assert.Equal(1, r.Spills.Where(s => s.Of == ann).Sum(s => s.Has(Ware.Cloth)));
        Assert.True(Until(host, both, () => Says("has fallen in")), a.Page?.Title ?? "no page"); a.Do("close"); Until(host, both, () => false, 0.3); a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => Pieces(b, 1)), string.Join(" / ", told));
    }

    /// <summary>What one has built weathers by the year, and its keeper sets new planks, standing on it with planks and a tool.</summary>
    [Fact]
    public void WhatIsBuiltWeathersAndIsPatchedByItsKeeper()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var r = host.Realm; Line? Row(Visit v) => v.Page?.Lines.FirstOrDefault(l => l.Knobs.Any(k => k.Id == "patch")); ann.Take(Stuff.Plank, 60);
        foreach (int i in new[] { 1, 3 }) foreach (int j in new[] { 1, 3 }) { a.PutUp(a.Who, "floor_plank", x + i, z + j, 0, 0); a.PutUp(a.Who, "roof_thatch_slope", x + i, z + j, 1, 0); } a.PutUp(a.Who, "wall_timber", x + 1, z, 0, 0); a.PutUp(a.Who, "wall_timber", x + 3, z, 0, 0);
        Assert.True(Until(host, both, () => Pieces(b, 10))); var stead = r.SteadOf(ann)!; Assert.Equal(4 * 3 + 4 * 2 + 2 * 4, stead.Timber); Point on = new(x + 1, -(z + 1)); Place(host, a, on); a.Do("here"); Assert.True(Until(host, both, () => a.Page != null)); Assert.Null(Row(a));
        // Four years go by.
        typeof(Stead).GetProperty("Worn")!.SetValue(stead, stead.Timber * 0.16); double worn = stead.Worn; ann.Spend(Stuff.Plank, ann.Has(Stuff.Plank)); if (ann.Has(Ware.Hammer) == 0) ann.Take(Ware.Hammer, 1); ann.Take(Ware.Bread, 4); Assert.True(r.Leaks(ann) > 0.3);
        Assert.True(Until(host, both, () => Row(a) is { } l && l.Text.Contains("lets the weather in") && !l.Knobs[0].Can)); ann.Take(Stuff.Plank, 20); Assert.True(Until(host, both, () => Row(a)?.Knobs[0].Can == true)); b.Do("here"); b.Do("patch"); Until(host, both, () => false, 0.4); Assert.Equal(worn, stead.Worn, 1);
        a.Do("patch"); Assert.True(Until(host, both, () => stead.Worn < worn - 0.9)); Assert.Equal(20 - (int)Math.Round(worn - stead.Worn), ann.Has(Stuff.Plank));
        // On what stands in a village somebody of it does it for pay, at the price on the page and at no other.
        Point? spot = null; foreach (var s in r.Places.Where(s => s.Living && s.Market.Seat == s.Id)) for (int i = 0; i < 4000 && spot == null; i++) { var c = new Point(Math.Round((s.Centre.X + (9 + i * 0.02) * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Round((s.Centre.Y + (9 + i * 0.02) * Math.Sin(i * 2.4)) / 2) * 2 + 1); if (r.WhyNotBuild(ann, c) == null && r.PlaceAt(c) == s) spot = c; } Assert.NotNull(spot);
        Place(host, a, spot!.Value); a.PutUp(a.Who, "floor_plank", (float)spot.Value.X, (float)-spot.Value.Y, 0, 0); Assert.True(Until(host, both, () => Pieces(b, 11) || Pieces(a, 11))); typeof(Stead).GetProperty("Worn")!.SetValue(stead, 5.5); r.Bring(ann, 300);
        a.Do("here"); Until(host, both, () => a.Page == null, 0.6); if (a.Page == null) a.Do("here"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id.StartsWith("order:"))) == true)); var order = a.Page!.Lines.SelectMany(l => l.Knobs).First(k => k.Id.StartsWith("order:")).Id; a.Do(order); Assert.True(Until(host, both, () => a.Page == null)); Speak(host, a, int.Parse(order.Split(':')[1])); Assert.True(Until(host, both, () => Offers(a, "patch."))); var bits = a.Page!.Box!.Pledges.First(p => p.Id.StartsWith("patch.")).Id.Split('.'); int planks = int.Parse(bits[2]), price = int.Parse(bits[3]), had = ann.Has(Stuff.Plank); long purse = ann.Coins, all = r.CountCoins();
        a.Do($"want:patch.{bits[1]}.{planks}.{price - 1}"); Until(host, both, () => false, 0.4); Assert.DoesNotContain(a.Page!.Box!.Pledges, p => p.Put); Agree(host, both, a, "patch."); Assert.True(Until(host, both, () => ann.Coins == purse - price)); Assert.Equal(had - planks, ann.Has(Stuff.Plank)); Assert.Equal(5.5 - planks, stead.Worn, 1); Assert.Equal(all, r.CountCoins());
    }

    /// <summary>A hut of two squares with a chest in it. Its locked door opens to its keeper and to a friend, to a stranger only from within, until they break it in.</summary>
    [Fact]
    public void ALockedDoorStopsWhomeverItIsNotOpenedTo()
    {
        var (host, a, b, both, ann, bob, _, _) = Site(); using var h = host; using var p = a; using var q = b; var r = host.Realm; bool Can(Visit v, string id) => v.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id.StartsWith(id) && k.Can)) == true; Point? spot = null;
        foreach (var s in r.Places.Where(s => s.Living && s.Market.Seat == s.Id)) for (int i = 0; i < 4000 && spot == null; i++) { var c = new Point(Math.Round((s.Centre.X + (9 + i * 0.02) * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Round((s.Centre.Y + (9 + i * 0.02) * Math.Sin(i * 2.4)) / 2) * 2 + 1); if (new[] { -2, 0, 2 }.All(d => r.WhyNotBuild(ann, new(c.X, c.Y + d)) == null)) spot = c; } Assert.True(spot != null, "no ground by a market");
        var at = spot!.Value; float x = (float)at.X, z = (float)-at.Y; Point Out = new(at.X, at.Y - 1.9), Far = new(at.X, at.Y - 4); ann.Take(Stuff.Plank, 30); ann.Take(Ware.Hammer, 1); Place(host, a, at); Place(host, b, Far);
        foreach (int back in new[] { 0, -2 }) { a.PutUp(a.Who, "floor_plank", x, z + back, 0, 0); a.PutUp(a.Who, "wall_timber", x - 1, z + back, 0, 2); a.PutUp(a.Who, "wall_timber", x + 1, z + back, 0, 2); } a.PutUp(a.Who, "wall_timber", x, z - 3, 0, 0); a.PutUp(a.Who, "wall_timber_door", x, z + 1, 0, 0); a.PutUp(a.Who, "chest_ironbound", x, z, 0, 0);
        Assert.True(Until(host, both, () => Pieces(b, 8) && b.Things.Any(t => t.Own == Own.Chest && host.Realm.Chests.Any(c => Math.Abs(c.At.X - t.X) < 0.1 && Math.Abs(c.At.Y - t.Y) < 0.1)))); var door = Assert.Single(r.SteadOf(ann)!.Doors); Assert.Equal(0, r.RoofOver(ann, at)); Assert.Contains(door, r.DoorsRound(ann, at)); DoorIs Is(Visit v) { var l = v.Built.Values.Single().Lot; return v.Door(l, l.Pieces.Single(k => k.Piece.Contains("_door"))); }
        bool Walks(Visit v, Point from, Point to) { Place(host, v, from); Until(host, both, () => false, 0.4); void Swings() { lock (Lock(host)) r.Swing(door); } bool opened = Is(v) == DoorIs.Opens; if (opened) Swings(); v.Stand(to, 0, 0, Gait.Walk); Until(host, both, () => false, 0.5); if (opened) Swings(); var guest = Guest(host, v); return Map.Distance((Point)guest.GetType().GetField("At")!.GetValue(guest)!, to) < 0.3; }
        // On the latch it lets anybody by. The smith fits a lock for the price on the page.
        Assert.Equal(DoorIs.Opens, Is(b)); Assert.True(Walks(b, Out, at)); Place(host, b, Far); r.Bring(ann, 500);
        // So young a village has no smith yet: one of them takes it up, with a tool in stock.
        var near = r.PlaceAt(at, 400)!.Families.Select(i => r.Families[i]).First(f => !f.Gone && f.Home is { Complete: true } home && home.Household == f.Id && f.Members.Any(k => r.Souls[k] is { Sick: false, Spouse: >= 0 })); near.Stock[(int)Ware.Hammer] = 3; var smith = r.Souls[near.Members.First(k => r.Souls[k] is { Sick: false, Spouse: >= 0 })]; smith.Calling = Job.Smith;
        Place(host, a, new(at.X, at.Y - 0.6)); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("its lock and repairs")), a.Stands.Prompt); a.Do("knock"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Text.StartsWith("Your door.")) == true && Can(a, "order:")), $"{a.Stands.Prompt} | {a.Page?.Title}: {a.Page?.Lines[0].Text}"); long purse = ann.Coins; var order = a.Page!.Lines.SelectMany(l => l.Knobs).First(k => k.Id.StartsWith("order:")).Id; a.Do(order); Assert.True(Until(host, both, () => a.Page == null)); Speak(host, a, int.Parse(order.Split(':')[1])); Assert.True(Until(host, both, () => Offers(a, "doorlock."))); Agree(host, both, a, "doorlock."); Assert.True(Until(host, both, () => door.Locked)); Assert.True(ann.Coins < purse);
        // Now it is a wall to the other, and to a blow or a hand held out; to its keeper it is not.
        Assert.True(Until(host, both, () => Is(b) == DoorIs.Barred)); Assert.Equal(DoorIs.Opens, Is(a)); Assert.False(Walks(b, Out, at)); Assert.DoesNotContain("chest", b.Stands.Prompt); Assert.True(Walks(a, Out, at)); Assert.True(Walks(a, at, Out));
        // It holds with no roof as with one, since nobody here climbs walls. Under a roof a night thief too has to come by the door.
        Assert.False(r.LockedIn(ann, at)); Place(host, a, Far); foreach (int back in new[] { 0, -2 }) a.PutUp(a.Who, "roof_thatch_slope", x, z + back, 1, 0); Assert.True(Until(host, both, () => Pieces(b, 10))); Assert.Equal(1, r.RoofOver(ann, at)); Assert.True(r.LockedIn(ann, at)); Assert.Equal(1, r.Walled(ann, at), 3);
        foreach (int back in new[] { 0, -2 }) a.TakeDown(a.Who, x, z + back, 1); Assert.True(Until(host, both, () => Pieces(b, 8))); Assert.Equal(0, r.RoofOver(ann, at));
        // From within it opens to anybody, once; and to a friend from either side for as long as they are one.
        Place(host, a, Far); Place(host, b, at); Assert.True(Until(host, both, () => Is(b) == DoorIs.Opens)); Assert.True(Walks(b, at, Out)); Assert.True(Until(host, both, () => Is(b) == DoorIs.Barred)); Assert.False(Walks(b, Out, at));
        var yards = (Yards)typeof(Host).GetField("_yards", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; yards.Of(a.Who).Helpers.Add(b.Who); Assert.True(Until(host, both, () => Is(b) == DoorIs.Opens)); Assert.True(Walks(b, Out, at)); yards.Of(a.Who).Helpers.Clear();
        // With a bed to let behind it, and its keeper about, the house is open to whoever comes. Kept for herself again, it is not.
        Point inner = new(at.X, at.Y + 2); Place(host, b, Far); Place(host, a, inner); ann.Take(Ware.Plank, Realm.PlanksForABed); ann.Take(Ware.Cloth, 1); ann.Take(Ware.Bread, 4); lock (Lock(host)) { r.Drink(ann, inner); r.StepDay(); r.Drink(ann, inner); Assert.NotNull(r.MakeBed(ann, inner)); Assert.True(r.LetBed(ann, inner, true)); }
        Assert.True(Until(host, both, () => Is(b) == DoorIs.Opens)); Assert.True(Walks(b, Out, at)); lock (Lock(host)) r.LetBed(ann, inner, false); Place(host, b, Far); Assert.True(Until(host, both, () => Is(b) == DoorIs.Barred)); Assert.False(Walks(b, Out, at));
        // Broken in, with a tool and part of the day, it is open ground until it is mended, and the lock is gone.
        Place(host, a, new(at.X, at.Y - 12)); Place(host, b, Out, at); if (bob.Has(Ware.Crowbar) > 0) bob.Spend(Ware.Crowbar, bob.Has(Ware.Crowbar)); Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("the door, which is locked")), b.Stands.Prompt); b.Do("use"); Assert.True(Until(host, both, () => b.Page?.Title == "A door")); Assert.False(Can(b, "doorbreak")); b.Do("doorbreak"); Until(host, both, () => false, 0.4); Assert.False(door.Broken);
        bob.Take(Ware.Crowbar, 1); bob.Take(Ware.Bread, 4); Assert.True(Until(host, both, () => Can(b, "doorbreak"))); long worth = r.MendWorth(at) + r.LockWorth(at); b.Do("doorbreak"); Assert.True(Until(host, both, () => door.Broken && Is(a) == DoorIs.Broken && Is(b) == DoorIs.Broken)); Assert.True(Walks(b, Out, at)); Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("chest")));
        Place(host, b, Far); a.Do("knock"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Text.Contains("broke your door in")) == true)); a.Do("close"); Place(host, a, new(at.X, at.Y - 0.6)); ann.Take(Ware.Bread, 4); a.Do("knock"); Assert.True(Until(host, both, () => Can(a, "doormend"))); int planks = ann.Has(Ware.Plank); a.Do("doormend"); Assert.True(Until(host, both, () => !door.Broken && Is(b) == DoorIs.Opens)); Assert.False(door.Locked); var wrong = Assert.Single(r.Wrongs, w => w.By == bob); Assert.Equal((CrimeKind.BreakingIn, ann), (wrong.Kind, wrong.Harmed)); Assert.InRange(wrong.Value, worth * 0.8, worth * 1.2); Assert.Equal(planks - Realm.PlanksToMendADoor, ann.Has(Ware.Plank));
    }

    [Fact]
    public void WhatIsBuiltIsThereAfterTheServerHasStopped()
    {
        string dir = Directory.CreateTempSubdirectory().FullName, file = Path.Combine(dir, "land"), secret = Visit.NewSecret(); var o = new HostOptions { Port = 0, Years = 1, File = file }; Lot had; int who;
        try
        {
            using (var host = new Host(o))
            {
                using var a = new Visit("127.0.0.1", host.Port, secret); var all = new[] { a }; Assert.True(Until(host, all, () => a.Now != null, 40)); var spot = Field(host); Place(host, a, spot); var ann = host.Realm.Settlers[0]; ann.Take(Stuff.Plank, 30);
                for (int i = 0; i < 60 && a.Built.Count == 0; i++) { a.PutUp(a.Who, "floor_plank", (float)spot.X + i % 8 * 3 - 12, (float)-spot.Y + i / 8 * 3 - 12, 0, 0); Until(host, all, () => a.Built.Count > 0, 0.2); } had = Assert.Single(a.Built).Value.Lot; who = a.Who;
                var stop = new CancellationTokenSource(); stop.Cancel(); host.Run(stop.Token);
            }
            using (var host = new Host(o))
            {
                using var a = new Visit("127.0.0.1", host.Port, secret); Assert.True(Until(host, new[] { a }, () => a.Built.Count > 0, 40)); var now = a.Built.Values.Single(); Assert.True(now.May); Assert.Equal(who, a.Who); Assert.Equal(had.Pieces, now.Lot.Pieces); Assert.Equal((had.X, had.Z), (now.Lot.X, now.Lot.Z)); Assert.NotEmpty(host.Realm.Steads);
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void WhatStandsOnGroundNotPaidForStaysUp()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var s = host.Realm.Places.OrderBy(k => Map.Distance(k.Centre, a.At)).First(); Point? spot = null;
        for (int i = 0; i < 4000 && spot == null; i++) { var c = new Point(Math.Round((s.Centre.X + (9 + i * 0.02) * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Round((s.Centre.Y + (9 + i * 0.02) * Math.Sin(i * 2.4)) / 2) * 2 + 1); if (host.Realm.GroundRent(c) > 0 && host.Realm.WhyNotBuild(ann, c) == null) spot = c; } Assert.True(spot != null, "no ground that costs anything"); var at = spot!.Value;
        float rent = 0; a.Site += (_, _, _, r) => rent = r; Place(host, a, new(at.X, at.Y + 3)); a.AskSite(a.Who, (float)at.X, (float)-at.Y); Assert.True(Until(host, both, () => rent > 0));
        a.PutUp(a.Who, "floor_plank", (float)at.X, (float)-at.Y, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 1))); var stead = host.Realm.SteadOf(ann)!; var told = new List<string>(); a.Told += told.Add;
        typeof(Settler).GetProperty("Coins")!.SetValue(ann, 0L); lock (Lock(host)) for (int d = 0; d < 60 && !host.Realm.GroundHeld(ann, at); d++) { typeof(Settler).GetProperty("Coins")!.SetValue(ann, 0L); host.Realm.StepDay(); } Assert.True(host.Realm.GroundHeld(ann, at), $"not held: rent {stead.Rent}, owes {stead.Owes}");
        a.TakeDown(a.Who, (float)at.X, (float)-at.Y, 0); a.TakeBack(); Assert.True(Until(host, both, () => told.Any(t => t.Contains("holds this")))); Assert.True(Pieces(a, 1)); Assert.NotNull(host.Realm.BuiltBy(at));
    }
    static object Lock(Host host) => typeof(Host).GetField("_gate", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!;

    /// <summary>What shuts a household in they pull down the same day. It comes off for whoever sees it, and lies there for the builder to pick up.</summary>
    [Fact]
    public void AVillageThatAsksForItIsBuiltInWithLeaveAndASignSaysSo()
    {
        using var host = new Host(new HostOptions { Port = 0, Seed = 3, Years = 2, SecondsPerHour = 600, Kin = true }); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b }; Assert.True(Until(host, both, () => a.Now != null && b.Now != null && host.Realm.Settlers.Count == 2, 60));
        var r = host.Realm; var ann = r.Settlers[a.Me - 1]; var bob = r.Settlers[b.Me - 1]; r.Acclaim(bob); var s = r.LedBy(bob)!; r.OrderLeave(bob, r.Souls.First(p => r.CanOrder(bob, p.Id)).Id, 50); r.Bring(ann, 500); ann.Take(Stuff.Plank, 8); var told = new List<string>(); a.Told += told.Add;
        var spot = Enumerable.Range(0, 4000).Select(i => new Point(Math.Floor((s.Centre.X + (8 + i * 0.03) * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Floor((s.Centre.Y + (8 + i * 0.03) * Math.Sin(i * 2.4)) / 2) * 2 + 1)).First(c => r.LacksLeave(ann, c) == s && r.WhyNotBuild(ann, c) == null);
        Place(host, a, new(spot.X + 2.4, spot.Y)); a.PutUp(a.Who, "floor_plank", (float)spot.X, (float)-spot.Y, 0, 0); Assert.True(Until(host, both, () => told.Any(t => t.Contains("no leave to build")), 5), string.Join(" / ", told)); Assert.True(Pieces(a, 0));
        Assert.True(r.BuyLeave(ann, bob.Soul).Done); Until(host, both, () => false, 0.2); a.PutUp(a.Who, "floor_plank", (float)spot.X, (float)-spot.Y, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 1), 5), string.Join(" / ", told)); Assert.DoesNotContain(ann.Papers, p => p.BuildsIn > 0);
        Assert.True(Until(host, both, () => a.Things.Any(t => t.Own == Own.Sign) , 5));
    }

    [Fact]
    public void WhatPeoplePullDownComesOffForEverybodyAndLiesThere()
    {
        for (int seed = 1; seed <= 16; seed++)
        {
            using var host = new Host(new HostOptions { Port = 0, Seed = seed, Years = 2, SecondsPerHour = 600 }); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b }; Assert.True(Until(host, both, () => Met(host, a, b), 60)); var r = host.Realm; var ann = r.Settlers[a.Me - 1];
            List<Point> Ring(Point home, int far) { var all = new List<Point>(); double cx = Math.Floor(home.X / 2) * 2 + 1, cy = Math.Floor(home.Y / 2) * 2 + 1; for (int y = -far; y <= far; y++) for (int x = -far; x <= far; x++) if (Math.Max(Math.Abs(x), Math.Abs(y)) == far && new Point(cx + 2 * x, cy + 2 * y) is var p && r.WhyNotBuild(ann, p) == null) all.Add(p); return all; }
            // A wall along the outside of each of those squares, where one can stand.
            (Point A, Point B)[] Round(Point home, int far) { double cx = Math.Floor(home.X / 2) * 2 + 1, cy = Math.Floor(home.Y / 2) * 2 + 1; return Ring(home, far).SelectMany(q => new[] { (2, 0), (-2, 0), (0, 2), (0, -2) }.Select(d => (A: q, B: new Point(q.X + d.Item1, q.Y + d.Item2)))).Where(e => Math.Max(Math.Abs(e.B.X - cx), Math.Abs(e.B.Y - cy)) > 2 * far + 1 && r.WhyNotBuild(ann, Mid(e)) == null).ToArray(); }
            static Point Mid((Point A, Point B) e) => new((e.A.X + e.B.X) / 2, (e.A.Y + e.B.Y) / 2);
            foreach (var s in r.Places) typeof(Settlement).GetProperty("BuildAsk")!.SetValue(s, 0); // leave to build has a test of its own
            var found = r.Places.Where(p => p.Living).SelectMany(p => p.Families).Select(i => r.Families[i]).Where(f => !f.Gone && f.Members.Count > 0 && r.Works.Any(w => w.Plan == "well" && Map.Distance(w.Place.At, r.HomeOf(f)) < 400)).SelectMany(f => new[] { 3, 4, 5, 6, 7, 8 }.Select(far => (F: f, Ring: Round(r.HomeOf(f), far)))).FirstOrDefault(x => x.Ring.Length >= 4 && r.WouldBeInTheWay(ann, x.Ring.SelectMany(e => new[] { e.A, e.B }).Distinct().ToArray(), x.Ring) is { } said && said.Contains("shut") && said.Contains(r.NameOf(x.F))); if (found.F == null) continue;
            var (home, ring) = (r.HomeOf(found.F), found.Ring); Place(host, b, home); var told = new List<string>(); a.Told += told.Add; int up = 0;
            foreach (var q in ring.Select(Mid)) { Place(host, a, new(q.X + 1.2, q.Y + 1.2)); while (ann.Has(Stuff.Plank) < 8 && ann.Take(Stuff.Plank, 1) > 0) { } a.PutUp(a.Who, "wall_timber", (float)q.X, (float)-q.Y, 0, 0); up++; Assert.True(Until(host, both, () => Pieces(a, up) && Pieces(b, up), 5), $"{up} of {ring.Length}: {string.Join(" / ", told)}"); Until(host, both, () => false, 0.12); }       // no faster than a hand may ask
            Assert.True(Until(host, both, () => told.Any(t => t.Contains("shut") || t.Contains("further")), 5)); int had = ann.Has(Stuff.Plank); long coins = ann.Coins;
            // The rest of the day goes by, at half a second an hour.
            var pace = (HostOptions)typeof(Host).GetField("_o", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; pace.SecondsPerHour = 0.5; bool came = Until(host, both, () => r.Spills.Count > 0, 40); if (!came && r.HomeOf(found.F) != home) continue;       // they moved house before they got to it
            Assert.True(came, "nobody pulled anything down"); pace.SecondsPerHour = 600; int fell = r.Spills.Sum(s => s.Has(Ware.Plank)) / Lots.PartOf("wall_timber")!.Planks; Assert.InRange(fell, 1, up - 1); Assert.True(Until(host, both, () => Pieces(a, up - fell) && Pieces(b, up - fell), 5)); Assert.Empty(r.PulledDown(ann)); Assert.True(Until(host, both, () => told.Any(t => t.Contains("pulled down")), 3));
            Assert.All(r.Spills, s => Assert.Equal(ann, s.Of)); a.Do("here"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == "debts")) == true, 5)); a.Do("close"); Place(host, a, DoorIn(r, found.F.Place)); a.Do("here"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == "debts" && k.Can)) == true, 5)); a.Do("debts"); Assert.True(Until(host, both, () => Offers(a, $"good.{found.F.Id}."), 5)); Agree(host, both, a, $"good.{found.F.Id}."); Assert.True(Until(host, both, () => ann.Coins < coins, 3));
            // Its place can be built on again when the way is free, and the planks taken up.
            Place(host, a, r.Spills[0].At); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("look at what is yours here"), 3)); a.Do("close"); a.Do("use"); a.Do("use"); Assert.True(Until(host, both, () => ann.Has(Stuff.Plank) > had, 3)); return;
        }
        Assert.Fail("no household could be shut in");
    }

    /// <summary>A stair that takes more than anybody carries is marked out for all to see. Both players bring to it, what is brought is kept with the land, and the last load puts it up.</summary>
    [Fact]
    public void APieceIsMarkedOutAndAnybodyBringsLoadsToIt()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; var stair = Lots.Parts.First(k => k.Piece == "stairs_outside"); void Leave(Settler s, int n) { s.Spend(Stuff.Plank, s.Has(Stuff.Plank)); if (n > 0) s.Take(Stuff.Plank, n); }
        Leave(ann, 6); Leave(bob, 13); a.PutUp(a.Who, stair.Piece, x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => a.Marks.Length == 1 && b.Marks.Length == 1)); Assert.Equal((stair.Piece, 6), (b.Marks[0].Piece.Piece, b.Marks[0].Planks)); Assert.Equal(0, ann.Has(Stuff.Plank)); Assert.True(Pieces(b, 0));
        var yards = new Yards(); yards.Load(((Yards)typeof(Host).GetField("_yards", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!).Save(), 2); Assert.Equal(new Makings(6, 0), yards.Of(a.Who).Brought.Values.Single()); Assert.Equal(1, yards.Of(a.Who).Marks.Count);
        // A stranger lays down what is still lacking, and keeps the rest.
        Place(host, b, new(b.Marks[0].At.X, b.Marks[0].At.Y - 2.4)); Assert.True(Until(host, both, () => b.Stands.Prompt.StartsWith("F  lay down")), b.Stands.Prompt); b.Do("use"); Assert.True(Until(host, both, () => Pieces(a, 1) && Pieces(b, 1) && a.Marks.Length == 0 && b.Marks.Length == 0)); Assert.Equal(13 - (stair.Planks - 6), bob.Has(Stuff.Plank)); Assert.Equal(a.Who, a.Built.Keys.Single().Yard);
        // What was brought to an outline that is rubbed out lies there still.
        Leave(ann, 5); a.PutUp(a.Who, stair.Piece, x + 5, z + 1, 0, 0); Assert.True(Until(host, both, () => b.Marks.Length == 1)); a.TakeDown(a.Who, a.Marks[0].LotX + a.Marks[0].Piece.X, a.Marks[0].LotZ + a.Marks[0].Piece.Z, 0); Assert.True(Until(host, both, () => b.Marks.Length == 0)); Assert.Contains(host.Realm.Spills, s => host.Realm.WhatLies(s).Contains("5 planks"));
    }

    /// <summary>Any small load counts: one plank inside a house marked out from a plan, one for a bed. A pile is made of what it shows, and is taken from and filled again.</summary>
    [Fact]
    public void OnePlankIsEnoughToGoOnWithAndAPileIsRealGoods()
    {
        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; bool Can(Visit v, string id) => v.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == id && k.Can)) == true; void Leave(Stuff w, int n) { ann.Spend(w, ann.Has(w)); if (n > 0) ann.Take(w, n); } int Heap() => a.Marks.Sum(m => m.Planks + m.Blocks + m.Many);
        // No logs, no pile: only its outline. Two logs lie in it at once, four more and it stands.
        Leave(Stuff.Log, 0); a.PutUp(a.Who, "log_pile", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => a.Marks.Length == 1)); Assert.True(Pieces(a, 0)); Assert.Equal(0, Heap());
        Leave(Stuff.Log, 2); a.PutUp(a.Who, "log_pile", x + 1, z + 1, 0, 0); Assert.True(Until(host, both, () => Heap() == 2)); Assert.Equal(0, ann.Has(Stuff.Log)); Leave(Stuff.Plank, 0); ann.Take(Stuff.Log, 4); Place(host, a, new(a.Marks[0].At.X, a.Marks[0].At.Y - 1.5));
        a.Do("use"); Assert.True(Until(host, both, () => Can(a, "mark:lay"))); a.Do("mark:lay"); Assert.True(Until(host, both, () => Pieces(b, 1) && a.Marks.Length == 0), a.Stands.Prompt); Assert.Equal(0, ann.Has(Stuff.Log));
        Assert.True(Until(host, both, () => Can(a, "mark:take:1")), $"{a.Page?.Title} {a.Stands.Prompt}"); a.Do("mark:take:1"); Assert.True(Until(host, both, () => Pieces(b, 0) && Heap() == 5)); Assert.Equal(1, ann.Has(Stuff.Log)); a.Do("mark:take:5"); Until(host, both, () => false, 0.5); int took = ann.Has(Stuff.Log); Assert.True(took > 1); Assert.Equal(6, took + Heap()); a.Do("close");
        // A stranger is not offered any of it.
        Place(host, b, new(x + 1, -(z + 1) - 1.5)); Until(host, both, () => false, 0.5); b.Do("mark:take:1"); Until(host, both, () => false, 0.5); Assert.Equal(6, took + Heap());
        // A bed and a cart are brought together a load at a time too, the bed on a floor of one's own.
        Leave(Stuff.Log, 0); Leave(Stuff.Plank, 0); ann.Spend(Ware.Cloth, ann.Has(Ware.Cloth)); if (ann.Has(Ware.Hammer) < 1) ann.Take(Ware.Hammer, 1); Place(host, a, new(x + 5, -(z + 1) + 3)); int marks = a.Marks.Length; ann.Take(Stuff.Plank, Lots.PartOf("floor_plank")!.Planks); a.PutUp(a.Who, "floor_plank", x + 5, z + 1, 0, 0); Assert.True(Until(host, both, () => Pieces(a, 1)));
        ann.Take(Stuff.Plank, 1); a.PutUp(a.Who, "bed", x + 5, z + 1, 0, 0); Assert.True(Until(host, both, () => a.Marks.Length == marks + 1)); Assert.Equal(0, ann.Has(Stuff.Plank)); ann.Take(Stuff.Plank, 3); ann.Take(Ware.Hide, 1); a.PutUp(a.Who, "bed", x + 5, z + 1, 0, 0);
        Assert.True(Until(host, both, () => host.Realm.OwnBeds.Any(k => k.Keeper == ann && k.Hide)), a.Stands.Prompt); Assert.True(Until(host, both, () => a.Marks.Length == marks));
        ann.Take(Stuff.Plank, 3); a.PutUp(a.Who, "cart", x + 5, z - 5, 0, 0); Assert.True(Until(host, both, () => a.Marks.Length == marks + 1)); Assert.False(ann.HasCart); ann.Take(Stuff.Plank, 7); a.PutUp(a.Who, "cart", x + 5, z - 5, 0, 0); Assert.True(Until(host, both, () => ann.HasCart && host.Realm.CartOf(ann) != null));
        // One plank for the house.
        Leave(Stuff.Log, 0); Leave(Stuff.Plank, 0); var plan = HousePlan.All[0]; var free = Enumerable.Range(1, 8).Select(k => new Point(x + 1, -(z + 1) + 6 * k)).ToList(); int had = a.Marks.Length;
        foreach (var at in free) { Place(host, a, at); a.MarkOut(a.Who, plan, (float)at.X, (float)-at.Y, 0); if (Until(host, both, () => a.Marks.Length > had, 1)) break; } Assert.True(a.Marks.Length > had, "no room for the house");
        int lay = Heap(); ann.Take(Stuff.Plank, 1); Assert.True(Until(host, both, () => a.Stands.Prompt.StartsWith("F  go on with")), a.Stands.Prompt); a.Do("use"); Assert.True(Until(host, both, () => ann.Has(Stuff.Plank) == 0, 5)); Assert.True(Until(host, both, () => Heap() == lay + 1));
    }

    /// <summary>Furniture sits flush against the wall it is aimed at, stands as it was turned, never in something else, and never before a door on either side.</summary>
    [Fact]
    public void FurnitureStandsWhereItIsAimedAndNeverBeforeADoor()
    {
        var lots = new Lots(); void Put(string piece, float x, float z, int turns = 0) => Assert.True(lots.Put(lots.AimAt(Lots.PartOf(piece)!, x, z, 0, turns), false)); string? No(string piece, float x, float z, int turns = 0) => lots.Refusal(lots.AimAt(Lots.PartOf(piece)!, x, z, 0, turns));
        for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) Put("floor_plank", 1 + 2 * i, 1 + 2 * k); Put("wall_timber", 1, 0); Put("wall_timber_door", 3, 0); Put("wall_timber", 5, 0); Put("wall_timber", 0, 1);
        var aim = lots.AimAt(Lots.PartOf("table")!, 1.2f, 0.5f, 0, 0); Assert.Equal(0.55f, aim.Z, 3); Assert.Null(lots.Refusal(aim)); var again = lots.AimAt(aim.Part, aim.X, aim.Z, 0, 0); Assert.Equal((aim.X, aim.Z, aim.Turn), (again.X, again.Z, again.Turn));
        Assert.Contains("doorway", No("barrel", 3, 0.8f)); Assert.Contains("doorway", No("barrel", 3, -0.8f)); Assert.Null(No("barrel", 3, 3)); Put("table", 1.2f, 0.5f); Assert.NotNull(No("bench", 1.2f, 0.6f)); Assert.Null(No("table", 5, 0.5f));

        var (host, a, b, both, ann, bob, x, z) = Site(); using var h = host; using var p = a; using var q = b; void Has(Stuff w, int n) { ann.Spend(w, ann.Has(w)); ann.Take(w, n); } int up = 0; void Up(string piece, float px, float pz) { Has(Stuff.Plank, 8); a.PutUp(a.Who, piece, px, pz, 0, 0); up++; Assert.True(Until(host, both, () => Pieces(b, up)), piece); }
        for (int i = 0; i < 2; i++) for (int k = 0; k < 2; k++) Up("floor_plank", x + 1 + 2 * i, z + 1 + 2 * k); Up("wall_timber_door", x + 1, z); Up("wall_timber", x + 3, z); ann.Take(Ware.Hammer, 1); ann.Take(Ware.Cloth, 1); Place(host, a, new(x + 2, -(z + 3.6)));
        var told = new List<string>(); a.Told += told.Add; Has(Stuff.Plank, 4); a.PutUp(a.Who, "chest_ironbound", x + 1, z + 0.7f, 0, 0); Assert.True(Until(host, both, () => told.Any(t => t.Contains("doorway"))), string.Join(" / ", told)); Assert.Empty(host.Realm.Chests.Where(c => c.Keeper == ann));
        a.PutUp(a.Who, "bed", x + 3, z + 0.6f, 0, 2); Assert.True(Until(host, both, () => host.Realm.OwnBeds.Any(k => k.Keeper == ann)), string.Join(" / ", told)); var bed = host.Realm.OwnBeds.First(k => k.Keeper == ann); Assert.Equal(90, bed.Turn % 180); Assert.Equal(z + 0.6, -bed.At.Y, 2);
        Assert.True(Until(host, both, () => b.Things.Any(t => t.Own == Own.Bed && t.Grain == bed.Turn && Math.Abs(t.Y - bed.At.Y) < 0.01))); Has(Stuff.Plank, 4); told.Clear(); a.PutUp(a.Who, "chest_ironbound", x + 3, z + 0.8f, 0, 0); Assert.True(Until(host, both, () => told.Any(t => t.Contains("stands there")))); 
    }
}
