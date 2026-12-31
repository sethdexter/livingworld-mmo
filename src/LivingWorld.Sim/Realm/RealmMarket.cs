namespace LivingWorld.Sim;

/// <summary>Buying and selling. Everybody asks their own price and learns from what is left at nightfall; everybody looks at a few sellers and takes the cheapest.</summary>
public sealed partial class Realm
{
    struct Offer { public Family F; public float[] From; public float Qty, Had; public int Ask; public bool Gate; }
    [PerWare] readonly List<Offer>[] _offers = Enumerable.Range(0, Callings.Wares).Select(_ => new List<Offer>()).ToArray();
    /// <summary>The share of every sale that goes to the settlement, for what everybody uses.</summary>

    /// <summary>What a family holds back for itself.</summary>
    double Keep(Family f, Ware w, double eats, bool farms)
    {
        double uses = f.Uses[(int)w] * 6;
        if (w == Ware.Grain) return uses + (farms ? eats * ((195 - DayOfYear) % World.DaysPerYear + 12) / Callings.Feeds[0] * 0.8 + SeedKept(f) : eats * 3);     // until the next harvest is in, and the seed for the one after
        if (Callings.Food(w)) return uses + eats * 1.2 / Callings.Feeds[(int)w];
        if (w == Ware.Log) return uses + (Season is 2 or 3 ? 9 : 4) + (Roofed(f) ? 0 : 40);
        if (w == Ware.Plank) return uses + (f.Home is { Complete: false } ? 80 : 0);
        return uses + (Callings.Tool(w) && NeedsTool(f, w) ? 1.3 : w is Ware.Pot or Ware.Lantern ? 1 : w == Ware.Candle && HasLantern(f) ? CandlesKept : 0);
    }

    bool Dealer(Family f) => f.Members.Exists(i => Souls[i].Calling is Job.Grocer or Job.Merchant);

    /// <summary>What the cheapest stall is asking this morning, where that is under the usual price. Shoppers look before they choose.</summary>
    [PerWare] readonly double[] _cheapest = new double[Callings.Wares];
    /// <summary>How much of a thing stood on offer at a market when it last opened: what was brought, and what is served at home in its villages.</summary>
    public double OnOffer(Market m, Ware w) => m.OnSale[(int)w];
    /// <summary>True if the household has been to its market today.</summary>
    public bool WentToMarket(Family f) => f.Marketed == Day;

