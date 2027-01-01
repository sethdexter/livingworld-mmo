using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A thing made by hand at the anvil is as good as what was done to it and when.</summary>
public class HandworkAtTheAnvil
{
    static void Fill(Settler who, Ware w, int n) { while (n > 0 && who.Take(w, n) is > 0 and var k) n -= k; }

    [Fact]
    public void WorkedAtTheRightHeatItIsSoundAndWorkedColdItIsNot()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(200); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(50_000); Bench? x = null; Point at = default;
        for (int i = 0; i < 400 && x == null; i++) { at = new Point(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)); x = r.BeginShop(who, at, Job.Smith); }
        Assert.NotNull(x); var spear = Realm.Handworks.First(h => h.Name == "spear"); Assert.NotNull(r.WhyNoHandwork(who, at, spear));
        foreach (var (w, n) in Realm.Lacks(x!)) Fill(who, w, n + 2); Fill(who, Ware.Hammer, 2);
        for (int d = 0; d < 40 && !x!.Gear.Ready; d++) { while (r.WorkShop(who, at).Done) { } Fill(who, Ware.Bread, 2); r.StepDay(); }
        Assert.True(x!.Gear.Ready); Fill(who, Ware.Ore, 6); Fill(who, Ware.Charcoal, 3); Fill(who, Ware.Hammer, 1);

        // Heated to orange, each part given its blows, back to the fire when it cools, quenched near the right heat: a sound spear.
        double t = 1000; Assert.Contains("fire", r.BeginHandwork(who, at, spear, t)); Assert.Contains("in the fire", r.StrikePiece(who, at, 0, 2, t));
        void Heat() { r.ToFire(who, at, true, t); t += Math.Max(0, 0.68 - who.Piece!.Heat) / 0.07; r.ToFire(who, at, false, t); }
        t += 9.5; r.ToFire(who, at, false, t); Assert.Contains("on the anvil", r.PieceInWords(who, t));
        for (int part = 0; part < 2; part++) for (int k = 0; k < spear.Parts[part].Needs / 2; k++) { if (who.Piece!.Heat < 0.55) Heat(); Assert.Contains("moves", r.StrikePiece(who, at, part, 2, t)); t += 1; }
        Heat(); Assert.Contains("made a spear", r.FinishPiece(who, at, t)); Assert.True(who.Owns(Arm.Spear)); Assert.Null(who.Piece);
        float sound = who.MarkOf(Arm.Spear)!.Flaw; Assert.InRange(sound, 0, 0.1f);

        // The same thing hammered hard and cold, and quenched cold: it holds a shape, and it is a poor one.
        var pick = Realm.Handworks.First(h => h.Name == "pick"); t += 100; Assert.Contains("already", r.BeginHandwork(who, at, spear, t)); Assert.Null(r.WhyNoHandwork(who, at, pick)); r.BeginHandwork(who, at, pick, t); r.ToFire(who, at, false, t); Assert.Contains("nowhere near", r.FinishPiece(who, at, t));
        for (int part = 0; part < 2; part++) for (int k = 0; k < 4; k++) Assert.Contains("dull", r.StrikePiece(who, at, part, 3, t));
        r.FinishPiece(who, at, t); Assert.True(who.Owns(Arm.Pick));
        // A piece left on the bench is there for anybody: a second player lifts it, and cannot work it without a bench of their own.
        Fill(who, Ware.Ore, 3); Fill(who, Ware.Charcoal, 1); var hammer = Realm.Handworks.First(h => h.Name == "hammer"); Assert.Contains("fire", r.BeginHandwork(who, at, hammer, t)); var thief = r.Settle(100);
        Assert.Empty(r.PiecesLying(who, at)); Assert.Same(who, Assert.Single(r.PiecesLying(thief, at))); Assert.True(r.TakePiece(thief, who, at, t).Value > 0); Assert.Null(who.Piece); Assert.True(thief.Piece!.Carried); Assert.Contains("own bench", r.StrikePiece(thief, at, 0, 2, t)); Assert.True(who.MarkOf(Arm.Pick)!.Flaw > sound + 0.4f, $"{who.MarkOf(Arm.Pick)!.Flaw}");
    }

    [Fact]
    public void TheSameBenchWorkMakesFurnitureColdAndHasteSpoilsIt()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(200); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(50_000); Bench? x = null; Point at = default;
        for (int i = 0; i < 400 && x == null; i++) { at = new Point(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)); x = r.BeginShop(who, at, Job.Joiner); }
        Assert.NotNull(x); foreach (var (w, n) in Realm.Lacks(x!)) Fill(who, w, n + 2); Fill(who, Callings.ToolsOf(Job.Joiner)[0], 2);
        for (int d = 0; d < 40 && !x!.Gear.Ready; d++) { while (r.WorkShop(who, at).Done) { } Fill(who, Ware.Bread, 2); r.StepDay(); }
        Assert.True(x!.Gear.Ready); Fill(who, Callings.ToolsOf(Job.Joiner)[0], 1); Fill(who, Ware.Plank, 8 - who.Has(Ware.Plank)); var chair = Realm.Handworks.First(h => h.Craft == Job.Joiner); int had = who.Has(Ware.Furniture);
        for (int c = 0; c < Settler.ADay; c++)
        {
            Fill(who, Ware.Plank, 4 - who.Has(Ware.Plank));
            Assert.Contains("bench", r.BeginHandwork(who, at, chair, 0)); for (int part = 0; part < 3; part++) for (int k = 0; k < chair.Parts[part].Needs; k++) r.StrikePiece(who, at, part, 1, 0);
            Assert.Contains("made", r.FinishPiece(who, at, 0));
        }
        Assert.Equal(had + Settler.ADay, who.Has(Ware.Furniture)); Assert.Contains("exhausted", r.WhyNoHandwork(who, at, chair)); r.StepDay();     // Settler.ADay chairs fill the day's work
        Fill(who, Ware.Plank, 4 - who.Has(Ware.Plank));
        Assert.Contains("bench", r.BeginHandwork(who, at, chair, 0)); for (int part = 0; part < 3; part++) for (int k = 0; k < 4; k++) r.StrikePiece(who, at, part, 3, 0);
        Assert.Contains("fire", r.FinishPiece(who, at, 0)); Assert.Equal(had + Settler.ADay, who.Has(Ware.Furniture)); Assert.True(who.Has(Ware.Plank) < 4);
    }

    /// <summary>Bread is shaped cold and then only watched: taken out golden it is a batch, left in it is coal. Cloth, clothes and shoes come of the same bench work.</summary>
    [Fact]
    public void LoavesAreWatchedInTheOvenAndClothClothesAndShoesAreMadeByHand()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(200); var who = r.Settle(0); r.OutfitBenches(who); double t = 1000; Assert.Equal(5, r.Benches.Count(b => b.Keeper == who));
        string Make(string name, double bakes)
        {
            var h = Realm.Handworks.First(h => h.Name == name); var b = r.Benches.First(b => b.Keeper == who && b.Job == h.Craft); foreach (var (w, n) in h.Takes) Fill(who, w, n - who.Has(w)); Assert.Null(r.WhyNoHandwork(who, b.At, h)); r.BeginHandwork(who, b.At, h, t);
            for (int part = 0; part < h.Parts.Length; part++) for (int k = 0; k < h.Parts[part].Needs; k++) r.StrikePiece(who, b.At, part, 1, t);
            Assert.Equal(1, r.PieceOn(b, t)!.Value.Done, 3); if (h.Oven) { Assert.Contains("not been in the oven", r.FinishPiece(who, b.At, t)); r.ToFire(who, b.At, true, t); t += bakes; Assert.True(r.PieceOn(b, t)!.Value.InFire); Assert.Contains("oven", r.StrikePiece(who, b.At, 0, 1, t)); }
            string said = r.FinishPiece(who, b.At, t); Assert.Null(r.PieceOn(b, t)); return said;
        }
        int bread = who.Has(Ware.Bread); Assert.Contains("10", Make("batch of loaves", 16)); Assert.Equal(bread + 10, who.Has(Ware.Bread)); Assert.Contains("black", Make("batch of loaves", 40)); Assert.Contains("Raw", Make("batch of loaves", 2)); Assert.Equal(bread + 10, who.Has(Ware.Bread));
        foreach (var (name, gives, n) in new[] { ("length of cloth", Ware.Cloth, 2), ("suit of clothes", Ware.Clothes, 1), ("pair of shoes", Ware.Shoes, 1) }) { r.StepDay(); int had = who.Has(gives); Assert.Contains("made", Make(name, 0)); Assert.True(who.Has(gives) >= had + n, name); }
    }

    [Fact]
    public void APieceMadeAtABetterHandsBenchTeachesMoreThanOneMadeAlone()
    {
        for (int seed = 1; seed < 9; seed++)
        {
            var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(5 * World.DaysPerYear); var who = r.Settle(9000); Point at = default; (int Family, Job Job, long Price) o = default;
            for (int d = 0; d < 90 && o.Price == 0; d++) { foreach (var s in r.Places.Where(p => p.Living)) if (r.BenchesToHire(who, s.Centre).FirstOrDefault(b => b.Job == Job.Joiner && r.Families[b.Family].Members.Max(i => r.Souls[i].SkillAt(Job.Joiner)) > who.CraftSkill(Job.Joiner) + 0.3) is { Price: > 0 } b) { o = b; at = s.Centre; break; } if (o.Price == 0) r.StepDay(); }
            if (o.Price == 0) continue; var x = r.HireBench(who, at, o.Family, o.Job); Assert.NotNull(x); var chair = Realm.Handworks.First(h => h.Craft == Job.Joiner); Fill(who, Callings.ToolsOf(Job.Joiner)[0], 1); Fill(who, Ware.Plank, 4);
            double was = who.CraftSkill(Job.Joiner); Assert.Contains("bench", r.BeginHandwork(who, x!.At, chair, 0)); for (int part = 0; part < 3; part++) for (int k = 0; k < chair.Parts[part].Needs; k++) r.StrikePiece(who, x.At, part, 1, 0);
            string said = r.FinishPiece(who, x.At, 0); Assert.Contains("shows you", said); Assert.True(who.CraftSkill(Job.Joiner) - was > 1.5 * Mastery.PerFind * 3, $"{who.CraftSkill(Job.Joiner) - was}"); return;
        }
        Assert.Fail("no joiner's bench stood idle anywhere");
    }

    [Fact]
    public void ShapingAnglesSeparateVisibleBendFromHiddenFlawAndStressChipsHiddenFlawsWhileCrookedSoundSteelHolds()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(200);
        var who = r.Settle(0); r.OutfitBenches(who);
        var smithBench = r.Benches.First(b => b.Keeper == who && b.Job == Job.Smith);
        var spear = Realm.Handworks.First(h => h.Name == "spear");
        var axe = Realm.Handworks.First(h => h.Name == "axe");
        Fill(who, Ware.Ore, 12); Fill(who, Ware.Charcoal, 8); Fill(who, Ware.Hammer, 1);

        // 1. Forging fast on the edge (AngleDraw) at good heat creates a visibly crooked (high Bend) yet internally sound (low Flaw) spear.
        double t = 500;
        r.BeginHandwork(who, smithBench.At, spear, t);
        void Heat() { r.ToFire(who, smithBench.At, true, t); t += Math.Max(0, 0.67 - who.Piece!.Heat) / 0.07; r.ToFire(who, smithBench.At, false, t); }
        Heat();
        for (int part = 0; part < 2; part++)
            while (who.Piece!.Done[part] < spear.Parts[part].Needs)
            {
                if (who.Piece.Heat < 0.56) Heat();
                r.StrikePiece(who, smithBench.At, part, 2, t, Realm.AngleDraw);
                t += 0.5;
            }
        Assert.True(who.Piece!.Bend > 0.25f);
        Assert.Contains("line", r.PieceInWords(who, t));
        // One truing blow reduces Bend; leave some visible Bend so we can verify crooked-but-sound handling in combat.
        float bendBeforeTrue = who.Piece.Bend;
        r.StrikePiece(who, smithBench.At, 0, 2, t, Realm.AngleTrue);
        Assert.True(who.Piece.Bend < bendBeforeTrue);
        // Finish first spear into main hand; then forge a clean crooked-but-sound dagger directly into main hand.
        Heat();
        r.FinishPiece(who, smithBench.At, t);
        var dagger = Realm.Handworks.First(h => h.Name == "dagger");
        Fill(who, Ware.Ore, 4); Fill(who, Ware.Charcoal, 4);
        r.BeginHandwork(who, smithBench.At, dagger, t);
        Heat();
        for (int part = 0; part < 2; part++)
            while (who.Piece!.Done[part] < dagger.Parts[part].Needs)
            {
                if (who.Piece.Heat < 0.56) Heat();
                r.StrikePiece(who, smithBench.At, part, 2, t, Realm.AngleDraw);
            }
        Heat();
        r.FinishPiece(who, smithBench.At, t);
        var crookedMark = who.MarkOf(Arm.Dagger)!;
        Assert.True(crookedMark.Bend >= 0.25f, $"Expected visible bend, got {crookedMark.Bend}");
        Assert.True(crookedMark.Flaw < 0.15f, $"Expected sound internal steel, got {crookedMark.Flaw}");

        // 2. Forging straight (AngleSteady + AngleTrue) while scorching & cold-quenching creates a straight ("polished") axe with a severe hidden Flaw.
        r.BeginHandwork(who, smithBench.At, axe, t);
        r.ToFire(who, smithBench.At, true, t); t += 20; r.ToFire(who, smithBench.At, false, t); // scorch in fire
        for (int part = 0; part < 2; part++)
            while (who.Piece!.Done[part] < axe.Parts[part].Needs)
                r.StrikePiece(who, smithBench.At, part, 2, t, Realm.AngleSteady);
        r.StrikePiece(who, smithBench.At, 0, 2, t, Realm.AngleTrue);
        t += 25; // let cool too far before quenching
        r.FinishPiece(who, smithBench.At, t);
        var flawedMark = who.MarkOf(Arm.Axe)!;
        Assert.True(flawedMark.Bend < 0.10f, $"Expected straight line, got {flawedMark.Bend}");
        Assert.True(flawedMark.Flaw >= 0.45f, $"Expected severe hidden flaw, got {flawedMark.Flaw}");

        // 3. In combat: crooked sound dagger swings slower due to Bend, yet NEVER chips under a heavy Opening blow.
        var fray = new Fray(who) { Winds = true };
        Assert.True(fray.Join(1, new Point(1.1, 0), Math.PI, Breed.Troll));
        // Slip a troll swing to earn an Opening!
        fray.Foes[0].Doing = FoeDoing.Swinging; fray.Foes[0].Clock = Combat.TrollSwing * Combat.TrollLandsAt - 0.02;
        Assert.True(fray.Spring(Math.PI / 2));
        fray.Step(0.05, new Point(0, 0), 0, false);
        // Wait out spring, keeping Opening (> 0)
        fray.Step(Combat.SpringSeconds, new Point(0, 0), 0, false);
        Assert.True(fray.Opening > 0);

        Assert.True(fray.Strike(Arm.Dagger, 0));
        double baseDaggerSec = Combat.Of(Arm.Dagger).Seconds * Mastery.Pace(who.ArmSkill(Arm.Dagger));
        Assert.True(fray.SwungWith.Seconds > baseDaggerSec * 1.04);
        var daggerEvents = new List<FrayEvent>();
        while (fray.Swinging) daggerEvents.AddRange(fray.Step(0.15, new Point(0, 0), 0, false));
        Assert.Contains(daggerEvents, e => e.What is FrayNews.FoeStruck or FrayNews.FoeKilled);
        Assert.DoesNotContain(daggerEvents, e => e.What == FrayNews.EdgeChipped);
        Assert.True(who.Condition(Gear.Dagger) > 95f);

        // 4. Straight polished axe with hidden Flaw chips sharply under an Opening power blow!
        var fray2 = new Fray(who) { Winds = true };
        Assert.True(fray2.Join(2, new Point(1.8, 0), Math.PI, Breed.Troll));
        fray2.Foes[0].Doing = FoeDoing.Swinging; fray2.Foes[0].Clock = Combat.TrollSwing * Combat.TrollLandsAt - 0.02;
        Assert.True(fray2.Spring(Math.PI / 2));
        fray2.Step(0.05, new Point(0, 0), 0, false);
        fray2.Step(Combat.SpringSeconds, new Point(0, 0), 0, false);
        Assert.True(fray2.Opening > 0);

        Assert.True(fray2.Strike(Arm.Axe, 0));
        var axeEvents = new List<FrayEvent>();
        while (fray2.Swinging) axeEvents.AddRange(fray2.Step(0.15, new Point(0, 0), 0, false));
        Assert.Contains(axeEvents, e => e.What == FrayNews.EdgeChipped);
        Assert.True(who.Condition(Gear.Axe) < 75f, $"Expected stress-chipped axe condition < 75, got {who.Condition(Gear.Axe)}");
    }
}

