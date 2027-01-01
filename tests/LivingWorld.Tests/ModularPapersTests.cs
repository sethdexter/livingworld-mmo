using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class ModularPapersTests
{
    static (Realm Realm, Settlement Place, Point Floor, Chest Chest, Settler Owner) SetupStore()
    {
        var r = new Realm(new RealmOptions { Seed = 2, Trolls = false });
        r.RunDays(60);
        var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
        var owner = r.Settle(5_000);
        Point floor = default;
        for (int i = 0; i < 800; i++)
        {
            double w = s.Streets.Reach + 24 + i * 0.2;
            var p = new Point(Math.Round((s.Centre.X + w * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Round((s.Centre.Y + w * Math.Sin(i * 2.4)) / 2) * 2 + 1);
            if (r.WhyNotBuild(owner, p) == null) { floor = p; break; }
        }
        r.SetBuilt(owner, new[] { floor }, null, null, Array.Empty<Point>());
        owner.Take(Ware.Hammer, 1); owner.Take(Ware.Plank, 4);
        var chest = r.MakeChest(owner, floor)!;
        Assert.NotNull(chest);
        return (r, s, floor, chest, owner);
    }

    [Fact]
    public void BearerReleaseLetsThiefCollectWhileNamedReleaseAndTornStubBlockImpostorAndForgery()
    {
        var (r, _, floor, chest, owner) = SetupStore();
        var courier = r.Settle(500);
        var thief = r.Settle(500);
        owner.Take(Ware.Bread, 6);
        Assert.Equal(6, r.PutIn(owner, floor, Ware.Bread, 6));
        owner.Take(Ware.Hide, 3);

        // 1. Bearer release intercepted by a thief lets the thief draw the goods from the store.
        Assert.True(r.IssueWrit(owner, WritKind.Release, floor, null, (int)Ware.Bread, 4, validDays: 5, tearStub: false, targetId: chest.Id).Done);
        var bearerSlip = owner.Papers.Single(p => p.WritKind == WritKind.Release);
        Assert.True(r.HandPaper(owner, thief, bearerSlip.Id));
        int hadBread = thief.Has(Ware.Bread);
        Assert.True(r.PresentWrit(thief, bearerSlip.Id, floor).Done);
        Assert.Equal(hadBread + 4, thief.Has(Ware.Bread));
        Assert.Equal(2, chest.Has(Ware.Bread));
        Assert.Contains(chest.Papers, p => p.Id == bearerSlip.Id && p.Redeemed);

        // 2. Named release + torn stub: wrong bearer is refused, and even a skilled forger fails the counterfoil stub check!
        Assert.True(r.IssueWrit(owner, WritKind.Release, floor, courier, (int)Ware.Bread, 2, validDays: 5, tearStub: true, targetId: chest.Id).Done);
        var namedWrit = owner.Papers.Single(p => p.WritKind == WritKind.Release && !p.IsStub);
        var stub = owner.Papers.Single(p => p.IsStub && p.StubNumber == namedWrit.StubNumber);
        Assert.True(r.MatchesStub(namedWrit, stub));
        Assert.Contains("true paper", r.CompareWithStub(owner, namedWrit));

        Assert.True(r.HandPaper(owner, thief, namedWrit.Id));
        Assert.False(r.PresentWrit(thief, namedWrit.Id, floor).Done); // named to courier, not thief

        // Skilled forger copies the named writ (or courier tries a forged duplicate against owner's stub).
        for (int i = 0; i < 16; i++) { courier.Take(Ware.Cloth, 1); Assert.True(r.Write(courier, "practice").Done); r.TearUp(courier, courier.Papers[^1].Id); }
        courier.Take(Ware.Cloth, 1);
        Assert.True(r.HandPaper(thief, courier, namedWrit.Id));
        Assert.True(r.ForgeWrit(courier, namedWrit.Id).Done);
        var forged = courier.Papers.Single(p => p.Forged);
        Assert.False(r.MatchesStub(forged, stub));

        // Presenting the forged duplicate while owner holds the real counterfoil stub exposes the forgery and records theft.
        var res = r.PresentWrit(courier, forged.Id, floor);
        Assert.False(res.Done);
        Assert.Contains("stub", res.Say);
        Assert.Equal(2, chest.Has(Ware.Bread));
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void AuthoritySafeConductBountyWarrantDeedContractTrialAndKeepingRoundTripWork()
    {
        var (r, s, floor, chest, owner) = SetupStore();
        var traveller = r.Settle(1_000);
        var outlaw = r.Settle(1_000);
        owner.GiveArm();
        long fund = r.WatchPays(s) * 10 + 1_000;
        s.Treasury += fund; r.CoinsBrought += fund;
        Assert.Contains("stand guard", r.StandGuard(owner, s));
        Assert.True(r.HoldsAuthority(owner, s));

        // 1. Safe-conduct acts as pass and exempts from arms/curfew checks.
        owner.Take(Ware.Hide, 4);
        Assert.True(r.IssueWrit(owner, WritKind.SafeConduct, s.Centre, traveller, validDays: 10).Done);
        var sc = owner.Papers.Last(p => p.WritKind == WritKind.SafeConduct);
        Assert.True(r.HandPaper(owner, traveller, sc.Id));
        Assert.Same(sc, r.PassFor(traveller, s.Id));

        // 2. Bounty voucher pays from settlement Treasury with strict coin conservation.
        Assert.True(r.IssueWrit(owner, WritKind.BountySlip, s.Centre, null, -1, 150, validDays: 10).Done);
        var bounty = owner.Papers.Last(p => p.WritKind == WritKind.BountySlip);
        Assert.True(r.HandPaper(owner, traveller, bounty.Id));
        long before = traveller.Coins, treasBefore = s.Treasury;
        Assert.True(r.PresentWrit(traveller, bounty.Id, s.Centre).Done);
        Assert.Equal(before + 150, traveller.Coins);
        Assert.Equal(treasBefore - 150, s.Treasury);

        // 3. Warrant posts the named offender onto WantedIn.
        Assert.True(r.IssueWrit(owner, WritKind.Warrant, s.Centre, outlaw, -1, 200, validDays: 15).Done);
        var warrant = owner.Papers.Last(p => p.WritKind == WritKind.Warrant);
        Assert.True(r.PresentWrit(owner, warrant.Id, s.Centre).Done);
        Assert.Contains(r.WantedIn(s.Id), w => w.Who == outlaw);

        // 4. Title deed conveys chest ownership (and key if locked).
        owner.Take(Ware.Cloth, 2);
        var deedIssued = r.IssueWrit(owner, WritKind.Deed, floor, traveller);
        Assert.True(deedIssued.Done, deedIssued.Say);
        var deed = owner.Papers.Last(p => p.WritKind == WritKind.Deed);
        Assert.True(r.HandPaper(owner, traveller, deed.Id));
        Assert.True(r.PresentWrit(traveller, deed.Id, floor).Done);
        Assert.Same(traveller, chest.Keeper);

        // 5. Overdue contract enforced in HoldTrial + Keeping round-trip.
        outlaw.Take(Ware.Cloth, 1);
        Assert.True(r.IssueWrit(outlaw, WritKind.Contract, s.Centre, traveller, -1, 120, validDays: 2, tearStub: true).Done);
        var contract = outlaw.Papers.Single(p => p.WritKind == WritKind.Contract && !p.IsStub);
        Assert.True(r.HandPaper(outlaw, traveller, contract.Id));

        var kept = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r) })).Land.Realm;
        int tIdx = r.Settlers.ToList().IndexOf(traveller), oIdx = r.Settlers.ToList().IndexOf(outlaw);
        var kt = kept.Settlers[tIdx]; var ko = kept.Settlers[oIdx];
        var kContract = kt.Papers.Single(p => p.WritKind == WritKind.Contract);
        Assert.Equal(120, kContract.WritAmount);
        Assert.True(kContract.StubNumber > 0);

        kept.RunDays(4); // past 2-day contract term
        Assert.True(kept.IsWritExpired(kContract));
        var verdict = kept.HoldTrial(kt, ko, s.Id, kContract);
        Assert.True(verdict.Done && verdict.Convicted);
        Assert.Equal(kept.CoinsBrought, kept.CountCoins());
    }

    [Fact]
    public void CoinReleaseMovesChestLotsUnsealedForgedSafeConductFailsStreetCheckAndFaithsAutoTitheAfterSevenDays()
    {
        var (r, s, floor, chest, owner) = SetupStore();
        var bearer = r.Settle(100);
        var forger = r.Settle(500);

        // 1. Coin release transfers physical Money lots out of chest.Lots cleanly.
        r.SortPurse(owner, floor);
        Assert.Equal(200, r.MoveCoins(owner, floor, 200));
        Assert.Equal(200, chest.Coins);
        owner.Take(Ware.Cloth, 2);
        Assert.True(r.IssueWrit(owner, WritKind.Release, floor, bearer, -1, 150, validDays: 5, tearStub: false, targetId: chest.Id).Done);
        var coinRel = owner.Papers.Last(p => p.WritKind == WritKind.Release);
        Assert.True(r.HandPaper(owner, bearer, coinRel.Id));
        long bearerBefore = bearer.Coins;
        Assert.True(r.PresentWrit(bearer, coinRel.Id, floor).Done);
        Assert.Equal(bearerBefore + 150, bearer.Coins);
        Assert.Equal(50, chest.Coins);
        Assert.Equal(150, bearer.Purse.Sum(l => l.Count));
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // 2. Unsealed forged safe-conduct (even by a practised hand) is rejected by SafeConductFor just as by PresentWrit.
        owner.GiveArm();
        long fund = r.WatchPays(s) * 10 + 500;
        s.Treasury += fund; r.CoinsBrought += fund;
        r.StandGuard(owner, s);
        Assert.True(r.IssueWrit(owner, WritKind.SafeConduct, s.Centre, null, validDays: 10, tearStub: true).Done);
        var realSc = owner.Papers.Single(p => p.WritKind == WritKind.SafeConduct && !p.IsStub);
        for (int i = 0; i < 16; i++) { forger.Take(Ware.Cloth, 1); Assert.True(r.Write(forger, "practice").Done); r.TearUp(forger, forger.Papers[^1].Id); }
        Assert.True(r.HandPaper(owner, forger, realSc.Id));
        forger.Take(Ware.Cloth, 1);
        Assert.True(r.ForgeWrit(forger, realSc.Id).Done);
        var fakeSc = forger.Papers.Single(p => p.Forged);
        Assert.True(r.HandPaper(forger, owner, realSc.Id)); // forger keeps only the unsealed forged copy
        Assert.Null(r.SafeConductFor(forger, s.Id));

        // 3. FoundFaith checks distance to the priest's candle table, and StepDay autonomously collects 7-day tithes.
        Point tableSpot = default;
        for (int i = 0; i < 500; i++)
        {
            var pt = new Point(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4));
            if (r.BeginShop(owner, pt, Job.Priest) is { } b) { b.Gear.Ready = true; tableSpot = pt; break; }
        }
        Assert.NotEqual(default, tableSpot);
        Assert.Null(r.FoundFaith(owner, new Point(tableSpot.X + 200, tableSpot.Y + 200), "Far Creed", "rite", 8).Made);
        var (faith, _) = r.FoundFaith(owner, tableSpot, "Hearthward", "tending the ember", 8);
        Assert.NotNull(faith);
        foreach (int fid in s.Families.Where(i => !r.Families[i].Gone).Take(3))
            r.Families[fid].FaithIdPlusOne = faith!.Id + 1;
        Assert.Equal(0, faith!.Coffer);
        r.RunDays(8);
        Assert.True(faith.Coffer > 0);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
