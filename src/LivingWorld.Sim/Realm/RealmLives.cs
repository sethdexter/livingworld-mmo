namespace LivingWorld.Sim;

/// <summary>Suppers, sickness, weddings, births and deaths; what people decide to live by, and where.</summary>
public sealed partial class Realm
{
    void Evening(Family f)
    {
        foreach (var w in Breakables)
        {
            ref float stock = ref f.Stock[(int)w];
            stock = Math.Max(0, stock - Broken(w, stock, ref f.Due[(int)w]));
        }
        if (f.Members.TrueForAll(i => Away(Souls[i]))) { for (int w = 0; w <= (int)Ware.Ale; w++) f.Stock[w] *= (float)Callings.Lasts[w]; return; }      // an empty house eats nothing
        double eats = Eats(f), need = eats, s;
        // What will not keep is eaten first.
        foreach (int w in EatOrder)
        {
            if (need <= 0) break;
            if (f.Stock[w] <= 0) continue;
            double n = Math.Min(f.Stock[w], need / Callings.Feeds[w]); f.Stock[w] -= (float)n; need -= n * Callings.Feeds[w];
        }
        if (need > 0.05 && BreadOnTrust(f, Places[f.Place], need) is > 0 and var given) { f.Stock[(int)Ware.Grain] -= (float)given; need -= given * Callings.Feeds[(int)Ware.Grain]; }
        if (need > 0.05 && IntoService(f, Places[f.Place])) return;
        double went = Math.Clamp(need / eats, 0, 1); f.Hunger += 0.12 * (went - f.Hunger);
        bool barn = f.Stock[0] > 200 && Works.Exists(w => w.Owner == f.Id && w.Plan == "barn" && w.Done);        // dry, and out of reach of mice
        for (int w = 0; w < Callings.Wares; w++) { if (w <= (int)Ware.Ale) f.Stock[w] *= (float)(w == 0 && barn ? 0.9998 : Callings.Lasts[w]); else if (Callings.Service((Ware)w)) f.Stock[w] = 0; }
        double burns = Season == 3 ? 0.75 : Season == 1 ? 0.15 : 0.35; burns *= 1 + 0.6 * Leaks(f); s = Math.Min(f.Stock[(int)Ware.Log], burns); f.Stock[(int)Ware.Log] -= (float)s;
        f.Cold += 0.15 * ((1 - s / burns) - f.Cold); BurnsCandles(f);
        f.Income += 0.03 * (f.Took - f.Income);
        double hard = 0.0009 + 0.004 * f.Hunger + 0.006 * f.Thirst + (Season == 3 ? 0.003 * f.Cold + (InATent(f) ? 0.002 : 0.0015 * Leaks(f)) + 0.001 * Math.Min(1, f.Due[(int)Ware.Clothes] / 3) : 0) + 0.0000012 * Places[f.Place].People;
        var floor = WithoutABed(f);
        foreach (int id in f.Members.ToArray())
        {
            var p = Souls[id]; if (Away(p)) continue;
            // A night in a bed mends. Whoever has none is never quite rested: fed, they come to nine tenths of their strength and no further.
            // Whoever is away with the cart is rested by the bed they found that night, at the far market or at an inn on the way, and not by
            // the one at home. Where the dark found them on the road with no inn near they slept rough beside it, which rests like the floor.
            bool bed = f.Trip is { } away && away.Who == id && (away.Stays >= 0 || away.Homeward || away.Gone > 0) ? away.BedDay == Day : Abroad(id) is { } far ? far.BedDay == Day : !floor.Contains(id) && !p.Rough;
            double mends = bed ? 0.02 : p.Health < RestedWithoutABed ? Math.Min(0.02, RestedWithoutABed - p.Health) : Math.Max(-0.01, RestedWithoutABed - p.Health);
            p.Health = Math.Clamp(p.Health + (went > 0.35 ? -0.035 * went : mends) - (p.Sick ? 0.03 : 0), 0, 1);
            if (p.Sick) { if (_rng.Chance(0.11)) p.Sick = false; else if (p.Health < 0.3 && _rng.Chance(0.05)) { Die(p, f.Hunger > 0.3 ? "of hunger" : "of a fever"); continue; } }
            else if (_rng.Chance(hard)) p.Sick = true;
            if (p.Health <= 0 && _rng.Chance(0.2)) { Starved++; Die(p, "of hunger"); }
        }
    }
    /// <summary>How far somebody who sleeps without a bed is ever rested: fed and well, their health mends to this and no further.</summary>
    public const double RestedWithoutABed = 0.9;
    /// <summary>
    /// Those of a household under its own roof who have no bed, where there are more of them than two to a bed. The sick and the weak have
    /// theirs first, then the head of the house and whom they are married to, then the children from the youngest up.
    /// </summary>
    public IReadOnlyList<int> WithoutABed(Family f)
    {
        if (f.Gone || !Roofed(f) || f.Members.Count <= f.Home!.Beds * 2) return Array.Empty<int>();
        var head = Head(f);
        return f.Members.OrderBy(i => Souls[i] is var p && (p.Sick || p.Health < 0.6) ? 0 : head != null && (i == head.Id || i == head.Spouse) ? 1 : 2).ThenByDescending(i => Souls[i].BornDay).ThenBy(i => i).Skip(f.Home.Beds * 2).ToList();
    }
    static readonly int[] EatOrder = { (int)Ware.Bread, (int)Ware.Fish, (int)Ware.Greens, (int)Ware.Meat, (int)Ware.Cheese, (int)Ware.Grain, (int)Ware.Flour };

