using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class Fighting
{
    const double Tick = 1 / 60.0;

    /// <summary>Runs a fight for so many seconds with the person standing where they are, and gathers what happened.</summary>
    static List<FrayEvent> Run(Fray fray, double seconds, Point at, double facing = 0, bool guarding = false, bool inReach = true, Func<Fray, bool>? until = null)
    {
        var all = new List<FrayEvent>();
        for (double t = 0; t < seconds; t += Tick)
        {
            all.AddRange(fray.Step(Tick, at, facing, guarding, inReach));
            if (until?.Invoke(fray) ?? false) break;
        }
        return all;
    }

    [Fact]
    public void Only_the_spear_outreaches_a_club()
    {
        foreach (var w in Combat.Weapons)
        {
            if (w.Arm == Arm.None) continue;
            Assert.Equal(w.Arm == Arm.Spear, w.Reach > Combat.TrollReach);
            Assert.True(w.Harm > 0 && w.Seconds > 0 && w.LandsAt is > 0 and < 1, w.Name);
        }
        Assert.Equal(Enum.GetValues<Arm>().Length, Combat.Weapons.Length);
        for (int i = 0; i < Combat.Weapons.Length; i++) Assert.Equal((Arm)i, Combat.Weapons[i].Arm);
    }

    [Fact]
    public void Standing_still_the_third_blow_strikes_you_down()
    {
        var who = new Settler();
        var fray = new Fray(who);
        Assert.True(fray.Join(1, new(6, 0), Math.PI));
        var news = Run(fray, 30, new(0, 0), until: f => who.Health <= 0);
        Assert.Equal(3, news.Count(n => n.What == FrayNews.Struck));
        Assert.Contains(news, n => n.What == FrayNews.StruckDown);
        Assert.Equal(0, who.Health);
        // With nobody left to fight, the troll goes back to where it stood.
        news = Run(fray, 20, new(0, 0));
        Assert.Contains(news, n => n.What == FrayNews.FoeLeft);
        Assert.Empty(fray.Foes);
        Assert.False(fray.Join(1, new(6, 0), 0), "nobody goes for someone already struck down");
    }

    [Fact]
    public void Stepping_back_out_of_reach_makes_the_club_miss()
    {
        var who = new Settler();
        var fray = new Fray(who);
        fray.Join(1, new(6, 0), Math.PI);
        Run(fray, 10, new(0, 0), until: f => f.Foes[0].Doing == FoeDoing.Swinging);
        Assert.Equal(FoeDoing.Swinging, fray.Foes[0].Doing);
        // The wind-up is the time there is: a person walks 4.2 m a second, and less than a metre is needed.
        double windUp = Combat.TrollSwing * Combat.TrollLandsAt;
        Assert.True((Combat.TrollReach - Combat.TrollStandsOff) / windUp < 4.2, "a walking step gets clear of the club");
        var news = Run(fray, 1, new(-1.2, 0));
        Assert.Contains(news, n => n.What == FrayNews.Dodged);
        Assert.Equal(100, who.Health);
    }

    [Fact]
    public void A_raised_shield_takes_most_of_a_blow_but_only_from_the_front()
    {
        var front = new Settler();
        var fray = new Fray(front);
        fray.Join(1, new(6, 0), Math.PI);
        var news = Run(fray, 10, new(0, 0), facing: 0, guarding: true, until: f => front.Health < 100);
        Assert.Contains(news, n => n.What == FrayNews.Guarded);
        Assert.True(100 - front.Health < Combat.TrollHarm / 3, $"the shield let {100 - front.Health} through");

        var back = new Settler();
        fray = new Fray(back);
        fray.Join(1, new(6, 0), Math.PI);
        news = Run(fray, 10, new(0, 0), facing: Math.PI, guarding: true, until: f => back.Health < 100);
        Assert.Contains(news, n => n.What == FrayNews.Struck);
        Assert.Equal(100 - Combat.TrollHarm, back.Health);
    }

    [Fact]
    public void Each_thing_in_hand_fights_its_own_way()
    {
        // A spear strikes a troll that is still coming, from further off than its club reaches.
        var who = new Settler();
        var fray = new Fray(who);
        fray.Join(1, new(3.2, 0), Math.PI);
        Assert.True(fray.Strike(Arm.Spear, 0));
        Assert.False(fray.Strike(Arm.Spear, 0), "one blow at a time");
        var news = Run(fray, Combat.Of(Arm.Spear).Seconds * 0.6, new(0, 0));
        Assert.Contains(news, n => n.What == FrayNews.FoeStruck);
        Assert.Equal(FoeDoing.Reeling, fray.Foes[0].Doing);
        Assert.Equal(100, who.Health);

        // A maul is slow, so it is swung as the troll comes in. It lays the troll on its back, and it stays there a while.
        fray = new Fray(new Settler());
        fray.Join(1, new(3.6, 0), Math.PI);
        fray.Strike(Arm.Maul, 0);
        news = Run(fray, 5, new(0, 0), until: f => f.Foes[0].Doing == FoeDoing.Down);
        Assert.Contains(news, n => n.What == FrayNews.FoeFelled);
        Run(fray, Combat.TrollDown - 0.2, new(0, 0));
        Assert.Equal(FoeDoing.Down, fray.Foes[0].Doing);

        // A blow at nothing, or the wrong way, meets nothing.
        fray = new Fray(new Settler());
        fray.Join(1, new(3.0, 0), Math.PI);
        fray.Strike(Arm.Axe, Math.PI);
        news = Run(fray, Combat.Of(Arm.Axe).Seconds, new(0, 0), until: f => !f.Swinging);
        Assert.Contains(news, n => n.What == FrayNews.Swished);
        Assert.False(new Fray(new Settler()).Strike(Arm.None, 0), "bare hands are no weapon against a troll");
    }

    [Fact]
    public void Enough_blows_kill_a_troll_and_a_blow_taken_spoils_your_own()
    {
        var who = new Settler();
        var fray = new Fray(who);
        fray.Join(7, new(2.0, 0), Math.PI);
        int blows = 0;
        var news = new List<FrayEvent>();
        // A sword and shield, fought well: guard up for the club, a cut in each breath the troll takes.
        for (double t = 0; t < 120 && fray.Foes.Count > 0; t += Tick)
        {
            var foe = fray.Foes[0];
            bool resting = foe.Doing is FoeDoing.Resting or FoeDoing.Reeling;
            if (resting && fray.Strike(Arm.SwordAndShield, 0)) blows++;
            news.AddRange(fray.Step(Tick, new(0, 0), 0, guarding: !resting));
        }
        Assert.Contains(news, n => n.What == FrayNews.FoeKilled && n.Foe == 7);
        Assert.Equal((int)Math.Ceiling(Combat.TrollHealth / (double)Combat.Of(Arm.SwordAndShield).Harm), blows);
        Assert.True(who.Health > 0, $"fought well, the swordsman lives: {who.Health}");
        Assert.DoesNotContain(news, n => n.What == FrayNews.Struck);

        // Swinging a slow maul into a club already on its way: the club lands first and the maul's blow is lost.
        who = new Settler();
        fray = new Fray(who);
        fray.Join(8, new(2.0, 0), Math.PI);
        Run(fray, 5, new(0, 0), until: f => f.Foes[0].Doing == FoeDoing.Swinging);
        Assert.True(fray.Strike(Arm.Maul, 0));
        news = Run(fray, 2, new(0, 0), until: f => !f.Swinging);
        Assert.Contains(news, n => n.What == FrayNews.Struck);
        Assert.DoesNotContain(news, n => n.What is FrayNews.FoeFelled or FrayNews.FoeStruck);
        Assert.Equal(100, fray.Foes[0].Health);
        Assert.False(fray.Strike(Arm.Maul, 0), "winded for a moment after a blow");
    }

    [Fact]
    public void Only_a_heavy_blow_stops_a_club_already_on_its_way()
    {
        foreach (var (arm, stops) in new[] { (Arm.Spear, false), (Arm.Axe, false), (Arm.Hammer, true), (Arm.Maul, true) })
        {
            var who = new Settler();
            var fray = new Fray(who);
            fray.Join(1, new(2.0, 0), Math.PI);
            Run(fray, 0.05, new(0, 0));
            Assert.Equal(FoeDoing.Swinging, fray.Foes[0].Doing);
            // The blow is timed to land just before the club would.
            var with = Combat.Of(arm);
            double lands = Combat.TrollSwing * Combat.TrollLandsAt - 0.08, starts = lands - with.Seconds * with.LandsAt;
            if (starts < 0) { fray.Foes[0].Clock -= -starts + 0.05; starts = 0.05; }
            Run(fray, starts - 0.05 + Tick / 2, new(0, 0));
            Assert.True(fray.Strike(arm, 0));
            var news = Run(fray, 1.2, new(0, 0), until: f => !f.Swinging);
            Assert.Contains(news, n => n.What is FrayNews.FoeStruck or FrayNews.FoeFelled);
            Assert.Equal(!stops, news.Any(n => n.What == FrayNews.Struck));
            Assert.Equal(stops ? 100 : 100 - Combat.TrollHarm, who.Health);
        }
    }

    [Fact]
    public void No_more_than_three_come_at_once_and_they_give_up_on_someone_they_cannot_reach()
    {
        var who = new Settler();
        var fray = new Fray(who);
        for (int i = 0; i < 5; i++) fray.Join(i, new(8, i * 3), Math.PI);
        Assert.Equal(Combat.AtOnce, fray.Foes.Count);
        // Up a stair, out of their reach: they push for a while, give it up and go back to their places.
        var news = Run(fray, 40, new(0, 0), inReach: false);
        Assert.Equal(Combat.AtOnce, news.Count(n => n.What == FrayNews.FoeLeft));
        Assert.Empty(fray.Foes);
        Assert.Equal(100, who.Health);

        // A wall in the way does the same.
        fray.Join(9, new(8, 0), Math.PI);
        for (double t = 0; t < 40; t += Tick) news.AddRange(fray.Step(Tick, new(0, 0), 0, false, true, (from, to) => to.X > 5));
        Assert.Empty(fray.Foes);
        Assert.Equal(100, who.Health);

        // Nor does a club go through a wall: a troll right outside one cannot strike someone right inside it.
        // (The wall stands half a metre from the person, and a troll is a metre through the middle.)
        fray.Join(11, new(2.0, 0), Math.PI);
        for (double t = 0; t < 3; t += Tick) fray.Step(Tick, new(0, 0), 0, false, true, (from, to) => to.X - 1 > 0.5);
        Assert.Equal(100, who.Health);
        Assert.NotEqual(FoeDoing.Swinging, fray.Foes[0].Doing);
        fray.Foes.Clear();

        // And nobody has to stay and fight: a troll is left behind by anyone who walks away.
        fray = new Fray(who);
        fray.Join(10, new(6, 0), Math.PI);
        double x = 0;
        for (double t = 0; t < 30 && fray.Foes.Count > 0; t += Tick) { x -= 4.2 * Tick; fray.Step(Tick, new(x, 0), Math.PI, false); }
        Assert.Empty(fray.Foes);
        Assert.Equal(100, who.Health);
    }

    [Fact]
    public void A_troll_that_went_back_hurt_is_no_better_when_it_comes_again()
    {
        var fray = new Fray(new Settler());
        fray.Join(3, new(3, 0), Math.PI);
        fray.Strike(Arm.Spear, 0);
        Run(fray, 0.5, new(0, 0));
        int left = fray.Foes[0].Health;
        Assert.Equal(Combat.TrollHealth - Combat.Of(Arm.Spear).Harm, left);
        fray.Break();
        Run(fray, 30, new(-40, 0));
        Assert.Empty(fray.Foes);
        fray.Join(3, new(3, 0), Math.PI);
        Assert.Equal(left, fray.Foes[0].Health);
    }

    [Fact]
    public void Wounds_last_and_mend_slowly()
    {
        var who = new Settler();
        var fray = new Fray(who);
        fray.Join(1, new(2, 0), Math.PI);
        Run(fray, 10, new(0, 0), until: f => who.Health < 100);
        int hurt = who.Health;
        Assert.Equal(100 - Combat.TrollHarm, hurt);
        who.Rest(Combat.MendsAfterHours);
        Assert.Equal(hurt, who.Health);
        who.Rest(1);
        Assert.Equal(hurt + Combat.MendsPerHour, who.Health);
        who.Rest(1000);
        Assert.Equal(100, who.Health);

        // Struck down, nothing mends until they have come round. They wake badly hurt, limping.
        Run(fray, 60, new(0, 0), until: f => who.Health <= 0);
        Assert.Equal(0, who.Health);
        who.Rest(50);
        Assert.Equal(0, who.Health);
        who.ComeRound();
        Assert.Equal(Combat.WakesWith, who.Health);
        Assert.True(who.Limps);
        who.Restore(500); Assert.Equal(100, who.Health);
        who.Restore(-3); Assert.Equal(1, who.Health);
    }
}

