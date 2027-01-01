using LivingWorld.Sim;
using Xunit;

public class TradesSeen
{
    /// <summary>Whoever saws for a living is out in the yard at it for most of the day, where anybody who goes by can see them.</summary>
    [Fact]
    public void Sawyers_work_where_they_can_be_seen()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })) { HourSeconds = 600 }; frames.Skip(24 * World.DaysPerYear * 4); var r = frames.Realm; int seen = 0, hidden = 0;
        for (int d = 0; d < 12; d++)
        {
            for (int h = 0; h < 24; h++)
            {
                var f = frames.Next(); if (f.Hour is < 9 or > 15) continue;
                for (int i = 0; i < f.Count; i++)
                {
                    var w = f.Walkers[i]; var p = r.Souls[w.Id]; if (w.Job != Job.Sawyer || p.Clan >= 0 || !p.AtHome || r.Works.Any(x => x.Owner == p.Family && x.Plan == "sawmill")) continue;
                    if (w.At(0.5, out _, out _, out _)) { if (w.WorksAt(0.5)) seen++; } else if (w.Inside(0.5, 1 / 780.0, out var nook, out _) && nook.Works) hidden++;
                }
            }
            frames.Skip(24 * 3);
        }
        Assert.True(seen > 20 && seen > 4 * hidden, $"{seen} hours in the yard, {hidden} within doors");
    }
}

public class TradesPlayed
{
    [Fact]
    public void VillagersOnlyBringHomeTheLastOfASeam()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Island = true });
        var s = r.Places.First(v => v.Living);
        var f = r.Families[s.Families.First()]; var worker = r.Souls[f.Members.First()];
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var toil = typeof(Realm).GetMethod("Toil", flags)!;
        foreach (var (job, ware) in new[] { (Job.Miner, Ware.Ore), (Job.Quarryman, Ware.Stone) })
        {
            var seam = new Land.Seam { At = s.Centre, Left = 0.5, Initial = 1, Ore = job == Job.Miner };
            r.Land.Seams.Add(seam);
            typeof(Realm).GetMethod("Survey", flags)!.Invoke(r, new object[] { s });
            double had = f.Stock[(int)ware];
            Assert.True((bool)toil.Invoke(r, new object[] { worker, f, s, job, 1d })!);
            Assert.Equal(0, seam.Left);
            Assert.Equal(had + 0.5, f.Stock[(int)ware], 5);
        }
    }

    [Fact]
    public void MiningOnlyTakesWhatFitsAndStopsWhenFull()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); var who = r.Settle();
        var seam = r.Land.Seams.First(s => s.Ore && s.Left > 5);
        who.Take(Ware.Pick, 1);
        who.Take(Ware.Ore, who.RoomFor(Ware.Ore) - 1);
        Assert.Equal(1, who.RoomFor(Ware.Ore));
        double left = seam.Left; int had = who.Has(Ware.Ore);
        r.Mines(who, seam.At, new());
        Assert.Equal(had + 1, who.Has(Ware.Ore));
        Assert.Equal(left - 1, seam.Left);
        var before = (who.Coins, who.DayLeft(r.Day), who.CraftSkill(Job.Miner), seam.Left);
        r.Mines(who, seam.At, new());
        Assert.Equal(before, (who.Coins, who.DayLeft(r.Day), who.CraftSkill(Job.Miner), seam.Left));
    }

    [Fact]
    public void ClayLeftInThePitIncludesWhatDidNotFit()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Island = true }); var who = r.Settle();
        var pit = r.Land.Pits.First(); int stretch = WildStock.Of(pit);
        who.Take(Ware.Spade, 1);
        who.Take(Ware.Clay, who.RoomFor(Ware.Clay) - 1);
        Assert.Equal(1, who.RoomFor(Ware.Clay));
        double left = r.WildStock.Left(Wild.Clay, stretch); int had = who.Has(Ware.Clay);
        r.DigsClay(who, pit);
        Assert.Equal(had + 1, who.Has(Ware.Clay));
        Assert.Equal(left - 1, r.WildStock.Left(Wild.Clay, stretch));
    }

    /// <summary>A played person can do the quarryman's and the charcoal burner's work, as villagers do.</summary>
    [Fact]
    public void A_player_breaks_stone_and_burns_charcoal()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); var who = r.Settle();
        var rock = r.Land.Seams.First(s => !s.Ore && s.Left > 3); double had = rock.Left; r.Quarries(who, rock.At, new());
        Assert.Equal(1, who.Has(Ware.Stone)); Assert.Equal(had - 1, rock.Left);
        who.Take(Ware.Pick, 1); r.Quarries(who, rock.At, new());
        Assert.Equal(3, who.Has(Ware.Stone)); Assert.Equal(had - 3, rock.Left);
        who.Take(Ware.Log, 1); r.BurnsCharcoal(who); Assert.Equal(0, who.Has(Ware.Log)); Assert.Equal(2, who.Has(Ware.Charcoal));
    }
}