/// <summary>What would kill a villager brings a player to the edge, is seen coming, and is counted.</summary>
public class TheEdgeOfDeath
{
    [Fact]
    public void DaysWithoutFoodAreCountedAsADeathThatWouldHaveBeen()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(30); var who = r.Settle(0); foreach (Ware w in Enum.GetValues<Ware>()) who.Spend(w, who.Has(w));
        for (int d = 0; d < 30 && who.DaysHungry < Realm.StarvesIn - 1; d++) r.StepDay(); Assert.Equal(Realm.StarvesIn - 1, who.DaysHungry); Assert.Empty(r.WouldHaveDied); Assert.True(who.Health > 0);
        r.StepDay(); Assert.Contains("hunger", Assert.Single(r.WouldHaveDied)); Assert.Equal(1, who.NearDeaths); r.StepDay(); Assert.Single(r.WouldHaveDied);
        Assert.False(r.GoesDown(who, "blows")); Assert.True(r.GoesDown(who, "blows")); Assert.Equal(2, r.WouldHaveDied.Count); Assert.Equal(Realm.WoundDays, r.WoundLeft(who));
    }

    [Fact]
    public void WhatSomebodyKeepsGoesToWhoeverTheirWillNames()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(200); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(50_000); var friend = r.Settle(100); Bench? x = null;
        for (int i = 0; i < 400 && x == null; i++) x = r.BeginShop(who, new Point(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), Job.Joiner);
        Assert.NotNull(x); r.Wills(who, who); Assert.Null(r.HeirOf(who)); Assert.False(r.Wills(who, friend).Done); who.Take(Ware.Cloth, 1); Assert.True(r.Wills(who, friend).Done); Assert.Same(friend, r.HeirOf(who)); Assert.True(r.PassOn(who, r.HeirOf(who)!) >= 1); Assert.Same(friend, x!.Keeper); Assert.Same(x, r.ShopAt(friend, x.At)); Assert.Null(r.ShopAt(who, x.At)); Assert.Null(who.Heir);
    }

    [Fact]
    public void OneWhoIsPlayedMarriesSomebodyTheyHaveGrownCloseToAndWouldLiveOnAsTheirChild()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(3 * World.DaysPerYear); var who = r.SettleAsChild(); Assert.NotNull(who); var p = r.PersonOf(who!)!;
        var q = r.Souls.First(o => o.Alive && o.Clan < 0 && o.Family >= 0 && o.Family != p.Family && o.Woman != p.Woman && o.Years(r.Day) is >= 18 and <= 48 && o.Mother != p.Mother && o.Id != p.Mother && o.Id != p.Father); if (q.Spouse >= 0) { r.Souls[q.Spouse].Spouse = -1; q.Spouse = -1; }
        p.BornDay = r.Day - 13 * World.DaysPerYear; Assert.Contains("Nobody marries before", r.WhyNotWed(who!, q.Id)); p.BornDay = q.BornDay; Assert.Contains("know you well enough", r.Propose(who!, q.Id)); Assert.Equal(-1, p.Spouse);
        r.Moves(q, p.Id, 0.7); Assert.Null(r.WhyNotWed(who!, q.Id)); Assert.Contains("says yes", r.Propose(who!, q.Id)); Assert.Equal(q.Id, p.Spouse); Assert.Equal(p.Id, q.Spouse); Assert.Equal(p.Family, q.Family); Assert.Equal("You are married.", r.Propose(who!, q.Id));
        Assert.Null(r.LivesOnAs(who!)); var child = r.Souls.First(o => o.Alive && o.Id != p.Id && o.Id != q.Id && o.Years(r.Day) is >= 8 and < 14); child.Mother = p.Woman ? p.Id : q.Id; child.Father = p.Woman ? q.Id : p.Id; Assert.Same(child, r.LivesOnAs(who!));
    }

    [Fact]
    public void WithDeathForGoodTheyLiveOnAsTheirChildOrBeginAgainAndTheWillIsKept()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(3 * World.DaysPerYear); r.DeathIsFinal = true; var who = r.SettleAsChild()!; var friend = r.Settle(0); var was = r.PersonOf(who)!; who.Practise(Job.Smith, 0.2); who.Take(Ware.Bread, 3);
        var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); Bench? x = null; for (int i = 0; i < 400 && x == null; i++) x = r.BeginShop(who, new Point(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), Job.Joiner);
        Assert.NotNull(x); who.Take(Ware.Cloth, 1); Assert.True(r.Wills(who, friend).Done); int spills = r.Spills.Count; int players = r.Settlers.Count; r.Finish(who); Assert.Equal(players, r.Settlers.Count);
        Assert.False(was.Alive); var now = r.PersonOf(who)!; Assert.NotSame(was, now); Assert.True(now.Played); Assert.Equal(Realm.BeginsAt, now.Years(r.Day)); Assert.NotNull(who.Reborn); Assert.Contains("begin again", who.DeathWord); Assert.Contains("will named", who.DeathWord); Assert.Equal(0, who.Has(Ware.Bread)); Assert.Equal(spills + 1, r.Spills.Count);
        Assert.Equal(0.6, who.CraftSkill(Job.Smith)); Assert.Same(friend, x!.Keeper); Assert.Contains("died of a finishing blow", r.WouldHaveDied[^1]);
        // With a child of eight or more, that is who they are next.
        var child = r.Souls.First(o => o.Alive && o.Id != now.Id && o.Years(r.Day) is >= 8 and < 14 && !o.Played); child.Mother = now.Id; r.Finish(who); Assert.Same(child, r.PersonOf(who)); Assert.False(now.Alive); Assert.Contains("live on as", who.DeathWord); Assert.Equal(players, r.Settlers.Count);
        // With neither will nor child, what they kept stands empty under nobody's name.
        var other = r.SettleAsChild()!; Bench? y = null; for (int i = 0; i < 400 && y == null; i++) y = r.BeginShop(other, new Point(s.Centre.X + (30 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (30 + i * 0.2) * Math.Sin(i * 2.4)), Job.Weaver); Assert.NotNull(y); int before = r.Settlers.Count; r.Finish(other); Assert.Equal(before + 1, r.Settlers.Count); Assert.Same(r.Settlers[^1], y!.Keeper); Assert.Contains("stands empty", other.DeathWord);
        // Two who are played marry when each has asked the other.
        var ann = r.SettleAsChild()!; var bob = r.SettleAsChild()!; var pa = r.PersonOf(ann)!; var pb = r.PersonOf(bob)!; pb.Woman = !pa.Woman; pa.BornDay = r.Day - 13 * World.DaysPerYear; Assert.Contains("before", r.ProposeTo(ann, bob)); pa.BornDay = pb.BornDay = r.Day - 20 * World.DaysPerYear;
        if (pa.Mother == pb.Mother) pb.Mother = -1; Assert.Contains("asked", r.ProposeTo(ann, bob)); Assert.Equal(-1, pa.Spouse); Assert.Contains("married", r.ProposeTo(bob, ann)); Assert.Equal(pb.Id, pa.Spouse); Assert.Equal(pa.Family, pb.Family);
    }

    /// <summary>A child with no parents is taken in, and counts as their own once raised for two years. The one they named comes first. What the law had against the dead ends, and a stranger can die too.</summary>
    [Fact]
    public void AnOrphanTakenInCountsAfterTwoYearsAndTheNamedChildComesFirst()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(3 * World.DaysPerYear); r.DeathIsFinal = true; var who = r.SettleAsChild()!; var home = r.KinOf(who)!; var p = r.PersonOf(who)!;
        var kids = r.Souls.Where(o => o.Alive && o.Clan < 0 && o.Family >= 0 && o.Family != home.Id && !o.Played && o.Years(r.Day) is >= 8 and < 12).OrderBy(o => o.BornDay).Take(2).ToList(); Assert.Equal(2, kids.Count); var (own, orphan) = (kids[0], kids[1]);
        if (r.WhyNotAdopt(who, orphan) != "They have somebody of their own.") orphan.Mother = p.Mother >= 0 ? p.Mother : p.Father; Assert.Equal("They have somebody of their own.", r.WhyNotAdopt(who, orphan)); orphan.Mother = orphan.Father = -1; home.Members.RemoveAll(i => home.Members.IndexOf(i) > 5);
        Assert.Null(r.WhyNotAdopt(who, orphan)); Assert.Contains("comes home", r.Adopt(who, orphan)); Assert.Equal(home.Id, orphan.Family); Assert.Contains(orphan.Id, home.Members); Assert.Null(r.LivesOnAs(who)); orphan.RaisedOn -= Realm.RaisedFor; Assert.Same(orphan, r.LivesOnAs(who));
        own.Mother = p.Id; Assert.Same(own, r.LivesOnAs(who)); Assert.True(r.Names(who, orphan)); Assert.Same(orphan, r.LivesOnAs(who));
        r.Wronged(CrimeKind.Blows, who, r.Settle(0), r.HomeOf(home), 0, new()); r.Finish(who); Assert.Same(orphan, r.PersonOf(who)); Assert.DoesNotContain(r.Wrongs, w => w.By == who); Assert.Equal(0, who.Chosen);
        var stranger = r.Settle(50); int all = r.Settlers.Count; r.Finish(stranger); Assert.NotNull(r.PersonOf(stranger)); Assert.Equal(0, stranger.Coins); r.RunDays(20); Assert.Equal(all, r.Settlers.Count); Assert.True(r.PersonOf(stranger)!.Alive);
    }
}