    void Trade(Market m)
    {
        GearFair(m); foreach (var l in _offers) l.Clear();
        m.Stalls.Clear(); m.FoodWant = 0; double fields = 0;
        var here = new List<Family>(); bool feast = Day % 7 == MarketDay(m); m.CameToday = 0;
        foreach (var s in Places)
        {
            if (s.Market != m) continue;
            foreach (int id in s.Families)
            {
                var f = Families[id]; if (f.Gone) continue;
                double eats = Eats(f); m.FoodWant += eats; int farmers = f.Members.Count(i => Souls[i].Calling == Job.Farmer); if (farmers > 0) fields += Math.Max(farmers * m.FieldsPer * 0.8, f.Fields.Sum(x => x.Size)) * (f.Fields.Count > 0 ? f.Fields.Average(x => x.Soil) : 0.8);
                if (!GoesToMarket(f, s, m, eats))
                {
                    // What a household serves at home (a bed for the night, an evening's cheer, a blessing) is to be had there whether or not they go to market today.
                    for (int w = (int)Ware.Building + 1; w < Callings.Wares; w++) if (Callings.Service((Ware)w) && f.Stock[w] - Keep(f, (Ware)w, eats, false) is var over && over >= 0.1) Put(f, f.Stock, w, over, false);
                    continue;
                }
                f.Marketed = Day; if (s.Id != m.Seat) { m.CameToday++; if (Head(f) is { } talks) { WordWith(f, talks.Id, s.Id, m.Seat); WordWith(f, talks.Id, m.Seat, s.Id); } }      // and at market people talk
                here.Add(f);
                bool farms = f.Fields.Count > 0, raises = f.Members.Exists(i => Callings.Of(Souls[i].Calling) is { Raises: true }), stands = !raises || feast || Own(f.Id, Day, 91) < 0.4;
                double most = 0; Ware sells = Ware.Grain;
                for (int w = 0; w < Callings.Wares; w++)
                {
                    double over = f.Stock[w]; if (over < 0.05) continue;
                    over -= Keep(f, (Ware)w, eats, farms); if (over < 0.1) continue;
                    if (w == 0 && farms) over = Math.Max(Math.Min(over, 6), over * 0.06);       // nobody carts the whole harvest to market in a day
                    Put(f, f.Stock, w, over, !stands && Callings.Raw((Ware)w));
                    if (stands && !Callings.Service((Ware)w) && over * m.Price[w] > most) { most = over * m.Price[w]; sells = (Ware)w; }
                }
                if (most > 150 && Boards(f)) m.Stalls.Add((id, sells));
            }
        }
        foreach (var f in Families)
            if (f.Trip is { Stays: >= 0, Homeward: false } trip && trip.To == m.Seat) { for (int w = 0; w < Callings.Wares; w++) if (trip.Cargo[w] > 0.1) Put(f, trip.Cargo, w, trip.Cargo[w], false); m.Stalls.Add((f.Id, Biggest(trip.Cargo, m))); }
        if (_wayfarers.Count + _loads.Count > 0) BundlesOnOffer(m, Put);
        foreach (var b in _booths)
            if (b is { Stands: true, Clerk: >= 0 } && b.Place == m.Seat) foreach (int w in Callings.Goods) if (b.Books.Stock[w] >= 1) _offers[w].Add(new Offer { F = b.Books, From = b.Books.Stock, Qty = b.Books.Stock[w], Had = b.Books.Stock[w], Ask = Math.Max(1, b.Books.Ask[w]) });
        if (_hostels.Count > 0) GuestBeds(m);
        m.FieldsGive = fields * Croft.Yields * 0.93 / World.DaysPerYear;
        for (int w = 0; w < Callings.Wares; w++) { m.OnSale[w] = _offers[w].Sum(o => o.Qty); double least = m.Price[w]; foreach (var o in _offers[w]) if (!o.Gate && o.Qty >= 1 && o.Ask < least) least = o.Ask; _cheapest[w] = least; }

        var ground = Places[m.Seat].Streets; ground.Stalls = Math.Max(m.Stalls.Count, ground.Stalls * 0.997);
        m.Crowd[Day % 7] += 0.2 * (m.CameToday + 0.15 * m.Stalls.Count - m.Crowd[Day % 7]);
        int n = here.Count, from = n == 0 ? 0 : _rng.Next(n);
        // Dealers are up first.
        for (int i = 0; i < n; i++) { var f = here[(from + i) % n]; if (Dealer(f)) Stockup(f, m); }
        for (int i = 0; i < n; i++) Shop(here[(from + i) % n], m);
        foreach (var f in Families) if (f.Trip is { Stays: >= 0, Homeward: false } trip && trip.To == m.Seat) LoadUp(f, trip, m);
        if (_wayfarers.Count + _coaches.Count + _loads.Count > 0) StrangersBuy(m);
        foreach (var b in _booths) if (b is { Stands: true, Clerk: >= 0 } && b.Place == m.Seat) StallBuys(b, m);
        foreach (var w in Works) if (Places[w.Settlement].Market == m) { if (w.Done) Upkeep_(w, m); else Fund(w, m); }
        foreach (var s in Places) if (s.Market == m) Arms(s, m);
        Close(m);

        void Put(Family f, float[] stock, int w, double qty, bool gate)
        {
            if (f.Ask[w] == 0) f.Ask[w] = Math.Max(1, (int)(m.Price[w] * (0.92 + 0.16 * _rng.Unit())));
            _offers[w].Add(new Offer { F = f, From = stock, Qty = (float)qty, Had = (float)qty, Ask = f.Ask[w], Gate = gate });
        }
    }
    static Ware Biggest(float[] cargo, Market m) { int best = 0; for (int w = 1; w < cargo.Length; w++) if (cargo[w] * m.Price[w] > cargo[best] * m.Price[best]) best = w; return (Ware)best; }

