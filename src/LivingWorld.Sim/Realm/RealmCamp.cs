namespace LivingWorld.Sim;

/// <summary>
/// The trolls who are no warriors, each for itself. Whether one takes up the club or lays it down, whether it stands by its hut when
/// somebody comes or runs with the young and what food it can carry, and whether it stays in a camp that has grown too hungry or
/// too crowded: each weighs that by its own nature and years, by what there is to lose and by what it has learned to fear. What a
/// camp does is what enough of them do.
/// </summary>
public sealed partial class Realm
{
    /// <summary>More mettle than this and a troll that is no warrior stands by its hut. And what one can carry off, in days of food for one.</summary>
    public const double StandsAt = 0.6, CarriesOff = 12;
    /// <summary>How near somebody has to come before a camp takes notice, and how near before those who stayed take up what lies to hand.</summary>
    public const double CampWakes = 110, CampCornered = 40;
    /// <summary>How few will not go off into the wild by themselves.</summary>
    const int LeaveTogether = 6;
    /// <summary>Trolls who were no warriors and ran from a march on their camp, and who stood, since the land began.</summary>
    public int Ran, Stood;

    static double Hunger(Clan clan) => clan.Living ? Math.Clamp(1 - clan.Food / clan.Members.Count / 18, 0, 1) : 1;
    /// <summary>How hard pressed a troll has to feel before it takes up the club, from 0 to 1: its own mark, by its nature and its years.</summary>
    public double ClubAt(Soul p) => Math.Clamp(0.38 + 1.3 * (p.Nature.Careful - p.Nature.Restless) + Math.Max(0, p.Years(Day) - 40) * 0.02, 0, 1);

    /// <summary>Each grown troll makes up its own mind about the club, as hunger presses on the camp.</summary>
    void TakeUpOrLayDown(Clan clan, double hunger)
    {
        double press = 0.25 + 0.5 * hunger;
        foreach (int i in clan.Members)
        {
            var p = Souls[i]; if (p.Years(Day) < 14 || p.Gang >= 0) continue; bool club = p.Calling == Job.Warrior; double mark = ClubAt(p);
            if (!club && press > mark + 0.04) p.Calling = Job.Warrior; else if (club && press < mark - 0.04 && clan.Lurk?.Members.Contains(i) != true) p.Calling = Job.Forager;
        }
    }

    /// <summary>
    /// How ready a troll that is no warrior is to stand by its hut against what is coming, from about 0 to 1. The warriors still at
    /// home against the strength that comes, a full store and young in the camp to stand for, its own nature and years, and what it
    /// has learned to fear of that place or that person.
    /// </summary>
    public double Mettle(int troll, double coming, int place = -1, Settler? who = null, double beside = 0)
    {
        if (troll < 0 || troll >= Souls.Count || Souls[troll] is not { Clan: >= 0, Alive: true } p) return 0; var clan = Clans[p.Clan]; int years = p.Years(Day); if (years < 14) return 0;
        double ours = 0; int young = 0; foreach (int i in clan.Members) { var o = Souls[i]; if (o.Years(Day) < 14) young++; else if (o.Calling == Job.Warrior && Fit(i) && clan.Lurk?.Members.Contains(i) != true) ours += Strength(o); }
        ours += beside; double odds = ours * ours / (ours * ours + coming * coming + 1e-9), store = Math.Min(1, clan.Food / clan.Members.Count / 30), brood = Math.Min(1, 3.0 * young / clan.Members.Count);
        return 0.2 + 0.5 * odds + 0.2 * store + 0.2 * brood + 0.3 * (p.Nature.Restless - 0.5) - 0.4 * (p.Nature.Careful - 0.5)
            - (years > 50 ? 0.3 : 0) - (p.Health < 0.6 ? 0.3 : 0) - 0.3 * (who != null ? clan.Fears.GetValueOrDefault(who) : 0) - 0.2 * (place >= 0 ? clan.Wary.GetValueOrDefault(place) : 0);
    }
    /// <summary>
    /// Who of a camp stands when that much strength comes for it. The warriors who are fit do. Of the others the boldest makes up its
    /// mind first, and each who stays makes staying look better to the next, so a camp holds together or breaks.
    /// </summary>
    public List<int> Stand(int clan, double coming, int place = -1, Settler? who = null)
    {
        var c = Clans[clan]; var stand = new List<int>(); var rest = new List<int>(); double beside = 0;
        foreach (int i in c.Members) { if (c.Lurk?.Members.Contains(i) == true || !Fit(i)) continue; if (Souls[i].Calling == Job.Warrior) stand.Add(i); else rest.Add(i); }
        for (bool more = true; more && rest.Count > 0;)
        {
            more = false; int best = -1; double most = StandsAt;
            foreach (int i in rest) { double m = Mettle(i, coming, place, who, beside); if (m > most) { most = m; best = i; } }
            if (best >= 0) { stand.Add(best); rest.Remove(best); beside += Strength(Souls[best]); more = true; }
        }
        return stand;
    }
    /// <summary>Whether this troll is among those who stand when that much strength comes for its camp.</summary>
    public bool StandsFor(int troll, double coming, int place = -1, Settler? who = null) => troll >= 0 && troll < Souls.Count && Souls[troll] is { Clan: >= 0, Alive: true } p && Stand(p.Clan, coming, place, who).Contains(troll);
    /// <summary>What a settler looks like to a camp, as strength.</summary>
    public double Menace(Settler who) => Might(who);

