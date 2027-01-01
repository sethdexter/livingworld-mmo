using System.Reflection;
using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class ItemIdentityTests
{
    static void Fill(Settler who, Ware w, int n) { while (n > 0 && who.Take(w, n) is > 0 and var k) n -= k; }

    [Fact]
    public void BowsAndDaggersWearCarryMarksAndWidenFromSevenSlots()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false });
        var place = r.Places.First(p => p.Living);
        var who = r.Settle(100);
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Instance;

        // Simulate an older 7-slot save before Widen() runs, and verify guards + Widen().
        typeof(Settler).GetField("_condition", any)!.SetValue(who, Enumerable.Repeat(100f, 7).ToArray());
        typeof(Settler).GetField("_mends", any)!.SetValue(who, new int[7]);
        typeof(Settler).GetField("_marks", any)!.SetValue(who, new Mark?[7]);
        Assert.Equal(100f, who.Condition(Gear.Bow));
        Assert.Null(who.MarkOf(Arm.Dagger));

        typeof(Realm).GetMethod("Widen", any)!.Invoke(r, null);
        Assert.Equal(Upkeep.Kinds, ((float[])typeof(Settler).GetField("_condition", any)!.GetValue(who)!).Length);
        Assert.Equal(Upkeep.Kinds, ((int[])typeof(Settler).GetField("_mends", any)!.GetValue(who)!).Length);
        Assert.Equal(Upkeep.Kinds, ((Mark?[])typeof(Settler).GetField("_marks", any)!.GetValue(who)!).Length);

        foreach (var (arm, gear, maker) in new[] { (Arm.Bow, Gear.Bow, "Alda Fletcher"), (Arm.Longbow, Gear.Longbow, "Bran Bowyer"), (Arm.Dagger, Gear.Dagger, "Cuthbert Smith") })
        {
            who.GiveArm(arm);
            var mark = new Mark { Arm = arm, Maker = maker, Place = place.Id, Source = place.Id, Day = r.Day, Flaw = 0f, Owner = who };
            typeof(Settler).GetMethod("SetMark", any)!.Invoke(who, new object?[] { arm, mark });
            Assert.Same(mark, who.MarkOf(arm));
            Assert.Contains(maker, r.LooksOver(who, arm));

            var fray = new Fray(who);
            Assert.True(fray.Strike(arm, 0));
            float oneStroke = 100f - who.Condition(gear);
            Assert.Equal(Upkeep.PerStroke[(int)gear], oneStroke, 4);

            // Faulty bow/dagger wears faster via reverse Gear -> Arm mark lookup in Settler.Wear.
            mark.Flaw = 1f;
            float before = who.Condition(gear);
            who.Stroke(gear);
            Assert.Equal(oneStroke * (1 + Realm.FaultWears), before - who.Condition(gear), 4);
        }
    }

    [Fact]
    public void MarkedAndUnmarkedAxesInChestAndPackedNeverSwapHistories()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false });
        r.RunDays(30);
        var place = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
        var who = r.Settle(5000);
        who.Measured = true;
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Instance;

        Point spot = default;
        for (int i = 0; i < 400; i++)
        {
            var p = new Point(place.Centre.X + (15 + i * 0.3) * Math.Cos(i * 2.4), place.Centre.Y + (15 + i * 0.3) * Math.Sin(i * 2.4));
            var cell = new Point(Math.Round(p.X / 2) * 2 + 1, Math.Round(p.Y / 2) * 2 + 1);
            if (r.WhyNotBuild(who, cell) == null && r.WouldBeInTheWay(who, new[] { cell }) == null) { spot = cell; break; }
        }
        r.SetBuilt(who, new[] { spot });
        who.Take(Ware.Plank, Realm.PlanksForAChest);
        who.Take(Ware.Hammer, 1);
        var chest = r.MakeChest(who, spot);
        Assert.NotNull(chest);

        var mark = new Mark { Arm = Arm.Axe, Maker = "Edric Smith", Place = place.Id, Source = place.Id, Day = r.Day, Flaw = 0.25f, Owner = who };

        // Put unmarked axe in chest FIRST, then marked axe SECOND.
        who.GiveArm(Arm.Axe);
        Assert.Null(who.MarkOf(Arm.Axe));
        Assert.True(r.Stow(who, spot, Arm.Axe));

        who.GiveArm(Arm.Axe);
        typeof(Settler).GetMethod("SetMark", any)!.Invoke(who, new object?[] { Arm.Axe, mark });
        Assert.True(r.Stow(who, spot, Arm.Axe));

        // First Unstow retrieves index 0 (the unmarked axe) — must NOT steal index 1's mark!
        Assert.True(r.Unstow(who, spot, Arm.Axe));
        Assert.True(who.Owns(Arm.Axe));
        Assert.Null(who.MarkOf(Arm.Axe));
        Assert.Contains("Nobody remembers", r.LooksOver(who, Arm.Axe));

        // Second Unstow puts the second axe (marked) into Packed because who already owns an Axe on body.
        Assert.True(r.Unstow(who, spot, Arm.Axe));
        Assert.Equal(1, who.InBag(Bags.As(Arm.Axe)));

        // Pack the worn unmarked axe too: Packed now has [marked, unmarked].
        Assert.True(r.Pack(who, Bags.As(Arm.Axe)));
        Assert.False(who.Owns(Arm.Axe));
        Assert.Equal(2, who.InBag(Bags.As(Arm.Axe)));

        // Unpack first from Packed -> marked axe; lay it down; unpack second -> unmarked axe.
        Assert.True(r.Unpack(who, Bags.As(Arm.Axe)));
        Assert.Same(mark, who.MarkOf(Arm.Axe));
        Assert.True(r.LayDown(who, spot, Arm.Axe));
        Assert.Null(who.MarkOf(Arm.Axe));

        Assert.True(r.Unpack(who, Bags.As(Arm.Axe)));
        Assert.Null(who.MarkOf(Arm.Axe));

        // Also test reverse order in Packed: [unmarked, marked] -> first unpack gets null, second gets mark.
        Assert.True(r.Pack(who, Bags.As(Arm.Axe))); // Packed: [unmarked]
        Assert.Contains("axe", r.PickUp(who, r.Spills[^1]).What);
        Assert.Same(mark, who.MarkOf(Arm.Axe));
        Assert.True(r.Pack(who, Bags.As(Arm.Axe))); // Packed: [unmarked, marked]

        // Verify save/load preserves exact per-item mark alignment.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who }));
        var br = back.Land.Realm;
        var you = back.You!;
        Assert.True(br.Unpack(you, Bags.As(Arm.Axe)));
        Assert.Null(you.MarkOf(Arm.Axe));
        Assert.True(br.Stow(you, spot, Arm.Axe));
        Assert.True(br.Unpack(you, Bags.As(Arm.Axe)));
        Assert.Equal("Edric Smith", you.MarkOf(Arm.Axe)?.Maker);
    }

    [Fact]
    public void CraftingSecondAxeViaHandworkLandsInPackedWithItsOwnMark()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false });
        r.RunDays(60);
        var place = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
        var who = r.Settle(5000);
        who.Measured = true;

        Bench? bench = null;
        Point at = default;
        for (int i = 0; i < 400 && bench == null; i++)
        {
            at = new Point(place.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4));
            bench = r.BeginShop(who, at, Job.Smith);
        }
        Assert.NotNull(bench);
        for (int k = 0; k < bench!.Gear.In.Count; k++) bench.Gear.In[k] = Callings.Of(Job.Smith)!.Kit[k].N;
        bench.Gear.Ready = true;

        var axe = Realm.Handworks.First(h => h.Makes == Arm.Axe);
        Fill(who, Ware.Hammer, 1);
        Fill(who, Ware.Ore, 4);
        Fill(who, Ware.Charcoal, 2);

        void CraftAxe(double t0, int force)
        {
            double t = t0;
            Assert.Null(r.WhyNoHandwork(who, at, axe));
            Assert.Contains("fire", r.BeginHandwork(who, at, axe, t));
            void Heat() { r.ToFire(who, at, true, t); t += Math.Max(0, 0.68 - who.Piece!.Heat) / 0.07; r.ToFire(who, at, false, t); }
            Heat();
            for (int part = 0; part < axe.Parts.Length; part++)
                for (int k = 0; k < (axe.Parts[part].Needs + force - 1) / force; k++)
                {
                    if (who.Piece!.Heat < 0.55) Heat();
                    r.StrikePiece(who, at, part, force, t);
                    t += 0.5;
                }
            Heat();
            Assert.Contains("made a axe", r.FinishPiece(who, at, t));
        }

        CraftAxe(100, 1);
        Assert.True(who.Owns(Arm.Axe));
        var firstMark = who.MarkOf(Arm.Axe);
        Assert.NotNull(firstMark);
        Assert.Equal(0, who.InBag(Bags.As(Arm.Axe)));

        // Crafting a second axe while already owning one lands in Packed with its own distinct Mark.
        CraftAxe(500, 2);
        Assert.True(who.Owns(Arm.Axe));
        Assert.Same(firstMark, who.MarkOf(Arm.Axe));
        Assert.Equal(1, who.InBag(Bags.As(Arm.Axe)));

        // Swap the first axe out so we can unpack and inspect the second axe's distinct mark.
        Point drop = at;
        Assert.True(r.LayDown(who, drop, Arm.Axe));
        Assert.True(r.Unpack(who, Bags.As(Arm.Axe)));
        var secondMark = who.MarkOf(Arm.Axe);
        Assert.NotNull(secondMark);
        Assert.NotSame(firstMark, secondMark);
        Assert.Same(who, secondMark!.Owner);

        // Longbow is too long for any bag (Shape.Of == 0), so owning one still refuses a second.
        who.GiveArm(Arm.Longbow);
        var joiner = Realm.Handworks.First(h => h.Makes == Arm.Longbow);
        Bench? jBench = null;
        Point jAt = default;
        for (int i = 0; i < 400 && jBench == null; i++)
        {
            jAt = new Point(place.Centre.X + (14 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (14 + i * 0.2) * Math.Sin(i * 2.4));
            jBench = r.BeginShop(who, jAt, Job.Joiner);
        }
        Assert.NotNull(jBench);
        for (int k = 0; k < jBench!.Gear.In.Count; k++) jBench.Gear.In[k] = Callings.Of(Job.Joiner)!.Kit[k].N;
        jBench.Gear.Ready = true;
        Assert.Equal("You have one already.", r.WhyNoHandwork(who, jAt, joiner));
    }
}
