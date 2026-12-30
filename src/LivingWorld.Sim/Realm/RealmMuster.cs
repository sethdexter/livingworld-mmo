namespace LivingWorld.Sim;

/// <summary>Coin put up to have trolls driven off, from whoever is the better for it, and those who mean to go for a share of it.</summary>
public sealed class Muster
{
    public int Id; public int Place, Clan;
    /// <summary>True if it is about a road they are watching, and not about their camp.</summary>
    public bool Road;
    /// <summary>Who called for it, or null if the place did.</summary>
    public Settler? By; public int Begun;
    public long Purse => Gifts.Sum(g => g.Coins);
    public readonly List<Gift> Gifts = new();
    /// <summary>What it would take in all for enough people to come, as they felt last night, or -1 if there are not enough who would for any money; how many would come for what lies there now, and how many it wants.</summary>
    public long Asks = -1; public int Willing, Wants;
    /// <summary>Those who go, once there are enough of them, what each has asked for it, the day they go and the hour they are there.</summary>
    public readonly List<int> Party = new(); internal readonly List<long> Owed = new(); public int Out = -1, Hour; internal int At = -1;
    /// <summary>Played people who have said they will be there.</summary>
    public readonly List<Settler> With = new();
    /// <summary>Those of them the others counted on when they set out. Whoever takes their word back after that is still one of these.</summary>
    internal readonly List<Settler> Promised = new();
}
/// <summary>Coin somebody has put up: a family, a place, or somebody who is played.</summary>
public sealed class Gift { public int Family = -1, Place = -1; public Settler? Who; public long Coins; }

public sealed partial class Settler
{
    /// <summary>Where they were last seen to stand.</summary>
    internal Point? StoodAt;
    /// <summary>How often they were there when a place went out counting on them, and how often not, by place.</summary>
    internal readonly Dictionary<int, int> WordKept = new(), WordBroken = new();
}

/// <summary>
/// Going out against trolls. Nobody is sent. Whoever suffers from them may put coin up, and everybody within a morning's walk asks themselves what they would
/// want for it: the day it costs, the chance of not coming home and who would be left behind, against what they fear if nothing is done and what there is to
/// share. When there is enough for what they ask between them, they go. They bring their own food, each has what they asked for, and what is over and what they find is shared.
/// </summary>
public sealed partial class Realm
{
    readonly List<Muster> _musters = new(); public IReadOnlyList<Muster> Musters => _musters; int _mustered;
    /// <summary>People will not go unless they are this much stronger than the trolls; how long a call stands; and how far people come from to join.</summary>
    const double WantsOdds = 1.3, HearsOf = 5000; const int CallStands = 20;
    public int MarchesWon { get; private set; } public int MarchesLost { get; private set; }
    /// <summary>How often people went out and came home without a blow struck, because some who had said they would be there were not.</summary>
    public int MarchesTurnedBack { get; private set; }

    /// <summary>How strong they take the trolls to be. They go by what somebody saw from a hill, and it may be a good way off.</summary>
    double Rumour(Muster m) => Against(m).Sum(i => Strength(Souls[i])) * (0.6 + 0.7 * Own(m.Clan * 61 + m.Place, m.Begun, 98));
    /// <summary>How many trolls people say there are.</summary>
    public int SaidToBe(Muster m) => (int)Math.Ceiling(Rumour(m) / BladeOf(Clans[m.Clan]));
    Point TargetOf(Muster m) => m.Road ? Clans[m.Clan].Lurk?.At ?? default : Clans[m.Clan].Camp;
    IEnumerable<int> Against(Muster m) { var clan = Clans[m.Clan]; return m.Road ? clan.Lurk?.Members ?? new() : clan.Members.Where(i => Fit(i) && clan.Lurk?.Members.Contains(i) != true); }

    /// <summary>What troubles a place that people could walk to and be back from by night: camps, and roads that are watched.</summary>
    public IReadOnlyList<(int Clan, bool Road, int Trolls, Point At)> Threats(int place)
    {
        var all = new List<(int, bool, int, Point)>(); var s = Places[place];
        foreach (var c in Clans)
        {
            if (!c.Living) continue; if (c.Lurk is { Members.Count: > 0 } l && Map.Distance(l.At, s.Centre) < 8000) all.Add((c.Id, true, l.Members.Count, l.At));
            if (Map.Distance(c.Camp, s.Centre) < 8000 && Over.Way(s.Centre, c.Camp).Metres is > 0 and <= Strikes) all.Add((c.Id, false, c.Members.Count(Fit) - (c.Lurk?.Members.Count ?? 0), c.Camp));
        }
        return all;
    }
    public Muster? MusterFor(int place, int clan, bool road) => _musters.Find(m => m.Place == place && m.Clan == clan && m.Road == road);