public class CluesLeftBehind
{
    /// <summary>What nobody saw is looked over the morning after where there is a guard, and some of it leaves a description behind that other clothes shed.</summary>
    [Fact]
    public void AnUnseenDeedMayLeaveADescriptionWhereThereIsAGuard()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); frames.Skip(World.DaysPerYear * 24 * 3 + 12); var r = frames.Realm; var thief = r.Settle(0);
        int place = r.Places.First(s => s.Living && s.Families.Sum(f => r.Families[f].Members.Count) > 14).Id; var guard = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && r.Families[p.Family].Place == place && p.Years(r.Day) > 20);
        var calling = typeof(Soul).GetMember("Calling")[0]; if (calling is System.Reflection.PropertyInfo prop) prop.SetValue(guard, Job.Guard); else ((System.Reflection.FieldInfo)calling).SetValue(guard, Job.Guard); var victims = r.Souls.Where(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Calling != Job.Guard && r.Families[p.Family].Place == place).Take(12).ToList();
        var wronged = typeof(Realm).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).First(m => m.Name == "Wronged" && m.GetParameters() is { Length: 7 } ps && ps[2].ParameterType == typeof(int));
        foreach (var v in victims) wronged.Invoke(r, new object[] { CrimeKind.Theft, thief, v.Id, 10L, 0L, 1, new List<int>() }); Assert.Equal((0, 0), r.SoughtIn(thief)); r.StepDay(); r.StepDay(); Assert.True(r.Places[place].Market.Hands[(int)Job.Guard] > 0, "no guard");
        var mine = r.Wrongs.Where(c => c.By == thief).ToList(); Assert.All(mine, c => Assert.True(c.Searched)); Assert.InRange(mine.Count(c => c.Clue), 1, victims.Count - 1); Assert.Equal(mine.Count(c => c.Clue), r.CluesFound);
        Assert.Equal((0, 1), r.SoughtIn(thief)); thief.Take(Ware.Clothes, 1); r.ChangeClothes(thief); Assert.Equal((0, 0), r.SoughtIn(thief)); Assert.True(Realm.ClueChance(20) < Realm.ClueChance(0));
    }

    /// <summary>Dressed as one person of the land, they are taken for that person by all but that person's own household, while their hands are empty.</summary>
    [Fact]
    public void DressedAsOnePersonOnlyThatPersonsHouseholdPutsTheRightNameToIt()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); frames.Skip(World.DaysPerYear * 24 * 3 + 12); var r = frames.Realm; var thief = r.Settle(0);
        var x = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20 && r.Families[p.Family].Members.Count(m => r.Souls[m].Alive) >= 2); var kin = r.Souls[r.Families[x.Family].Members.First(m => m != x.Id && r.Souls[m].Alive)];
        var other = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Family != x.Family);
        Assert.False(r.DressLike(thief, x.Id).Done); thief.Take(Ware.Clothes, 1); int look = thief.Look; Assert.True(r.DressLike(thief, x.Id).Done); Assert.Same(x, r.TakenFor(thief)); Assert.NotEqual(look, thief.Look);
        var wronged = typeof(Realm).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).First(m => m.Name == "Wronged" && m.GetParameters() is { Length: 7 } ps && ps[2].ParameterType == typeof(int));
        wronged.Invoke(r, new object[] { CrimeKind.Theft, thief, other.Id, 10L, 0L, 1, new List<int> { kin.Id, other.Id } }); var c = r.Wrongs.Last(w => w.By == thief);
        var knew = (HashSet<int>)typeof(Wrong).GetField("Knew", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(c)!; Assert.Contains(kin.Id, knew); Assert.DoesNotContain(other.Id, knew);
        thief.ArmInHand = true; Assert.Null(r.TakenFor(thief)); thief.ArmInHand = false; thief.Take(Ware.Clothes, 1); r.ChangeClothes(thief); Assert.Null(r.TakenFor(thief));
    }

    /// <summary>Poison is steeped from herbs, sickens by night, is settled by herbs bound in time, and left alone brings somebody to the edge of death.</summary>
    [Fact]
    public void PoisonSickensByNightAndHerbsSettleIt()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); var by = r.Settle(100); var one = r.Settle(100); var two = r.Settle(100); Assert.False(r.BrewPoison(by).Done); by.Take(Ware.Herb, 4); Assert.True(r.BrewPoison(by).Done); Assert.True(r.BrewPoison(by).Done); Assert.Equal(2, by.Doses);
        Assert.True(r.Poison(by, one)); Assert.True(r.Poison(by, two)); Assert.False(r.Poison(by, one)); Assert.True(one.Poisoned); Assert.Equal(0, r.Hampered(one)); int near = r.NearDeaths;
        r.StepDay(); Assert.True(one.Health < 100); Assert.True(r.Hampered(one) >= Realm.PoisonSlows); one.Take(Ware.Herb, 1); Assert.True(r.Bind(one)); Assert.False(one.Poisoned);
        for (int n = 0; n < Realm.PoisonKills; n++) r.StepDay(); Assert.False(two.Poisoned); Assert.True(r.NearDeaths > near); Assert.Equal(0, one.PoisonedNights);
    }

    /// <summary>A wound slows whoever has it less as their health comes back, and not at all once they are whole.</summary>
    [Fact]
    public void AWoundSlowsLessAsHealthComesBack()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); var who = r.Settle(100); r.GoesDown(who, "blows", Wound.Break);
        who.Restore(Combat.WakesWith); Assert.Equal(Realm.BreakSlows, r.Hampered(who), 6); who.Restore(60); Assert.Equal(Realm.BreakSlows / 2, r.Hampered(who), 6);
        who.Restore(100); Assert.Equal(0, r.Hampered(who), 6); Assert.True(r.WoundLeft(who) > 0);
    }

    /// <summary>Whether a guard can be bought depends on the person: one takes the coin and the place forgets, another remembers who offered.</summary>
    [Fact]
    public void AGuardWhoCanBeBoughtForgetsAndOneWhoCannotRemembersTheFace()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); frames.Skip(World.DaysPerYear * 24 * 3 + 12); var r = frames.Realm; var thief = r.Settle(5000);
        var wronged = typeof(Realm).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).First(m => m.Name == "Wronged" && m.GetParameters() is { Length: 7 } ps && ps[2].ParameterType == typeof(int));
        var calling = typeof(Soul).GetMember("Calling")[0]; void Guard(Soul p) { if (calling is System.Reflection.PropertyInfo prop) prop.SetValue(p, Job.Guard); else ((System.Reflection.FieldInfo)calling).SetValue(p, Job.Guard); }
        bool Grown(Soul p) => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20; var soft = r.Souls.First(p => Grown(p) && p.Nature.Diligent < Realm.TakesCoinBelow); var hard = r.Souls.First(p => Grown(p) && p.Nature.Diligent >= Realm.TakesCoinBelow && r.Families[p.Family].Place != r.Families[soft.Family].Place);
        Assert.Null(r.BribeAsked(thief, soft.Id)); Guard(soft); Guard(hard); Assert.Null(r.BribeAsked(thief, soft.Id)); int easy = r.Families[soft.Family].Place, stern = r.Families[hard.Family].Place;
        wronged.Invoke(r, new object[] { CrimeKind.Theft, thief, soft.Id, 100L, 0L, 1, new List<int> { soft.Id } }); wronged.Invoke(r, new object[] { CrimeKind.Theft, thief, hard.Id, 100L, 0L, 1, new List<int> { hard.Id } });
        Assert.True(r.LookedFor(thief, easy)); long asks = r.BribeAsked(thief, soft.Id)!.Value, had = thief.Coins; Assert.True(r.Bribe(thief, soft.Id).Done); Assert.Equal(had - asks, thief.Coins); Assert.False(r.LookedFor(thief, easy)); Assert.Equal(1, r.Bribes);
        Assert.False(r.Bribe(thief, hard.Id).Done); Assert.Equal(had - asks, thief.Coins); Assert.True(r.SoughtIn(thief).Named >= 1); Assert.True(r.LookedFor(thief, stern));
    }

    /// <summary>A killing is heard before it is paid for: one who saw only clothes proves nothing, three do; a small theft is settled at once.</summary>
    [Fact]
    public void AKillingNotProvenFallsAtTheHearingAndASmallTheftIsSettledAtOnce()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); frames.Skip(World.DaysPerYear * 24 * 3 + 12); var r = frames.Realm; var thief = r.Settle(0);
        var wronged = typeof(Realm).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).First(m => m.Name == "Wronged" && m.GetParameters() is { Length: 7 } ps && ps[2].ParameterType == typeof(int));
        var folk = r.Souls.Where(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20).Take(4).ToList(); int place = r.Families[folk[0].Family].Place;
        void Done(CrimeKind kind, long value, params Soul[] saw) { wronged.Invoke(r, new object[] { kind, thief, folk[3].Id, value, 0L, 0, saw.Select(p => p.Id).ToList() }); r.Wrongs.Last(c => c.By == thief).Told.Add(place); }
        Done(CrimeKind.Killing, 0, folk[0]); Assert.True(r.LookedFor(thief, place)); Assert.Equal((0L, 0), r.Arrest(thief, place)); Assert.False(r.LookedFor(thief, place)); Assert.Contains("not proven", thief.Verdict);
        Done(CrimeKind.Killing, 0, folk[0], folk[1], folk[2]); thief.Verdict = null; Assert.True(r.Arrest(thief, place).Days > 0); Assert.Contains("proven", thief.Verdict);
        Done(CrimeKind.Theft, 10, folk[0]); thief.Verdict = null; Assert.True(r.Arrest(thief, place).Days > 0); Assert.Null(thief.Verdict);
    }
}