public class Sieges
{
    static World WithABandFormingUp(out Warband band)
    {
        var w = new World(new WorldOptions { Seed = 5, People = 2000, Trolls = 700 });
        for (int h = 0; h < 24 * 400 && !w.Bands.Any(b => b.State == BandState.Forming); h++) w.StepHour();
        band = w.Bands.First(b => b.State == BandState.Forming);
        return w;
    }

    [Fact]
    public void A_band_forms_up_in_sight_of_the_place_before_it_strikes()
    {
        var w = WithABandFormingUp(out var band);
        Assert.Equal(World.FormsUpHours, band.HoursLeft);
        Assert.Contains(w.Events, e => e.Kind == "march" && e.Text.Contains("form up"));
        int battles = w.Battles.Count, size = band.Members.Count;
        for (int h = 1; h < World.FormsUpHours; h++)
        {
            w.StepHour();
            Assert.Equal(BandState.Forming, band.State);
            Assert.Equal(battles, w.Battles.Count);
        }
        w.StepHour();
        Assert.Equal(battles + 1, w.Battles.Count);
        Assert.Equal(size, w.Battles[^1].Trolls.Count);
        Assert.True(band.State == BandState.Returning || !w.Bands.Contains(band));
    }

    [Fact]
    public void While_it_forms_up_the_band_stands_in_the_line_it_will_fight_in()
    {
        var w = new World(new WorldOptions { Seed = 5, People = 2000, Trolls = 700 });
        var maker = new FrameMaker(w);
        Frame f = maker.Next();
        for (int h = 0; h < 24 * 400 && !w.Bands.Any(b => b.State == BandState.Forming && b.HoursLeft == 1); h++) f = maker.Next();
        var band = w.Bands.First(b => b.State == BandState.Forming);
        var standing = new Dictionary<int, Point>();
        for (int i = 0; i < f.Count; i++)
            if (band.Members.Contains(f.Walkers[i].Id)) { f.Walkers[i].At(1, out var at, out _, out bool moving); Assert.False(moving); standing[f.Walkers[i].Id] = at; }
        Assert.Equal(band.Members.Count, standing.Count);
        for (int i = 0; i < band.Members.Count; i++)
            Assert.True(Map.Distance(standing[band.Members[i]], Ranks.Spot(band.Target, i, band.Members.Count, false).At) < 0.01);
        Assert.Contains(f.Bands, b => b.State == BandState.Forming);
        // And when the fight begins, nobody in the line has to move.
        var ids = band.Members.ToList();
        f = maker.Next();
        Assert.Contains(f.Battles, b => b.Site == band.Target);
        for (int i = 0; i < f.Count; i++)
            if (standing.TryGetValue(f.Walkers[i].Id, out var was)) { f.Walkers[i].At(0.5, out var at, out _, out _); Assert.True(Map.Distance(was, at) < 0.01); Assert.True(f.Walkers[i].Fights); }
    }

