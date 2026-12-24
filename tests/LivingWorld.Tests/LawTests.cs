using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class CrimeAndLaw
{
    static World At(int hour, int days = 2, ulong seed = 1)
    {
        var w = new World(new WorldOptions { Seed = seed, People = 3000, Trolls = 0 });
        w.RunDays(days);
        while (w.Hour != hour) w.StepHour();
        return w;
    }
    static Person Baker(World w) => w.People.First(p => p.Alive && p.Job == Job.Baker && p.Stock > 5 && p.JailDays == 0 && w.Households[p.Household].Coins > 2000);
    static void Known(World w, Settler s, Person p)
    {
        for (int i = 0; i < 20 && s.DealingsWith(p.Household) < Justice.KnowsWell; i++) { s.Take(Stuff.Bread, 1); p.Stock = Math.Min(p.Stock, 20); w.SellTo(s, p.Id, Stuff.Bread, 1); }
        Assert.True(s.DealingsWith(p.Household) >= Justice.KnowsWell);
    }

    [Fact]
    public void The_square_at_noon_has_eyes_and_the_road_at_night_has_none()
    {
        var w = At(12);
        var buyer = w.People.First(p => p.Alive && p.Place == Place.Market);
        var noon = w.Rob(w.Settle(), buyer.Id, w.PositionOf(buyer));
        Assert.True(noon.Done && noon.Seen > 3, noon.Say);
        w = At(3);
        var victim = Baker(w); var s = w.Settle();
        victim.Place = victim.LastPlace = Place.Road; victim.TripDays = 1; victim.TripStart = w.Day - 1;     // out on the north road with a cart
        var night = w.Rob(s, victim.Id, w.PositionOf(victim));
        Assert.True(night.Done && night.Coins > 0, night.Say);
        Assert.Equal((0, "Nobody saw."), (night.Seen, night.Say));
        w.RunDays(4);
        Assert.False(w.Wanted(s));
        Assert.Empty(w.GuardsWhoKnow(s, Map.Market));
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void Someone_who_knows_the_thief_gives_the_name_and_a_stranger_only_the_coat()
    {
        var w = At(23);
        var p = Baker(w);
        Settler friend = w.Settle(), stranger = w.Settle();
        Known(w, friend, p); friend.Dress(1, false); stranger.Dress(2, false);
        Assert.True(w.Steal(friend, p.Id, 2, w.HomeOf(p)).Seen >= 1);
        Assert.True(w.Steal(stranger, p.Id, 2, w.HomeOf(p)).Seen >= 1);
        Assert.True(w.Shuns(p.Id, friend));
        w.RunDays(1);
        Assert.True(w.Wanted(friend));
        Assert.False(w.Wanted(stranger));
        var post = w.PositionOf(w.People.First(x => x.Alive && x.Job == Job.Guard && x.Place == Place.Work || x.Alive && x.Job == Job.Guard));
        while (w.Hour != 12) w.StepHour();
        var guard = w.People.First(x => x.Alive && x.Job == Job.Guard && x.Place == Place.Work);
        post = w.PositionOf(guard);
        Assert.Contains(guard.Id, w.GuardsWhoKnow(friend, post));
        Assert.Contains(guard.Id, w.GuardsWhoKnow(stranger, post));     // by the coat
        stranger.Dress(3, false);
        Assert.Empty(w.GuardsWhoKnow(stranger, post));
        friend.Dress(3, true);
        Assert.Empty(w.GuardsWhoKnow(friend, post));                    // a hood hides a wanted face
        w.RunDays(Justice.DescriptionFades + 1);
        Assert.DoesNotContain(w.Crimes, c => c.By == stranger);
        Assert.Contains(w.Crimes, c => c.By == friend);
    }

    [Fact]
    public void An_arrest_pays_the_victim_back_and_closes_the_matter()
    {
        var w = At(23);
        var p = Baker(w); var s = w.Settle(5000);
        Known(w, s, p);
        long home = w.Households[p.Household].Coins;
        long taken = w.Rob(s, p.Id, w.HomeOf(p)).Coins;
        Assert.Equal(home - taken, w.Households[p.Household].Coins);
        while (w.Hour != 21) w.StepHour();
        long fine = w.FineOn(s), coins = s.Coins; home = w.Households[p.Household].Coins;
        Assert.Equal(Justice.Fine[(int)CrimeKind.Robbery] + 2 * taken, fine);
        Assert.Equal((fine, 0), w.Arrest(s));
        Assert.Equal((coins - fine, home + taken, false), (s.Coins, w.Households[p.Household].Coins, w.Wanted(s)));
        Assert.False(w.Shuns(p.Id, s));
        Assert.Equal((0L, 0), w.Arrest(s));
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void A_murder_is_for_good_and_the_poor_work_it_off()
    {
        var w = At(12);
        var p = w.People.First(x => x.Alive && x.Place == Place.Market); var s = w.Settle();
        var deed = w.Kill(s, p.Id, w.PositionOf(p));
        Assert.True(deed.Done); Assert.False(p.Alive);
        Assert.DoesNotContain(p.Id, w.Households[p.Household].Members);
        Assert.False(w.Kill(s, p.Id, w.PositionOf(p)).Done);
        w.RunDays(1);
        Assert.Contains(w.Crimes, c => c.By == s && c.Reported);
        var (paid, days) = w.Arrest(s);
        Assert.Equal((0L, Justice.MostDays), (paid, days));
        w.RunDays(5);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void The_wronged_and_those_who_have_heard_will_not_deal()
    {
        var w = At(12);
        var p = Baker(w); var s = w.Settle(1000);
        Known(w, s, p);
        w.Steal(s, p.Id, 1, w.HomeOf(p));
        w.RunDays(1);
        for (int night = 0; night < 6 && !w.Wanted(s); night++) { while (w.Hour != 23) w.StepHour(); w.Steal(s, p.Id, 1, w.HomeOf(p)); w.RunDays(1); }      // some nights nobody is at home to see it
        Assert.True(w.Wanted(s));
        while (w.Hour != 12) w.StepHour();
        s.Take(Stuff.Bread, 5);
        Assert.Equal(0, w.SellTo(s, p.Id, Stuff.Bread, 1).Units);
        Assert.All(w.Board(), o => Assert.NotNull(w.WhyNot(s, o)));
        Assert.All(w.Board(), o => Assert.Null(w.WhyNot(w.Settle(), o) is { } r && r.Contains("nothing to do") ? r : null));
    }

    [Fact]
    public void Too_far_away_or_no_one_there()
    {
        var w = At(12); var s = w.Settle(); var p = Baker(w);
        Assert.False(w.Steal(s, p.Id, 1, new Point(5000, 5000)).Done);
        Assert.False(w.Rob(s, -1, Map.Market).Done);
        Assert.False(w.Rob(new Settler(), p.Id, w.HomeOf(p)).Done);
        Assert.Empty(w.Crimes);
    }
}