public class Papers
{
    /// <summary>A paper is a thing: written, read by whoever holds it, handed on, copied in another's hand by one who has a true one, and fallen with whoever carried it.</summary>
    [Fact]
    public void APaperIsWrittenHandedOnCopiedAndFallsWithItsBearer()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); var ann = r.Settle(0); var bob = r.Settle(0); Assert.False(r.Write(ann, "Bearer may take two sacks.").Done); ann.Take(Ware.Cloth, 1); Assert.True(r.Write(ann, "Bearer may take [two] sacks.").Done);
        var slip = ann.Papers.Single(); Assert.DoesNotContain("[", slip.Text); Assert.False(slip.Forged); Assert.Contains("your own hand", r.Reads(ann, slip)); Assert.True(r.HandPaper(ann, bob, slip.Id)); Assert.Empty(ann.Papers); Assert.DoesNotContain("your own hand", r.Reads(bob, slip));
        // With a true paper of hers to copy from, he writes another in her hand. She knows it is not hers; a practised reader sees it, a green one does not.
        Assert.False(r.Write(bob, "Bearer may take ten sacks.", new Paper()).Done); bob.Take(Ware.Cloth, 1); Assert.Equal(1, bob.Has(Ware.Cloth)); Assert.True(r.Write(bob, "Bearer may take ten sacks.", slip).Done); var fake = bob.Papers.Last(); Assert.True(fake.Forged); Assert.True(r.SeesThrough(ann, fake)); Assert.False(r.SeesThrough(r.Settle(0), fake)); Assert.False(r.SeesThrough(ann, slip));
        // What he carried lies where he fell, papers and all, for whoever picks it up.
        Assert.True(r.TearUp(bob, slip.Id)); var heap = r.Fall(bob, new Point(0, 0), Falls.Everything, true)!; Assert.Empty(bob.Papers); Assert.Contains("paper", r.PickUp(ann, heap).What); Assert.Same(fake, ann.Papers.Single());
        // A will is such a paper. Hers names him while somebody carries it; one he writes in her hand names him too once his hand is good enough for a clerk.
        ann.Take(Ware.Cloth, 3); Assert.True(r.Write(ann, "A note.").Done); var note = ann.Papers.Last(); var cat = r.Settle(0); Assert.True(r.Wills(ann, bob).Done); var will = ann.Papers.Last(); Assert.Same(bob, r.HeirOf(ann)); Assert.True(r.HandPaper(ann, cat, will.Id)); Assert.Same(bob, r.HeirOf(ann)); Assert.True(r.TearUp(cat, will.Id)); Assert.Null(r.HeirOf(ann));
        Assert.True(r.HandPaper(ann, cat, note.Id)); cat.Take(Ware.Cloth, 20); Assert.True(r.Wills(cat, cat, note).Done); Assert.Null(r.HeirOf(ann)); for (int n = 0; n < 8; n++) { r.Write(cat, "Practice."); r.TearUp(cat, cat.Papers.Last().Id); } Assert.True(r.Wills(cat, cat, note).Done); Assert.Same(cat, r.HeirOf(ann));
        Assert.True(r.TearUp(ann, fake.Id)); foreach (var p in cat.Papers.Where(p => p.Wills >= 0).ToArray()) r.TearUp(cat, p.Id); r.TearUp(cat, note.Id);
        // A kept land keeps its papers, and goes on numbering them.
        ann.Take(Ware.Cloth, 1); Assert.True(r.Write(ann, "Bearer may take ten sacks.", null).Done); fake = ann.Papers.Single();
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = ann })); var kept = back.You!.Papers.Single(); Assert.Equal(fake.Text, kept.Text); Assert.False(kept.Forged); back.You.Take(Ware.Cloth, 1); Assert.True(back.Land.Realm.Write(back.You, "More.").Done); Assert.True(back.You.Papers.Last().Id > kept.Id);
    }

    /// <summary>A slip on a stall is honoured by its clerk for whoever brings it; a poor copy is kept and its bearer seen, a good one passes.</summary>
    [Fact]
    public void AClerkGivesGoodsToWhoeverBringsTheKeepersSlipAndCatchesAPoorCopy()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); frames.Skip(World.DaysPerYear * 24 * 3 + 12); var r = frames.Realm; var place = r.Places.First(s => s.Living && s.Market.Seat == s.Id); var ann = r.Settle(100_000); var bob = r.Settle(0);
        ann.Take(Ware.Plank, Realm.StallPlanks); var b = r.OpenBooth(ann, place.Id)!; ann.Take(Ware.Bread, 40); Assert.Equal(40, r.Shelve(b, Ware.Bread, 40)); ann.Take(Ware.Cloth, 3); Assert.True(r.WriteSlip(ann, b, Ware.Bread, 5).Done); var slip = ann.Papers.Last(); Assert.False(r.WriteSlip(bob, b, Ware.Bread, 5).Done);
        Assert.True(r.HandPaper(ann, bob, slip.Id)); Assert.False(r.Redeem(bob, slip.Id, place.Centre).Done); Assert.Single(bob.Papers);      // nobody minds it yet
        typeof(Booth).GetProperty("Clerk")!.SetValue(b, r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20).Id);
        // He copies it first, badly: he has written nothing before. Then he cashes the true one.
        bob.Take(Ware.Cloth, 1); Assert.True(r.WriteSlip(bob, b, Ware.Bread, 5, slip).Done); var fake = bob.Papers.Last(); Assert.True(r.Redeem(bob, slip.Id, place.Centre).Done); Assert.Equal(5, bob.Has(Ware.Bread)); Assert.Equal(35, b.Has(Ware.Bread));
        // Laid beside a true one the copy shows, even to him who made it badly; and a slip on the till pays coins to its bearer.
        ann.Take(Ware.Cloth, 2); Assert.True(r.WriteSlip(ann, b, Ware.Bread, 1).Done); Assert.True(r.HandPaper(ann, bob, ann.Papers.Last().Id)); Assert.Contains("not the same hand", r.Compare(bob, fake, bob.Papers.Last())); Assert.True(r.TearUp(bob, bob.Papers.Last().Id));
        r.MoveCoins(b, 300); Assert.True(r.WriteSlip(ann, b, Realm.CoinSlip, 50).Done); Assert.True(r.HandPaper(ann, bob, ann.Papers.Last().Id)); long purse = bob.Coins; Assert.True(r.Redeem(bob, bob.Papers.Last().Id, place.Centre).Done); Assert.Equal(purse + 50, bob.Coins); Assert.Equal(250, b.Till);
        int wrongs = r.Wrongs.Count; var caught = r.Redeem(bob, fake.Id, place.Centre); Assert.False(caught.Done); Assert.Contains("false", caught.Say); Assert.Empty(bob.Papers); Assert.Equal(wrongs + 1, r.Wrongs.Count); Assert.Equal(35, b.Has(Ware.Bread));
    }
}