    /// <summary>Buys as much of a thing as is wanted, to be had and paid for, at no more than so much each. Returns how much that was.</summary>
    double Buy(Family? buyer, Settlement? town, Market m, Ware ware, double qty, double most, bool dealer = false, Action<Family, double>? from = null, float[]? into = null)
    {
        int w = (int)ware; var list = _offers[w]; double got = 0; bool dear = false;
        for (int tries = 0; tries < 6 && qty > 0.02 && list.Count > 0; tries++)
        {
            int best = -1;
            for (int k = 0; k < Math.Min(3, list.Count); k++)
            {
                int i = list.Count <= 3 ? k : _rng.Next(list.Count);
                if (list[i].Qty < 0.02 || list[i].F == buyer || list[i].Gate && !dealer) continue;
                if (best < 0 || list[i].Ask < list[best].Ask) best = i;
            }
            if (best < 0) { if (list.Count <= 3) break; continue; }
            var o = list[best]; if (o.Ask > most) { dear = true; break; }
            long purse = buyer?.Coins ?? town!.Treasury; double n = Math.Min(Math.Min(qty, o.Qty), purse / (double)o.Ask); if (n < 0.02) break;
            long pay = Math.Min(purse, (long)Math.Round(n * o.Ask)), dues = (long)(pay * Places[m.Seat].Dues);
            if (buyer != null) buyer.Coins -= pay; else town!.Treasury -= pay;
            o.F.Coins += pay - dues; o.F.Took += pay - dues; Places[m.Seat].Treasury += dues;
            o.Qty -= (float)n; list[best] = o; o.From[w] = (float)Math.Max(0, o.From[w] - n);
            if (Callings.Service(ware) && ware != Ware.Building) Serve(o.F, ware, n);
            if (into != null) into[w] += (float)n; else if (buyer != null && !Callings.Service(ware)) buyer.Stock[w] += (float)n;
            from?.Invoke(o.F, n);
            if (buyer != null && ware is Ware.Healing or Ware.Writing or Ware.Candle or Ware.Blessing && o.F.Id >= 0) CallsOn(Head(buyer), o.F, ware switch { Ware.Healing => "Goes to be seen to by the healer", Ware.Writing => "Goes to have a letter written", Ware.Candle => "Goes to buy candles of the chandler", _ => "Goes to ask the priest's blessing" }, 10);
            m.SoldToday[w] += n; m.PaidToday[w] += pay; if (Callings.Raw(ware) && !dealer) m.RawTurnover += pay * 0.05;
            got += n; qty -= n;
        }
        if (qty > 0.02 && !dear && !dealer) m.UnmetToday[w] += qty;
        return got;
    }
    /// <summary>What a service uses up is used when it is given.</summary>
    void Serve(Family f, Ware w, double n)
    {
        foreach (var c in Callings.Makers[(int)w]) if (f.Members.Exists(i => Souls[i].Calling == c.Job)) { double each = c.Makes[0].N; foreach (var (t, k) in c.Takes) if (w == c.Makes[0].W) f.Stock[(int)t] = (float)Math.Max(0, f.Stock[(int)t] - n * k / each); return; }
    }