    [Fact]
    public void A_settler_who_brings_down_a_troll_is_paid_and_the_band_is_one_fewer()
    {
        var w = WithABandFormingUp(out var band);
        var who = w.Settle();
        long coins = w.CountCoins(), treasury = w.Treasury;
        int size = band.Members.Count, troll = band.Members[0], killed = w.Today.Killed;
        Assert.Equal(World.TrollBounty, w.Fell(who, troll));
        Assert.False(w.People[troll].Alive);
        Assert.Equal(size - 1, band.Members.Count);
        Assert.Equal(World.TrollBounty, who.Coins);
        Assert.Equal(treasury - World.TrollBounty, w.Treasury);
        Assert.Equal(coins, w.CountCoins());
        Assert.Equal(killed + 1, w.Today.Killed);
        Assert.Equal(-1, w.Fell(who, troll));                     // it cannot be brought down twice
        Assert.Equal(-1, w.Fell(new Settler(), band.Members[0])); // nor by someone who is not of this world
        Assert.Equal(-1, w.Fell(who, w.People.First(p => p.Alive && p.Side == Side.Town).Id));
        // The fight that follows is with the trolls who are left: an extra defender only ever helps.
        for (int h = 0; h < World.FormsUpHours; h++) w.StepHour();
        Assert.Equal(size - 1, w.Battles[^1].Trolls.Count);
        Assert.Equal(coins, w.CountCoins());
    }

    [Fact]
    public void The_last_troll_of_a_band_takes_the_band_with_it()
    {
        var w = WithABandFormingUp(out var band);
        var who = w.Settle();
        w.Treasury = 500;       // a poor town pays what it has, and no more
        long coins = w.CountCoins();
        long paid = 0;
        foreach (int id in band.Members.ToList()) paid += w.Fell(who, id);
        Assert.Equal(500, paid);
        Assert.Equal(0, w.Treasury);
        Assert.DoesNotContain(band, w.Bands);
        Assert.Contains(w.Events, e => e.Text.Contains("cut down by a settler"));
        Assert.Equal(coins, w.CountCoins());
        int battles = w.Battles.Count;
        w.RunDays(2);
        Assert.Equal(coins, w.CountCoins());
        Assert.DoesNotContain(w.Battles.Skip(battles), b => b.Trolls.Count == 0);
    }
}
