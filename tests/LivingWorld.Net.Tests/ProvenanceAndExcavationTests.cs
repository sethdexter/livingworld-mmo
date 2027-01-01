using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;
using static SharedFights;
using static SharedLand;

namespace LivingWorld.Net.Tests;

public class ProvenanceAndExcavationTests
{
    static void BoostSkill(Settler who, Job job, int targetLevel)
    {
        for (int i = 0; i < 400 && Mastery.Level(who.CraftSkill(job)) < targetLevel; i++)
            who.Practise(job, 0.08);
        Assert.True(Mastery.Level(who.CraftSkill(job)) >= targetLevel);
    }

    [Fact]
    public void MaterialBatchesRecordRegionalProvenanceBlendOnCrossRegionMixingAndPersistAcrossKeeping()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 4, Island = true, Trolls = false }));
        var r = frames.Realm;
        Assert.True(r.Places.Count >= 2);
        var townA = r.Places[0];
        var townB = r.Places[1];

        var novice = r.Settle(500);
        var expert = r.Settle(500);
        BoostSkill(expert, Job.Smith, Realm.ProvenanceReadLevel);

        // Pick a dry upland rock cell near townA and a marsh/lowland cell near townB so environmental qualities differ naturally.
        Point siteA = townA.Centre, siteB = townB.Centre;
        float bestQ = -1f, worstQ = 99f;
        foreach (int c in LivingWorld.Sim.Land.Round(townA.Centre, 1200))
        {
            var pt = LivingWorld.Sim.Land.Middle(c);
            if (r.NearestPlace(pt) != townA.Id) continue;
            float q = r.EnvironmentalQuality(Ware.Ore, pt);
            if (q > bestQ) { bestQ = q; siteA = pt; }
        }
        foreach (int c in LivingWorld.Sim.Land.Round(townB.Centre, 1200))
        {
            var pt = LivingWorld.Sim.Land.Middle(c);
            if (r.NearestPlace(pt) != townB.Id) continue;
            float q = r.EnvironmentalQuality(Ware.Ore, pt);
            if (q < worstQ) { worstQ = q; siteB = pt; }
        }

        // Record unmixed batch from region A on both novice and expert.
        Assert.Equal(2, expert.Take(Ware.Ore, 2));
        r.RecordBatch(expert, Ware.Ore, siteA, 2, qualityBonus: 0.12f);
        var batchA = expert.BatchOf(Ware.Ore);
        Assert.NotNull(batchA);
        Assert.Equal(townA.Id + 1, batchA!.Value.SourcePlusOne);
        Assert.InRange(batchA.Value.Quality, 0.75f, 1.25f);

        Assert.Equal(2, novice.Take(Ware.Ore, 2));
        r.RecordBatch(novice, Ware.Ore, siteA, 2, qualityBonus: 0.12f);

        // Expert reads exact purity and regional provenance; novice does not recognise region.
        string expertRead = r.InspectBatch(expert, Ware.Ore);
        string noviceRead = r.InspectBatch(novice, Ware.Ore);
        Assert.Contains(townA.Name, expertRead);
        Assert.DoesNotContain(townA.Name, noviceRead);

        // ApplyBatchToMark transfers provenance and quality adjustment onto a weapon Mark.
        var mark = new Mark { Arm = Arm.Spear, Maker = "Test", Place = townB.Id, Flaw = 0.25f };
        r.ApplyBatchToMark(expert, Ware.Ore, mark);
        Assert.Equal(townA.Id, mark.Source);
        Assert.True(mark.Flaw < 0.25f);

        // Mixing stock from region B blends quality weighted by count and clears SourcePlusOne = 0!
        float qA = batchA.Value.Quality;
        float qB = Math.Clamp(r.EnvironmentalQuality(Ware.Ore, siteB) - 0.10f, 0.75f, 1.25f);
        Assert.Equal(2, expert.Take(Ware.Ore, 2));
        r.RecordBatch(expert, Ware.Ore, siteB, 2, qualityBonus: -0.10f);

        var mixed = expert.BatchOf(Ware.Ore);
        Assert.NotNull(mixed);
        Assert.Equal(0, mixed!.Value.SourcePlusOne);
        Assert.Equal((qA * 2 + qB * 2) / 4f, mixed.Value.Quality, 3);
        string mixedRead = r.InspectBatch(expert, Ware.Ore);
        Assert.DoesNotContain(townA.Name, mixedRead);
        Assert.DoesNotContain(townB.Name, mixedRead);
        Assert.Contains("mixed", mixedRead);

        // Verify Keeping.Write / Keeping.Read round-trip preserves Dictionary<Ware, (int, float)> _batches!
        var shown = frames.Next();
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = frames, Shown = shown, You = expert }));
        var keptBatch = kept.You!.BatchOf(Ware.Ore);
        Assert.NotNull(keptBatch);
        Assert.Equal(0, keptBatch!.Value.SourcePlusOne);
        Assert.Equal(mixed.Value.Quality, keptBatch.Value.Quality, 4);
    }

    [Fact]
    public void UnshoredDeepExcavationCavesInDamagesNearbyBuildingsWhileShoringPreventsCollapseAndHandlesBadAirAndFlooding()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 5, Island = true, Trolls = false }));
        var r = frames.Realm;
        var town = r.Places[0];

        // Find a dry spot well away from water (>= 30 m from any wet/marsh cell) for controlled structural & gas testing.
        Point drySite = default;
        for (int i = 0; i < 2000; i++)
        {
            var pt = new Point(town.Centre.X + 40 + (i % 40) * 8, town.Centre.Y + 40 + (i / 40) * 8);
            bool anyWet = false;
            for (int rad = 0; rad <= 24 && !anyWet; rad += 3)
                for (int k = 0; k < 16 && !anyWet; k++)
                {
                    var probe = new Point(pt.X + rad * Math.Cos(k * Math.PI / 8), pt.Y + rad * Math.Sin(k * Math.PI / 8));
                    if (r.Land.Wet(probe) || r.Land.KindAt(probe) == Terrain.Marsh) anyWet = true;
                }
            if (!anyWet && r.StormOn(pt, r.Day) == null && r.SkyAt(pt, r.Day * 24.0 + 12).Storm <= 0.35) { drySite = pt; break; }
        }
        Assert.NotEqual(default, drySite);

        var digger = r.Settle(500);
        digger.Take(Ware.Pick, 1);
        digger.Take(Ware.Spade, 1);

        // Place a player Stead and a village Structure within 10 m of drySite to verify cave-in subsidence damage!
        var steadSquare = new Point(Math.Floor((drySite.X + 4) / 2) * 2 + 1, Math.Floor(drySite.Y / 2) * 2 + 1);
        r.SetBuilt(digger, new[] { steadSquare }, timber: 20);
        var stead = r.SteadOf(digger)!;
        Assert.Equal(0, stead.Worn);

        var nearbyWork = new Structure
        {
            Id = 999, Settlement = town.Id, Plan = "watchtower",
            Place = new Plot(new Point(drySite.X - 5, drySite.Y), 0, 0),
            Pieces = 10, Planks = 10, NeedPlanks = 10, Stone = 10, NeedStone = 10, Days = 5, NeedDays = 5
        };
        r.Works.Add(nearbyWork);

        // Dig unshored to depth 1, 2, 3 -> guaranteed cave-in by depth 3 (Depth >= Props + 3), hurting digger and causing subsidence!
        Assert.True(r.DigExcavation(digger, drySite).Done);
        var ex = r.ExcavationAt(drySite);
        Assert.NotNull(ex);
        Assert.Equal(1, ex!.Depth);

        for (int step = 0; step < 3 && !ex.Collapsed; step++)
        {
            r.RunDays(1); // restore daily work budget
            r.DigExcavation(digger, drySite);
        }
        Assert.True(ex.Collapsed);
        Assert.True(digger.Health < 100);
        Assert.True(stead.Worn > 0, "Expected cave-in subsidence to increase nearby Stead.Worn");
        Assert.True(nearbyWork.Cracked > 0, "Expected cave-in subsidence to crack nearby stone Structure");

        // Blocked while collapsed; ClearCollapse restores access.
        r.RunDays(1);
        Assert.False(r.DigExcavation(digger, drySite).Done);
        var cleared = r.ClearCollapse(digger, drySite);
        Assert.True(cleared.Done, cleared.Say);
        Assert.False(ex.Collapsed);

        // Now test a properly shored shaft dug to depth 3: pit-props prevent cave-in, and depth 3 accumulates BadAir + torch firedamp flash!
        var shoredSite = new Point(drySite.X + 18, drySite.Y);
        digger.Restore(100);
        digger.Take(Ware.Plank, 10);
        digger.Take(Ware.Hammer, 1);

        r.RunDays(1);
        Assert.True(r.DigExcavation(digger, shoredSite).Done); // Depth 1
        Assert.True(r.ShoreExcavation(digger, shoredSite).Done); // Props 1
        Assert.True(r.ShoreExcavation(digger, shoredSite).Done); // Props 2

        r.RunDays(1);
        Assert.True(r.DigExcavation(digger, shoredSite).Done); // Depth 2 (Props 2 -> safe)
        Assert.True(r.ShoreExcavation(digger, shoredSite).Done); // Props 3

        r.RunDays(1);
        var dug3 = r.DigExcavation(digger, shoredSite); // Depth 3 (Props 3 -> safe from cave-in, accumulates BadAir)
        Assert.True(dug3.Done, dug3.Say);
        var shoredEx = r.ExcavationAt(shoredSite)!;
        Assert.False(shoredEx.Collapsed);
        Assert.Equal(3, shoredEx.Depth);
        Assert.Equal(3, shoredEx.Props);
        Assert.True(shoredEx.BadAir);

        // Entering/digging bad air with an open lit torch triggers a firedamp flash (hurts digger, puts out torch, clears gas).
        digger.Take(Ware.Log, 1);
        r.Torch(digger, Arm.None);
        Assert.True(digger.TorchLit && !digger.ByLantern);
        int healthBeforeFlash = digger.Health;
        var flash = r.DigExcavation(digger, shoredSite);
        Assert.True(flash.Done);
        Assert.Contains("firedamp", flash.Say);
        Assert.True(digger.Health < healthBeforeFlash);
        Assert.False(digger.TorchLit);
        Assert.False(shoredEx.BadAir);

        // Re-trigger BadAir at depth 4 with a horn lantern: no firedamp explosion, and VentExcavation clears it safely!
        r.RunDays(1);
        digger.Take(Ware.Lantern, 1);
        digger.Take(Ware.Candle, 1);
        r.Torch(digger, Arm.None);
        Assert.True(digger.TorchLit && digger.ByLantern);
        int healthWithLantern = digger.Health;
        Assert.True(r.DigExcavation(digger, shoredSite).Done); // Depth 4 (Props 3 -> unsupported == 1, safe!)
        Assert.Equal(healthWithLantern, digger.Health);
        Assert.True(shoredEx.BadAir);
        var vented = r.VentExcavation(digger, shoredSite);
        Assert.True(vented.Done, vented.Say);
        Assert.False(shoredEx.BadAir);

        // Test wet-ground flooding at Depth >= 2 and bailing with a pot.
        Point wetBank = default;
        for (int c = 0; c < r.Land.Kind.Length; c++)
        {
            if (r.Land.Kind[c] <= Terrain.Brook) continue;
            var pt = LivingWorld.Sim.Land.Middle(c);
            if (r.Land.Wet(pt)) continue;
            if (LivingWorld.Sim.Land.Beside(c).Any(n => r.Land.Kind[n] is Terrain.River or Terrain.Brook))
            {
                if (r.ExcavationAt(pt, 12) == null) { wetBank = pt; break; }
            }
        }
        Assert.NotEqual(default, wetBank);
        digger.Take(Ware.Plank, 4);
        digger.Take(Ware.Pot, 1);
        r.RunDays(1);
        Assert.True(r.DigExcavation(digger, wetBank).Done); // Depth 1
        Assert.True(r.ShoreExcavation(digger, wetBank).Done); // Props 1
        r.RunDays(1);
        var floodDig = r.DigExcavation(digger, wetBank); // Depth 2 near water -> Flooded!
        Assert.True(floodDig.Done, floodDig.Say);
        var wetEx = r.ExcavationAt(wetBank)!;
        Assert.True(wetEx.Flooded);
        Assert.False(r.DigExcavation(digger, wetBank).Done);
        var bailed = r.BailExcavation(digger, wetBank);
        Assert.True(bailed.Done, bailed.Say);
        Assert.False(wetEx.Flooded);

        // Keeping round-trip preserves all excavations and their states.
        var shown = frames.Next();
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = frames, Shown = shown, You = digger }));
        var keptEx = kept.Land.Realm.ExcavationAt(shoredSite);
        Assert.NotNull(keptEx);
        Assert.Equal(4, keptEx!.Depth);
        Assert.Equal(3, keptEx.Props);
    }

    [Fact]
    public void ExcavationsAndStockInspectionSyncLiveOverNetworkViaDealingsAndTellsSeams()
    {
        var (host, a, b, both, ann, _) = Pair();
        using var h = host; using var va = a; using var vb = b;

        // Find a dry spot near player A.
        Point site = a.At;
        for (int i = 0; i < 200; i++)
        {
            var candidate = new Point(a.At.X + 8 + i * 3, a.At.Y);
            if (!host.Realm.Land.Wet(candidate) && host.Realm.StandingStoneAt(candidate, 8) == null) { site = candidate; break; }
        }
        Place(host, a, site);
        ann.Take(Ware.Pick, 1);
        ann.Take(Ware.Hammer, 1);
        ann.Take(Ware.Plank, 4);
        BoostSkill(ann, Job.Quarryman, Realm.ProvenanceReadLevel);

        Until(host, both, () => false, 0.3);
        a.Do("here");
        Assert.True(Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == "excdig" && k.Can) == true, 4));
        a.Do("excdig");

        // Verify Tells.Seams syncs the new excavation to client B's Land.Excavations!
        Assert.True(Until(host, both, () => b.Land.Excavations.Count == 1 && b.Land.Excavations[0].Depth == 1, 4));
        Assert.InRange(Map.Distance(b.Land.Excavations[0].At, site), 0, 0.1);

        // Shore with planks via HerePage and verify Props == 1 syncs to client B!
        Assert.True(Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == "excshore" && k.Can) == true, 4));
        a.Do("excshore");
        Assert.True(Until(host, both, () => b.Land.Excavations[0].Props == 1, 4));

        // Open CarriedPage and inspect the excavated stone batch!
        string? told = null;
        a.Told += t => told = t;
        a.Do("carried");
        string inspectId = $"inspectstock:{(int)Ware.Stone}";
        Assert.True(Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == inspectId && k.Can) == true, 4));
        a.Do(inspectId);
        Assert.True(Until(host, both, () => told != null && told.Contains("stone"), 4), told ?? "no inspection message");
    }

    [Fact]
    public void ProspectDriveTraverseAndSapTunnelWorkEndToEnd()
    {
        var r = new Realm(new RealmOptions { Seed = 7 });
        var who = r.Settle(2000);
        who.Take(Ware.Pick, 1);
        who.Take(Ware.Hammer, 1);
        who.Take(Ware.Axe, 1);
        who.Take(Ware.Plank, 20);
        Point a = new(r.Places[0].Centre.X + 20, r.Places[0].Centre.Y + 20);
        for (int i = 0; i < 80 && r.Land.Wet(a); i++) a = new(a.X + 4, a.Y);
        Point b = new(a.X + 12, a.Y);
        for (int i = 0; i < 80 && r.Land.Wet(b); i++) b = new(b.X + 4, b.Y);

        // Prospecting reads the ground without failing.
        string prospect = r.ProspectGround(who, a);
        Assert.Contains("sound the ground", prospect);

        // Sink and shore two shafts 12+ m apart to depth 2 with 2+ props each.
        Assert.True(r.DigExcavation(who, a).Done);
        Assert.True(r.ShoreExcavation(who, a).Done);
        Assert.True(r.DigExcavation(who, a).Done);
        Assert.True(r.ShoreExcavation(who, a).Done);
        r.StepDay();
        Assert.True(r.DigExcavation(who, b).Done);
        Assert.True(r.ShoreExcavation(who, b).Done);
        Assert.True(r.DigExcavation(who, b).Done);
        Assert.True(r.ShoreExcavation(who, b).Done);
        r.StepDay();

        // Drive tunnel linking A and B.
        var driven = r.DriveTunnel(who, a);
        Assert.True(driven.Done, driven.Say);
        var exA = r.ExcavationAt(a)!;
        var exB = r.ExcavationAt(b)!;
        Assert.Equal(exB.Id, exA.TunnelToId);
        Assert.Equal(exA.Id, exB.TunnelToId);

        // Traverse from A to B.
        var tr = r.TraverseTunnel(who, a);
        Assert.True(tr.Done, tr.Say);
        Assert.InRange(Map.Distance(tr.To, exB.At), 0, 0.1);

        // Sieging/sapping collapses both ends.
        var sap = r.SapTunnel(who, a, new List<int>());
        Assert.True(sap.Done, sap.Say);
        Assert.True(exA.Collapsed);
        Assert.True(exB.Collapsed);
        Assert.Equal(0, exA.Props);
        Assert.Equal(0, exB.Props);
    }
}