    /// <summary>Wool that goes into a coat made at home.</summary>
    const float HomeSpun = 4;
    void Shop(Family f, Market m)
    {
        double eats = Eats(f), careful = Head(f)!.Nature.Careful, larder = Larder(f); bool away = f.Place != m.Seat; int adults = Math.Max(1, Adults(f));
        double rich = f.Coins / (adults * Comfort * m.DaysPay), food = eats * ((away ? 6 : 2.5) + 3 * careful) - larder, bill = eats * m.Plain;
        // The cheapest way to be full, to their own taste, and something better beside it for those who can.
        double lacking = 0;
        if (food > 0) { lacking = food; lacking -= Dine(f, m, food, rich, eats, false); f.Short += 0.2 * (Math.Clamp(lacking / eats, 0, 1) * Math.Clamp(1.5 - Larder(f) / (2 * eats), 0, 1) - f.Short); }          // an empty stall is no worry to those with bread for three days
        else f.Short *= 0.8;
        if (rich > 0.5 && larder > eats * 2) Dine(f, m, Math.Min(eats * 0.4, eats * 0.15 * rich) * (away ? 4 : 1), rich, eats, true);
        double heap = (Season == 3 ? 7 : Season == 2 ? 6 : 2.5) - f.Stock[(int)Ware.Log];
        if (heap > 0) Buy(f, null, m, Ware.Log, heap, m.Worth[(int)Ware.Log] * (1 + rich));

        // What their crafts need, as long as there is a living in it at the price.
        foreach (int i in f.Members)
            if (Callings.Of(Souls[i].Calling) is { Takes.Length: > 0 } c && Souls[i].Grown(Day))
            {
                if (c.Also.Length > 0) StuffForLanterns(f, m, c);
                double value = c.Makes.Sum(x => x.N * m.Price[(int)x.W]), cost = c.Takes.Sum(x => x.N * m.Worth[(int)x.W]);
                if (c.Job == Job.Potter ? KilnRoom(f, c) < 0.1 : f.Stock[(int)c.Makes[0].W] > c.Makes[0].N * 5 && !Callings.Service(c.Makes[0].W)) continue;
                double busy = Math.Clamp((m.Sold[(int)c.Makes[0].W] + m.Unmet[(int)c.Makes[0].W] + ForCrafts(m, c.Job, c.Makes[0].W) + 0.15 * c.Makes[0].N) / c.Makes[0].N / Math.Max(1, m.Hands[(int)c.Job]), 0.05, 1);
                double left = value * 0.85 - m.DaysPay - c.Takes.Sum(x => x.N * m.Price[(int)x.W]);          // what the work would bring them beyond a day's pay: they would give up to half of it to have the stuff
                foreach (var (w, n) in c.Takes) { double craft = ForCrafts(m, c.Job, w) / Math.Max(1, m.Hands[(int)c.Job]), want = (n * busy + craft) * (away ? 6 : 3) - f.Stock[(int)w]; if (want <= 0) continue; double before = m.UnmetToday[(int)w]; Buy(f, null, m, w, want, Math.Max(m.Worth[(int)w] * Math.Clamp(value * 0.85 / cost, 0.3, 4), m.Price[(int)w] + left * 0.5 / (n * c.Takes.Length))); m.UnmetToday[(int)w] = Math.Min(m.UnmetToday[(int)w], before + n * busy + craft); }
                // No ale to be had for the bar: grain to brew some at home, as an alehouse does where no brewer is.
                if (c.Job == Job.Innkeeper && f.Stock[(int)Ware.Ale] < CheerADay * AleInCheer * busy && Math.Min(f.Stock[(int)Ware.Grain], (Larder(f) - 3 * Eats(f)) / Callings.Feeds[(int)Ware.Grain]) < 3 * CheerADay * AleInCheer * busy * GrainInAle)
                    Buy(f, null, m, Ware.Grain, 3 * CheerADay * AleInCheer * busy * GrainInAle, m.Worth[(int)Ware.Grain] * 1.5);
            }

        // Clothes, shoes, pots and the rest: each when the old one is done for.
        bool pressed = f.Coins < bill * 12; double lacks = 0; int asked = 0; int head = f.Members.Count; var who = Head(f)!.Nature; double sick = f.Members.Count(i => Souls[i].Sick);
        // Wool nobody will give anything for is spun by the fire, and worn. It is not what a tailor makes, but it is warm.
        if (Season == 3 && f.Due[(int)Ware.Clothes] >= 1 && f.Stock[(int)Ware.Clothes] < 1 && f.Stock[(int)Ware.Wool] >= HomeSpun && m.Price[(int)Ware.Wool] * HomeSpun < m.Price[(int)Ware.Clothes] * 0.5) { f.Stock[(int)Ware.Wool] -= HomeSpun; f.Stock[(int)Ware.Clothes] += 1; }
        Wants(Ware.Clothes, 0.0045 * head, 1.4, !pressed); Wants(Ware.Shoes, 0.006 * head, 1.2, !pressed);
        if (Day % 3 == f.Id % 3) BuysTools(f, m, rich, pressed);
        if (!pressed && f.Stock[(int)Ware.Pot] < RunsLow) Need(Ware.Pot, 1, 1.5);
        Wants(Ware.Candle, 0.12, 0.7, !pressed && rich > 0.4);
        if (!pressed && rich > 0.4) ALantern(f, m, rich);
        Wants(Ware.Furniture, 0.0016 * head, 0.6, rich > 1 && Roofed(f)); Wants(Ware.Ale, (0.12 + 0.35 * who.Sociable) * adults, 0.8, !pressed && rich > 0.3);
        Wants(Ware.Cheer, CheerWanted(who.Sociable) * adults + 0.6 * f.Members.Sum(i => Souls[i].Rough ? 0 : Souls[i].Habit), 0.8, !pressed && rich > 0.4); Wants(Ware.Blessing, 0.04 * head, 1, !pressed); 
        // Whoever deals for a living has their books and bills written up, and everybody else a letter now and then.
        int books = f.Members.Count(i => Souls[i].Calling is Job.Merchant or Job.Grocer or Job.Innkeeper); Wants(Ware.Writing, 0.0025 * adults + 0.05 * books, 0.8, books > 0 ? !pressed : rich > 0.8);
        f.Wants += 0.02 * (lacks / asked - f.Wants);          // how much of all that a household needs they are doing without
        if (sick > 0 && f.Coins > bill * 2) { double got = Buy(f, null, m, Ware.Healing, sick, m.Worth[(int)Ware.Healing] * (1 + rich)); foreach (int i in f.Members) if (Souls[i].Sick && got >= 0.9) { got--; if (_rng.Chance(0.45)) Souls[i].Sick = false; Souls[i].Health = Math.Min(1, Souls[i].Health + 0.1); } }

        if (f.Home is { Complete: false } home && f.Coins > bill * 20)
        {
            int lack = home.PlanksWanted(2) - (int)f.Stock[(int)Ware.Plank]; if (lack > 0) { double before = m.UnmetToday[(int)Ware.Plank]; Buy(f, null, m, Ware.Plank, lack, m.Worth[(int)Ware.Plank] * 1.6); m.UnmetToday[(int)Ware.Plank] = Math.Min(m.UnmetToday[(int)Ware.Plank], before + 3); }
            TakePlanks(f, 60);
            double hands = home.Planks > 0 || home.TakesDownNext ? 1.5 : 0;
            if (hands > 0) Buy(f, null, m, Ware.Building, hands, m.Worth[(int)Ware.Building] * (0.8 + 0.5 * Math.Min(2, rich)), from: (b, n) => { home.Build(n * Nailed(home), Roofed(f), Day); SendTo(b, home.Pitch.Door); });
        }

        if (f.Coins > bill * 20) FitsOut(f, m);
        BuysABeast(f, Places[f.Place], m, rich); Yoke(f, m);
        // Timber for the roof, seed for the spring, and boards for a cart.
        double patch = f.Worn - 3 - f.Stock[(int)Ware.Plank] - 0.5 * Labour.PlanksPerLog * f.Stock[(int)Ware.Log]; if (patch > 3 && !pressed) Need(Ware.Plank, Math.Min(10, patch), 1.4);
        if (f.Horses > 0 && Corn(f) is > 0 and var corn && 2 * eats + corn * (away ? 6 : 3) - f.Stock[(int)Ware.Grain] is > 1 and var oats) Need(Ware.Grain, oats, 1.5);
        double seed = Season is 3 or 0 && f.Fields.Count > 0 ? SeedKept(f) - f.Stock[0] : 0; if (seed > 1) Need(Ware.Grain, Math.Min(40, seed), 1.8);
        if (Season <= 1 && f.Garden is { } bed && (bed.Size - bed.Sown) / EachPlants - f.Stock[(int)Ware.Greens] is > 1 and var plants) Need(Ware.Greens, plants, 1.3);
        BreaksUpTheCart(f);
        if (!f.HasCart && (WantsACart(f) || f.Members.Exists(i => Souls[i].Calling == Job.Merchant))) { if (f.Stock[(int)Ware.Plank] < CartPlanks) Need(Ware.Plank, CartPlanks - f.Stock[(int)Ware.Plank], 1.6); if (f.Stock[(int)Ware.Iron] < 1) Need(Ware.Iron, 1, 1.6); Carts(f); }
        Outfits(f, m);

        void Need(Ware w, double n, double keen) { double before = m.UnmetToday[(int)w]; Buy(f, null, m, w, n, m.Worth[(int)w] * keen); m.UnmetToday[(int)w] = Math.Min(m.UnmetToday[(int)w], before + n * 0.1); }
        void Wants(Ware w, double rate, double keen, bool able)
        {
            asked++; ref float due = ref f.Due[(int)w]; due = (float)Math.Min(due + rate, Math.Max(3, rate * 6)); bool part = Callings.Service(w) || w is Ware.Ale or Ware.Candle;
            if (due < 1 && !(part && due > 0.4)) return;
            double n = part ? due : Math.Floor(due), own = f.Stock[(int)w];
            if (own >= n) { f.Stock[(int)w] -= (float)n; due -= (float)n; return; }
            if (!able) { lacks += Math.Min(1, due / 3); return; }
            double before = m.UnmetToday[(int)w], got = Buy(f, null, m, w, n, m.Worth[(int)w] * keen * (0.75 + 0.5 * Own(f.Id, (int)w, 72)) * (0.9 + 0.7 * Math.Min(rich, 3)) * (0.8 + 0.2 * Math.Min(3, due)));      // the longer they have gone without, the more they would give
            m.UnmetToday[(int)w] = Math.Min(m.UnmetToday[(int)w], before + rate * 1.3);          // the same want is not counted again each day
            if (got > 0) { if (w == Ware.Cheer) f.CheeredOn = Day; due -= (float)got; if (!Callings.Service(w)) f.Stock[(int)w] = (float)Math.Max(0, f.Stock[(int)w] - got); }
            lacks += Math.Min(1, due / 3);
        }
    }