    void Lives()
    {
        const int Month = 30; int n = Souls.Count;
        for (int id = Day % Month; id < n; id += Month)
        {
            var p = Souls[id]; if (!p.Alive || p.Clan >= 0 || Away(p)) continue;
            int age = p.Years(Day); var f = Families[p.Family]; double per = Month / (double)World.DaysPerYear;
            double yearly = age < 1 ? 0.07 : age < 5 ? 0.02 : 0.004 + 0.00004 * Math.Exp(0.105 * age);
            // The years take one who is played as they take anybody; an accident nobody saw coming does not.
            if (_rng.Chance(yearly * per * (1.6 - 0.6 * p.Health))) { if (age >= OldFrom && _settlers.Find(s => s.Soul == p.Id) is { } played) { Edge(played, "old age"); continue; } Die(p, age < 2 ? "in the cradle" : age > 60 ? "of old age" : "after an accident"); continue; }
            if (p.Woman && p.Spouse >= 0 && !Away(Souls[p.Spouse]) && age is >= World.OfAge and <= 42 && Souls[p.Spouse].Years(Day) >= World.OfAge && f.Hunger < 0.15 && f.Members.Count < 9 && !f.Members.Exists(i => Souls[i].Mother == id && Day - Souls[i].BornDay < 1.7 * World.DaysPerYear) && _rng.Chance(0.42 * per * (age > 35 ? 0.5 : 1)))
            {
                var child = Born(p.Name.Split(' ')[^1], 0, f, _rng.Chance(0.5)); child.BornDay = Day; child.Mother = id; child.Father = p.Spouse;
                child.Nature = Nature.Child(p.Nature, Souls[p.Spouse].Nature, child.Seed); Births++;
            }
            DrinkTells(p, f, Places[f.Place]);
            if (p.Spouse < 0 && age is >= World.OfAge and < 50 && !_settlers.Exists(s => s.Soul == p.Id)) Court(p, f);      // nobody who is played is married off
        }
        foreach (var f in Families) if (!f.Gone && (Day + f.Id * 7) % 60 == 0 && !f.Members.TrueForAll(i => Souls[i].Rough)) Settle(f);
        foreach (var f in Families) if (!f.Gone && f.GoesTo >= 0) GoForAHouse(f);
    }

    void Die(Soul p, string how)
    {
        if (p.Played || _settlers.Exists(s => s.Soul == p.Id)) return;      // nobody who is played dies for good yet
        GangLoses(p); p.Alive = false; Deaths++; _mourning.RemoveAll(m => Day - m.Day > 3); _mourning.Add((Day, p.Family, p.Id)); var f = Families[p.Family]; f.Members.Remove(p.Id);
        if (p.Spouse >= 0) Souls[p.Spouse].Spouse = -1;
        if (p.Years(Day) >= 14) Tell("death", $"{p.Name} of {Places[f.Place].Name} dies {how}, aged {p.Years(Day)}.");
        if (f.Trip?.Who == p.Id) { for (int w = 0; w < Callings.Wares; w++) f.Stock[w] += f.Trip.Cargo[w]; f.Trip = null; }
        if (_wayfarers.Find(w => w.Who == p.Id) is { } away) { for (int w = 0; w < Callings.Wares; w++) f.Stock[w] += away.Bag[w]; _wayfarers.Remove(away); }
        Orphans(f);
    }

    /// <summary>A family with no grown member left joins kin or neighbours; one with nobody left leaves its house empty.</summary>
    void Orphans(Family f)
    {
        if (f.Members.Count > 0 && !f.Members.Exists(i => Souls[i].Grown(Day)))
        {
            var kin = Souls[f.Members[0]]; Family? to = null;
            foreach (int q in new[] { kin.Mother, kin.Father }) if (q >= 0 && Souls[q].Alive) to = Families[Souls[q].Family];
            to ??= Places[f.Place].Families.Select(i => Families[i]).Where(o => o != f && !o.Gone && Adults(o) > 0).OrderBy(o => o.Members.Count + 3 * o.Hunger).FirstOrDefault();
            if (to == null || to == f) return;
            foreach (int i in f.Members) { Souls[i].Family = to.Id; to.Members.Add(i); }
            f.Members.Clear(); Hand(f, to);
        }
        if (f.Members.Count > 0) return;
        var s = Places[f.Place]; s.Families.Remove(f.Id); s.Treasury += f.Coins; f.Coins = 0; LosesHorses(f, false); LeavesGear(f); Leave(f, s);
    }
    static void Hand(Family from, Family to) { to.Herd += from.Herd; from.Herd = 0; to.Oxen += from.Oxen; from.Oxen = 0; HandHorses(from, to); HandGear(from, to); to.Coins += from.Coins; from.Coins = 0; for (int w = 0; w < Callings.Wares; w++) { to.Stock[w] += from.Stock[w]; from.Stock[w] = 0; } }
    /// <summary>What cannot be carried away stays for whoever comes next.</summary>
    void Leave(Family f, Settlement s)
    {
        if (f.Home != null) { if (f.Home.Complete) f.Home.Worn = f.Worn; f.Worn = 0; f.Home.Household = -1; s.Vacant.Add(f.Home); f.Home = null; }   // the state they left it in stays with the house
        foreach (var x in f.Fields.ToList()) GiveUp(x);
        foreach (var w in s.Works) if (w.Owner == f.Id) w.Owner = -1;
    }

