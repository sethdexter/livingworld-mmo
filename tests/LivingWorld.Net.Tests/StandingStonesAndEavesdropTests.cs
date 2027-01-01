using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;
using static SharedFights;
using static SharedLand;

namespace LivingWorld.Net.Tests;

public class StandingStonesAndEavesdropTests
{
    [Fact]
    public void StandingStonesSeedDeterministicallyGrantBloodVisionsAndDrainSoilAcrossKeepingWhenPried()
    {
        var landA = new Land(7, island: true, rich: true);
        var landB = new Land(7, island: true, rich: true);
        Assert.InRange(landA.StandingStones.Count, 5, 9);
        Assert.Equal(landA.StandingStones, landB.StandingStones);
        Assert.All(landA.StandingStones, p => Assert.False(landA.Wet(p)));

        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 7, Island = true, Trolls = true }));
        var r = frames.Realm;
        var who = r.Settle(500);
        var stone = r.Land.StandingStones[0];

        // Seeking a vision within reach costs 25 blood, yields a non-empty sim-grounded omen, and blocks same-day repeat.
        Assert.Equal(100, who.Health);
        var vision = r.SeekVision(who, new Point(stone.X + 1.5, stone.Y));
        Assert.True(vision.Done, vision.Say);
        Assert.Equal(100 - Realm.VisionBloodCost, who.Health);
        Assert.Contains("glimpse", vision.Say);
        Assert.False(r.SeekVision(who, stone).Done);

        // Prying without pick/crowbar fails; with a pick it removes the stone, gives a shard, and permanently drains surrounding soil.
        var cells = LivingWorld.Sim.Land.Round(stone, Realm.StoneDrainRadius).Where(c => r.Land.Kind[c] > Terrain.Brook && r.Land.Soil[c] > 20).ToList();
        Assert.NotEmpty(cells);
        int soilSumBefore = cells.Sum(c => (int)r.Land.Soil[c]);

        Assert.False(r.PryStandingStone(who, stone).Done);
        who.Take(Ware.Pick, 1);
        var pried = r.PryStandingStone(who, new Point(stone.X + 1.0, stone.Y));
        Assert.True(pried.Done, pried.Say);
        Assert.Null(r.StandingStoneAt(stone));
        Assert.Equal(1, who.StoneShards);

        int soilSumAfter = cells.Sum(c => (int)r.Land.Soil[c]);
        Assert.True(soilSumAfter < soilSumBefore * 0.75, $"before={soilSumBefore}, after={soilSumAfter}");

        // Raise a ritual stone elsewhere using the pried fragment, and verify Keeping.Write / Keeping.Read preserves both the ritual site and drained soil.
        Point elsewhere = default;
        for (int i = 0; i < 500; i++)
        {
            var candidate = new Point(stone.X + 250 + i * 15, stone.Y);
            if (!r.Land.Wet(candidate) && r.StandingStoneAt(candidate, 12) == null) { elsewhere = candidate; break; }
        }
        Assert.NotEqual(default, elsewhere);
        var raised = r.RaiseRitualStone(who, elsewhere);
        Assert.True(raised.Done, raised.Say);
        Assert.Equal(0, who.StoneShards);
        Assert.True(r.StandingStoneAt(elsewhere) is { Ritual: true });

        var shown = frames.Next();
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = frames, Shown = shown, You = who }));
        var kr = kept.Land.Realm;
        Assert.Null(kr.StandingStoneAt(stone));
        Assert.True(kr.StandingStoneAt(elsewhere) is { Ritual: true });
        int keptSoilSum = cells.Sum(c => (int)kr.Land.Soil[c]);
        Assert.Equal(soilSumAfter, keptSoilSum);
    }

    [Fact]
    public void RemovedAndRaisedStandingStonesSyncToVisitingClientsOverTellsSeams()
    {
        var (host, a, b, both, ann, _) = Pair();
        using var h = host; using var va = a; using var vb = b;
        var stone = host.Realm.Land.StandingStones[0];
        Assert.Equal(host.Realm.Land.StandingStones, b.Land.StandingStones);

        ann.Take(Ware.Pick, 1);
        Place(host, a, new Point(stone.X + 1.0, stone.Y));
        Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("F  look at the standing stone"), 4));
        a.Do("use");
        Assert.True(Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == "stonepry" && k.Can) == true, 4));
        a.Do("stonepry");
        Assert.True(Until(host, both, () => b.Land.RemovedStandingStones.Contains(0) && a.About.Count >= 0, 4));

        var site = new Point(stone.X + 20, stone.Y);
        if (host.Realm.Land.Wet(site)) site = new Point(stone.X, stone.Y + 20);
        Place(host, a, site);
        Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == "stoneraise" && k.Can) == true, 4);
        if (a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == "stoneraise" && k.Can) != true)
        {
            a.Do("here");
            Assert.True(Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == "stoneraise" && k.Can) == true, 4));
        }
        a.Do("stoneraise");
        Assert.True(Until(host, both, () => b.Land.RitualStones.Count == 1, 4));
        Assert.InRange(Map.Distance(b.Land.RitualStones[0], site), 0, 0.1);
    }

    [Fact]
    public void CrouchingOrSneakingAtAClosedDoorwayEavesdropsOnWhispersAndPlainTalkInside()
    {
        var (host, a, b, both, ann, bob) = Pair();
        using var h = host; using var va = a; using var vb = b;
        foreach (var s in host.Realm.Places) typeof(Settlement).GetProperty("BuildAsk")!.SetValue(s, 0);

        int x = 0, z = 0; var c = a.At;
        for (int i = 0; i < 1600; i++)
        {
            x = (int)Math.Round((c.X + i % 40 * 6) / 2) * 2;
            z = (int)Math.Round((-c.Y + i / 40 * 6) / 2) * 2;
            bool free = true;
            for (int dx = -5; dx <= 5 && free; dx++) for (int dz = -5; dz <= 5 && free; dz++)
                free = host.Realm.WhyNotBuild(ann, new(x + dx, -(z + dz))) == null;
            if (free) break;
        }

        Place(host, a, new(x + 1, -(z + 5)));
        Place(host, b, new(x + 3, -(z + 5)));
        ann.Take(Stuff.Plank, 30);
        Assert.True(Until(host, both, () => a.Stands.Planks == ann.Has(Stuff.Plank)));
        // Build a closed wall with a closed door on the south/north edge at (x+1, -z).
        a.PutUp(a.Who, "floor_plank", x + 1, z + 1, 0, 0);
        a.PutUp(a.Who, "wall_timber", x - 1, z, 0, 0);
        a.PutUp(a.Who, "wall_timber_door", x + 1, z, 0, 0);
        a.PutUp(a.Who, "wall_timber", x + 3, z, 0, 0);
        Assert.True(Until(host, both, () => a.Built.Values.Sum(l => l.Lot.Pieces.Count) == 4));

        // Place speaker A inside the shut room and listener B just outside the shut door (~1.8 m apart across the closed door).
        var insideSpot = new Point(x + 1, -(z + 1));
        var outsideDoor = new Point(x + 1, -z + 0.8);
        Place(host, a, insideSpot);
        Place(host, b, outsideDoor);
        b.Stand(outsideDoor, 0, (float)(-Math.PI / 2), Gait.Stand);
        Until(host, both, () => false, 0.5);

        var heard = new List<(int Loud, string Text)>();
        b.Spoke += (who, loud, text) => { if (who != 0) heard.Add((loud, text)); };

        // Standing upright outside the closed door: whisper inside does NOT pass the wall/closed door.
        a.Say("/w secret ledger under the hearthstone");
        Until(host, both, () => false, 0.6);
        Assert.Empty(heard);

        // Crouching at the closed doorway: whisper inside passes through (muffled), and plain talk comes through unbroken!
        b.Stand(outsideDoor, 0, (float)(-Math.PI / 2), Gait.Crouch);
        Until(host, both, () => false, 0.4);

        a.Say("/w secret ledger under the hearthstone");
        Assert.True(Until(host, both, () => heard.Any(m => m.Loud == 0), 4));

        heard.Clear();
        const string plainSentence = "Meet the Guildmaster at the north bridge before dawn tomorrow";
        a.Say(plainSentence);
        Assert.True(Until(host, both, () => heard.Any(m => m.Loud == 1), 4));
        Assert.Equal(plainSentence, heard.First(m => m.Loud == 1).Text);
    }
}
