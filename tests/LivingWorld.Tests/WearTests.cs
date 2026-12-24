using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class WearAndMending
{
    static World Town(int days, int trolls = 0, int people = 3000)
    {
        var w = new World(new WorldOptions { Seed = 1, People = people, Trolls = trolls });
        w.RunDays(days);
        return w;
    }
    static void WearOut(Settler s, Gear g, float below = 1) { for (int i = 0; i < 2000 && s.Condition(g) > below; i++) s.Stroke(g); }

    [Fact]
    public void Things_work_as_new_until_dull_and_never_stop_working()
    {
        var s = new Settler();
        int strokes = 0, told = 0;
        while (s.Condition(Gear.Axe) > 0) { if (s.Stroke(Gear.Axe)) told++; strokes++; if (s.Condition(Gear.Axe) >= Upkeep.Dull) Assert.Equal(1, s.Keenness(Gear.Axe)); }
        Assert.Equal(1, told);
        Assert.InRange(strokes, 300, 500);
        Assert.Equal(Upkeep.Worst, s.Keenness(Gear.Axe), 3);
        Assert.Equal(100, s.Condition(Gear.Pick));
        Assert.True(s.PatchUp(Gear.Axe));
        Assert.Equal((Upkeep.ByHand, 1f), (s.Condition(Gear.Axe), s.Keenness(Gear.Axe)));
        Assert.False(s.PatchUp(Gear.Axe));
        Assert.False(s.Renew(Gear.Axe));
        s.Take(Stuff.Tool, 1);
        Assert.True(s.Renew(Gear.Axe));
        Assert.Equal((100f, 0), (s.Condition(Gear.Axe), s.Has(Stuff.Tool)));
    }

    [Fact]
    public void A_dull_weapon_bites_less()
    {
        var s = new Settler(); var f = new Fray(s);
        Assert.True(f.Strike(Arm.Spear, 0));
        Assert.Equal(Combat.Of(Arm.Spear).Harm, f.SwungWith.Harm);
        Assert.True(s.Condition(Gear.Spear) < 100);
        WearOut(s, Gear.Spear, 0);
        var g = new Fray(s); g.Strike(Arm.Spear, 0);
        Assert.Equal((int)Math.Round(Combat.Of(Arm.Spear).Harm * Upkeep.Worst), g.SwungWith.Harm);
    }

    [Fact]
    public void A_smith_mends_for_a_fee_and_each_mending_leaves_a_little_less()
    {
        var w = Town(3); var s = w.Settle(5000);
        var smith = w.People.First(p => p.Alive && p.Job == Job.Smith && !p.Sick && p.JailDays == 0 && w.HaveMended(s, p.Id, Gear.Axe, w.HomeOf(p)).Say.Contains("no better"));
        var home = w.HomeOf(smith);
        WearOut(s, Gear.Axe);
        Assert.False(w.HaveMended(s, smith.Id, Gear.Axe, new Point(9000, 9000)).Done);
        Assert.False(w.HaveMended(s, smith.Id, Gear.Clothes, home).Done);
        var (done, paid, say) = w.HaveMended(s, smith.Id, Gear.Axe, home);
        Assert.True(done, say); Assert.True(paid > 0);
        Assert.Equal(5000 - paid, s.Coins);
        Assert.Equal(100 * Upkeep.MendingLoses, s.Condition(Gear.Axe), 2);
        Assert.Equal(1, s.DealingsWith(smith.Household));
        // They have only so many hours in a day.
        int more = 0;
        for (; more < 20; more++) { WearOut(s, Gear.Pick); if (!w.HaveMended(s, smith.Id, Gear.Pick, home).Done) break; }
        Assert.InRange(more, 0, Upkeep.MendsADay - 1);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void A_forge_and_a_lump_of_ore_will_do_it_too()
    {
        var w = Town(1); var s = w.Settle(100000);
        var at = new Point(40, 40);
        WearOut(s, Gear.Hammer);
        Assert.False(w.MendAtForge(s, Gear.Hammer, at).Done);
        s.Take(Stuff.Log, 20);
        var forge = w.OpenRoom(s, Fitting.Forge, at);
        Assert.NotNull(forge);
        Assert.Contains("ore", w.MendAtForge(s, Gear.Hammer, at).Say);
        s.Take(Stuff.Ore, 1);
        Assert.True(w.MendAtForge(s, Gear.Hammer, at).Done);
        Assert.Equal(0, s.Has(Stuff.Ore));
    }

    [Fact]
    public void Townsfolk_mend_and_replace_and_few_go_in_rags()
    {
        var w = Town(200);
        Assert.True(w.ToolsMended > w.ToolsRenewed && w.ToolsRenewed > 100, $"{w.ToolsMended} mended, {w.ToolsRenewed} new");
        Assert.True(w.ClothesMended > 100 && w.ClothesRenewed > 100);
        var town = w.People.Where(p => p.Alive && p.Side == Side.Town).ToList();
        Assert.InRange(town.Count(p => p.Clothes < Upkeep.Rags), 0, town.Count / 12);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void Clothes_that_want_mending_are_work_for_a_settler()
    {
        var w = Town(40); var s = w.Settle();
        w.TakeUp(s, Profession.Textiles);
        // Somebody's coat gives out sooner or later, though not on a day anybody can name.
        for (int h = 0; h < 24 * 20 && (w.Hour != 12 || !w.Board(Profession.Textiles).Any(o => o.Grade == 1)); h++) w.StepHour();
        var offer = w.Board(Profession.Textiles).First(o => o.Grade == 1);
        var home = w.Households[w.People[offer.Client].Household];
        float before = home.Members.Min(id => w.People[id].Clothes);
        var job = w.TakeJobFor(s, offer);
        Assert.NotNull(job);
        var step = w.Work(job!, w.PlaceOf(job!)!.Value);
        Assert.True(step.Finished && step.Paid > 0 && step.Experience > 0, step.Say);
        Assert.True(home.Members.Average(id => w.People[id].Clothes) > before);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void Pay_for_errands_settles_where_it_suits_both_sides()
    {
        var kinds = new[] { JobKind.Letters, JobKind.Carriage };
        double Average(int trolls)
        {
            var w = Town(100, trolls, 10000); double sum = 0;
            for (int d = 0; d < 100; d++) { w.RunDays(1); sum += kinds.Average(w.GoingRate) / 100; }
            return sum;
        }
        double[] rates = new double[2];
        Parallel.For(0, 2, i => rates[i] = Average(i * 300));
        Assert.InRange(rates[0], Errand.LowestRate * 1.5, Errand.HighestRate * 0.9);
        Assert.True(rates[1] < rates[0], $"with more people idle it pays less: {rates[1]:0.00} against {rates[0]:0.00}");
    }

    [Fact]
    public void Gear_is_written_down_and_a_damaged_record_does_no_harm()
    {
        var s = new Settler(); WearOut(s, Gear.Axe, 50); s.Stroke(Gear.Clothes);
        var t = new Settler(); t.Restore(s.RecordGear());
        Assert.Equal(s.Condition(Gear.Axe), t.Condition(Gear.Axe));
        t.Restore((GearRecord?)null);
        t.Restore(new GearRecord(new[] { float.NaN, -5, 900 }, new[] { -3 }));
        Assert.Equal((100f, 0f, 100f, 100f), (t.Condition(Gear.Spear), t.Condition(Gear.SwordAndShield), t.Condition(Gear.Maul), t.Condition(Gear.Clothes)));
        t.Restore(new GearRecord(null!, null!));
    }
}