    /// <summary>Food for so many person-days, from what suits their taste and purse best. Returns how much they got.</summary>
    double Dine(Family f, Market m, double days, double rich, double eats, bool finer)
    {
        double got = 0; int seed = f.Id;
        for (int pick = 0, done = 0; pick < (finer ? 2 : 4) && days - got > 0.1; pick++)
        {
            int best = -1; double least = double.MaxValue;
            for (int w = 0; w <= (int)Ware.Cheese; w++)
            {
                if ((done >> w & 1) != 0 || w == (int)Ware.Flour || _offers[w].Count == 0) continue;
                double had = f.Stock[w] * Callings.Feeds[w] / eats;
                double felt = _cheapest[w] / Callings.Feeds[w] * (0.75 + 0.5 * Own(seed, w, 44)) * (1 + 0.5 * had) * (w == 0 ? 1 + 0.45 * Math.Min(2, rich) : 1); if (finer && w is 0 or 2) continue;
                if (felt < least) { least = felt; best = w; }
            }
            if (best < 0) break;
            done |= 1 << best; double part = pick == 0 && !finer ? 0.65 : 1, before = m.UnmetToday[best];
            got += Buy(f, null, m, (Ware)best, (days - got) * part / Callings.Feeds[best], m.Price[best] * (finer ? 1.3 : 3)) * Callings.Feeds[best];
            m.UnmetToday[best] = Math.Min(m.UnmetToday[best], before + eats * 0.3);
        }
        if (!finer && got < days) { m.UnmetToday[(int)Ware.Bread] += Math.Min(days - got, eats) * 0.4; m.UnmetToday[0] += Math.Min(days - got, eats) * 0.5; }
        return got;
    }

