using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class FaithsTrialsAndArsonTests
{
    static (RealmFrames Frames, Settlement Seat, Settler Leader) SetupLandWithLeader()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false }));
        var r = frames.Realm;
        r.RunDays(60);

        Settler? leader = null;
        Settlement? seat = null;
        for (int k = 0; k < 20 && seat == null; k++)
        {
            var cand = r.SettleAsChild();
            if (cand == null) break;
            r.GrowUp(cand);
            r.Acclaim(cand);
            if (r.LedBy(cand) is { Living: true } led && led.Market.Seat == led.Id && led.Families.Count >= 5)
            {
                leader = cand;
                seat = led;
            }
        }
        Assert.NotNull(seat);
        return (frames, seat!, leader!);
    }

    static Bench GiveCandleTable(Realm r, Settler priest, Settlement s)
    {
        var c = s.Centre;
        for (int i = 0; i < 800; i++)
        {
            var at = new Point(c.X + (8 + i * 0.2) * Math.Cos(i * 2.4), c.Y + (8 + i * 0.2) * Math.Sin(i * 2.4));
            if (r.BeginShop(priest, at, Job.Priest) is { } b)
            {
                b.Gear.Ready = true;
                return b;
            }
        }
        throw new InvalidOperationException("No room for priest candle table.");
    }

    [Fact]
    public void RivalFaithsPreachConvertCollectTithesConservingCoinsAndCanBeBanned()
    {
        var (frames, seat, leader) = SetupLandWithLeader();
        var r = frames.Realm;

        var founderA = r.Settle(1_000);
        var founderB = r.Settle(1_000);

        // Cannot found a faith without a priest candle table or chapel.
        Assert.Null(r.FoundFaith(founderA, seat.Centre, "Sunward Creed", "greeting the dawn", 4).Made);

        var tableA = GiveCandleTable(r, founderA, seat);
        var tableB = GiveCandleTable(r, founderB, seat);

        // Found two rival faiths: gentle 4% tithe vs exacting 25% tithe.
        var (faithA, _) = r.FoundFaith(founderA, tableA.At, "Sunward Creed", "greeting the dawn", 4);
        var (faithB, _) = r.FoundFaith(founderB, tableB.At, "Iron Vigil", "fasting by iron", 25);
        Assert.NotNull(faithA);
        Assert.NotNull(faithB);
        Assert.Equal(faithA!.Id + 1, founderA.FaithIdPlusOne);
        Assert.Equal(faithB!.Id + 1, founderB.FaithIdPlusOne);

        // Preach in the settlement; lower tithe faith converts households readily.
        var preachB = r.Preach(founderB, seat.Centre);
        Assert.True(preachB.Done);
        Assert.NotEmpty(preachB.Gathered);

        var preachA = r.Preach(founderA, seat.Centre);
        Assert.True(preachA.Done);
        Assert.NotEmpty(preachA.Gathered);
        // Once per day limit.
        Assert.False(r.Preach(founderA, seat.Centre).Done);

        // Preach across a couple more days so faithA clearly holds follower households.
        for (int d = 0; d < 3; d++)
        {
            r.StepDay();
            r.Preach(founderA, seat.Centre);
        }
        int followersA = seat.Families.Count(i => !r.Families[i].Gone && r.Families[i].FaithIdPlusOne == faithA.Id + 1);
        Assert.True(followersA > 0);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // Collect 7-day tithes: coins transfer from follower households to founder with strict coin conservation.
        long founderBefore = founderA.Coins;
        var tithe = r.CollectTithes(founderA, seat.Centre);
        Assert.True(tithe.Done);
        Assert.True(tithe.Gathered > 0);
        Assert.Equal(tithe.Gathered, faithA.Coffer);
        Assert.Equal(founderBefore + tithe.Gathered, founderA.Coins);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // Cannot collect again before 7 days pass.
        Assert.False(r.CollectTithes(founderA, seat.Centre).Done);

        // Founder can distribute part of coffer to poor / chest while conserving coins.
        long dist = Math.Min(10, faithA.Coffer);
        Assert.True(r.DistributeTithes(founderA, seat.Id, dist, toPoor: true).Done);
        Assert.Equal(tithe.Gathered - dist, faithA.Coffer);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // Village leader bans the exacting cult (Iron Vigil) in seat; open preaching is halted & fined, and tithes there are 0.
        r.Acclaim(leader);
        foreach (int fid in seat.Families.Take(2)) r.Families[fid].FaithIdPlusOne = faithB.Id + 1;
        Assert.True(r.BanFaith(leader, faithB.Id, seat.Id).Done);
        Assert.Contains(seat.Id, faithB.BannedIn);

        r.StepDay();
        long fineBefore = r.FineOn(founderB, seat.Id);
        var bannedPreach = r.Preach(founderB, seat.Centre);
        Assert.False(bannedPreach.Done);
        Assert.True(r.FineOn(founderB, seat.Id) > fineBefore);

        var bannedTithes = r.CollectTithes(founderB, seat.Centre);
        Assert.Equal(0, bannedTithes.Gathered);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void ArsonRequiresTorchDamagesTimberSpawnsBurningCampfireAndRecordsArsonCrime()
    {
        var (frames, seat, _) = SetupLandWithLeader();
        var r = frames.Realm;

        var builder = r.Settle(2_000);
        var arsonist = r.Settle(500);

        // Build a wooden player stead near seat.
        var cell = new Point(Math.Floor(seat.Centre.X / 2) * 2 + 15, Math.Floor(seat.Centre.Y / 2) * 2 + 15);
        r.SetBuilt(builder, new[] { cell }, timber: 40);
        var stead = r.SteadOf(builder)!;
        Assert.Equal(0, stead.Worn);

        // Without a lit torch, arson is refused.
        int witness = seat.Families.SelectMany(f => r.Families[f].Members).First(id => r.Souls[id].Alive && r.Souls[id].Grown(r.Day));
        Assert.False(r.SetArson(arsonist, cell, new List<int> { witness }).Done);

        // Light a torch (takes a log) and set arson.
        arsonist.Take(Ware.Log, 2);
        r.Torch(arsonist, Arm.None);
        Assert.True(arsonist.TorchLit);

        var deed = r.SetArson(arsonist, cell, new List<int> { witness });
        Assert.True(deed.Done);
        Assert.True(stead.Worn > 0);

        // Visible 3D burning Campfire spawned at the scorched target!
        var blaze = r.FireBy(cell, 3.0);
        Assert.NotNull(blaze);
        Assert.True(r.HoursLeft(blaze!, 12) >= Realm.ArsonBlazeHours - 0.01);

        // High-severity CrimeKind.Arson recorded.
        var wrong = Assert.Single(r.Wrongs, w => w.By == arsonist && w.Kind == CrimeKind.Arson);
        Assert.True(wrong.Fine >= Justice.Fine[(int)CrimeKind.Arson]);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void HoldTrialExaminesWitnessesHandwritingAndSealsConvictingOrAcquittingWithCoinConservation()
    {
        var (frames, seat, _) = SetupLandWithLeader();
        var r = frames.Realm;

        var merchant = r.Settle(3_000);
        var forger = r.Settle(3_000);
        var innocent = r.Settle(1_000);

        // 1. Acquittal when no witnesses/clues and genuine paper is presented.
        merchant.Take(Ware.Cloth, 3);
        Assert.True(r.Write(merchant, "Honest receipt of goods.").Done);
        var genuine = merchant.Papers[^1];

        var acquittal = r.HoldTrial(merchant, innocent, seat.Id, genuine);
        Assert.True(acquittal.Done);
        Assert.False(acquittal.Convicted);
        Assert.Equal(0, acquittal.Paid);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // 2. Conviction on detected forged handwriting / seal mismatch.
        Assert.True(r.HandPaper(merchant, forger, genuine.Id));
        forger.Take(Ware.Cloth, 2);
        // Unpractised forger copies merchant's hand (Skill = 0.2 <= ClerkSees 0.5) and presses their own mismatched seal!
        Assert.True(r.Write(forger, "Pay the bearer 200 coins from my chest.", copying: genuine).Done);
        var forged = forger.Papers[^1];
        forged.Seal = r.Settlers.ToList().IndexOf(forger); // mismatched wax seal (Seal != Hand)
        Assert.True(forged.Forged);
        Assert.True(r.HandPaper(forger, merchant, forged.Id));

        long merchantBefore = merchant.Coins, forgerBefore = forger.Coins, chestBefore = seat.Treasury;
        var forgeryVerdict = r.HoldTrial(merchant, forger, seat.Id, forged);
        Assert.True(forgeryVerdict.Done);
        Assert.True(forgeryVerdict.Convicted);
        Assert.True(forgeryVerdict.Paid > 0);
        Assert.Equal(forgerBefore - forgeryVerdict.Paid, forger.Coins);
        Assert.True(merchant.Coins > merchantBefore);
        Assert.True(seat.Treasury >= chestBefore);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // 3. Conviction on witness testimony for a crime in seat.
        var thief = r.Settle(2_000);
        var witnesses = seat.Families.SelectMany(f => r.Families[f].Members).Where(id => r.Souls[id].Alive && r.Souls[id].Grown(r.Day)).Take(2).ToList();
        r.Drink(merchant, seat.Centre);
        r.Drink(thief, seat.Centre);
        r.Wronged(CrimeKind.Robbery, thief, merchant, seat.Centre, 150, witnesses);

        long thiefBefore = thief.Coins;
        var witnessVerdict = r.HoldTrial(merchant, thief, seat.Id);
        Assert.True(witnessVerdict.Done);
        Assert.True(witnessVerdict.Convicted);
        Assert.Equal(witnessVerdict.Fine, witnessVerdict.Paid);
        Assert.Equal(thiefBefore - witnessVerdict.Paid, thief.Coins);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void KeepingRoundTripPreservesFaithsFollowersBansArsonAndDealingsMethodsWork()
    {
        var (frames, seat, leader) = SetupLandWithLeader();
        var r = frames.Realm;

        var priest = r.Settle(2_000);
        var table = GiveCandleTable(r, priest, seat);
        var (faith, _) = r.FoundFaith(priest, table.At, "Hearthlight", "tending the embers", 6);
        Assert.NotNull(faith);

        int famId = seat.Families.First(i => !r.Families[i].Gone);
        r.Families[famId].FaithIdPlusOne = faith!.Id + 1;
        int otherPlace = r.Places.First(p => p.Living && p.Id != seat.Id).Id;
        faith.BannedIn.Add(otherPlace);

        // Also record an Arson wrong and verify Dealings partial methods via LivingWorld.Net reflection.
        var builder = r.Settle(1_000);
        var cell = new Point(Math.Floor(seat.Centre.X / 2) * 2 + 17, Math.Floor(seat.Centre.Y / 2) * 2 + 17);
        r.SetBuilt(builder, new[] { cell }, timber: 30);

        var arsonist = r.Settle(1_000);
        arsonist.Take(Ware.Log, 2);
        r.Torch(arsonist, Arm.None);

        string netDll = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "LivingWorld.Net", "bin", "Debug", "net8.0", "LivingWorld.Net.dll"));
        var netAsm = System.Reflection.Assembly.LoadFrom(netDll);
        var dealingsType = netAsm.GetType("LivingWorld.Net.Dealings")!;
        var lineListType = typeof(List<>).MakeGenericType(netAsm.GetType("LivingWorld.Net.Line")!);
        var frame = frames.Next();

        static void Put(object on, string name, object value)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            if (on.GetType().GetProperty(name, any) is { } p) p.SetValue(on, value);
            else on.GetType().GetField(name, any)!.SetValue(on, value);
        }

        object NewDeals(Settler who, Point at)
        {
            var d = Activator.CreateInstance(dealingsType, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, new object?[] { frames, who }, null)!;
            Put(d, "Now", frame);
            Put(d, "Part", 0.5);
            Put(d, "At", at);
            return d;
        }

        var faithRows = dealingsType.GetMethod("FaithRows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var arsonRows = dealingsType.GetMethod("ArsonRows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var trialRows = dealingsType.GetMethod("TrialRows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var faithTrialDo = dealingsType.GetMethod("FaithTrialDo", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var showsProp = dealingsType.GetProperty("Shows")!;

        var priestDeals = NewDeals(priest, seat.Centre);
        var rows1 = Activator.CreateInstance(lineListType)!;
        faithRows.Invoke(priestDeals, new[] { rows1 });
        Assert.True((int)lineListType.GetProperty("Count")!.GetValue(rows1)! > 0);
        string preachSay = (string)faithTrialDo.Invoke(priestDeals, new object[] { "preach", (Func<int, int>)(_ => 0), seat.Centre })!;
        Assert.Contains("Hearthlight", preachSay);

        var arsonDeals = NewDeals(arsonist, cell);
        var rows2 = Activator.CreateInstance(lineListType)!;
        arsonRows.Invoke(arsonDeals, new[] { rows2 });
        Assert.Equal(1, (int)lineListType.GetProperty("Count")!.GetValue(rows2)!);
        string arsonSay = (string)faithTrialDo.Invoke(arsonDeals, new object[] { "arson", (Func<int, int>)(_ => 0), cell })!;
        Assert.Contains("Flames catch", arsonSay);
        Assert.Contains(r.Wrongs, w => w.By == arsonist && w.Kind == CrimeKind.Arson);

        // Trial via Dealings with a paper in hand triggers Hold(Palm.Paper).
        builder.Take(Ware.Cloth, 1);
        r.Write(builder, "Statement of the fire.");
        var builderPaper = builder.Papers[^1];
        var builderDeals = NewDeals(builder, seat.Centre);
        var rows3 = Activator.CreateInstance(lineListType)!;
        trialRows.Invoke(builderDeals, new object[] { rows3, seat });
        Assert.True((int)lineListType.GetProperty("Count")!.GetValue(rows3)! > 0);
        int arsonIdx = r.Settlers.ToList().IndexOf(arsonist);
        _ = (string)faithTrialDo.Invoke(builderDeals, new object[] { "trial", (Func<int, int>)(i => i == 1 ? arsonIdx : builderPaper.Id), seat.Centre })!;
        Assert.Equal("Paper", showsProp.GetValue(builderDeals)!.ToString());

        // Round-trip through Keeping.Write / Keeping.Read.
        int arsonistIdx = r.Settlers.ToList().IndexOf(arsonist);
        var bytes = Keeping.Write(new Kept { Land = frames, You = priest });
        var loaded = Keeping.Read(bytes);
        var r2 = loaded.Land.Realm;

        var faith2 = Assert.Single(r2.Faiths, f => f.Name == "Hearthlight");
        Assert.Equal("tending the embers", faith2.Rite);
        Assert.Equal(6, faith2.TithePercent);
        Assert.Contains(otherPlace, faith2.BannedIn);
        Assert.Equal(faith2.Id + 1, loaded.You!.FaithIdPlusOne);
        Assert.Equal(faith2.Id + 1, r2.Families[famId].FaithIdPlusOne);
        Assert.Contains(r2.Wrongs, w => w.By == r2.Settlers[arsonistIdx] && w.Kind == CrimeKind.Arson);
        Assert.Equal(r2.CoinsBrought, r2.CountCoins());
    }
}