    // ---- weddings ----

    void Court(Soul p, Family f)
    {
        if (!_rng.Chance(0.25 + 0.5 * p.Nature.Sociable)) return;
        var s = Places[f.Place]; Soul? match = null; double best = 0.15;
        bool Fits(Soul q) => q.Alive && !Away(q) && q.Family >= 0 && q.Family != f.Id && q.Woman != p.Woman && q.Spouse < 0 && q.Years(Day) is >= World.OfAge and <= 50 && Math.Abs(q.BornDay - p.BornDay) <= 9 * World.DaysPerYear && !(p.Mother >= 0 && (p.Mother == q.Mother || p.Mother == q.Id) || q.Mother == p.Id);
        double Likes(Soul q) => Own(p.Seed, q.Seed, 51) * 0.7 + 0.3 * (1 - Math.Abs(p.Nature.Diligent - q.Nature.Diligent)) + 0.5 * FeelingAbout(p, q.Id);
        // Whoever they already care for comes to mind before anybody they might chance to meet, and nobody courts where they bear a grudge.
        if (p.Ties.Count > 0) foreach (var t in p.Tied) if (Souls[t.Who] is var q && Fits(q) && FeelingAbout(p, q.Id) > Friend && FeelingAbout(q, p.Id) >= 0 && Likes(q) is var likes && likes > best) { best = likes; match = q; }
        for (int i = 0; i < 6; i++)
        {
            // Mostly from the same place, now and then from wherever people trade.
            var where = _rng.Chance(0.85) ? s : Places[_rng.Next(Places.Count)]; if (where.Families.Count == 0 || where.Market != s.Market && !_rng.Chance(0.3)) continue;
            var o = Families[where.Families[_rng.Next(where.Families.Count)]]; if (o == f || o.Members.Count == 0) continue;
            var q = Souls[o.Members[_rng.Next(o.Members.Count)]];
            if (Away(q) || q.Woman == p.Woman || q.Spouse >= 0 || q.Years(Day) is < World.OfAge or > 50 || Math.Abs(q.BornDay - p.BornDay) > 9 * World.DaysPerYear) continue;
            if (p.Mother >= 0 && (p.Mother == q.Mother || p.Mother == q.Id) || q.Mother == p.Id) continue;
            double likes = Likes(q); if (likes > best) { best = likes; match = q; }
        }
        if (match == null) return; CallsOn(p, Families[match.Family], $"Goes courting {match.Name}", 17);
        if (!_rng.Chance(Math.Min(1, best))) return;
        Wed(p, match);
    }
    /// <summary>Whether these two could marry at all: both free, of age, near enough in years, and no near kin.</summary>
    bool CouldWed(Soul p, Soul q) => p != q && !Away(p) && !Away(q) && p.Alive && q.Alive && p.Family >= 0 && q.Family >= 0 && q.Woman != p.Woman && p.Spouse < 0 && q.Spouse < 0 && p.Years(Day) is >= World.OfAge and <= 50 && q.Years(Day) is >= World.OfAge and <= 50 && Math.Abs(q.BornDay - p.BornDay) <= 9 * World.DaysPerYear && !(p.Mother >= 0 && (p.Mother == q.Mother || p.Mother == q.Id) || q.Mother == p.Id);
    /// <summary>Why one who is played cannot ask this person to marry them today, or null. They are asked as anybody is: it takes a friendship that has grown, on both sides.</summary>
    public string? WhyNotWed(Settler who, int soul)
    {
        if (PersonOf(who) is not { } p) return "You are nobody's kin here."; if (soul < 0 || soul >= Souls.Count) return "There is nobody to ask."; var q = Souls[soul];
        if (p.Years(Day) < World.OfAge) return $"You are {p.Years(Day)}. Nobody marries before {World.OfAge}."; if (p.Spouse >= 0) return "You are married."; if (q.Spouse >= 0) return "They are married."; if (q.Years(Day) < World.OfAge) return "They are too young.";
        if (!CouldWed(p, q)) return "That is no match anybody here would hear of."; if (FeelingAbout(q, p.Id) < 2 * Friend) return "They do not know you well enough for that. Evenings in the same company, and what you do for each other, bring people close.";
        return null;
    }
    /// <summary>One who is played asks somebody of the land to marry them, and is taken if they may be. The wedding is the same as anybody's.</summary>
    public string Propose(Settler who, int soul) { if (WhyNotWed(who, soul) is { } no) return no; var p = PersonOf(who)!; var q = Souls[soul]; Wed(p, q); who.Touch(); return $"{q.Name} says yes. You are married, and keep house together."; }
    /// <summary>Two who are played marry when each has asked the other. Asking the one who has asked already is the wedding.</summary>
    public string ProposeTo(Settler who, Settler other)
    {
        if (PersonOf(who) is not { } p || PersonOf(other) is not { } q) return "One of you is nobody's kin here."; if (p.Spouse == q.Id) return "You are married to them.";
        if (p.Years(Day) < World.OfAge || q.Years(Day) < World.OfAge) return $"Nobody marries before {World.OfAge}."; if (p.Spouse >= 0 || q.Spouse >= 0) return "One of you is married."; if (!CouldWed(p, q)) return "That is no match anybody here would hear of.";
        if (other.Asked != who) { who.Asked = other; who.Touch(); return "You have asked them. If they ask you too, you are married."; }
        who.Asked = other.Asked = null; Wed(p, q); who.Touch(); other.Touch(); return "You are married, and keep house together.";
    }
    void Wed(Soul p, Soul match)
    {
        var f = Families[p.Family]; var s = Places[f.Place];
        var g = Families[match.Family]; p.Spouse = match.Id; match.Spouse = p.Id;
        // Both households come to the door for it, before anybody moves.
        var host = Roofed(f) || !Roofed(g) ? f : g; var door = host.Home?.Pitch.Door ?? host.Tent.At; foreach (int i in f.Members.Concat(g.Members)) if (Souls[i].Grown(Day)) _calls.Add(new(i, door, $"Goes to the wedding of {p.Name} and {match.Name}", 12));
        bool pHeads = Adults(f) == 1, qHeads = Adults(g) == 1;
        if (pHeads || qHeads)
        {
            // One of them has a home already. Everyone moves in there.
            var (to, from) = pHeads && (!qHeads || Roofed(f)) ? (f, g) : (g, f); var mover = to == f ? match : p;
            if (Adults(from) == 1) { foreach (int i in from.Members) { Souls[i].Family = to.Id; to.Members.Add(i); } from.Members.Clear(); Hand(from, to); Orphans(from); }
            else Join(mover, from, to);
        }
        else
        {
            var n = new Family { Id = Families.Count, Place = f.Place, MovedDay = Day, LodgesWith = f.Home != null ? f.Id : g.Place == f.Place ? g.Id : f.Id, Tent = f.Tent }; Families.Add(n); s.Families.Add(n.Id);
            Join(p, f, n); Join(match, g, n);
        }
        Tell("wedding", $"{p.Name} and {match.Name} marry in {s.Name}.");

        void Join(Soul who, Family from, Family to)
        {
            double share = 0.8 / (from.Members.Count + 1); long coins = (long)(Math.Max(0, from.Coins) * share); from.Coins -= coins; to.Coins += coins; double head = from.Herd * share; from.Herd -= head; to.Herd += head; int yoked = from.Oxen / 2; from.Oxen -= yoked; to.Oxen += yoked; if (from.Horses > 1) { from.Horses--; to.Horses++; }
            foreach (int g in Callings.Goods) if ((Ware)g is var w and (Ware.Grain or Ware.Log or Ware.Cheese)) { float part = (float)(from.Stock[(int)w] * share); from.Stock[(int)w] -= part; to.Stock[(int)w] += part; }
            if (from.Fields.Count > 1 && who.Calling == Job.Farmer) { var x = from.Fields[^1]; from.Fields.Remove(x); to.Fields.Add(x); x.Family = to.Id; }
            from.Members.Remove(who.Id); if (!Follows(from, who.Calling) && from.GearFor(who.Calling) is { } own) { from.Gear.Remove(own); to.Gear.Add(own); } to.Members.Add(who.Id); who.Family = to.Id;
        }
    }

