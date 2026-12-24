using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class ProfessionsAndHireBoard
{
    static World Morning(ulong seed = 1, int days = 0, int trolls = 0)
    {
        var w = new World(new WorldOptions { Seed = seed, People = 3000, Trolls = trolls });
        w.RunDays(days);
        while (w.Hour != 9) w.StepHour();
        return w;
    }

    /// <summary>A settler who has reached a level by the only road there is to it.</summary>
    static Settler Tradesman(World w, Profession p, int level)
    {
        var s = w.Settle();
        var experience = new int[Professions.Count];
        experience[(int)p] = Professions.ExperienceForLevel(level);
        s.Career.Restore(new CareerRecord((int)p, experience, 0, 0, 0), w.Day);
        return s;
    }

    static (World World, JobOffer Offer) Find(JobKind kind, int grade = 0, int days = 0)
    {
        for (ulong seed = 1; seed < 8; seed++)
        {
            var w = Morning(seed, kind == JobKind.Letters ? 14 : days);     // it takes a while to miss somebody
            for (int h = 0; h < 24 * 6; h++, w.StepHour())
                if (w.Board().FirstOrDefault(o => o.Kind == kind && (grade == 0 || o.Grade == grade)) is { } found) return (w, found);
        }
        throw new Xunit.Sdk.XunitException($"No {kind} of grade {grade} on any board");
    }

    static void Supply(Settler s, JobOffer o) { if (o.Brings is { } b) Assert.Equal(b.Count, s.Take(b.What, b.Count)); }

    static JobStep Through(World w, Contract c)
    {
        JobStep step = default;
        for (int i = 0; i < 10 && c.State == JobState.Open; i++) { step = w.Work(c, w.PlaceOf(c)!.Value); Assert.True(step.Moved, step.Say); }
        return step;
    }

    [Fact]
    public void Reading_the_board_changes_nothing()
    {
        var a = Morning(3, 2, 120); var b = Morning(3, 2, 120);
        for (int h = 0; h < 72; h++) { a.StepHour(); b.StepHour(); Assert.Equal(b.Board(), b.Board()); }
        Assert.Equal(a.Fingerprint(), b.Fingerprint());
    }

    [Theory]
    [InlineData(JobKind.Firewood)]
    [InlineData(JobKind.RaiseHouse)]
    [InlineData(JobKind.Carriage)]
    [InlineData(JobKind.Letters)]
    [InlineData(JobKind.Tending)]
    [InlineData(JobKind.WallStone)]
    [InlineData(JobKind.WallWork)]
    [InlineData(JobKind.Loaves)]
    [InlineData(JobKind.NewTool)]
    public void Every_kind_of_job_can_be_done_and_pays_what_it_said(JobKind kind)
    {
        var (w, offer) = Find(kind);
        var s = Tradesman(w, offer.Profession, 5);
        Supply(s, offer);
        var c = w.TakeJobFor(s, offer);
        Assert.NotNull(c);
        Assert.Equal(offer.Pay, w.HeldCoins);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
        Assert.DoesNotContain(offer, w.Board());
        Assert.Null(w.TakeJobFor(s, offer));                    // nobody can take it twice
        bool town = c!.Payer < 0;
        var end = Through(w, c);
        Assert.True(end.Finished);
        Assert.Equal(offer.Pay - (town ? 0 : offer.Pay / 16), end.Paid);
        Assert.Equal((end.Paid, 0L), (s.Coins, w.HeldCoins));
        Assert.Equal(Professions.ExperienceFor(offer.Grade), end.Experience);
        Assert.Equal((JobState.Done, 1, 0), (c.State, s.Career.Done, s.LoadWeight));
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
        Assert.DoesNotContain(w.Board(), o => o.Kind == kind && o.Client == offer.Client && o.Variant == offer.Variant);
        Assert.False(w.Work(c, new Point(0, 0)).Moved);
    }

    [Fact]
    public void Firewood_ends_up_in_the_house_it_was_wanted_in()
    {
        var (w, offer) = Find(JobKind.Firewood);
        var s = w.Settle(); var home = w.Households[w.People[offer.Client].Household];
        int before = home.Wood; long coins = home.Coins;
        var c = w.TakeJobFor(s, offer)!;
        Assert.Equal(coins - offer.Pay, home.Coins);
        var at = w.PlaceOf(c)!.Value;
        Assert.False(w.Work(c, at).Moved);                      // no logs
        Supply(s, offer);
        Assert.False(w.Work(c, new Point(at.X + 40, at.Y)).Moved);      // not there
        Assert.Equal(before, home.Wood);
        Assert.True(w.Work(c, at).Finished);
        Assert.Equal((before + offer.Units, 0), (home.Wood, s.Has(Stuff.Log)));
    }

    [Fact]
    public void A_master_builder_can_finish_a_house_and_the_family_moves_in()
    {
        var (w, offer) = Find(JobKind.RaiseHouse, 3);
        var s = Tradesman(w, Profession.Infrastructure, 4);
        Supply(s, offer);
        var c = w.TakeJobFor(s, offer)!;
        var home = w.Households[w.People[offer.Client].Household];
        Assert.True(Through(w, c).Finished);
        Assert.Equal(House.Finished, w.Houses[c.Site].Stage);
        Assert.Equal((c.Site, home.Id), (home.House, w.Houses[c.Site].Household));
        w.RunDays(5);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void A_load_belongs_to_its_owner_and_weighs_on_whoever_carries_it()
    {
        var (w, offer) = Find(JobKind.Carriage);
        var s = Tradesman(w, Profession.Transportation, 4);
        Person seller = w.People[offer.From], buyer = w.People[offer.Client];
        int stock = seller.Stock, inputs = buyer.Inputs;
        var c = w.TakeJobFor(s, offer)!;
        Assert.Equal(stock - offer.Units, seller.Stock);        // set aside at once
        s.Take(Stuff.Log, 1000);
        Assert.False(w.Work(c, w.HomeOf(seller)).Moved);        // no room for it
        s.Spend(Stuff.Log, s.Has(Stuff.Log));
        Assert.True(w.Work(c, w.HomeOf(seller)).Moved);
        Assert.Equal(offer.LoadWeight, s.Weight);
        Assert.Equal(inputs, buyer.Inputs);
        Assert.True(w.Work(c, w.HomeOf(buyer)).Finished);
        Assert.Equal((0, inputs + offer.Units), (s.Weight, buyer.Inputs));
    }

    [Fact]
    public void Letters_make_friends_dearer_to_each_other()
    {
        var (w, offer) = Find(JobKind.Letters, 1);
        var c = w.TakeJobFor(w.Settle(), offer)!;
        var to = w.People[c.Stops[0]];
        int before = w.FeelingAbout(to, offer.Client);
        Through(w, c);
        Assert.True(w.FeelingAbout(to, offer.Client) > before || before >= 100);
    }

    [Fact]
    public void Better_jobs_want_someone_of_the_trade()
    {
        var (w, offer) = Find(JobKind.WallStone);
        var anyone = w.Settle();
        Assert.NotNull(w.WhyNot(anyone, offer));
        Assert.Null(w.TakeJobFor(anyone, offer));
        Assert.NotNull(w.WhyNot(Tradesman(w, Profession.Medical, 9), offer));
        Assert.Null(w.WhyNot(Tradesman(w, Profession.Resources, Professions.LevelFor(offer.Grade)), offer));
        Assert.NotNull(w.WhyNot(new Settler(), offer));         // not of this world
    }

    [Fact]
    public void Only_work_in_their_own_profession_teaches_it()
    {
        var (w, offer) = Find(JobKind.Letters, 1);
        var s = w.Settle();
        Assert.True(w.TakeUp(s, Profession.Medical));
        var end = Through(w, w.TakeJobFor(s, offer)!);
        Assert.True(end.Paid > 0);
        Assert.Equal((0, 0), (end.Experience, s.Career.Experience(Profession.Communication)));
    }

    [Fact]
    public void Changing_profession_takes_time_and_forgets_nothing()
    {
        var w = Morning();
        var s = Tradesman(w, Profession.Medical, 3);
        Assert.False(w.TakeUp(s, Profession.Medical));
        Assert.True(w.TakeUp(s, Profession.Resources));
        Assert.False(s.Career.Practises(Profession.Resources, w.Day));
        w.RunDays(Professions.DaysToChange);
        Assert.True(s.Career.Practises(Profession.Resources, w.Day));
        Assert.Equal((1, 3), (s.Career.WorksAt(Profession.Medical, w.Day), s.Career.Level(Profession.Medical)));
        var fresh = w.Settle();
        w.TakeUp(fresh, Profession.Medical);
        Assert.True(fresh.Career.Practises(Profession.Medical, w.Day));     // the first is free
    }

    [Fact]
    public void Letting_someone_down_gives_their_coins_back_and_is_remembered()
    {
        var (w, offer) = Find(JobKind.Firewood);
        var s = w.Settle(); int house = w.People[offer.Client].Household;
        long coins = w.Households[house].Coins;
        var c = w.TakeJobFor(s, offer)!;
        Assert.True(w.GiveUp(c));
        Assert.False(w.GiveUp(c));
        Assert.Equal((coins, 0L, 1), (w.Households[house].Coins, s.Coins, s.Career.Failed));
        Assert.NotNull(w.WhyNot(s, offer));
        Assert.Null(w.WhyNot(w.Settle(), offer));
        Assert.False(s.Career.RefusedBy(house, w.Day + Professions.GrudgeDays));
    }

    [Fact]
    public void A_job_not_done_in_time_is_lost_and_the_load_goes_to_its_owner()
    {
        var (w, offer) = Find(JobKind.Carriage);
        var s = Tradesman(w, Profession.Transportation, 4);
        var c = w.TakeJobFor(s, offer)!;
        w.Work(c, w.PlaceOf(c)!.Value);
        Assert.True(s.LoadWeight > 0);
        for (int h = 0; h < offer.Hours; h++) { Assert.Equal(JobState.Open, c.State); w.StepHour(); }
        Assert.Equal((JobState.Failed, 0, 1), (c.State, s.LoadWeight, s.Career.Failed));
        Assert.Equal(0, w.HeldCoins);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void Only_so_many_jobs_at_once()
    {
        var w = Morning(1, 3);
        var s = w.Settle(); var master = Tradesman(w, Profession.Communication, 5);
        int took = 0, tookMaster = 0;
        foreach (var o in w.Board()) if (w.TakeJobFor(s, o) != null) took++;
        foreach (var o in w.Board()) if (w.TakeJobFor(master, o) != null) tookMaster++;
        Assert.Equal((1, 3), (took, tookMaster));
    }

    [Fact]
    public void A_career_is_kept_and_a_damaged_one_is_read_with_care()
    {
        var w = Morning();
        var s = Tradesman(w, Profession.Medical, 3);
        w.TakeUp(s, Profession.Food);
        var back = new Career();
        back.Restore(s.Career.Record(w.Day), 0);
        Assert.Equal((Profession.Food, Professions.DaysToChange, 3), (back.Main, back.LearningUntil, back.Level(Profession.Medical)));
        back.Restore(new CareerRecord(99, new[] { -5, int.MaxValue }, -1, -1, 900), 0);
        Assert.Equal((null, 0, 0, Professions.DaysToChange), (back.Main, back.Experience(Profession.Transportation), back.Done, back.LearningUntil));
        Assert.Equal(Labour.MostPractice, back.Experience(Profession.Infrastructure));
        back.Restore(new CareerRecord(1, null!, 0, 0, 0), 0);
        back.Restore(null, 0);
    }

    [Fact]
    public void Those_the_day_leaves_idle_find_work_and_the_pay_follows_how_many_they_are()
    {
        var w = new World(new WorldOptions { Seed = 2, People = 3000, Trolls = 200 });
        var kinds = new[] { JobKind.Carriage, JobKind.Letters, JobKind.Firewood };
        bool rose = false, fell = false, seen = false;
        for (int d = 0; d < 60; d++)
        {
            var before = kinds.Select(w.GoingRate).ToArray();
            for (int h = 0; h < 24; h++)
            {
                w.StepHour();
                foreach (var p in w.People) if (p.Place == Place.Work && p.ErrandDay == w.Day && p.Errand >= 0 && w.Hour is > 10 and < 16)
                    { seen = true; Assert.True(Map.Distance(w.HomeOf(w.People[p.Errand]), w.PositionOf(p)) < 0.01); }       // they really walk there
            }
            for (int i = 0; i < kinds.Length; i++) { double now = w.GoingRate(kinds[i]); rose |= now > before[i]; fell |= now < before[i]; Assert.InRange(now, Errand.LowestRate, Errand.HighestRate); }
        }
        Assert.True(seen && rose && fell && w.ErrandsRun > 300, $"{w.ErrandsRun} errands");
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    /// <summary>Five settlers, one to a profession, live off the board for forty days beside a troll clan.</summary>
    [Fact]
    public void People_can_make_a_living_from_the_board_and_the_books_stay_straight()
    {
        var w = new World(new WorldOptions { Seed = 4, People = 3000, Trolls = 200 });
        w.RunDays(14);
        var trades = Enum.GetValues<Profession>().Where(Professions.HasWork).ToList();
        var settlers = trades.ConvertAll(t => { var s = w.Settle(); w.TakeUp(s, t); return s; });
        var luck = new Random(1);
        for (int h = 0; h < 24 * 40; h++)
        {
            w.StepHour();
            Assert.Equal(w.CoinsAtStart, w.CountCoins());
            for (int i = 0; i < trades.Count; i++)
            {
                var s = settlers[i];
                foreach (var c in w.ContractsOf(s).ToList())
                {
                    if (luck.Next(4) == 0) continue;
                    if (c.Offer.Brings is { } b) s.Take(b.What, b.Count - s.Has(b.What));
                    if (w.PlaceOf(c) is { } at) w.Work(c, at);
                }
                if (w.Hour is < 8 or > 18 || luck.Next(3) > 0) continue;
                foreach (var o in w.Board(trades[i]).OrderByDescending(o => o.Grade)) if (w.TakeJobFor(s, o) != null) break;
            }
            Assert.All(w.Households, x => Assert.True(x.Coins >= 0 && x.Wood >= 0));
            Assert.True(w.Treasury >= 0);
        }
        for (int i = 0; i < trades.Count; i++)
        {
            var c = settlers[i].Career;
            Console.WriteLine($"{trades[i]}: {c.Done} done, {c.Failed} failed, level {c.Level(trades[i])}, {settlers[i].Coins} coins");
            Assert.True(c.Done > 20 && c.Level(trades[i]) >= 3, $"{trades[i]}: {c.Done} jobs, level {c.Level(trades[i])}");
        }
    }
}