    Muster Call(int place, int clan, bool road, Settler? by) { var m = new Muster { Id = _mustered++, Place = place, Clan = clan, Road = road, By = by, Begun = Day }; _musters.Add(m); Reckon(m); return m; }
    /// <summary>Somebody who is played calls for people to go with them, or for them, and puts coin up. If there is a call already they add to it.</summary>
    public Muster? CallOut(Settler who, Point at, int clan, bool road, long coins)
    {
        if (PlaceAt(at) is not { } s || coins < 0 || who.Coins < coins || Shuns(s, who) || !Threats(s.Id).Any(t => t.Clan == clan && t.Road == road)) return null;
        var m = MusterFor(s.Id, clan, road) ?? Call(s.Id, clan, road, who); if (coins > 0) { who.Pay(-coins); if (m.Gifts.Find(g => g.Who == who) is { } had) had.Coins += coins; else m.Gifts.Add(new Gift { Who = who, Coins = coins }); } Reckon(m); who.Touch(); return m;
    }
    /// <summary>They will be there, or will not after all.</summary>
    public void GoAlong(Settler who, Muster m, bool goes) { if (!_musters.Contains(m)) return; m.With.Remove(who); if (goes) m.With.Add(who); Reckon(m); who.Touch(); }
    /// <summary>Takes back what they put up, as long as nobody has set out for it.</summary>
    public bool TakeBack(Settler who, Muster m) { if (m.Out >= 0 || m.Gifts.Find(g => g.Who == who) is not { } mine) return false; m.Gifts.Remove(mine); who.Pay(mine.Coins); if (m.By == who && m.Gifts.Count == 0) _musters.Remove(m); else Reckon(m); who.Touch(); return true; }
    /// <summary>How far a place counts on somebody who says they will be there: in full until they have stayed away from a march of its own, and after that by how often they came and how often they did not.</summary>
    /// <summary>
    /// What a village holds of people's word goes with whoever travels from it and comes home again: a household that walks in to market, a
    /// carter between two markets. One who likes to talk tells it, a quiet one seldom does (<see cref="Nature.Sociable"/> is the share of
    /// their journeys on which they do).
    /// The other village then knows as much as the first, of the word kept and of the word broken. What it hears twice it does not count twice.
    /// </summary>
    void WordWith(Family f, int who, int from, int to)
    {
        if (_settlers.Count == 0 || from == to) return; WrongsWith(f, from, to); if (Own(f.Id, Day, 35) >= Souls[who].Nature.Sociable) return;
        foreach (var w in _settlers)
        {
            bool news = false; foreach (var word in new[] { w.WordKept, w.WordBroken }) if (word.GetValueOrDefault(from) > word.GetValueOrDefault(to)) { word[to] = word[from]; news = true; }
            if (news) w.Touch();
        }
    }
    public double WordCounts(Settlement s, Settler who) { int kept = WordKept(s, who), broke = WordBroken(s, who); return (1.0 + kept) / (1 + kept + 2 * broke); }
    public int WordKept(Settlement s, Settler who) => who.WordKept.GetValueOrDefault(s.Id);
    public int WordBroken(Settlement s, Settler who) => who.WordBroken.GetValueOrDefault(s.Id);
    /// <summary>Whether those who go are on the road. Whoever takes their word back now has broken it.</summary>
    public bool OnTheRoad(Muster m) => m.Out >= 0 && m.At >= 0;
    /// <summary>What those who have said they will be there come to, as the place counts on each.</summary>
    double Counted(Muster m) { var s = Places[m.Place]; double all = 0; foreach (var w in m.With) all += Might(w) * WordCounts(s, w); return all; }
    /// <summary>They are here now. Whoever has said they would be at a fight has to be.</summary>
    public void Stands(Settler who, Point at) => who.StoodAt = at;

    static double Might(Settler who) => (who.Owns(Arm.SwordAndShield) ? 1.8 : who.Owns(Arm.Spear) || who.Owns(Arm.Maul) ? 1.4 : 1.1) * (0.4 + 0.6 * who.Health / 100.0);