    // ---- what to live by ----

    /// <summary>The word goes round that somebody has taken a trade up, or left it.</summary>
    void Word(Soul p, Family f, Settlement s, Job job, int sign)
    {
        if (Callings.Of(job) is not { } c || job is Job.Farmer or Job.Merchant or Job.Grocer) return; var (_, away, plenty) = PlaceFor(s, f, c, Math.Max(1, s.Market.Hands[(int)job]));
        double hand = Settler.ADay * (p.Skills.ContainsKey(job) ? p.SkillAt(job) : 0.62) * plenty * Tired(away, c.Loads); foreach (var (w, n) in c.Makes) s.Market.Coming[(int)w] += sign * n * hand;
    }
    /// <summary>The food there will be in a day once those who have just turned to making it are at work.</summary>
    static double FoodSoon(Market m) { double all = m.FoodMade; for (int w = 1; w <= (int)Ware.Cheese; w++) if ((Ware)w is not (Ware.Flour or Ware.Bread)) all += m.Coming[w] * Callings.Feeds[w]; return all; }

    /// <summary>
    /// The custom there is for a service in a day: what people pay for, and what they ask for beyond what is on offer. What they ask for and
    /// leave, with more on offer than they take, is no custom for one more who would serve.
    /// </summary>
    public static double Custom(Market m, Ware w) => Math.Min(m.Want[(int)w], m.Sold[(int)w] + Math.Max(0, m.Want[(int)w] - m.Made[(int)w]));
    /// <summary>What somebody could expect a calling to bring them, in coins a day, as far as they can tell from the market they know.</summary>
    double Prospect(Soul p, Family f, Settlement s, Livelihood c, out double busy)
    {
        busy = 1; var m = s.Market; if (c.Job == Job.Coachman && !Coaches) return 0; int hands = m.Hands[(int)c.Job] + (p.Calling == c.Job ? 0 : 1); bool tried = p.Skills.ContainsKey(c.Job);
        if (c.Capital > 0 && f.Coins < c.Capital * m.Level * (tried ? 0.4 : 1) && p.Calling != c.Job) return 0;
        // The gear has to come out of what they have, and what it costs comes off what the craft brings.
        double kit = GearFor(f, c, m); if (kit > 0 && p.Calling != c.Job && f.Coins < kit * 1.1 && !(f.Coins > 2 * m.DaysPay && s.Idle.Exists(x => x.Job == c.Job && x.Family != f.Id))) return 0;        // or they begin at a bench somebody else is not using
        double skill = tried ? p.SkillAt(c.Job) : 0.62; foreach (int k in new[] { p.Mother, p.Father }) if (!tried && k >= 0 && Souls[k].Calling == c.Job) skill = 0.85;
        if (c.Job == Job.Grocer) return m.RawTurnover * 0.16 / hands * (s.Id == m.Seat ? 1 : 0.2);
        if (c.Job == Job.Coachman) return CoachProspect(p, f, s, out busy);
        if (c.Job == Job.Merchant) return Rounds(s) / hands * (0.7 + 0.6 * p.Nature.Restless);
        if (c.Job == Job.Farmer)
        {
            double sells = Math.Clamp((m.FoodWant * 1.35 - FoodSoon(m) + (p.Calling == Job.Farmer ? 7 : 0)) / 7, 0.03, 1), far = f.Fields.Count > 0 ? Map.Distance(f.Fields[0].At, s.Centre) : s.Lie.FarField;
            // Whatever the market does, corn of their own is bread they need not buy, for the first of them who grows it.
            double grows = Math.Max(1, m.FieldsPer) * Croft.Yields * 0.8 * Callings.Feeds[0]; if (!f.Members.Exists(i => i != p.Id && Souls[i].Calling == Job.Farmer)) sells = Math.Max(sells, Math.Min(1, Eats(f) * World.DaysPerYear / grows));
            return Math.Max(1, m.FieldsPer) * Croft.Yields * 0.9 / World.DaysPerYear * Math.Min(1.1, skill + 0.15) * m.Price[0] * sells * Tired(far, 1) + 0.05 * m.DaysPay;       // and half the year for something else
        }
        var (_, away, plenty) = PlaceFor(s, f, c, hands); if (away > 6000) return 0;
        double hand = Settler.ADay * skill * plenty * Tired(away, c.Loads), take = 0, there = 1, make = 0; busy = 0;
        foreach (var (w, n) in c.Takes) { take += n * m.Price[(int)w]; there = Math.Min(there, 0.25 + (m.Made[(int)w] + 0.1 * m.OnSale[(int)w]) / n); }
        foreach (var (w, n) in c.Makes)
        {
            double out_ = n * hand; if (w == Ware.Lodging && (out_ = Math.Min(out_, BedsToLet(f))) <= 0) continue;       // nobody lets a bed they have not got
            double others = Math.Max(m.Made[(int)w] + m.Coming[(int)w] - (p.Calling == c.Job ? out_ : 0), (hands - 1) * n * plenty * 0.6), sells = (m.Want[(int)w] * 1.15 - others) / out_;
            if (Callings.Service(w)) sells = Custom(m, w) * 1.1 / hands / out_;
            if (Callings.Food(w) && w is not Ware.Bread and not Ware.Flour) sells = Math.Max(sells, (m.FoodWant * 1.15 - FoodSoon(m)) / Callings.Feeds[(int)w] / out_ * 0.8);
            sells = Math.Clamp(sells, 0, 1); busy = Math.Max(busy, sells); make += out_ * m.Price[(int)w] * sells;
        }
        // What is asked for by the piece fills as much of the day, at what each of them brings beyond its stuff.
        double pieces = 0, days = 0; foreach (var x in Callings.Crafted) if (x.By == c.Job)
        {
            double each = Custom(m, x.What) / hands, gain = m.Price[(int)x.What]; foreach (var (w, n) in x.Of) gain -= n * m.Price[(int)w]; if (gain > 0) { pieces += each * gain; days += each * x.Days / hand; }
        }
        if (days > 1) { pieces /= days; days = 1; } busy = Math.Max(busy, days);
        return pieces + (1 - days) * Math.Max(0, make - take * hand * Math.Min(1, make / Math.Max(1, c.Makes.Sum(x => x.N * hand * m.Price[(int)x.W])))) * there - kit / GearAhead;
    }

