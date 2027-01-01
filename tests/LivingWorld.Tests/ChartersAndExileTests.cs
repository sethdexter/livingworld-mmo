using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class ChartersAndExileTests
{
    static (RealmFrames Frames, Guild Guild, Settler Member, Settlement Seat, Settler Leader) SetupGuildWithLeader()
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
            if (r.LedBy(cand) is { Living: true } led && led.Market.Seat == led.Id && led.Families.Count >= 4)
            {
                leader = cand;
                seat = led;
            }
        }
        Assert.NotNull(seat);
        var m = seat!.Market;
        var craft = Job.Potter;
        var callingProp = typeof(Soul).GetMember("Calling")[0];
        var sinceField = typeof(Soul).GetField("SinceDay", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        void SetCraft(Soul p)
        {
            if (callingProp is System.Reflection.PropertyInfo pi) pi.SetValue(p, craft);
            else ((System.Reflection.FieldInfo)callingProp).SetValue(p, craft);
            sinceField?.SetValue(p, r.Day - 120);
        }
        foreach (int fid in seat.Families.Take(4))
        {
            var f = r.Families[fid];
            f.Coins += 2_000;
            r.CoinsBrought += 2_000;
            int headId = f.Members.First(id => r.Souls[id].Alive && r.Souls[id].Grown(r.Day));
            SetCraft(r.Souls[headId]);
        }

        var member = r.Settle(5_000);
        Bench? bench = null;
        var c = seat.Centre;
        for (int i = 0; i < 600 && bench == null; i++)
            bench = r.BeginShop(member, new(c.X + (8 + i * 0.2) * Math.Cos(i * 2.4), c.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), craft);
        Assert.NotNull(bench);
        bench!.Gear.Ready = true;

        var (made, _, _) = r.CallGuild(member, bench.At);
        if (made == null)
        {
            for (int d = 0; d < 35 && made == null; d++)
            {
                r.StepDay();
                made = r.Guilds.FirstOrDefault(x => x.Market == m.Id && x.Job == craft);
            }
            Assert.NotNull(made);
            if (r.GuildOf(member) != made) Assert.True(r.JoinGuild(member, made!));
        }
        r.Acclaim(leader!);
        return (frames, made!, member, seat, leader!);
    }

    static Booth OpenStall(Realm r, Settler keeper, Settlement s)
    {
        keeper.Take(Ware.Plank, Realm.StallPlanks + 2);
        for (int i = 0; i < 1200; i++)
        {
            double dist = 4 + (i % 40) * 0.7, ang = i * 2.39996;
            var at = new Point(s.Centre.X + dist * Math.Cos(ang), s.Centre.Y + dist * Math.Sin(ang));
            if (r.BuyPlot(keeper, s, at, 0) == null)
            {
                var b = r.Booths.Last(x => x.Keeper == keeper && x.Place == s.Id);
                Assert.True(r.BuildStall(keeper, b, at));
                return b;
            }
        }
        throw new InvalidOperationException("No free stall plot found.");
    }

    [Fact]
    public void GuildCharterRegistrationMonopolyEnforcementAndRevocation()
    {
        var (frames, g, member, seat, leader) = SetupGuildWithLeader();
        var r = frames.Realm;

        // Without a sheet, drafting fails; with cloth, drafts a sealed charter paper.
        Assert.False(r.DraftCharter(member).Done);
        member.Take(Ware.Cloth, 2);
        Assert.True(r.DraftCharter(member).Done);
        var charter = Assert.Single(member.Papers, p => p.GuildCharterPlusOne == g.Id + 1);
        Assert.Equal(r.Settlers.ToList().IndexOf(member), charter.Seal);
        Assert.False(charter.Forged);

        // Registering with the settlement leader sends CharterFee into Treasury.
        long treasuryBefore = seat.Treasury, memberBefore = member.Coins;
        Assert.True(r.RegisterCharter(member, seat.Id).Done);
        Assert.Equal(charter.Id, g.CharterId);
        Assert.Equal(seat.Id + 1, g.CharterPlacePlusOne);
        Assert.True(r.CharterIntact(g));
        Assert.Equal(treasuryBefore + Realm.CharterFee, seat.Treasury);
        Assert.Equal(memberBefore - Realm.CharterFee, member.Coins);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // Granting local 30-day monopoly charges MonopolyFee and activates monopoly in seat.
        treasuryBefore = seat.Treasury;
        Assert.True(r.GrantMonopoly(member, seat.Id).Done);
        Assert.True(g.Monopoly);
        Assert.Equal(r.Day + Realm.MonopolyDays, g.MonopolyUntilDay);
        Assert.True(r.HasMonopoly(g, seat.Id));
        Assert.True(seat.Treasury > treasuryBefore);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // Non-guild stranger trying to stock competing wares on a stall is barred openly, or fined & cleared if shelved.
        var ware = Callings.Of(g.Job)!.Makes[0].W;
        var outsider = r.Settle(5_000);
        outsider.Take(ware, 4);
        var stall = OpenStall(r, outsider, seat);
        Assert.NotNull(r.WhyMonopolyBars(outsider, seat.Id, ware));
        Assert.False(r.StockStall(stall, ware, 2).Done);
        Assert.Equal(0, stall.Has(ware));

        // Guild member is NOT barred from openly stocking the craft's ware.
        Assert.Null(r.WhyMonopolyBars(member, seat.Id, ware));

        // If an outsider puts monopolized goods out anyway, enforcement clears the counter and records a rule fine; underground hand-to-hand trade still works.
        Assert.True(r.Shelve(stall, ware, 2) > 0);
        Assert.True(r.EnforceMonopoly(stall));
        Assert.Equal(0, stall.Has(ware));
        Assert.True(r.FineOn(outsider, seat.Id) > 0);

        var buyer = r.Settle(500);
        r.Drink(outsider, seat.Centre);
        r.Drink(buyer, seat.Centre);
        var sellSwap = new Swap(); sellSwap.Gives[(int)ware] = 1;
        var buySwap = new Swap { Coins = 25 };
        Assert.Null(r.Trade(outsider, sellSwap, buyer, buySwap));
        Assert.Equal(1, buyer.Has(ware));

        // Tearing up the physical charter paper breaks CharterIntact and allows disputing/striking down registration.
        Assert.True(r.TearUp(member, charter.Id));
        Assert.False(r.CharterIntact(g));
        Assert.False(r.HasMonopoly(g, seat.Id));
        Assert.True(r.RevokeCharter(outsider, g.Id).Done);
        Assert.Equal(0, g.CharterId);
        Assert.Equal(0, g.CharterPlacePlusOne);
        Assert.False(g.Monopoly);

        // Re-draft, re-register, re-grant, then verify the village leader can revoke an intact charter at will.
        Assert.True(r.DraftCharter(member).Done);
        Assert.True(r.RegisterCharter(member, seat.Id).Done);
        Assert.True(r.GrantMonopoly(member, seat.Id).Done);
        Assert.True(r.HasMonopoly(g, seat.Id));
        Assert.False(r.RevokeCharter(outsider, g.Id).Done);
        Assert.True(r.RevokeCharter(leader, g.Id).Done);
        Assert.False(g.Monopoly);
        Assert.Equal(0, g.CharterPlacePlusOne);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void VillageExileTriggersBlocksPrivilegesListsWantedAndLiftsOnRestitution()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false });
        r.RunDays(60);
        Settler? leader = null;
        Settlement? found = null;
        for (int k = 0; k < 20 && found == null; k++)
        {
            var cand = r.SettleAsChild();
            if (cand == null) break;
            r.GrowUp(cand);
            r.Acclaim(cand);
            if (r.LedBy(cand) is { Living: true } led && led.Market.Seat == led.Id && led.Families.Count >= 3)
            {
                leader = cand;
                found = led;
            }
        }
        Assert.NotNull(leader);
        var s = found!;
        var at = s.Centre;

        // Appoint a guard and raise dread so passes/permits are normally asked of strangers.
        int guardSoul = r.Souls.First(p => p is { Alive: true, Family: >= 0 } && r.Families[p.Family].Place == s.Id && p.Id != leader!.Soul && p.Grown(r.Day)).Id;
        var calling = typeof(Soul).GetMember("Calling")[0];
        if (calling is System.Reflection.PropertyInfo prop) prop.SetValue(r.Souls[guardSoul], Job.Guard);
        else ((System.Reflection.FieldInfo)calling).SetValue(r.Souls[guardSoul], Job.Guard);
        s.Dread = 0.9;

        var victim = r.Settle(2_000);
        var offender = r.Settle(5_000);
        r.Drink(victim, at);
        r.Drink(offender, at);

        // Repeat / heavy unpaid wrong named in s triggers automatic village exile on StepDay (RuleDay).
        r.Wronged(CrimeKind.Robbery, offender, victim, at, 200, new List<int>());
        r.TellOf(victim, at);
        Assert.True(r.FineOn(offender, s.Id) >= Realm.ExileFineThreshold);
        r.StepDay();
        Assert.True(r.IsExiled(offender, s.Id));
        Assert.Contains(offender, s.Exiled);

        // Listed on WantedIn as Exiled.
        var entry = Assert.Single(r.WantedIn(s.Id), w => w.Who == offender);
        Assert.Contains("Exiled", entry.For);

        // Exile restrictions: cannot buy passes/permits or rent beds/stalls in that settlement.
        Assert.False(r.RequestPass(offender, guardSoul).Done);
        Assert.False(r.RequestPermit(offender, guardSoul).Done);
        Assert.NotNull(r.BuyPlot(offender, s, at, 0));
        Assert.Empty(r.Beds(offender, s.Id));
        foreach (int f in s.Families) Assert.False(r.RentBed(offender, f));

        // Lifting exile pays double fine restitution (settling victim's loss and sending village share + surcharge to Treasury).
        long fine = r.FineOn(offender, s.Id);
        long restitution = r.ExileRestitution(offender, s.Id);
        Assert.Equal(2 * fine, restitution);
        long treasuryBefore = s.Treasury, victimBefore = victim.Coins, offenderBefore = offender.Coins;
        Assert.True(r.LiftExile(offender, s.Id).Done);
        Assert.False(r.IsExiled(offender, s.Id));
        Assert.Equal(0, r.FineOn(offender, s.Id));
        Assert.Equal(offenderBefore - restitution, offender.Coins);
        Assert.Equal(victimBefore + 200, victim.Coins);
        Assert.Equal(treasuryBefore + restitution - 200, s.Treasury);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        // Played leader can also pronounce exile directly, and offender can lift it by paying restitution to Treasury.
        var second = r.Settle(2_000);
        Assert.True(r.PronounceExile(leader!, second, s.Id).Done);
        Assert.True(r.IsExiled(second, s.Id));
        Assert.Contains(r.WantedIn(s.Id), w => w.Who == second && w.For.Contains("Exiled"));
        long ask = r.ExileRestitution(second, s.Id);
        Assert.True(ask >= 2 * Realm.Permit);
        Assert.True(r.LiftExile(second, s.Id).Done);
        Assert.False(r.IsExiled(second, s.Id));
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void KeepingRoundTripPreservesChartersMonopoliesAndExiles()
    {
        var (frames, g, member, seat, leader) = SetupGuildWithLeader();
        var r = frames.Realm;
        member.Take(Ware.Hide, 1);
        Assert.True(r.DraftCharter(member).Done);
        Assert.True(r.RegisterCharter(member, seat.Id).Done);
        Assert.True(r.GrantMonopoly(member, seat.Id).Done);

        var exiled = r.Settle(1_000);
        Assert.True(r.PronounceExile(leader, exiled, seat.Id).Done);

        int exiledIdx = r.Settlers.ToList().IndexOf(exiled);
        int charterId = g.CharterId, untilDay = g.MonopolyUntilDay, guildId = g.Id;

        var bytes = Keeping.Write(new Kept { Land = frames, You = member });
        var loaded = Keeping.Read(bytes);
        var r2 = loaded.Land.Realm;

        var g2 = Assert.Single(r2.Guilds, x => x.Id == guildId);
        Assert.Equal(charterId, g2.CharterId);
        Assert.Equal(seat.Id + 1, g2.CharterPlacePlusOne);
        Assert.True(g2.Monopoly);
        Assert.Equal(untilDay, g2.MonopolyUntilDay);
        Assert.True(r2.HasMonopoly(g2, seat.Id));

        var paper2 = Assert.Single(loaded.You!.Papers, p => p.Id == charterId);
        Assert.Equal(guildId + 1, paper2.GuildCharterPlusOne);

        var exiled2 = r2.Settlers[exiledIdx];
        Assert.True(r2.IsExiled(exiled2, seat.Id));
        Assert.Contains(exiled2, r2.Places[seat.Id].Exiled);
    }

    [Fact]
    public void DealingsLawAndGuildPagesShowChartersExileSoughtHereAndPalmAnimations()
    {
        var (frames, g, member, seat, leader) = SetupGuildWithLeader();
        var r = frames.Realm;
        string netDll = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "LivingWorld.Net", "bin", "Debug", "net8.0", "LivingWorld.Net.dll"));
        var netAsm = System.Reflection.Assembly.LoadFrom(netDll);
        var dealingsType = netAsm.GetType("LivingWorld.Net.Dealings")!;
        var knockField = dealingsType.GetField("KnockAnyHour", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
        bool oldKnock = (bool)knockField.GetValue(null)!;
        knockField.SetValue(null, true);
        try
        {
            var homeFam = seat.Families.Select(f => r.Families[f]).First(f => !f.Gone && f.Home != null);
            var door = homeFam.Home!.Pitch.Door;
            var frame = frames.Next();
            r.Acclaim(leader);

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
                double ang = Math.Atan2(homeFam.Home!.Pitch.Middle.Y - at.Y, homeFam.Home.Pitch.Middle.X - at.X);
                Put(d, "Facing", ang);
                return d;
            }
            var openMethod = dealingsType.GetMethod("Open", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var writeMethod = dealingsType.GetMethod("Write", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!;
            var guildDo = dealingsType.GetMethod("GuildDo", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var lawDo = dealingsType.GetMethod("LawDo", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var soughtHere = dealingsType.GetMethod("SoughtHere", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var showsProp = dealingsType.GetProperty("Shows")!;

            member.Take(Ware.Cloth, 1);
            var memberDeals = NewDeals(member, door);
            openMethod.Invoke(memberDeals, new object[] { "guild" });
            var guildSheet = writeMethod.Invoke(memberDeals, null);
            Assert.NotNull(guildSheet);

            string draftSay = (string)guildDo.Invoke(memberDeals, new object[] { "draftcharter", (Func<int, int>)(_ => 0) })!;
            Assert.Contains("seal the charter", draftSay);
            Assert.Equal("Paper", showsProp.GetValue(memberDeals)!.ToString());

            string regSay = (string)guildDo.Invoke(memberDeals, new object[] { "regcharter", (Func<int, int>)(_ => 0) })!;
            Assert.Contains("chartered here", regSay);
            Assert.Equal("Paper", showsProp.GetValue(memberDeals)!.ToString());

            // Exile wanted page, SoughtHere on unhooded exile, and LiftExile showing Palm.Coins.
            var exile = r.Settle(2_000);
            Assert.True(r.PronounceExile(leader, exile, seat.Id).Done);

            var hunterDeals = NewDeals(member, door);
            Assert.NotNull(soughtHere.Invoke(hunterDeals, new object[] { exile, seat.Centre }));
            exile.Take(Ware.Cloth, 2);
            Assert.True(r.MakeHood(exile).Done);
            Assert.True(r.Hood(exile, true).Done);
            Assert.Null(soughtHere.Invoke(hunterDeals, new object[] { exile, seat.Centre }));
            Assert.True(r.Hood(exile, false).Done);
            Assert.NotNull(soughtHere.Invoke(hunterDeals, new object[] { exile, seat.Centre }));

            var exileDeals = NewDeals(exile, door);
            openMethod.Invoke(exileDeals, new object[] { "wanted" });
            var wantedSheet = writeMethod.Invoke(exileDeals, null)!;
            var linesProp = wantedSheet.GetType().GetProperty("Lines")!;
            var lines = (Array)linesProp.GetValue(wantedSheet)!;
            Assert.True(lines.Length > 0);
            bool hasExileLine = false;
            foreach (var lineObj in lines)
            {
                string txt = (string)lineObj!.GetType().GetProperty("Text")!.GetValue(lineObj)!;
                if (txt.Contains("Exiled")) hasExileLine = true;
            }
            Assert.True(hasExileLine);

            string liftSay = (string)lawDo.Invoke(exileDeals, new object[] { "liftexile", door })!;
            Assert.Contains("exile is lifted", liftSay);
            Assert.Equal("Coins", showsProp.GetValue(exileDeals)!.ToString());
            Assert.False(r.IsExiled(exile, seat.Id));
            Assert.Null(soughtHere.Invoke(hunterDeals, new object[] { exile, seat.Centre }));
        }
        finally
        {
            knockField.SetValue(null, oldKnock);
        }
    }
}