public class SightAndHearing
{
    /// <summary>Somebody out of doors sees what is in front of them and only hears what is behind; going low and slow is heard from less far, running from farther.</summary>
    [Fact]
    public void WhoeverStandsBehindSomebodyIsOnlyHeardAndTreadDecidesHowFar()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); frames.Skip(World.DaysPerYear * 24 * 3 + 12); var f = frames.Next(); int found = -1; Point q = default; double facing = 0;
        for (int i = 0; i < f.Count && found < 0; i++) if (frames.Realm.Souls[f.Walkers[i].Id] is { Alive: true, Clan: < 0 } && f.Walkers[i].At(1, out q, out facing, out _) && !frames.WallBetween(q, q)) found = i;
        Assert.True(found >= 0); ref var w = ref f.Walkers[found]; Point Off(double turn, double far) => new(q.X + Math.Cos(facing + turn) * far, q.Y + Math.Sin(facing + turn) * far);
        Assert.True(frames.Notices(in w, 1, Off(0, 12), 12, Stir.Plain) || frames.WallBetween(Off(0, 12), q)); Assert.False(frames.Notices(in w, 1, Off(Math.PI, 12), 12, Stir.Plain)); Assert.True(frames.Notices(in w, 1, Off(Math.PI, 10), 12, Stir.Loud));
        Assert.True(frames.Notices(in w, 1, Off(Math.PI, 4), 12, Stir.Plain)); Assert.False(frames.Notices(in w, 1, Off(Math.PI, 4), 12, Stir.Soft)); Assert.False(frames.Notices(in w, 1, Off(0, 7), 23, Stir.Soft, low: true)); Assert.True(frames.Notices(in w, 1, Off(Math.PI, 4), 12, Stir.Plain, low: true));      // low hides from the eye in the dark, quiet from the ear, and neither does the other's work
        Assert.True(frames.Notices(in w, 1, Off(0, 7), 23, Stir.Soft) || frames.WallBetween(Off(0, 7), q));
    }
}

