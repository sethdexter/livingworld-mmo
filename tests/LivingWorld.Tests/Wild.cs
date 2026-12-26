using LivingWorld.Sim;
namespace LivingWorld.Tests;

/// <summary>Wolves and boar: what they live on, whom they go for, and how they fight.</summary>
public class WildBeasts
{
    const double Tick = 1 / 60.0;
    static Realm Grown(int years, bool wolves = true) { var land = new Realm(new RealmOptions { Seed = 2, Wolves = wolves }); land.RunDays(years * World.DaysPerYear); return land; }

    [Fact]
    public void Packs_live_on_the_game_breed_and_have_beasts_when_the_winter_is_hard()
    {
        var land = Grown(3); Assert.InRange(land.Packs.Count, 4, 24); Assert.True(land.Packs.Max(p => p.Wolves.Max(w => w.Born)) > World.DaysPerYear); Assert.True(land.WolfKills > 0); Assert.Contains(land.Events, e => e.Kind == "wolves");
        double left = 0, full = 0; for (int i = 0; i < WildStock.Side * WildStock.Side; i++) { left += land.WildStock.Left(Wild.Game, i); full += land.WildStock.Full(Wild.Game, i); } Assert.InRange(left / full, 0.5, 0.98);
        Assert.InRange(land.People, Grown(3, false).People * 0.6, 1e9);
        // With the game gone they starve.
        int wolves = land.Packs.Sum(p => p.Wolves.Count); for (int d = 0; d < 200; d++) { for (int i = 0; i < WildStock.Side * WildStock.Side; i++) land.WildStock.Take(Wild.Game, i, 1e9); land.RunDays(1); }
        Assert.True(land.WolvesStarved > 5); Assert.True(land.Packs.Sum(p => p.Wolves.Count) < wolves * 0.7);
    }

    [Fact]
    public void A_land_from_before_there_were_wolves_has_them_once_it_is_told_to_and_keeps_them()
    {
        var land = new Realm(new RealmOptions { Seed = 1 }); var frames = new RealmFrames(land); frames.Skip(48); Assert.Empty(land.Packs); Assert.Empty(land.Creatures(land.Places[0].Centre, 2000, 12));
        land.Wolves = true; frames.Skip(48); Assert.NotEmpty(land.Packs); var again = Keeping.Read(Keeping.Write(new Kept { Land = frames })).Land;
        frames.Skip(24 * 20); again.Skip(24 * 20); Assert.Equal(land.Packs.Select(p => (p.Id, p.At, p.Fed, p.Wolves.Count)), again.Realm.Packs.Select(p => (p.Id, p.At, p.Fed, p.Wolves.Count)));
    }

    [Fact]
    public void A_boar_killed_is_so_much_less_game_and_a_wolf_killed_is_paid_for_where_it_had_beasts()
    {
        var land = Grown(2); var me = land.Settle(100); var at = land.Places.First(p => p.Living).Centre; var boar = land.Tracks(at, 12, 1500)!.Value; double was = land.WildStock.Left(Wild.Game, boar.Pack);
        var got = land.Kill(me, boar.Id)!.Value; Assert.Equal(Realm.BoarMeat, got.Meat); Assert.Equal(Realm.BoarMeat, me.Has(Ware.Meat)); Assert.InRange(was - land.WildStock.Left(Wild.Game, boar.Pack), 6.9, 7.1);
        Assert.Null(land.Kill(me, boar.Id)); Assert.DoesNotContain(land.Creatures(at, 1500, 12), c => c.Id == boar.Id);
        var pack = land.Packs.First(p => p.Robbed >= 0 && land.Places[p.Robbed].Wolfed > 0.5 && land.Places[p.Robbed].Treasury > 100); int n = pack.Wolves.Count; long all = land.CountCoins(), had = me.Coins;
        var skin = land.Kill(me, pack.Wolves[0].Id)!.Value; Assert.Equal(n - 1, pack.Wolves.Count); Assert.Equal(pack.Robbed, skin.Place); long pay = land.ClaimWolves(me, skin.Place); Assert.True(pay > 0); Assert.Equal(had + pay, me.Coins); Assert.Equal(all, land.CountCoins()); Assert.Equal(0, land.ClaimWolves(me, skin.Place));
    }

    [Fact]
    public void Fed_wolves_keep_away_by_day_and_hungry_ones_come_and_lose_heart_as_they_fall()
    {
        var land = Grown(1); var me = land.Settle(0); var pack = land.Packs.First(p => p.Wolves.Count >= 4); int wolf = pack.Wolves[0].Id; var at = new Point(pack.Den.X + 300, pack.Den.Y);
        pack.Fed = 1; Assert.False(land.WolfComes(wolf, 1, 3, me, Arm.Axe, 0, at, 12)); pack.Fed = 0.2; Assert.True(land.WolfComes(wolf, 1, 3, me, Arm.Axe, 0, at, 12)); Assert.False(land.WolfComes(wolf, 1, 3, me, Arm.Axe, 5, at, 12));
        Assert.True(land.WolfGoes(wolf, 0.4, 0, me, Arm.Axe, 0, at, 12));
    }

    [Fact]
    public void A_charge_goes_past_whoever_steps_aside_and_strikes_whoever_stands()
    {
        foreach (bool aside in new[] { false, true })
        {
            var who = new Settler(); var fray = new Fray(who) { Winds = true }; var at = new Point(0, 0); fray.Join(7, new(5, 0), Math.PI, Breed.Boar); var news = new List<FrayEvent>();
            for (double t = 0; t < 2 && !news.Exists(n => n.What is FrayNews.Struck or FrayNews.Slipped); t += Tick)
            {
                if (aside && !fray.Springing && fray.Foes[0].Clock > Breed.Boar.Gathers + 0.1 && fray.Foes[0].Doing == FoeDoing.Swinging) fray.Spring(Math.PI / 2); if (fray.Springing) at = new(at.X, at.Y + Combat.SpringPace * Tick);
                news.AddRange(fray.Step(Tick, at, 0, false));
            }
            Assert.Contains(news, n => n.What == (aside ? FrayNews.Slipped : FrayNews.Struck)); Assert.Equal(aside ? 100 : 100 - Breed.Boar.Harm, who.Health); Assert.Equal(aside, fray.Opening > 0);
        }
    }

    [Fact]
    public void Wolves_go_in_and_out_and_do_not_stand_to_be_hit()
    {
        var who = new Settler(); var fray = new Fray(who) { Winds = true }; for (int i = 0; i < 3; i++) Assert.True(fray.Join(20 + i, new(6, i * 3), 0, Breed.Wolf)); Assert.False(fray.Join(30, new(6, 0), 0, Breed.Wolf)); double near = 0, all = 0; int bites = 0;
        for (double t = 0; t < 8; t += Tick) { bites += fray.Step(Tick, new(0, 0), 0, false).Count(n => n.What == FrayNews.Struck); foreach (var f in fray.Foes) { all++; if (Map.Distance(f.At, new(0, 0)) < 2.3) near++; } }
        Assert.InRange(bites, 3, 10); Assert.InRange(near / all, 0.05, 0.7);
    }
}