    /// <summary>A grocer buys at the farm gate, and has it on the counter whenever somebody wants it.</summary>
    void Stockup(Family f, Market m)
    {
        if (f.Trip != null || !f.Members.Exists(i => Souls[i].Calling == Job.Grocer)) return;
        int others = Math.Max(1, m.Hands[(int)Job.Grocer]);
        for (int w = 0; w <= (int)Ware.Cheese; w++)
        {
            if (!Callings.Raw((Ware)w)) continue;
            double want = (m.Sold[w] + m.Unmet[w]) * 2.5 / others - f.Stock[w]; if (want < 0.5) continue;
            long before = f.Coins; double got = Buy(f, null, m, (Ware)w, want, m.Price[w] * 0.95, dealer: true);
            if (got > 0.1) { int cost = (int)((before - f.Coins) / got); f.Ask[w] = Math.Max(1, (int)(0.6 * f.Ask[w] + 0.4 * cost * 1.25)); }
        }
    }

    /// <summary>Timber, stone and builders for something other than a house, paid by whoever wants it.</summary>
    void Fund(Structure w, Market m)
    {
        Family? f = w.Owner >= 0 ? Families[w.Owner] : null; var s = Places[w.Settlement]; if (f is { Gone: true }) return;
        long purse = f?.Coins ?? s.Treasury; if (purse < m.DaysPay * (f != null ? 2 : 1)) return;
        if (Structure.IsByre(w.Plan) && (f == null || purse < m.DaysPay * 8)) return;          // beasts can wait: no household goes short for a shed
        var basket = new float[Callings.Wares];
        if (w.Planks < w.NeedPlanks) { Buy(f, s, m, Ware.Plank, Math.Min(24, w.NeedPlanks - w.Planks), m.Worth[(int)Ware.Plank] * 2, into: basket); w.Planks += basket[(int)Ware.Plank]; }
        if (w.Stone < w.NeedStone) { Buy(f, s, m, Ware.Stone, Math.Min(12, w.NeedStone - w.Stone), m.Worth[(int)Ware.Stone] * 2, into: basket); w.Stone += basket[(int)Ware.Stone]; }
        double ready = Math.Min(w.NeedPlanks == 0 ? 1 : w.Planks / w.NeedPlanks, w.NeedStone == 0 ? 1 : w.Stone / w.NeedStone) * w.NeedDays - w.Days;
        if (ready > 0.2) Buy(f, s, m, Ware.Building, Math.Min(3, ready), m.Worth[(int)Ware.Building] * 2, from: (b, n) => { w.Days += n; SendTo(b, w.Place.At); });
        w.Version++; if (Structure.IsByre(w.Plan)) { Raised(w, s); return; }
        if (w.Done) Tell("building", w.Plan == "wall" ? $"The wall round {s.Name} is whole." : $"{s.Name} has a new {w.Plan.Replace('_', ' ')}.");
    }
    void SendTo(Family builder, Point at) { foreach (int i in builder.Members) if (Souls[i] is { Calling: Job.Builder, Doing: Doing.Work } b) { b.At = at; b.AtHome = false; } }

