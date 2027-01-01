using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A door in the doorway of a house of one's own: it shuts the room, takes a lock, is forced or broken in, and mended.</summary>
public class Doors
{
    static Realm Grown(int seed, int days) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(days); return r; }
    static IEnumerable<Point> Round(Point p) => new[] { new Point(p.X + 2, p.Y), new Point(p.X - 2, p.Y), new Point(p.X, p.Y + 2), new Point(p.X, p.Y - 2) };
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
    /// <summary>A house of nine squares walled all round but for a doorway on the south side of the second square, a chest in the middle, in a village where a smith has a tool to make a lock of.</summary>
    static (Realm R, Settler Who, Point[] Patch, (Point A, Point B)[] Walls, (Point A, Point B) Doorway, Chest C) House(bool market = false)
    {
        foreach (int seed in new[] { 1, 2, 3, 4 })
        {
            var r = Grown(seed, 4 * World.DaysPerYear + 2); var who = r.Settle(10_000);
            foreach (var place in r.Places.Where(p => p.Living && (!market || p.Market.Seat == p.Id)).OrderByDescending(p => p.People))
            {
                Point[] patch; try { patch = Nine(r, who, place); } catch (Xunit.Sdk.XunitException) { continue; }
                if (market && r.PlaceAt(patch[0]) == null) continue;        // free ground only out beyond the village: no traveller asks for a bed there
                var doorway = (patch[1], new Point(patch[1].X, patch[1].Y - 2));
                var walls = patch.SelectMany(p => Round(p).Where(q => !patch.Contains(q)).Select(q => (p, q))).Where(e => e != doorway).ToArray();
                r.SetBuilt(who, patch, walls); who.Take(Ware.Plank, Realm.PlanksForAChest + 2); who.Take(Ware.Hammer, 1); who.Take(Ware.Crowbar, 1); who.Take(Ware.Bread, 30);
                if (r.MakeChest(who, patch[4]) == null || r.LockOffer(who, patch[4]) is not { } smith) { r.SetBuilt(who, Array.Empty<Point>()); r.StepDay(); continue; }      // no smith here: on to the next village, with a new day for the work
                // A lock is made of a tool out of the smith's house: they have enough by them for a door and a chest.
                r.Families[r.Souls[smith.Who].Family].Stock[(int)Ware.Lock] += 3;
                return (r, who, patch, walls, doorway, r.ChestOf(who, patch[4])!);
            }
        }
        throw new Xunit.Sdk.XunitException("no village with room and a smith");
    }
    static Point Mid((Point A, Point B) e) => new((e.A.X + e.B.X) / 2, (e.A.Y + e.B.Y) / 2);

    [Fact]
    public void ADoorShutsTheRoomAndALockOnItKeepsTheChestSafer()
    {
        var (r, who, patch, walls, doorway, c) = House(); var at = Mid(doorway);
        // An open doorway: the room is not walled all round, and there is no door to lock.
        Assert.InRange(r.Walled(who, patch[4]), 0.7, 0.95); Assert.Null(r.DoorOf(who, at)); Assert.Null(r.DoorLockOffer(who, at)); Assert.False(r.LockedIn(who, patch[4])); double open = r.Hard(c);
        // With a door in it the room is shut all round. The door alone does little for the chest; anybody may lift the latch.
        r.SetBuilt(who, patch, walls, new[] { doorway }); var door = r.DoorOf(who, at); Assert.NotNull(door); Assert.Equal(1, r.Walled(who, patch[4]), 3); Assert.Single(r.DoorsBefore(who, patch[4])); Assert.False(r.LockedIn(who, patch[4]));
        Assert.InRange(r.Hard(c), open, open + 0.15);
        // Told again the same, it is the same door. A smith fits a lock for what a chest's lock costs, and no coin is made or lost.
        r.SetBuilt(who, patch, walls, new[] { (doorway.Item2, doorway.Item1) }); Assert.Same(door, r.DoorOf(who, at));
        var offer = r.DoorLockOffer(who, at); Assert.NotNull(offer); Assert.Equal(r.LockOffer(who, patch[4])!.Value.Price, offer!.Value.Price); long all = r.CountCoins(), mine = who.Coins; double shut = r.Hard(c);
        Assert.True(r.FitDoorLock(who, at)); Assert.True(door!.Locked); Assert.Equal(mine - offer.Value.Price, who.Coins); Assert.Equal(all, r.CountCoins()); Assert.Null(r.DoorLockOffer(who, at)); Assert.True(r.LockedIn(who, patch[4]));
        Assert.Equal(1 - (1 - shut) * 0.6, r.Hard(c), 3);
        // A lock on the chest as well: safer still, never wholly.
        Assert.True(r.FitLock(who, patch[4])); Assert.InRange(r.Hard(c), 0.9, 0.95);
        // Saved and read back, the door and its lock are there.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var br = back.Land.Realm; Assert.True(br.DoorOf(back.You, at)!.Locked); Assert.True(br.LockedIn(back.You, patch[4]));
        // The doorway walled up or the door taken out: no door, and its lock with it.
        r.SetBuilt(who, patch, walls); Assert.Null(r.DoorOf(who, at)); Assert.False(r.LockedIn(who, patch[4])); r.SetBuilt(who, patch, walls, new[] { doorway }); Assert.False(r.DoorOf(who, at)!.Locked);
    }

    [Fact]
    public void ALockedDoorIsForcedWithAToolAndABrokenOneStandsOpenUntilMended()
    {
        var (r, who, patch, walls, doorway, c) = House(); var at = Mid(doorway); double gap = r.Walled(who, patch[4]); r.SetBuilt(who, patch, walls, new[] { doorway }); var door = r.DoorOf(who, at)!; Assert.True(r.FitDoorLock(who, at)); r.MoveCoins(who, patch[4], 800);
        // Somebody else without a tool gets nothing; with one, the lock is forced, the chest emptied, the door left whole and the keeper told.
        var thief = r.Settle(0); thief.Take(Ware.Bread, 10); var none = r.Rifle(thief, patch[4]); Assert.Equal("", none.What); Assert.Same(who, none.Of); Assert.True(door.Locked); Assert.Equal(800, c.Coins);
        thief.Take(Ware.Crowbar, 1); double day = thief.DayLeft(r.Day); var got = r.Rifle(thief, patch[4]); Assert.Equal(800, got.Value); Assert.False(door.Locked); Assert.False(door.Broken); Assert.True(thief.DayLeft(r.Day) < day); Assert.Contains("forced", door.Word);
        // Broken in, it is no wall: the room stands open as with a bare doorway, and no lock can be fitted to it.
        Assert.Same(door, r.DoorAt(at)!.Value.Door); Assert.Same(who, r.DoorAt(at)!.Value.Keeper); Assert.Null(r.DoorAt(new Point(at.X + 20, at.Y)));
        r.StepDay(); Assert.True(r.BreakDoor(thief, at)); Assert.True(door.Broken); Assert.False(r.BreakDoor(thief, at)); Assert.Equal(gap, r.Walled(who, patch[4]), 6); Assert.Empty(r.DoorsBefore(who, patch[4])); Assert.Null(r.DoorLockOffer(who, at)); Assert.Contains("broke your door", door.Word);
        // Mending takes a plank, a tool and part of the day, and only the keeper does it.
        Assert.False(r.MendDoor(thief, at)); who.Spend(Ware.Plank, who.Has(Ware.Plank)); Assert.Contains("plank", r.WhyNotMend(who, at)); Assert.False(r.MendDoor(who, at));
        who.Take(Ware.Plank, 1); Assert.Null(r.WhyNotMend(who, at)); double left = who.DayLeft(r.Day); Assert.True(r.MendDoor(who, at)); Assert.False(door.Broken); Assert.False(door.Locked); Assert.Equal(0, who.Has(Ware.Plank)); Assert.True(who.DayLeft(r.Day) < left);
        Assert.Equal(1, r.Walled(who, patch[4]), 3); Assert.Equal("It is whole.", r.WhyNotMend(who, at)); Assert.NotNull(r.DoorLockOffer(who, at));
    }

    [Fact]
    public void BreakingInIsAWrongWorthWhatMakingItGoodCosts()
    {
        var (r, who, patch, walls, doorway, c) = House(); var at = Mid(doorway); r.SetBuilt(who, patch, walls, new[] { doorway }); var door = r.DoorOf(who, at)!; Assert.True(r.FitDoorLock(who, at)); r.MoveCoins(who, patch[4], 800);
        long lockWorth = r.LockWorth(at), mend = r.MendWorth(at); Assert.True(lockWorth > mend && mend > 0); Assert.Equal(50, Justice.Fine[(int)CrimeKind.BreakingIn]); Assert.Equal("breaking in", Justice.Names[(int)CrimeKind.BreakingIn]);
        // Seen by a guard, if the land has one: then the place is told at once. Otherwise by every grown person of the village.
        var there = r.Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, at)).First(); var guards = r.Souls.Where(p => p.Alive && p.Calling == Job.Guard).Take(1).ToList(); bool guard = guards.Count > 0;
        var saw = (guard ? guards : there.Families.SelectMany(i => r.Families[i].Members).Select(i => r.Souls[i]).Where(p => p.Alive && p.Grown(r.Day)).ToList()).Select(p => p.Id).ToList(); Assert.True(guard || saw.Count > 0, "nobody to see it");
        // Forcing the lock on the way to the chest: remembered on the door until somebody is told, then a wrong of its own beside the theft.
        var thief = r.Settle(5000); thief.Take(Ware.Bread, 10); thief.Take(Ware.Crowbar, 1); Assert.Empty(r.HarmDone(thief, at)); Assert.Null(r.BrokeIn(thief, at, saw)); Assert.Equal(800, r.Rifle(thief, patch[4]).Value);
        Assert.Same(thief, door.HarmedBy); Assert.Equal(lockWorth, door.Harm); Assert.Equal(lockWorth, r.HarmDone(thief, at)[who]); Assert.Empty(r.HarmDone(thief, new Point(at.X + 200, at.Y))); Assert.Empty(r.Wrongs);
        var deed = r.BrokeIn(thief, at, saw); Assert.NotNull(deed); Assert.True(deed!.Value.Done); Assert.Equal(0, deed.Value.Coins); Assert.Equal(saw.Count, deed.Value.Seen); Assert.Equal(guard ? 1 : 0, deed.Value.GuardsSaw);
        var wrong = Assert.Single(r.Wrongs); Assert.Equal(CrimeKind.BreakingIn, wrong.Kind); Assert.Same(thief, wrong.By); Assert.Same(who, wrong.Harmed); Assert.Equal(lockWorth, wrong.Value); Assert.Equal(50 + 2 * lockWorth, wrong.Fine);
        Assert.Null(door.HarmedBy); Assert.Empty(r.HarmDone(thief, at)); Assert.Null(r.BrokeIn(thief, at, saw)); Assert.Single(r.Wrongs);
        // The door broken in the day after: another wrong, worth the mending at that day's prices.
        r.StepDay(); mend = r.MendWorth(at); Assert.True(r.BreakDoor(thief, at)); Assert.Equal(mend, r.HarmDone(thief, at)[who]); Assert.NotNull(r.BrokeIn(thief, at, saw)); Assert.Equal(2, r.Wrongs.Count); Assert.Equal(mend, r.Wrongs[1].Value);
        // Taken by the guards of the place, they pay the fines; the keeper gets what the damage costs, the village the rest.
        r.StepDay(); int place = wrong.Place; Assert.Equal(there.Id, place); Assert.All(r.Wrongs, w => Assert.Contains(place, w.Told)); Assert.True(r.LookedFor(thief, place));
        long owed = r.Wrongs.Sum(w => w.Fine), mine = who.Coins, theirs = thief.Coins, chest = r.Places[place].Treasury; var (paid, days) = r.Arrest(thief, place);
        Assert.Equal(owed, paid); Assert.Equal(0, days); Assert.Equal(theirs - owed, thief.Coins); Assert.Equal(mine + lockWorth + mend, who.Coins); Assert.Equal(chest + owed - lockWorth - mend, r.Places[place].Treasury); Assert.Empty(r.Wrongs); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Mended, and broken in by its own keeper: no wrong.
        int wrongs = r.Wrongs.Count; Assert.True(r.MendDoor(who, at)); Assert.True(r.BreakDoor(who, at)); Assert.Null(door.HarmedBy); Assert.Empty(r.HarmDone(who, at)); Assert.Null(r.BrokeIn(who, at, saw)); Assert.Equal(wrongs, r.Wrongs.Count);
    }

    [Fact]
    public void ALockedDoorOpensToItsKeeperToAGuestWhoPaidAndToAnybodyWhileTheHouseIsOpen()
    {
        var (r, who, patch, walls, doorway, c) = House(market: true); var at = Mid(doorway); r.SetBuilt(who, patch, walls, new[] { doorway }); var door = r.DoorOf(who, at)!; var guest = r.Settle(50_000); var stranger = r.Settle(0); var away = new Point(at.X + 800, at.Y);
        Assert.NotEqual(3, r.Season); Assert.Same(who, r.KeeperOf(door)); r.MoveCoins(who, patch[4], 800);
        // On the latch it opens to anybody. Locked, to its keeper only: whoever else goes for the chest has to force it.
        Assert.True(r.OpensTo(door, stranger)); Assert.False(r.LockedOut(stranger, who, patch[4])); Assert.True(r.FitDoorLock(who, at)); Assert.True(r.OpensTo(door, who)); Assert.False(r.OpensTo(door, stranger)); Assert.False(r.OpensTo(door, guest));
        Assert.False(r.OpenHouse(door)); Assert.True(r.LockedOut(stranger, who, patch[4])); Assert.False(r.LockedOut(who, who, patch[4])); Assert.Equal("", r.Rifle(stranger, patch[4]).What);
        // A bed let behind it, at ten times what travellers give so that none comes, and the keeper about: the house is open, and somebody lets in whoever comes.
        who.Take(Ware.Plank, Realm.PlanksForABed); who.Take(Ware.Cloth, Realm.ClothForABed); r.Drink(who, patch[4]); Assert.True(r.MakeBed(who, patch[0]) != null, r.WhyNoBed(who, patch[0]) ?? "no bed was made"); Assert.False(r.OpenHouse(door), "the house is open before a bed is let"); Assert.True(r.LetBed(who, patch[0], true), r.WhyNotLet(who, patch[0]) ?? "the bed was not let");
        var h = r.HostelAt(who, patch[0])!; int price = r.SetBedPrice(who, patch[0], h.Asks * 10); Assert.True(r.DoorKept(h)); Assert.True(r.OpenHouse(door)); Assert.True(r.OpensTo(door, stranger)); Assert.True(r.LockedIn(who, patch[4])); Assert.False(r.LockedOut(stranger, who, patch[4]));
        // The keeper gone with nobody hired: shut to strangers again. A guest who paid for tonight while it was open still gets in, until the night is over.
        Assert.True(r.TakeLetBed(guest, patch[0], price)); r.Drink(who, away); Assert.False(r.DoorKept(h)); Assert.False(r.OpenHouse(door)); Assert.False(r.OpensTo(door, stranger)); Assert.True(r.OpensTo(door, guest)); Assert.False(r.LockedOut(guest, who, patch[4]));
        guest.Take(Ware.Bread, 10); who.Take(Ware.Bread, 10); r.Drink(guest, patch[0]); r.StepDay(); Assert.Equal(Night.Bed, guest.Slept); Assert.False(r.OpensTo(door, guest)); Assert.True(r.LockedOut(guest, who, patch[4]));
        // In an open house a chest wants a lock of its own: a stranger who is let in takes what lies in an open one, and forces nothing.
        r.Drink(who, patch[4]); Assert.True(r.OpenHouse(door)); var got = r.Rifle(stranger, patch[4]); Assert.Equal(800, got.Value); Assert.True(door.Locked); Assert.Null(door.HarmedBy); Assert.Empty(r.HarmDone(stranger, at));
        // The bed kept for themselves again: no open house. The door broken in opens to anybody, and is no open house either.
        Assert.True(r.LetBed(who, patch[0], false)); Assert.False(r.OpenHouse(door)); Assert.False(r.OpensTo(door, stranger)); stranger.Take(Ware.Crowbar, 1); stranger.Take(Ware.Bread, 5); Assert.True(r.BreakDoor(stranger, at)); Assert.True(r.OpensTo(door, stranger)); Assert.False(r.OpenHouse(door));
    }

    [Fact]
    public void ADoorIsAWallToTheNeighbours()
    {
        // A ring of squares round somebody's house, walled along its far side but for one doorway: they walk out through it. With a door in the doorway they are shut in, are told so before, and pull it down.
        for (int seed = 1; seed < 7; seed++)
        {
            var r = Grown(seed, 2); var who = r.Settle(100_000);
            foreach (var s in r.Places.Where(p => p.Living)) foreach (int i in s.Families)
            {
                var f = r.Families[i]; if (f.Gone || f.Members.Count == 0) continue; var home = r.HomeOf(f); var mid = new Point(Math.Floor(home.X / 2) * 2 + 1, Math.Floor(home.Y / 2) * 2 + 1);
                foreach (int far in new[] { 3, 4, 5, 6, 7, 8 })
                {
                    var ring = new List<Point>(); for (int y = -far; y <= far; y++) for (int x = -far; x <= far; x++) if (Math.Max(Math.Abs(x), Math.Abs(y)) == far && new Point(mid.X + 2 * x, mid.Y + 2 * y) is var p && r.WhyNotBuild(who, p) == null) ring.Add(p);
                    if (ring.Count < 4) continue; double Far(Point p) => Math.Max(Math.Abs(p.X - mid.X), Math.Abs(p.Y - mid.Y)); var set = new HashSet<Point>(ring);
                    var all = ring.SelectMany(p => Round(p).Where(q => !set.Contains(q) && Far(q) >= Far(p)).Select(q => (p, q))).ToArray(); if (r.WouldBeInTheWay(who, ring.ToArray(), all) is not { } said || !said.Contains("shut")) continue;
                    foreach (var doorway in all)
                    {
                        var walls = all.Where(e => e != doorway).ToArray(); if (r.WouldBeInTheWay(who, ring.ToArray(), walls) is { } still && still.Contains("shut")) continue;
                        string? warned = r.WouldBeInTheWay(who, ring.ToArray(), walls, new[] { doorway }); Assert.NotNull(warned); Assert.Contains("shut", warned);
                        r.SetBuilt(who, ring.ToArray(), walls); r.StepDay(); var h = r.Hindered(who, f.Id); Assert.True(h == null || !h.Shut); Assert.Empty(r.PulledDown(who));
                        r.SetBuilt(who, ring.ToArray(), walls, new[] { doorway }); r.StepDay(); h = r.Hindered(who, f.Id); Assert.NotNull(h); Assert.NotEmpty(r.PulledDown(who)); return;
                    }
                }
            }
        }
        throw new Xunit.Sdk.XunitException("no household could be walled in but for one doorway");
    }

    [Fact]
    public void DoorsAreReadOffThePiecesOfAHouse()
    {
        // One square with a stone wall on three sides and a door on the fourth; an inside doorway is no door.
        var lot = new Lot { X = 0, Z = 0 }; lot.Pieces.Add(new Laid("wall_timber_door", 1, 0, 0, 0)); lot.Pieces.Add(new Laid("partition_timber_door", 1, 2, 0, 0)); lot.Pieces.Add(new Laid("wall_stone_door", 2, 1, 0, 90));
        var doors = Realm.DoorsIn(new[] { lot }); Assert.Equal(2, doors.Length); Assert.All(doors, d => Assert.Equal(2, Math.Abs(d.A.X - d.B.X) + Math.Abs(d.A.Y - d.B.Y))); Assert.Empty(Lots.Shut(new[] { lot }).Intersect(doors));
    }
}