    /// <summary>The least somebody would go for, in coins paid when it is done. Below nought they would go for nothing, only to be rid of them.</summary>
    double GoesFor(Soul p, Muster m, int heads)
    {
        var f = Families[p.Family]; var s = Places[f.Place]; double pay = s.Market.DaysPay, wins = WantsOdds * WantsOdds / (1 + WantsOdds * WantsOdds), dies = 0.35 * (wins * 0.2 + (1 - wins) * 0.34);
        int young = f.Members.Count(i => Souls[i].Years(Day) < 14); double life = pay * (35 + 12 * young + (young > 0 && Adults(f) == 1 ? 60 : 0)) * (0.4 + 1.2 * p.Nature.Careful) * (1.2 - 0.5 * p.Nature.Restless);
        double worth = Math.Max(0, f.Coins) / 6.0; for (int w = 0; w <= (int)Ware.Cheese; w++) worth += f.Stock[w] * 0.3 * s.Market.Price[w]; worth += f.Herd * 0.5 * s.Market.Price[(int)Ware.Beast];
        double fears = s.Dread * (0.5 * worth + 0.05 * life), hoard = m.Road ? 0 : Clans[m.Clan].Coins * 0.5 / heads, asks = Math.Max(pay * 0.7, p.Hire) + dies * life - wins * (fears + hoard);
        if (p.Calling == Job.Guard) asks -= pay + 0.5 * dies * life;        // it is what they are paid for
        if (f.Coins < 4 * pay || f.Hunger > 0.1) asks *= asks > 0 ? 0.6 : 1;
        foreach (var g in m.With) asks -= Math.Min(0.3, 0.04 * g.DealingsWith(f.Id)) * Math.Abs(asks);
        return asks / wins;
    }

    /// <summary>Everybody who hears of it thinks it over, and it comes out what it would take.</summary>
    List<(Soul P, long Asks)> Reckon(Muster m)
    {
        double theirs = Rumour(m), goal = theirs * WantsOdds, ours = Counted(m); var place = Places[m.Place]; m.Wants = (int)Math.Ceiling(goal / FolkStrength); m.Asks = -1; m.Willing = 0;
        var all = new List<(Soul P, double Asks)>();
        foreach (var s in Places) if (s.Living && Map.Distance(s.Centre, place.Centre) < HearsOf) foreach (var p in Able(s)) if (Larder(Families[p.Family]) > 1.5 && !_musters.Exists(o => o != m && o.Party.Contains(p.Id))) all.Add((p, GoesFor(p, m, m.Wants)));
        all.Sort((a, b) => a.Asks != b.Asks ? a.Asks.CompareTo(b.Asks) : a.P.Id.CompareTo(b.P.Id)); long purse = m.Purse; int go = 0; double least = double.MaxValue, sum = 0;
        for (int k = 1; k <= all.Count; k++)
        {
            ours += Strength(all[k - 1].P); sum += Math.Ceiling(Math.Max(0, all[k - 1].Asks)); if (sum <= purse) m.Willing = k; if (ours < goal) continue;
            least = Math.Min(least, sum); if (sum <= purse) go = k; if (ours > goal * 1.8) break;
        }
        if (least < 1e15) m.Asks = (long)least; return all.Take(go).Select(x => (x.P, (long)Math.Ceiling(Math.Max(0, x.Asks)))).ToList();
    }

    /// <summary>What everybody who suffers by it would put up at the most: the place, by how afraid it is or what trade it loses, and those who live by the road.</summary>
    List<(Gift From, long Most)> Backers(Muster m)
    {
        var s = Places[m.Place]; var market = s.Market; var all = new List<(Gift, long)>(); var lair = Clans[m.Clan].Lurk;
        double harm = m.Road ? (lair?.Took ?? 0) * market.Plain * 8 : Math.Max(0, s.Dread - 0.2) * s.People * market.DaysPay; long chest = (long)Math.Min(s.Treasury * 0.6, harm); if (chest > 0) all.Add((new Gift { Place = s.Id }, chest));
        if (m.Road) foreach (var v in Places) if (v.Living && v.Market == market) foreach (int i in v.Families) if (Families[i] is { Gone: false } f && f.Members.Exists(k => Souls[k].Calling == Job.Merchant))
        {
            double worst = 0; foreach (var (road, risk) in _peril) if (road.Item1 == market.Seat || road.Item2 == market.Seat) worst = Math.Max(worst, risk);
            if ((long)Math.Min(f.Coins * 0.15, worst * 6 * market.DaysPay * (0.6 + 0.8 * Head(f)!.Nature.Careful)) is > 0 and var gives) all.Add((new Gift { Family = i }, gives));
        }
        return all;
    }