    static string A(string what) => ("aeiou".Contains(what[0]) ? "an " : "a ") + what;

    void Reconsider(Soul p, Family f, Settlement s)
    {
        if (p.Calling == Job.Guard) return;        // until the town lets them go
        p.ThinkDay = Day + (p.Calling == Job.None ? 4 : 12 + _rng.Next(20));
        double idle = s.Market.DaysPay * 0.07, best = Math.Max(idle, p.Hire), spare = idle; Job first = Job.None, second = Job.None, simple = Job.None; double now = 0, plain = idle * 0.8;
        // In a small place nobody needs a tailor every day. On the others they do what anybody can, so a trade is worth what it brings and that beside it.
        double aside = idle; foreach (var c in Callings.All) if (!c.Craft && c.Job != Job.Farmer && !Callings.Service(c.Makes[0].W)) aside = Math.Max(aside, Prospect(p, f, s, c, out _) * 0.8);
        foreach (var c in Callings.All)
        {
            // Whoever serves waits for custom all day, as the healer and the priest do: an idle bar leaves no day for anything else.
            double felt = Prospect(p, f, s, c, out double busy); if ((c.Job == Job.Coachman || c.Craft && c.Makes.Length > 0 && !Callings.Service(c.Makes[0].W)) && felt > 0) felt += (1 - busy) * aside * (c.Job == Job.Coachman ? 1.25 : 1); felt *= (0.82 + 0.36 * Own(p.Seed, (int)c.Job, 52));
            if (c.Job == p.Calling) { now = felt; felt *= (c.Job == Job.Farmer ? 1.5 : 1.25) + 0.5 * p.Nature.Steady; }          // better the trade you know
            if (felt > best) { (second, spare) = (first, best); best = felt; first = c.Job; } else if (felt > spare) { spare = felt; second = c.Job; }
            if (!c.Craft && c.Job != Job.Farmer && (c.Job == Job.Builder || !Callings.Service(c.Makes[0].W)) && felt > plain) { plain = felt; simple = c.Job; }
        }
        // A farmer in the middle of the year does not walk off the field.
        bool tied = p.Calling == Job.Farmer && f.Fields.Exists(x => x.Sown > 0 && x.Reaped < 1) || f.Trip?.Who == p.Id || OnTheRoad(p.Id);
        // One bad week is no reason to throw a trade over. It has to go on, and how long somebody bears it is their own affair: steady people bear more, and an empty purse or a hungry house bears nothing.
        double better = best / Math.Max(now, 0.05 * s.Market.DaysPay) - 1; if (first == p.Calling || first == Job.None) p.Restive *= 0.6; else p.Restive += Math.Min(1.5, better);
        double bears = p.Calling == Job.None ? 0 : (0.2 + 1.1 * p.Nature.Steady) * Math.Clamp(f.Coins / (15 * s.Market.DaysPay), 0.1, 1.3) * (1 - Math.Min(0.9, 2 * f.Hunger));
        if (first != p.Calling && !tied && p.Restive >= bears && first != Job.None && (p.Calling == Job.None || Day - p.SinceDay > 25))
        {
            if (p.Calling != Job.None && Callings.Of(first)!.Craft) Tell("trade", $"{p.Name} of {s.Name} gives up being {A(Callings.Of(p.Calling)!.Name)} and turns {Callings.Of(first)!.Name}.");
            else if (Callings.Of(first)!.Craft) Tell("trade", $"{p.Name} sets up as {A(Callings.Of(first)!.Name)} in {s.Name}.");
            Word(p, f, s, p.Calling, -1); s.Market.Hands[(int)p.Calling]--; p.Calling = first; p.SinceDay = Day; p.Restive = 0; s.Market.Hands[(int)first]++; Word(p, f, s, first, 1);
        }
        // Somebody who does better by the day than by any trade lives by the day.
        else if (first == Job.None && p.Calling is not (Job.None or Job.Farmer) && p.Hire > now * 1.2 && !tied) { Word(p, f, s, p.Calling, -1); p.Restive = 0; s.Market.Hands[(int)p.Calling]--; p.Calling = Job.None; p.SinceDay = Day; s.Market.Hands[(int)Job.None]++; }
        p.Spare = simple != p.Calling ? simple : second;
        if (f.Home is { Complete: true } h && Day - p.SinceDay > 40 && Callings.Of(p.Calling)?.Bench != null && (Callings.Of(p.Calling)!.Kit.Length == 0 || f.GearFor(p.Calling) != null) && h.Design.Trade != p.Calling && !f.Members.Exists(i => Souls[i].Calling == h.Design.Trade)) h.Redraw(h.Design with { Trade = p.Calling });
        SignOver(p, f, s);
    }

