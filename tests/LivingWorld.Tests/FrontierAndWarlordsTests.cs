using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class FrontierAndWarlordsTests
{
    [Fact]
    public void DepletingWildGameTriggersPackMigrationAndShiftsLivestockPressure()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Wolves = true, Trolls = false });
        r.RunDays(World.DaysPerYear);
        Assert.NotEmpty(r.Packs);

        var target = r.Places.Where(s => s.Living).OrderByDescending(s => s.Families.Sum(i => r.Families[i].Herd)).First();
        foreach (int i in target.Families)
            if (!r.Families[i].Gone) r.Families[i].Herd = Math.Max(r.Families[i].Herd, 18);

        var pack = r.Packs.OrderBy(p => Map.Distance(p.Den, target.Centre)).First();
        // Place pack ~3.3 km away from target so it is outside raid range (3 km) before migrating, then strip wild game across nearby cells.
        double angle = Math.Atan2(pack.Den.Y - target.Centre.Y, pack.Den.X - target.Centre.X);
        Point startDen = default;
        for (int k = 0; k < 24; k++)
        {
            double a = angle + k * 0.26;
            Point cand = new(target.Centre.X + 3350 * Math.Cos(a), target.Centre.Y + 3350 * Math.Sin(a));
            if (Land.At(cand) >= 0 && !r.Land.Wet(cand) && Math.Abs(cand.X) < 7500 && Math.Abs(cand.Y) < 7500)
            {
                startDen = cand;
                break;
            }
        }
        Assert.NotEqual(default, startDen);
        pack.Den = startDen;
        pack.At = startDen;
        pack.Fed = 0.35;
        pack.MigratedOn = -99;

        for (int s = 0; s < WildStock.Side * WildStock.Side; s++)
            r.WildStock.Take(Wild.Game, s, 1e9);

        int killsBefore = r.WolfKills;
        bool migrated = false;
        for (int d = 0; d < 20; d++)
        {
            for (int s = 0; s < WildStock.Side * WildStock.Side; s++)
                r.WildStock.Take(Wild.Game, s, 1e9);
            r.StepDay();
            if (Map.Distance(pack.Den, startDen) >= 1200) migrated = true;
            if (migrated && r.WolfKills > killsBefore) break;
        }

        Assert.True(migrated, $"Expected pack den to migrate 1.2-3.5 km from {startDen}, stayed at {pack.Den}");
        Assert.InRange(Map.Distance(pack.Den, startDen), 1200, 3500);
        Assert.True(pack.MigratedOn >= 0);
        Assert.True(Map.Distance(pack.Den, target.Centre) < Map.Distance(startDen, target.Centre));
        Assert.True(r.WolfKills > killsBefore || r.Places.Any(s => s.Wolfed > 0), "Displaced hungry wolves should increase livestock raids near grazing herds");
    }

    [Fact]
    public void TrollClanCrownsWarlordOccupiesMineBlocksMiningClearsAndReclaims()
    {
        var r = new Realm(new RealmOptions { Seed = 4, Trolls = true, Wolves = false });
        r.RunDays(30);
        var clan = r.Clans.First(c => !c.Folk && c.Living && c.Members.Count >= 6);
        foreach (int i in clan.Members.Where(i => r.Souls[i].Years(r.Day) >= 14).Take(6))
            r.Souls[i].Calling = Job.Warrior;
        clan.Food = 2; // hungry enough that warriors keep their clubs

        // Pick an undefended rich ore seam near a living settlement and move camp within 1.8 km of it.
        var seam = r.Land.Seams.Where(s => s.Ore && s.Left > 2000 && r.Places.Any(p => p.Living && Map.Distance(p.Centre, s.At) < 4000))
            .OrderBy(s => r.Places.Where(p => p.Living).Min(p => Math.Abs(Map.Distance(p.Centre, s.At) - 2200)))
            .First();
        Point camp = default;
        for (int k = 0; k < 36; k++)
        {
            double a = k * (2 * Math.PI / 36);
            Point cand = new(seam.At.X + 1800 * Math.Cos(a), seam.At.Y + 1800 * Math.Sin(a));
            if (Land.At(cand) >= 0 && !r.Land.Wet(cand) && Math.Abs(cand.X) < 7500 && Math.Abs(cand.Y) < 7500)
            {
                camp = cand;
                break;
            }
        }
        Assert.NotEqual(default, camp);
        clan.Camp = camp;
        clan.Lurk = null;
        clan.Stronghold = null;
        clan.StrongholdKind = "";
        clan.WarlordPlusOne = 0;

        r.RunDays(15);

        int warlord = r.WarlordOf(clan);
        Assert.True(warlord >= 0, "Strong troll clan should crown a warlord");
        Assert.Equal(warlord + 1, clan.WarlordPlusOne);
        Assert.NotNull(clan.Stronghold);
        Assert.Contains(clan.StrongholdKind, new[] { "mine", "bridge", "ruin" });
        Assert.NotNull(clan.Lurk);
        Assert.Contains(warlord, clan.Lurk!.Members);

        // Ensure mine occupation blocks peaceful player mining within 35 m.
        clan.Stronghold = seam.At;
        clan.StrongholdKind = "mine";
        clan.Lurk.At = seam.At;
        var miner = r.Settle(500);
        miner.Take(Ware.Pick, 1);
        double leftBefore = seam.Left;
        string blocked = r.Mines(miner, seam.At, new List<int>());
        Assert.Contains("warlord", blocked, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(leftBefore, seam.Left);

        // Also check Prospects surfaces the warlord threat near a village.
        var nearPlace = r.Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, seam.At)).First();
        if (Map.Distance(nearPlace.Centre, seam.At) < 7900)
        {
            var threats = r.Threats(nearPlace.Id);
            Assert.Contains(threats, t => t.Clan == clan.Id && t.Road);
        }

        // Slaying the warlord clears the stronghold and re-opens the mine for peaceful mining.
        long loot = r.Slay(miner, warlord);
        Assert.True(loot >= 0);
        Assert.Null(clan.Stronghold);
        Assert.Equal("", clan.StrongholdKind);
        Assert.Equal(0, clan.WarlordPlusOne);

        string dug = r.Mines(miner, seam.At, new List<int>());
        Assert.Contains("bring up", dug, StringComparison.OrdinalIgnoreCase);
        Assert.True(seam.Left < leftBefore);

        // Left undefended, the surviving clan crowns a new warlord and reclaims territory.
        r.RunDays(15);
        int nextWarlord = r.WarlordOf(clan);
        Assert.True(nextWarlord >= 0 && nextWarlord != warlord);
        Assert.NotNull(clan.Stronghold);
        Assert.NotEmpty(clan.StrongholdKind);
    }

    [Fact]
    public void KeepingRoundTripPreservesMigrationAndWarlordStrongholdState()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 2, Wolves = true, Trolls = true }));
        var r = frames.Realm;
        frames.Skip(24 * 15);
        var shown = frames.Next();

        var pack = r.Packs.First();
        pack.MigratedOn = r.Day - 3;

        var clan = r.Clans.First(c => !c.Folk && c.Living);
        int lord = clan.Members.First(i => r.Souls[i].Years(r.Day) >= 14);
        clan.WarlordPlusOne = lord + 1;
        Point hold = r.Land.Seams.First(s => s.Ore).At;
        clan.Stronghold = hold;
        clan.StrongholdKind = "mine";
        clan.Lurk = new Lair { At = hold, Since = r.Day - 2 };
        clan.Lurk.Members.Add(lord);

        byte[] bytes = Keeping.Write(new Kept { Land = frames, Shown = shown, Seed = r.Options.Seed });
        var loaded = Keeping.Read(bytes);
        var r2 = loaded.Land.Realm;

        var pack2 = r2.Packs.First(p => p.Id == pack.Id);
        Assert.Equal(pack.MigratedOn, pack2.MigratedOn);

        var clan2 = r2.Clans[clan.Id];
        Assert.Equal(lord + 1, clan2.WarlordPlusOne);
        Assert.Equal(hold, clan2.Stronghold);
        Assert.Equal("mine", clan2.StrongholdKind);
        Assert.Equal(lord, r2.WarlordOf(clan2));
    }
}