    /// <summary>A day of every call that stands: coin is put up if it is enough to be of use, and those who are ready set out in the morning.</summary>
    void MustersDay()
    {
        foreach (var m in _musters.ToArray())
        {
            if (m.Out >= 0) { if (m.Out == Day) SetsOut(m); continue; }
            var clan = Clans[m.Clan]; if (!clan.Living || m.Road && clan.Lurk == null || !Places[m.Place].Living || Day - m.Begun > CallStands && m.By == null || Day - m.Begun > 2 * CallStands) { Disband(m); continue; }
            var party = Reckon(m); long short_ = m.Asks - m.Purse;
            if (party.Count == 0 && m.Asks >= 0 && short_ > 0 && Backers(m) is var backers && backers.Sum(b => b.Most) is var most && most >= short_)
            {
                long left = short_; foreach (var (from, upTo) in backers)
                {
                    long gives = Math.Min(left, Math.Min(upTo, (long)Math.Ceiling(short_ * (double)upTo / most))); if (gives <= 0) continue; left -= gives; if (from.Family >= 0) Families[from.Family].Coins -= gives; else Places[from.Place].Treasury -= gives;
                    if (m.Gifts.Find(g => g.Who == null && g.Family == from.Family && g.Place == from.Place) is { } had) had.Coins += gives; else { from.Coins = gives; m.Gifts.Add(from); }
                }
                party = Reckon(m);
            }
            if (party.Count == 0) continue;
            m.Party.AddRange(party.Select(p => p.P.Id)); m.Owed.AddRange(party.Select(p => p.Asks)); m.Out = Day + 1; m.Hour = (int)Math.Clamp(8 + Over.Way(Places[m.Place].Centre, TargetOf(m)).Metres / Map.WalkMetresPerHour + 1, 11, 17);
            Tell("battle", $"{party.Count} will go out from {Places[m.Place].Name} in the morning against {(m.Road ? $"the {They(clan)} on the road" : $"{clan.Name}'s camp")}{(m.Purse > 0 ? $", for {m.Purse:N0} coins between them" : "")}.");
        }
    }
    /// <summary>Whether somebody is on the march today.</summary>
    bool Marches(int id) { foreach (var m in _musters) if (m.Out == Day && m.Party.Contains(id)) return true; return false; }

    /// <summary>
    /// About the hour those who go leave their village so as to be at the fight at its hour: what the walk takes, as the hours of that day are
    /// laid out (<see cref="RealmFrames"/>). Less than nothing while nobody is to go.
    /// </summary>
    public double LeavesAt(Muster m)
    {
        if (!_musters.Contains(m) || m.Out < 0) return -1; var from = Places[m.Place].Centre; var at = TargetOf(m);
        double far = Map.Distance(from, at) > 300 ? TownPlan.Length(Way(from, at)) : 300; return Math.Max(0.5, m.Hour - 0.35 - far / Map.WalkMetresPerHour);
    }
    void SetsOut(Muster m)
    {
        var clan = Clans[m.Clan]; var foes = Against(m).Where(i => !_strikes.Exists(x => x.Clan == clan && x.Fight.Trolls.Contains(i))).ToList();
        if (foes.Count == 0) { Disband(m); return; }
        var party = m.Party.Select(i => Souls[i]).Where(p => p.Alive && !p.Sick && p.Health > 0.5).ToList(); var owed = party.Select(p => m.Owed[m.Party.IndexOf(p.Id)]).ToList(); m.Party.Clear(); m.Party.AddRange(party.Select(p => p.Id)); m.Owed.Clear(); m.Owed.AddRange(owed);
        if (party.Sum(Strength) + Counted(m) < Rumour(m) * 1.1) { m.Party.Clear(); m.Owed.Clear(); m.Out = -1; return; }
        m.Promised.Clear(); m.Promised.AddRange(m.With);
        foreach (var p in party) Eaten(Families[p.Family], 1);
        // At a camp the warriors stand. Each of the others stands by its hut or runs, as its own mettle has it against what it sees coming.
        if (!m.Road) { double coming = party.Sum(Strength) + m.With.Sum(Might); var all = Stand(clan.Id, coming, m.Place); var stand = foes.Where(all.Contains).ToList(); Ran += foes.Count - stand.Count; Stood += stand.Count(i => Souls[i].Calling != Job.Warrior); foes = stand; }
        var at = TargetOf(m); var c = Places[m.Place].Centre; Fights.Add(new Fight(Day, m.Hour, at, Math.Atan2(at.Y - c.Y, at.X - c.X), clan.Id, m.Place, foes, m.Party.ToArray(), new List<int>()) { TrollsWon = false }); _warpath[clan.Id] = (Day, null); m.At = Fights.Count - 1;
    }
    /// <summary>Food for the road, out of the larder, what will not keep first.</summary>
    static void Eaten(Family f, double days) { foreach (int w in EatOrder) { double n = Math.Min(f.Stock[w], days / Callings.Feeds[w]); f.Stock[w] -= (float)n; if ((days -= n * Callings.Feeds[w]) < 0.01) return; } }

    /// <summary>Settles the marches whose hour has come.</summary>
    void MarchesBy(int hour) { foreach (var m in _musters.ToArray()) if (m.Out >= 0 && m.At >= 0 && Fights[m.At].Hour <= hour) Settles(m); }

    void Settles(Muster m)
    {
        var fight = Fights[m.At]; var fallen = (List<int>)fight.Fallen; var clan = Clans[m.Clan]; var s = Places[m.Place]; int day = fight.Day;
        var trolls = fight.Trolls.Select(i => Souls[i]).Where(p => p.Alive).ToList(); var party = fight.Defenders.Select(i => Souls[i]).Where(p => p.Alive).ToList(); var there = m.With.Where(w => w.StoodAt is { } at && Map.Distance(at, fight.At) < 150).ToList();
        // At the camp they see who has come, and remember it. If some they counted on are not there, and without them they are fewer than they would have set out as, nobody strikes a blow:
        // they go home, and the call stands without those who stayed away.
        var absent = m.Promised.Where(w => !there.Contains(w)).ToList();
        // Everybody who walked out saw it, and tells it at home: the village that called, and every village somebody in the party came from.
        var saw = new HashSet<int> { s.Id }; foreach (var p in party) saw.Add(Families[p.Family].Place);
        foreach (var w in m.Promised) { var word = absent.Contains(w) ? w.WordBroken : w.WordKept; foreach (int place in saw) word[place] = word.GetValueOrDefault(place) + 1; w.Touch(); }
        m.Promised.Clear();
        if (absent.Count > 0 && trolls.Count > 0 && party.Sum(Strength) + there.Sum(Might) < Rumour(m) * 1.1)
        {
            int away = absent.Count; m.With.RemoveAll(absent.Contains); fight.CalledOff = true; m.Party.Clear(); m.Owed.Clear(); m.Out = -1; m.At = -1; MarchesTurnedBack++; Reckon(m);
            string against = m.Road ? $"the {They(clan)} on the road" : $"{clan.Name}'s camp", stayed = away == 1 ? "One who said they would be there is not" : $"{away} who said they would be there are not";
            Tell("battle", party.Count + there.Count == 0 ? $"Nobody goes out from {s.Name} against {against}. {stayed}." : $"{party.Count + there.Count} from {s.Name} go out against {against}. {stayed}, and they turn back without a blow struck.", fight.Hour + 1, day); return;
        }
        double folk = party.Sum(Strength); int breaks = fight.Trolls.Count * 2 / 3;
        // Robbers are no soldiers. When more come for them than they could beat they make off through the trees, each for themselves.
        if (clan.Folk && folk + there.Sum(Might) > trolls.Sum(Strength)) breaks = fight.Trolls.Count; var went = party.ToList();
        bool lost = trolls.Count > breaks && (party.Count == 0 || Blows(trolls, party, 1 + there.Sum(Might) / Math.Max(0.1, folk), fallen, breaks)); fight.TrollsWon = lost; int slain = fight.Trolls.Count(i => _downed.Contains(i)); Bury(fallen, day); _musters.Remove(m);
        int heads = went.Count + there.Count; long purse = m.Purse; string who = $"{went.Count} from {s.Name}{(there.Count > 0 ? there.Count == 1 ? " and a stranger" : $" and {there.Count} strangers" : "")}";
        void Give(Soul p, long coins) { var f = Families[p.Family]; if (f.Gone) s.Treasury += coins; else { f.Coins += coins; f.Took += coins; } }
        long Owed(Soul p) => m.Party.IndexOf(p.Id) is >= 0 and var i ? m.Owed[i] : 0;
        if (lost || heads == 0)
        {
            // The dead are paid for. What is left goes back to whoever put it up.
            long paid = 0; foreach (var p in went) if (!p.Alive) { long each = Owed(p); Give(p, each); paid += each; } Return(m, purse - paid); MarchesLost++; Alarm(s, 0.1);
            Tell("battle", $"{who} go out against {(m.Road ? $"the {They(clan)} on the road" : $"{clan.Name}'s camp")} and are thrown back. {fallen.Count + slain} lie dead.", fight.Hour + 1, day); return;
        }
        long hoard = m.Road ? 0 : clan.Coins; clan.Coins -= hoard; long all = purse + hoard - went.Sum(Owed), share = all / heads; foreach (var p in went) Give(p, Owed(p) + share); foreach (var w in there) { w.Pay(share); w.Touch(); } s.Treasury += all - share * heads; MarchesWon++;
        clan.Wary[s.Id] = Math.Max(0.8, clan.Wary.GetValueOrDefault(s.Id)); foreach (var w in there) clan.Fears[w] = Math.Min(1, clan.Fears.GetValueOrDefault(w) + 0.1);
        int taken = clan.Folk ? Rounds(clan, s, fight.Trolls, trolls) : 0; string held = taken > 0 ? $" {taken} {(taken == 1 ? "is" : "are")} brought back bound." : "";
        if (clan.Folk) { if (went.FirstOrDefault(p => p.Alive) is { } bears) { var home = Families[bears.Family]; double part = m.Road ? 0.3 : 1; for (int w = 0; w < Callings.Wares; w++) { float n = (float)(clan.Loot[w] * part); clan.Loot[w] -= n; home.Stock[w] += n; } } }
        if (m.Road) { clan.Lurk = null; clan.StruckDay = day + 15; Soothe(s, 0.12); foreach (var k in _peril.Keys.ToArray()) if (k.Item1 == s.Id || k.Item2 == s.Id) _peril[k] *= 0.4; Tell("battle", $"{who} clear the road of {They(clan)}. {fallen.Count + slain} lie dead.{held}", fight.Hour + 1, day); return; }
        // What the trolls had laid in goes home on people's backs, as far as it can be carried.
        // Those who ran took what they could carry. The rest of the store is there for the taking.
        int ran = clan.Members.Count(i => !fight.Trolls.Contains(i) && Souls[i].Years(day) >= 14 && clan.Lurk?.Members.Contains(i) != true); double saved = Math.Min(clan.Food, ran * CarriesOff);
        double food = Math.Min((clan.Food - saved) * 0.7, heads * 20.0); clan.Food -= food; if (went.Count > 0) foreach (var p in went) { var f = Families[p.Family]; if (!f.Gone) f.Stock[(int)Ware.Grain] += (float)(food / went.Count / Callings.Feeds[0]); }
        Tell("battle", $"{who} fall on {clan.Name}'s camp and burn it. {fallen.Count + slain} lie dead.{held}", fight.Hour + 1, day); s.Dread *= 0.35; clan.Lurk = null; if (clan.Members.Count == 0) return;
        if (clan.Folk) { MovesOn(clan); return; }
        // Those who are left go where nobody will follow.
        var left = clan.Members.ToList(); if (SettleClan(left, clan.Camp, 0) is { } far) { far.Food = clan.Food; far.Wary[s.Id] = 1; far.StruckDay = day + 60; clan.Members.Clear(); clan.Huts.Clear(); clan.Food = 0; }
    }

    void Return(Muster m, long coins)
    {
        long all = m.Purse, left = coins; if (all <= 0) return;
        foreach (var g in m.Gifts) { long back = g == m.Gifts[^1] ? left : Math.Min(left, coins * g.Coins / all); left -= back; if (g.Who != null) { g.Who.Pay(back); g.Who.Touch(); } else if (g.Family >= 0 && !Families[g.Family].Gone) Families[g.Family].Coins += back; else Places[g.Family >= 0 ? Families[g.Family].Place : g.Place].Treasury += back; }
        m.Gifts.Clear();
    }
    void Disband(Muster m) { Return(m, m.Purse); _musters.Remove(m); }
}