    // ---- where to live ----

    /// <summary>How well people do in a place, about 1 when they manage.</summary>
    double Draw(Settlement s)
    {
        var fs = s.Families.Select(i => Families[i]).Where(f => !f.Gone).ToList(); if (fs.Count == 0) return 0;
        double hungry = fs.Average(f => f.Hunger + 0.4 * f.Short), wants = fs.Average(f => f.Wants), land = Math.Clamp((1900 - s.Lie.FarField) / 1200, 0, 1), rich = fs.Average(f => Math.Min(3, f.Coins / (12 * s.Market.DaysPay)));
        // A place where water is far or short is a poor place to live, whatever else it has.
        double water = fs.Average(f => 1.5 * Math.Max(0, f.Fetching - 0.03) + 4 * f.Thirst);
        return Math.Clamp(0.55 + 0.55 * land + 0.35 * rich - 5 * hungry - 0.5 * wants - water, 0, 2.2);
    }

    /// <summary>Now and then a family asks itself whether it is well where it is: house, room and place.</summary>
    bool KeepsAnInn(Family f) => Works.Exists(w => w.Owner == f.Id && w.Plan is "inn" or "waystation");
    void Settle(Family f)
    {
        var s = Places[f.Place]; var head = Head(f)!;
        // More of them than there are beds for: they add to the house once ten days' living is laid by, in coin or in the larder. It is their own
        // hands that build, and those at home see to it while one of them is away with the cart.
        if (f.Home is { Complete: true } h && f.Members.Count > h.Design.Beds * 2 && (f.Coins > 10 * s.Market.DaysPay || Larder(f) > 10 * Eats(f)) && Architect.Larger(h.Design, NeedsOf(f), h.Pitch) is { } larger) h.Redraw(larger);
        if (f.Trip != null || Harnessed(f)) return;
        if (Day - f.MovedDay < 150) return;
        // Those who walk far to their work think of living beside it.
        foreach (int i in KeepsAnInn(f) ? new() : f.Members)      // an inn is where it stands: its keepers do not leave it for work elsewhere
            if (Callings.Of(Souls[i].Calling) is { Site: Haunt.Woods or Haunt.Quarry or Haunt.Mine or Haunt.Fields or Haunt.Water or Haunt.Pasture } c && Day - Souls[i].SinceDay > 100)
            {
                Point at = c.Site == Haunt.Fields ? f.Fields.Count > 0 ? f.Fields[^1].At : s.Centre : s.Lie.At[(int)c.Site]; double far = c.Site == Haunt.Fields && f.Fields.Count > 0 ? f.Fields.Average(x => Map.Distance(x.At, s.Centre)) : c.Site == Haunt.Fields ? 0 : s.Lie.Far[(int)c.Site];
                if (far is < 900 or > 5500 || !_rng.Chance(Math.Min(0.6, (Tired(200, c.Loads) / Tired(far, c.Loads) - 1) * (0.4 + 0.8 * head.Nature.Restless)))) continue;
                var there = Places.Where(o => o.Living && Map.Distance(o.Centre, at) < 700).OrderBy(o => Map.Distance(o.Centre, at)).FirstOrDefault();
                if (there == s) continue;
                if (there == null)
                {
                    if (SiteNear(at, c.Site) is not { } site || Places.Any(o => o.Living && Map.Distance(o.Centre, site) < 700)) continue;
                    there = Deserted(site, 700) ?? Found(site, Places[s.Market.Seat]);
                    Tell("founding", $"{head.Name} leaves {s.Name} to live by the {c.Site switch { Haunt.Mine => "mine", Haunt.Quarry => "quarry", Haunt.Woods => "woods", Haunt.Water => "water", _ => "fields" }}, and calls the place {there.Name}.");
                }
                Move(f, s, there); return;
            }
        // Those who go hungry, or have nothing to do, look for somewhere better, or leave the land.
        bool want = f.Hunger + 0.3 * f.Short > 0.22 || f.Income < 0.06 * s.Market.DaysPay && f.Coins < 2.4 * s.Market.DaysPay && f.Fields.Count == 0;
        if (want && f.Thirst <= 0.1 && f.Hunger + 0.3 * f.Short > 0.22 && StaysForService(f, s)) return;
        if (want || f.Thirst > 0.1)
        {
            var better = Places.Where(o => o.Living && o != s && Map.Distance(o.Centre, s.Centre) < 9000).Select(o => (o, d: Draw(o) - Map.Distance(o.Centre, s.Centre) / 15000)).OrderByDescending(x => x.d).FirstOrDefault();
            if (better.o != null && better.d > Draw(s) + 0.3 && _rng.Chance(0.5)) Move(f, s, better.o);
            else if (want && _rng.Chance(0.35))
            {
                Tell("leaving", $"The {NameOf(f)} family give up and leave {s.Name}."); Left += f.Members.Count; CoinsBrought -= f.Coins; f.Coins = 0; LosesHorses(f, true); LeavesGear(f);
                foreach (int i in f.Members) { GangLoses(Souls[i]); Souls[i].Alive = false; } f.Members.Clear(); s.Families.Remove(f.Id); Leave(f, s);
            }
        }
    }
    void Move(Family f, Settlement from, Settlement to)
    {
        from.Families.Remove(f.Id); bool same = from.Market == to.Market && f.Fields.Count > 0 && Map.Distance(f.Fields[0].At, to.Centre) < KeepsFields; var keep = same ? f.Fields.ToList() : null; if (same) f.Fields.Clear();
        Leave(f, from); if (keep != null) f.Fields.AddRange(keep);
        LeaveGarden(f); f.NoGround = -1; f._rightTo = null; f.Place = to.Id; to.Families.Add(f.Id); f.MovedDay = Day; f.LodgesWith = -1; PitchTent(f, to); Tread.Walk(Over.Way(from.Centre, to.Centre).Path ?? new(), 0.1f);
    }
    /// <summary>Dry, fairly level ground near something people want to live beside.</summary>
    Point? SiteNear(Point at, Haunt what)
    {
        Point? best = null; double most = double.MinValue;
        for (int i = 0; i < 60; i++)
        {
            double r = 60 + 320 * _rng.Unit(), a = 2 * Math.PI * _rng.Unit(); Point q = new(at.X + r * Math.Cos(a), at.Y + r * Math.Sin(a)); int n = 0; double bad = 0, wet = 0;
            foreach (int c in Land.Round(q, 70)) { n++; if (Land.Kind[c] is Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Rock or Terrain.Marsh) bad++; bad += Land.Rock[c] / 700.0; }
            foreach (int c in Land.Round(q, 260)) if (Land.Kind[c] is Terrain.Brook or Terrain.River) { wet = 1; break; }
            if (n == 0 || bad / n > 0.3 || OnField(q, 25)) continue;
            double good = 0.8 * wet - 2 * bad / n - r / 500; if (good > most) { most = good; best = q; }
        }
        return best;
    }

