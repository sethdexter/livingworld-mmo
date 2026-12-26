using LivingWorld.Sim;
namespace LivingWorld.Tests;

/// <summary>What fighting and working on foot asks of whoever does it: breath, a spring out of the way, and getting better at it.</summary>
public class Feel
{
    const double Tick = 1 / 60.0;
    static (Settler, Fray) Begin(bool winds = true, double off = 2.2) { var who = new Settler(); var fray = new Fray(who) { Winds = winds }; Assert.True(fray.Join(1, new(off, 0), Math.PI)); return (who, fray); }

    [Fact]
    public void A_club_goes_past_whoever_springs_as_it_falls_and_leaves_an_opening()
    {
        var (who, fray) = Begin(); var at = new Point(0, 0); var news = new List<FrayEvent>(); bool sprung = false;
        for (double t = 0; t < 3 && !news.Exists(n => n.What is FrayNews.Slipped or FrayNews.Struck); t += Tick)
        {
            // On the spot, so that only the timing can save them and not the distance.
            if (!sprung && fray.Foes[0] is { Doing: FoeDoing.Swinging } f && f.Clock > Combat.TrollSwing * Combat.TrollLandsAt - 0.12) sprung = fray.Spring(Math.PI);
            news.AddRange(fray.Step(Tick, at, 0, false));
        }
        Assert.True(sprung); Assert.Contains(news, n => n.What == FrayNews.Slipped); Assert.Equal(100, who.Health); Assert.True(fray.Opening > 0);
        int before = fray.Foes[0].Health; for (double t = 0; t < 0.5 && !fray.Strike(Arm.Axe, 0); t += Tick) fray.Step(Tick, at, 0, false);
        news.Clear(); for (double t = 0; t < 0.6; t += Tick) news.AddRange(fray.Step(Tick, at, 0, false));
        Assert.Equal((int)Math.Round(Math.Round(27 * Mastery.Harm(Mastery.Least)) * Combat.OpeningHarm), before - fray.Foes[0].Health);
    }

    [Fact]
    public void Breath_runs_out_and_comes_back()
    {
        var who = new Settler(); var fray = new Fray(who) { Winds = true }; int blows = 0;
        for (double t = 0; t < 12; t += Tick) { if (fray.Strike(Arm.Axe, 0)) blows++; fray.Step(Tick, new(0, 0), 0, false); }
        Assert.InRange(blows, 5, 13); Assert.True(fray.Breath < 0.3);       // twelve seconds hold fourteen swings of an axe
        for (double t = 0; t < 5; t += Tick) fray.Step(Tick, new(0, 0), 0, false);
        Assert.Equal(1, fray.Breath, 3); Assert.True(fray.Spring(0)); Assert.True(fray.Springing); Assert.False(fray.Strike(Arm.Axe, 0));
    }

    [Fact]
    public void Without_winds_a_fight_goes_as_it_always_did()
    {
        var (who, fray) = Begin(winds: false); Assert.False(fray.Spring(0)); int blows = 0;
        for (double t = 0; t < 8.6; t += Tick) { if (fray.Strike(Arm.Axe, Math.PI)) blows++; fray.Step(Tick, new(0, 0), 0, false, inReach: false); }
        Assert.Equal(1, fray.Breath); Assert.InRange(blows, 9, 11); Assert.Equal(Mastery.Level(new Settler().ArmSkill(Arm.Axe)), Mastery.Level(who.ArmSkill(Arm.Axe)));
    }

    [Fact]
    public void Practice_makes_better_quickly_at_first_and_slower_later()
    {
        var who = new Settler(); double start = who.ArmSkill(Arm.Spear); int level = 0, first = 0, all = 0;
        for (int i = 1; i <= 4000; i++) { int up = who.Practise(Arm.Spear, Mastery.PerBlow); if (up > 0) { Assert.True(up > level); level = up; if (first == 0) first = i; all = i; } }
        Assert.InRange(first, 1, 40); Assert.True(all > first * 5); Assert.InRange(who.ArmSkill(Arm.Spear), start, Mastery.Most);
        Assert.True(Mastery.Harm(who.ArmSkill(Arm.Spear)) > Mastery.Harm(start)); Assert.True(Mastery.Pace(who.ArmSkill(Arm.Spear)) < Mastery.Pace(start)); Assert.Equal(start, who.ArmSkill(Arm.Axe));
    }

    [Fact]
    public void What_is_worth_doing_near_by_is_read_off_the_land_and_changes_nothing()
    {
        var land = new Realm(new RealmOptions { Seed = 1 }); var frames = new RealmFrames(land); frames.Skip(24 * World.DaysPerYear * 5 + 9); var me = land.Settle(500);
        var place = land.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
        // A copy of the land that nobody asks goes on day for day as the one that was asked.
        var other = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = me })).Land; var all = land.Prospects(me, place.Centre, 9);
        frames.Skip(24 * 10); other.Skip(24 * 10); Assert.Equal(other.Realm.Families.Select(f => (f.Coins, f.Members.Count)), land.Families.Select(f => (f.Coins, f.Members.Count)));
        Assert.InRange(all.Count, 1, 5); Assert.Contains(all, a => a.Kind == ProspectKind.Need); Assert.Equal(all.Count, all.Select(a => a.Id).Distinct().Count());
        Assert.All(all.Where(a => a.Kind == ProspectKind.Work), a => Assert.True(a.Pay > 0));
        // Somebody with food in the pack is not told to look for some.
        me.Take(Ware.Bread, 5); Assert.DoesNotContain(land.Prospects(me, place.Centre, 9), a => a.Id == "food");
    }
}