/// <summary>A place afraid of strangers has its guards ask a toll; the pass is a paper, and a poor copy of one is caught.</summary>
public class Passes
{
    [Fact]
    public void AFrightenedPlaceAsksStrangersForAPassAndAPoorCopyIsKept()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); var ann = r.Settle(100); var bob = r.Settle(0);
        var g = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20 && !(r.PersonOf(ann) is { Family: >= 0 } a && r.Families[a.Family].Place == r.Families[p.Family].Place)); var place = r.Places[r.Families[g.Family].Place];
        var calling = typeof(Soul).GetMember("Calling")[0]; if (calling is System.Reflection.PropertyInfo prop) prop.SetValue(g, Job.Guard); else ((System.Reflection.FieldInfo)calling).SetValue(g, Job.Guard);
        Assert.Null(r.TollAsked(ann, g.Id)); Assert.Null(r.PostOf(place, g.Id)); place.Dread = 0.9; Assert.Equal(Realm.Toll, r.TollAsked(ann, g.Id));
        // Its guards stand post where the road comes in, past the last houses.
        Assert.True(r.PostOf(place, g.Id) is { } post && Map.Distance(post.At, place.Centre) > 10 && Map.Distance(post.Looks, place.Centre) > Map.Distance(post.At, place.Centre)); ann.Take(Ware.Bread, 50); Assert.Equal(Realm.Toll + 10, r.TollAsked(ann, g.Id)); ann.Spend(Ware.Bread, 50);
        Assert.Empty(r.RulesFor(ann, r.Families[r.Souls.First(p => p is { Alive: true, Family: >= 0 } && r.Families[p.Family].Place != place.Id).Family].Place)); Assert.Equal(4, r.RulesFor(ann, place.Id).Count);
        // Paid for, the pass is good and she is left alone for the day.
        long had = r.Families[g.Family].Coins; Assert.True(r.BuyPass(ann, g.Id).Done); Assert.Equal(100 - Realm.Toll, ann.Coins); Assert.Equal(had + Realm.Toll, r.Families[g.Family].Coins); var pass = r.PassFor(ann, place.Id)!; Assert.False(pass.Forged);
        // A first copy by an unpractised hand is caught, kept and held against its bearer.
        ann.Take(Ware.Cloth, 1); Assert.True(r.ForgePass(ann, pass.Id).Done); var copy = ann.Papers.Last(); Assert.True(copy.Forged); Assert.True(r.HandPaper(ann, bob, copy.Id));
        int wrongs = r.Wrongs.Count; Assert.True(r.ShowPass(ann, g.Id).Done); Assert.Null(r.TollAsked(ann, g.Id)); Assert.Equal(wrongs, r.Wrongs.Count);
        // No stranger trades there without a permit; a permit is a pass too, and a poor copy of one is kept.
        Assert.NotNull(r.WhyNoStall(ann, place.Id)); Assert.False(r.BuyPermit(ann, g.Id).Done); typeof(Settler).GetMethod("Pay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)!.Invoke(ann, new object[] { 500L }); Assert.True(r.BuyPermit(ann, g.Id).Done); Assert.Null(r.WhyNoStall(ann, place.Id)); Assert.Null(r.PermitAsked(ann, g.Id));
        var permit = ann.Papers.Last(); ann.Take(Ware.Cloth, 1); Assert.True(r.ForgePass(ann, permit.Id).Done); Assert.True(r.TearUp(ann, permit.Id)); int before = r.Wrongs.Count; Assert.Contains("no guard's hand", r.WhyNoStall(ann, place.Id)); Assert.Equal(before + 1, r.Wrongs.Count); wrongs = r.Wrongs.Count;
        // One of the land's own from another place pays the same toll out of their household's purse; a neighbour does not.
        var away = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20 && r.Families[p.Family].Place != place.Id && r.Families[p.Family].Coins >= Realm.Toll); long theirs = r.Families[away.Family].Coins; Assert.True(r.TollOn(away.Id, g.Id)); Assert.Equal(theirs - Realm.Toll, r.Families[away.Family].Coins);
        Assert.False(r.TollOn(r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p != g && r.Families[p.Family].Place == place.Id).Id, g.Id));
        // A stranger with a weapon out is told to put it up, and it is held against one who does not.
        Assert.False(r.BansArms(ann, g.Id)); typeof(Settler).GetProperty("ArmInHand")!.SetValue(ann, true); Assert.True(r.BansArms(ann, g.Id)); Assert.False(r.ArmedStill(ann, g.Id).Done); Assert.False(r.BansArms(ann, g.Id));
        // By night a place that afraid sends strangers off its streets, and holds it against one who stays, once.
        Assert.False(r.Curfew(ann, g.Id, 12)); Assert.True(r.Curfew(ann, g.Id, 23)); Assert.False(r.OutAfterDark(ann, g.Id, 23).Done); Assert.Equal(CrimeKind.Rule, r.Wrongs[^1].Kind); Assert.False(r.Curfew(ann, g.Id, 23)); wrongs = r.Wrongs.Count;
        if (r.PersonOf(bob) is { Family: >= 0 } b && r.Families[b.Family].Place == place.Id) return;   // he was born there: nobody stops him
        Assert.False(r.ShowPass(bob, g.Id).Done); Assert.Equal(wrongs + 1, r.Wrongs.Count); Assert.Empty(bob.Papers);
    }
}