    // ---- what a place does together ----

    void Affairs(Settlement s)
    {
        if ((Day + s.Id) % (s.Streets.Changed ? 8 : 40) == 0) s.Streets.Think();
        if ((Day + s.Id * 3) % 40 == 0) Survey(s);
        // Word gets about. The better people do, and the more of them there are to tell of it, the more come.
        if (_rng.Chance(0.011 * Math.Sqrt(s.People / 28.0) * Draw(s) * (Season == 3 ? 0.2 : Season == 0 ? 1.7 : 1)))
        {
            Arrive(s, 25); Family f = Families[^1]; var road = RoadIn(s); f.CameBy = road; if (road != null) Tread.Walk(road, 0.12f);
        }
        if ((Day + s.Id) % 10 == 0) { Together(s); Alms(s); MarchOut(s); PutsUpABoard(s); }
        Guard(s); RuleDay(s); SeesSites(s);
        OwnMarket(s);
    }

    /// <summary>A full chest does nobody good: what is over goes to those who have least.</summary>
    void Alms(Settlement s)
    {
        long over = s.Treasury - (long)(s.Wish * 1.2 + s.Market.Hands[(int)Job.Guard] * s.Market.DaysPay * 30 + 5 * s.Market.DaysPay); if (over <= 0 || s.Project != null) return;
        var poor = s.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Coins < 1.8 * s.Market.DaysPay * Math.Max(1, Adults(f))).OrderBy(f => f.Coins).Take(12).ToList();
        foreach (var f in poor) { long gift = Math.Min(over / poor.Count, (long)s.Market.DaysPay); s.Treasury -= gift; f.Coins += gift; }
    }

    static double CostOf(string plan, Market m) { var p = Structure.Plans[plan]; return p.Planks * m.Price[(int)Ware.Plank] + p.Stone * m.Price[(int)Ware.Stone] + p.Days * m.Price[(int)Ware.Building]; }

    /// <summary>Finds ground for a building and starts it. False if there is none.</summary>
    bool Build(Settlement s, string plan, int owner, Func<Point, double>? cares)
    {
        var (wide, deep, _, _, _, _) = Structure.Plans[plan]; int d = Math.Max(2, deep);
        if (s.Streets.Look(ref _rng, Nature.Middling, Array.Empty<Point>(), null, Math.Max(2, wide), d, owner < 0, cares) is not { } pitch || owner >= 0 && !GetsLeave(Families[owner], s)) return false;
        TakeGround(pitch, s); Start(s, plan, owner, new Plot(pitch.Middle, pitch.Place.Facing, 0)); return true;
    }
    /// <summary>A palisade or a stone wall, begun with stakes and string. Everybody brings logs or stone and lends a hand, and the chest pays for the rest.</summary>
    bool Enclose(Settlement s)
    {
        if (Rampart.Around(s, Land, Tread) is not { } wall) return false;
        var old = s.Wall; double metres = wall.Metres; wall.Works = Start(s, "wall", -1, new Plot(s.Centre, 0, 0)); var w = wall.Works; w.NeedPlanks = metres * (wall.Stone ? 0.2 : 1.4); w.NeedStone = wall.Stone ? metres * 1.6 : 0; w.NeedDays = metres / (wall.Stone ? 3 : 5); w.Pieces = wall.Runs.Count + wall.Keep.Count;
        if (old != null) { w.Planks = Math.Min(w.NeedPlanks * 0.5, old.Works.NeedPlanks * 0.6); s.Works.Remove(old.Works); Works.Remove(old.Works); }
        foreach (var run in wall.Runs) for (double d = 0, all = Map.Distance(run.A, run.B); d < all; d += 2) MakeWay(s, Map.Between(run.A, run.B, d / all), 3);
        s.Wall = wall; s.Streets.Enclose(wall.Runs.Concat(wall.Keep).ToList());
        Tell("wall", old == null ? $"{s.Name} begins a wall, for fear of trolls." : $"{s.Name} has outgrown its wall and begins another."); return true;
    }
    int _works;
    Structure Start(Settlement s, string plan, int owner, Plot place)
    {
        var p = Structure.Plans[plan]; var w = new Structure { Id = _works++, Begun = Day, Settlement = s.Id, Owner = owner, Plan = plan, Place = place, Pieces = p.Pieces, NeedPlanks = p.Planks, NeedStone = p.Stone, NeedDays = p.Days };
        if (plan == "well" && Day == 0) { w.Planks = p.Planks; w.Stone = p.Stone; }        // the first of them found one here
        Works.Add(w); s.Works.Add(w); return w;
    }
}
