using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Somebody leads a village for as long as most of its households do as they say, and what they ask is gathered at the doors.</summary>
public class Rule
{
    static Realm Grown(int years = 2) { var r = new Realm(new RealmOptions { Seed = 3 }); r.RunDays(years * World.DaysPerYear); return r; }

    [Fact]
    public void RightsArePaidIntoTheChestAndThePaperGoesWithItsBearer()
    {
        var r = Grown(); var me = r.SettleAsChild()!; r.Acclaim(me); var s = r.LedBy(me)!;
        int other = r.Souls.First(p => r.CanOrder(me, p.Id)).Id;
        var rights = Enum.GetValues<Right>().Where(x => Realm.HasGround(s, x)).ToArray();
        foreach (var x in rights) r.OrderRight(me, other, x, 10);
        bool bought = false;
        for (int d = 0; d < 40 && !bought; d++)
        {
            r.RunDays(1); Assert.Equal(r.CoinsBrought, r.CountCoins());
            bought = s.Families.Any(i => rights.Any(x => r.Families[i].HoldsRight(x, r.Day)));
        }
        Assert.True(bought); // the chest also pays out in those days; the sale into it is checked exactly below
        var visitor = r.Settle(500); var right = rights[0]; Assert.Equal(right, r.NeedsRight(visitor, s.Centre, right));
        r.Poached(visitor, s.Centre, right, new() { other }); r.Poached(visitor, s.Centre, right, new() { other });
        Assert.Equal(CrimeKind.Rule, Assert.Single(r.Wrongs, w => w.By == visitor).Kind);
        long chest = s.Treasury; Assert.True(r.BuyRight(visitor, me.Soul, right).Done); Assert.Equal(chest + 10, s.Treasury);
        Assert.Null(r.NeedsRight(visitor, s.Centre, right)); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void WhoBuildsInAVillageAsksItsLeaderPlotByPlotOrOwesForItByMorning()
    {
        var r = Grown(); var me = r.SettleAsChild()!; r.Acclaim(me); var s = r.LedBy(me)!; int other = r.Souls.First(p => r.CanOrder(me, p.Id)).Id;
        var who = r.Settle(5_000); who.Take(Ware.Bread, 30);
        Point Free(Point? clear = null) { for (int i = 0; i < 4000; i++) { var c = new Point(Math.Floor((s.Centre.X + (8 + i * 0.03) * Math.Cos(i * 2.4)) / 2) * 2 + 1, Math.Floor((s.Centre.Y + (8 + i * 0.03) * Math.Sin(i * 2.4)) / 2) * 2 + 1); if (r.GroundRent(c) > 0 && r.WhyNotBuild(who, c) == null && (clear is not { } o || Map.Distance(o, c) > Realm.PlotReach + 2)) return c; } throw new Exception("no room"); }
        // Nothing is asked until the leader asks it, and never of the leader.
        var one = Free(); Assert.Null(r.LacksLeave(who, one)); r.OrderLeave(me, other, 50); Assert.Same(s, r.LacksLeave(who, one)); Assert.Null(r.LacksLeave(me, one));
        // Leave is good for one plot, and its price goes to the chest.
        long chest = s.Treasury; Assert.True(r.BuyLeave(who, me.Soul).Done); Assert.Equal(chest + 50, s.Treasury); Assert.Null(r.BeginsPlot(who, one)); Assert.Null(r.LacksLeave(who, one)); Assert.DoesNotContain(who.Papers, p => p.BuildsIn > 0);
        r.SetBuilt(who, new[] { one }); var two = Free(one); Assert.Same(s, r.LacksLeave(who, two));
        // Without it they are told once and may go on, and owe twice the price by morning, once.
        Assert.Contains("no leave", r.BeginsPlot(who, two)); Assert.Null(r.BeginsPlot(who, two)); r.SetBuilt(who, new[] { one, two });
        long had = who.Coins; r.StepDay(); Assert.InRange(had - who.Coins, 100, 110); Assert.Contains("without leave", r.SteadOf(who)!.Word); had = who.Coins; r.StepDay(); Assert.InRange(had - who.Coins, 0, 10); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Unpaid, it is pulled down after so many days, by two who are seen at it the day before. What was there with leave stays.
        var poor = r.Settle(0); poor.Take(Ware.Bread, 60); who = poor; var three = Free(two); r.BeginsPlot(poor, three); r.SetBuilt(poor, new[] { three }); bool seen = false;
        for (int d = 0; d <= Realm.LeaveWaits; d++) { Assert.Empty(r.PulledDown(poor)); r.StepDay(); seen |= s.RightCalls(r.Day - 1).Any(c => c.Pulls); } r.StepDay();
        Assert.True(seen); Assert.Single(r.PulledDown(poor)); Assert.True(r.SteadOf(poor)!.Owes < 50); Assert.Empty(r.PulledDown(r.Settlers.First(x => x.Coins > 1000)));
        // A household the leader will have no more of is given none.
        Assert.False(r.RefusedBy(me, other)); r.Refuses(me, other); Assert.True(r.RefusedBy(me, other));
    }

    [Fact]
    public void HouseholdsPayForLeaveToBuildAndVillagesStillGrow()
    {
        var r = Grown(1); bool led = false, bought = false; int people = r.Places.Sum(p => p.People);
        for (int d = 0; d < 3 * World.DaysPerYear; d++) { r.RunDays(1); led |= r.Places.Any(s => s.Leader >= 0 && s.BuildAsk > 0); bought |= r.Places.Any(s => s.RightCalls(r.Day - 1).Any(c => c is { Caught: false, What: "building" })); }
        Assert.True(led); Assert.True(bought); Assert.True(r.Places.Sum(p => p.People) > people); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void AVillageComesToFollowSomebodyAndTheirTaxGoesFromTheHousesToItsChest()
    {
        var r = Grown(); int rounds = 0; Settlement? led = null;
        for (int d = 0; d < 120; d++)
        {
            r.RunDays(1); Assert.Equal(r.CoinsBrought, r.CountCoins());
            foreach (var s in r.Places.Where(s => s.Leader >= 0))
            {
                Assert.True(s.Families.Count >= 3); if (s.TaxedOn < r.Day - 1 || s.TaxedOn <= 0 || s.TaxCalls.Count == 0) continue; rounds++; led = s;
                Assert.All(s.TaxCalls, c => { Assert.InRange(c.Paid, 0, c.Asked); if (c.Said == TaxSaid.Refuses) Assert.Equal(0, c.Paid); if (c.Said == TaxSaid.Pays) Assert.Equal(c.Asked, c.Paid); });
            }
        }
        Assert.True(rounds > 3, $"the tax was gathered {rounds} times"); Assert.StartsWith(led!.Name, r.RuleOf(led.Id));
    }

    [Fact]
    public void APlayedPersonLeadsWhereMostFollowThemAndLosesThemByAskingTooMuch()
    {
        var r = Grown(); var me = r.SettleAsChild()!; int i = me.Soul; Assert.Null(r.LedBy(me)); var home = r.Places[r.Families[r.Souls[i].Family].Place];
        int head = r.Souls.First(p => r.CanAskToFollow(me, p.Id)).Id; Assert.Contains(r.Souls[head].Name, r.AskToFollow(me, head)); Assert.False(r.CanOrder(me, head)); Assert.Equal("They do not take that from you.", r.OrderTax(me, head, false, 5));
        r.Acclaim(me); Assert.Same(home, r.LedBy(me)); Assert.Equal(i, home.Leader); Assert.Equal(0, home.HouseTax); int other = home.Families.Select(f => r.Head(r.Families[f])!.Id).First(p => p != i);
        for (int k = 0; k < 12; k++) r.OrderTax(me, other, false, 5); Assert.Equal(0.6, home.HouseTax, 3); r.OrderTax(me, other, true, -100); Assert.Equal(0, home.SaleTax);
        r.RunDays(40); Assert.NotEqual(i, home.Leader); Assert.Equal(r.CoinsBrought, r.CountCoins());
        r.Acclaim(me); r.StandDown(me); Assert.Null(r.LedBy(me));
    }

    [Fact]
    public void WhoeverLeadsMayTakeFromTheChestAndThoseWhoKnowThinkLessOfThem()
    {
        var r = Grown(); var me = r.SettleAsChild()!; r.Acclaim(me); var home = r.LedBy(me)!; Assert.True(home.ChestDay > 0); Assert.Same(home, r.ChestBy(home.AtChest)); home.Treasury += 100; r.CoinsBrought += 100; long all = home.Treasury, had = me.Coins;
        var heads = home.Families.Where(f => f != r.Souls[me.Soul].Family).Select(f => r.Head(r.Families[f])!).ToList(); var saw = heads[0]; double felt = r.FeelingAbout(saw, me.Soul), other = r.FeelingAbout(heads[1], me.Soul);
        Assert.Contains("Nobody", r.TakeFromChest(me, home, 0.1, new int[0], 12)); Assert.Equal(felt, r.FeelingAbout(saw, me.Soul)); Assert.Contains("will tell", r.TakeFromChest(me, home, 0.5, new[] { saw.Id }, 12));
        Assert.Equal(had + all, me.Coins + home.Treasury); Assert.True(r.FeelingAbout(saw, me.Soul) < felt); Assert.Equal(other, r.FeelingAbout(heads[1], me.Soul)); double now = r.FeelingAbout(saw, me.Soul);
        r.Gossip(r.Families[saw.Family], r.Families[heads[1].Family]); r.Gossip(r.Families[heads[1].Family], r.Families[saw.Family]); Assert.True(r.FeelingAbout(heads[1], me.Soul) < other); Assert.Equal(now, r.FeelingAbout(saw, me.Soul));
        r.StandDown(me); Assert.Equal("It is not yours to open.", r.TakeFromChest(me, home, 1, new int[0], 12)); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void GuardsWorkForWhoeverLeadsAndStayWhenThatChanges()
    {
        var r = Grown(); var me = r.SettleAsChild()!; r.Acclaim(me); var home = r.LedBy(me)!; home.Treasury += 5000; r.CoinsBrought += 5000;
        int g = r.Souls.First(p => r.GuardPay(me, p.Id) != null && r.FeelingAbout(p, me.Soul) >= 0).Id; Assert.Contains("answer to you", r.HireGuard(me, g)); Assert.Equal(Job.Guard, r.Souls[g].Calling); Assert.Contains(r.Souls[me.Soul].Name, r.WorksFor(g)); int wanted = home.GuardsWanted; Assert.True(wanted > 0);
        long chest = home.Treasury; r.RunDays(1); Assert.True(home.Treasury < chest); Assert.Equal(r.CoinsBrought, r.CountCoins());
        r.StandDown(me); Assert.Equal(Job.Guard, r.Souls[g].Calling); Assert.Contains("nobody leads", r.WorksFor(g)); Assert.Equal(-1, home.GuardsWanted); Assert.False(r.CanLetGo(me, g));
        r.Acclaim(me); Assert.Contains("goes home", r.LetGuardGo(me, g)); Assert.Equal(Job.None, r.Souls[g].Calling); Assert.Null(r.WorksFor(g));
    }

    [Fact]
    public void AStewardKeepsThePlaceWhileItsLeaderIsAway()
    {
        var r = Grown(); var me = r.SettleAsChild()!; var home = r.Places[r.Families[r.Souls[me.Soul].Family].Place];
        do r.RunDays(1); while ((r.Day + home.Id) % Realm.VoteDays != 1); r.Acclaim(me);      // the households have just voted, so the leader can step out and test steward takeover
        home.Treasury += 5000; r.CoinsBrought += 5000; var at = home.Centre;
        int k = r.Souls.First(p => r.CanName(me, p.Id) && r.NameSteward(me, p.Id).Contains("whenever")).Id; Assert.Equal(k, home.Steward); Assert.Equal(-1, r.Keeping(home)); Assert.False(r.CanName(me, k));
        r.LieDown(me, at, 0); r.RunDays(1);
        // A steward who is on the road themselves keeps nothing until they are home.
        for (int d = 0; d < 7 && r.Keeping(home) != k; d++) { Assert.True(r.Souls[k].Doing == Doing.Travel || r.Families[r.Souls[k].Family].Trip?.Who == k, $"{r.Souls[k].Doing}"); r.RunDays(1); r.Acclaim(me); }
        Assert.Equal(me.Soul, home.Leader); Assert.Equal(k, r.Keeping(home)); Assert.Contains(r.Souls[k].Name, r.RuleOf(home.Id)); Assert.Contains("is away", r.StewardInWords(k));
        string told = r.Wake(me); Assert.Contains("was to keep", told); Assert.Contains("The chest held", told); r.TakeUp(me); Assert.Equal(-1, r.Keeping(home)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Another who plays may be named, and gives the orders while the leader is away, and only then.
        Settler? other = null; for (int i = 0; i < 40 && other == null; i++) if (r.SettleAsChild() is { } next && r.CanName(me, next.Soul)) other = next;
        if (other != null) { r.NameSteward(me, other.Soul); Assert.Null(r.LedBy(other)); r.LieDown(me, at, 0); Assert.Same(home, r.LedBy(other)); Assert.Equal("You lead nobody.", r.StandDown(other)); r.EndSteward(other, other.Soul); Assert.Null(r.LedBy(other)); }
    }

    [Fact]
    public void TheChestStandsInWhicheverBuildingTheLeaderNames()
    {
        foreach (string plan in new[] { "market_hall", "chapel", "inn", "waystation" }) Assert.NotNull(Rooms.OfPlan(plan)!.Coffer);
        // Whoever leads villages here sees to a chest indoors, standing before it.
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })) { HourSeconds = 60 }; var r = frames.Realm; r.RunDays(5 * World.DaysPerYear); int stood = 0;
        for (int h = 0; h < 24 * 10; h++) { var f = frames.Next(); foreach (var s in r.Places.Where(s => s.ChestIn >= 0)) for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Nooks is { } n && n.Exists(x => Map.Distance(x.At, s.AtChest) < 0.05 && x.Pose == Pose.Talks)) stood++; }
        var halls = r.Places.Where(s => s.ChestIn >= 0).ToList(); Assert.NotEmpty(halls); Assert.All(halls, s => { var w = r.TownHall(s)!; Assert.True(Rooms.OfPlan(w.Plan)!.Covers(w.Place, s.ChestAt)); }); Assert.True(stood > 0, "nobody was seen at a chest in a town hall");
        // A player who leads names another, and it is carried there overnight.
        var me = r.SettleAsChild()!; r.Acclaim(me); var home = r.LedBy(me)!; foreach (var w in r.Halls(home)) { Assert.Contains("town hall", r.NameHall(me, w.Id)); r.RunDays(1); if (r.LedBy(me) != home) break; Assert.Equal(w.Id, home.ChestIn); Assert.True(Rooms.OfPlan(w.Plan)!.Covers(w.Place, home.ChestAt)); }
        r.StandDown(me); Assert.Equal("That is not yours to say.", r.NameHall(me, home.Hall)); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