/// <summary>A trade beside the honest one comes of doing; and anybody may go over the ground of a deed nobody saw.</summary>
public class TradesNobodyGives
{
    [Fact]
    public void WhatIsDoneOftenBecomesATradeAndAThiefTakerFindsWhatWasLeft()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); var thief = r.Settle(0); var finder = r.Settle(0); Assert.Null(r.Underhand(thief));
        typeof(Settler).GetProperty("Liftings")!.SetValue(thief, 12); Assert.Contains("practised cutpurse", r.Underhand(thief));
        var wronged = typeof(Realm).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).First(m => m.Name == "Wronged" && m.GetParameters() is { Length: 7 } ps && ps[2].ParameterType == typeof(int));
        var victims = r.Souls.Where(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20).Take(40).ToList(); int found = 0, days = 0;
        foreach (var v in victims)
        {
            int place = r.Families[v.Family].Place; wronged.Invoke(r, new object[] { CrimeKind.Theft, thief, v.Id, 200L, 0L, 1, new List<int>() }); var c = r.Wrongs[^1]; if (!r.CouldLookInto(finder, place)) continue; days++;
            long had = finder.Coins; var look = r.LookInto(finder, place); Assert.False(r.CouldLookInto(finder, place)); typeof(Settler).GetProperty("LookedInto")!.SetValue(finder, 0);
            if (look.Done) { found++; Assert.True(c.Clue || r.Wrongs.Any(x => x.Clue)); Assert.True(finder.Coins >= had); }
        }
        Assert.True(days > 0); Assert.True(found > 0, "of forty looks one finds something"); Assert.Equal(found, finder.Findings); Assert.Equal(found, r.CluesFound);
    }
}