    /// <summary>
    /// Once in a while each grown troll weighs going: too many mouths for what the land about the camp feeds, an empty store, a place
    /// that has hurt them, against its own restlessness and what holds it. A few do not go off alone. Enough of them together do,
    /// with young and food in their share, and when nearly all would go the camp is left.
    /// </summary>
    void WhoWouldGo(Clan clan, double hunger)
    {
        int n = clan.Members.Count; double crowd = n / Math.Max(1, clan.Room), beset = 0, settled = Math.Clamp((Day - clan.MovedDay) / 200.0, 0, 1);
        // A place that has hurt them weighs on them as far as it is near: at an hour's walk wholly, beyond two not at all.
        foreach (var (k, v) in clan.Wary) if (Places[k].Living) beset = Math.Max(beset, v * Math.Clamp((6000 - Map.Distance(Places[k].Centre, clan.Camp)) / 3000, 0, 1));
        var go = new List<int>(); int grown = 0;
        foreach (int i in clan.Members)
        {
            var p = Souls[i]; if (p.Years(Day) < 14 || clan.Lurk?.Members.Contains(i) == true) continue; grown++;
            // Whoever has only just put up a hut does not leave it again for little.
            double urge = 0.8 * (crowd - 1) + 0.5 * hunger + 0.4 * beset + 0.6 * (p.Nature.Restless - 0.5) - 0.3 * (p.Nature.Careful - 0.5) - (p.Years(Day) > 45 ? 0.2 : 0) - 0.5 * (1 - settled);
            if (urge > 0.55) go.Add(i);
        }
        if (go.Count < LeaveTogether) return; double share = go.Count / (double)grown; bool all = share > 0.8 && clan.Lurk == null;
        foreach (int i in clan.Members) if (Souls[i].Years(Day) < 14 && (all || Own(Souls[i].Seed, clan.Id, 6) < share)) go.Add(i);
        if (all) foreach (int i in clan.Members) if (!go.Contains(i)) go.Add(i);
        double part = go.Count / (double)n; foreach (int i in go) clan.Members.Remove(i);
        if (SettleClan(go, clan.Camp, 0) is not { } young) { clan.Members.AddRange(go); return; }
        young.Food = clan.Food * part; clan.Food -= young.Food; clan.MovedDay = young.MovedDay = Day; foreach (var (k, v) in clan.Wary) young.Wary[k] = v;
        if (clan.Members.Count == 0) { clan.Huts.Clear(); clan.Lurk = null; Tell("trolls", $"{clan.Name}'s trolls have left their camp, all {go.Count} of them."); }
        else Tell("trolls", $"{go.Count} trolls leave {clan.Name} for a camp of their own.");
    }
}