    void Close(Market m)
    {
        Reckon(m);
        for (int w = 0; w < Callings.Wares; w++)
        {
            foreach (var o in _offers[w])
            {
                if (o.F.Id < 0) continue;       // a player sets their own prices
                double sold = 1 - o.Qty / o.Had; int ask = o.F.Ask[w];
                if (!o.Gate) ask = sold > 0.8 ? (int)Math.Ceiling(ask * (1.02 + 0.05 * Math.Min(1, m.UnmetToday[w] / (m.SoldToday[w] + 0.1)))) : sold < 0.15 ? (int)(ask * 0.988) : ask;
                // Those who need the coin take what they can get. The rest would sooner keep a thing that keeps than let it go for less than went into it.
                double pressed = Math.Clamp(1.5 - o.F.Coins / (3.0 * m.DaysPay * Math.Max(1, Adults(o.F))), 0, 1), least = m.Worth[w] * 0.75 * (1 - 0.7 * pressed) * (Callings.Lasts[w] < 0.9 && !Callings.Service((Ware)w) ? 0.4 : 1);
                // Those in a guild hold to what they agreed, as long as they can afford to.
                if (o.F.Guild is { } guild && (int)Callings.Of(guild.Job)!.Makes[0].W == w && !o.Gate) { guild.Offered += o.Had; guild.Sold += o.Had - o.Qty; least = Math.Max(least, guild.Least * (1 - 0.5 * pressed)); }
                o.F.Ask[w] = Math.Max(1, Math.Max(ask, (int)Math.Min(least, Math.Ceiling(o.F.Ask[w] * 1.05))));
            }
            double paid = m.SoldToday[w] > 0 ? m.PaidToday[w] / m.SoldToday[w] : 0;
            if (paid > 0) m.Price[w] += 0.12 * (paid - m.Price[w]);
            else if (m.UnmetToday[w] > 0) m.Price[w] += 0.02 * (Math.Max(m.Price[w], m.Worth[w] * 2) - m.Price[w]);
            else if (_offers[w].Count > 0) m.Price[w] += 0.04 * (_offers[w].Min(o => o.Ask) - m.Price[w]);
            else m.Price[w] += 0.01 * (m.Worth[w] - m.Price[w]);
            m.Sold[w] += 0.06 * (m.SoldToday[w] - m.Sold[w]); m.Unmet[w] += 0.06 * (m.UnmetToday[w] - m.Unmet[w]); m.Made[w] += 0.04 * (m.MadeToday[w] - m.Made[w]); m.Coming[w] *= 0.96;
            m.SoldToday[w] = m.PaidToday[w] = m.UnmetToday[w] = m.MadeToday[w] = 0;
        }
        m.RawTurnover *= 0.95; m.Plain = double.MaxValue;
        for (int w = 0; w <= (int)Ware.Cheese; w++) if (w != (int)Ware.Flour) m.Plain = Math.Min(m.Plain, m.Price[w] / Callings.Feeds[w]);
        // People see who else has just taken a thing up, before any of it reaches the market.
        m.FoodMade = m.FieldsGive * Callings.Feeds[0]; for (int w = 1; w <= (int)Ware.Cheese; w++) if (w is not ((int)Ware.Flour) and not ((int)Ware.Bread)) m.FoodMade += m.Made[w] * Callings.Feeds[w];
        if (Day % 5 != m.Id % 5) return;
        // What is wanted of a thing is also wanted of whatever it is made from, all the way down.
        for (int w = 0; w < Callings.Wares; w++) m.Want[w] = m.Sold[w] + m.Unmet[w];
        for (int turn = 0; turn < 3; turn++)
        {
            var more = new double[Callings.Wares];
            foreach (var c in Callings.All) if (c.Takes.Length > 0) { var (w, n) = c.Makes[0]; double lack = Math.Max(0, m.Want[(int)w] - m.Made[(int)w]); foreach (var (t, k) in c.Takes) more[(int)t] += lack * k / n; }
            foreach (var x in Callings.Crafted) { double lack = Math.Max(0, m.Want[(int)x.What] - m.Made[(int)x.What]); foreach (var (t, k) in x.Of) more[(int)t] += lack * k; }
            for (int w = 0; w < Callings.Wares; w++) m.Want[w] = Math.Max(m.Want[w], m.Sold[w] + m.Unmet[w] + more[w]);
        }
    }
}