public class Posts
{
    [Fact]
    public void WhereNobodyIsPaidToWatchTheHouseholdsTakeTurns()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); var r = frames.Realm; var place = r.Places.Where(s => s.Living).OrderByDescending(s => s.People).First();
        List<Soul> Watch() => r.Souls.Where(p => p is { Alive: true, Calling: Job.Guard, Family: >= 0 } && r.Families[p.Family].Place == place.Id).ToList();
        void Days(int most, Func<bool> till, double dread) { for (int day = 0; day < most && !till(); day++) { place.Dread = dread; place.Treasury = 0; frames.Skip(24); } }
        Assert.Empty(Watch());
        // Afraid of strangers and with nothing in its chest, it has one of its own at the watch within the week, for no pay, and by day.
        Days(8, () => Watch().Count > 0, 0.9); var first = Assert.Single(Watch()); Assert.Equal(0, first.Pay); Assert.DoesNotContain(Enumerable.Range(r.Day, 30), d => r.NightWatch(first, d));
        // After four weeks the watch passes to another household, and the first goes back to a trade.
        Days(Realm.WatchTurn + 8, () => Watch().FirstOrDefault() != first, 0.9); var second = Assert.Single(Watch()); Assert.NotEqual(first.Family, second.Family); Assert.NotEqual(Job.Guard, first.Calling);
        // When the fear has passed nobody keeps it.
        Days(8, () => Watch().Count == 0, 0); Assert.Empty(Watch()); Assert.NotEqual(Job.Guard, second.Calling);
    }

    [Fact]
    public void AFrightenedPlaceWithAGuardPutsUpABoardThatHoldsPapers()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); var r = frames.Realm; var ann = r.Settle(100); ann.Take(Ware.Cloth, 1);
        var g = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20); var place = r.Places[r.Families[g.Family].Place];
        var calling = typeof(Soul).GetMember("Calling")[0]; void Posted() { if (calling is System.Reflection.PropertyInfo prop) prop.SetValue(g, Job.Guard); else ((System.Reflection.FieldInfo)calling).SetValue(g, Job.Guard); place.Dread = 0.9; }
        Assert.Empty(r.RulesPosted(place.Id)); Assert.DoesNotContain(r.Works, w => w.Plan == Realm.NoticeBoard);
        for (int day = 0; day < 12 && !place.Works.Exists(w => w.Plan == Realm.NoticeBoard); day++) { Posted(); place.Treasury += 500; frames.Skip(24); }
        // It stands on ground of its own, where no house is or will be.
        Posted(); var board = place.Works.Find(w => w.Plan == Realm.NoticeBoard); Assert.NotNull(board); Assert.True(Map.Distance(board!.Place.At, place.Centre) <= 60 && r.BoardBy(board.Place.At) == board && !r.Houses.Any(h => h.Pitch.Covers(board.Place.At)), "the board stands in a house or out of the place"); Assert.True(r.RulesPosted(place.Id).Count >= 3, "no rules on the board");
        // Whoever comes by may pin a paper up, and anybody may take it down again.
        r.Write(ann, "Lost: one grey mare.", null); int paper = Assert.Single(ann.Papers).Id;
        Assert.False(r.Pin(ann, null, paper)); Assert.True(r.Pin(ann, board, paper)); Assert.Empty(ann.Papers); Assert.Single(board.Pinned);
        // What hangs there is kept with the land.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = ann })).Land.Realm; Assert.Equal("Lost: one grey mare.", Assert.Single(back.BoardBy(board.Place.At)!.Pinned).Text);
        var bob = r.Settle(0); Assert.True(r.Unpin(bob, board, paper)); Assert.Empty(board.Pinned); Assert.Single(bob.Papers);
    }

    [Fact]
    public void AGuardOfAFrightenedPlaceStandsOnTheRoadIn()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); var r = frames.Realm; foreach (var s in r.Places) s.Dread = 0.9;
        var calling = typeof(Soul).GetMember("Calling")[0]; foreach (var g in r.Souls.Where(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && p.Years(r.Day) > 20).GroupBy(p => r.Families[p.Family].Place).Select(x => x.First())) { if (calling is System.Reflection.PropertyInfo prop) prop.SetValue(g, Job.Guard); else ((System.Reflection.FieldInfo)calling).SetValue(g, Job.Guard); }
        int stood = 0;
        // Wherever a guard is at work at one in the afternoon, it is at their post and not in the middle of the place.
        for (int day = 0; day < 4 && stood == 0; day++)
        {
            frames.Skip(24); while (frames.Next().Hour != 13) { }
            foreach (var p in r.Souls) if (p is { Alive: true, Family: >= 0, Acting: Job.Guard, Doing: Doing.Work } && r.PostOf(r.Places[r.Families[p.Family].Place], p.Id) is { } post && frames.Where(p.Id, 0.5) is { Indoors: false } at && Map.Distance(at.At, post.At) < 3) stood++;
        }
        Assert.True(stood > 0, "no guard stood post: " + string.Join("; ", r.Souls.Where(p => p is { Alive: true, Family: >= 0 } && (p.Acting == Job.Guard || p.Calling == Job.Guard)).Take(6).Select(p => $"{p.Calling}/{p.Acting}/{p.Doing} post {r.PostOf(r.Places[r.Families[p.Family].Place], p.Id)?.At} at {frames.Where(p.Id, 0.5)}")) + $" places {r.Places.Count(x => x.Living)} day {r.Day}");
    }
}
