namespace LivingWorld.Sim;

// What people come to feel about each other, outside their own household: from evenings at the same fire, the same well, the same table,
// by how their natures suit, and from what passes between them. A tie fades when they stop meeting, and each holds only the dozen that
// matter most. Nothing is dealt out: who is whose friend follows from where each chose to spend their time.

/// <summary>What one person feels about another: above nothing a friend, below it a grudge. <see cref="Day"/> is when they last met or had to do with each other.</summary>
public sealed class Tie { public int Who; public float Feeling; public int Day; }

public sealed partial class Soul
{
    List<Tie>? _ties;
    /// <summary>Those outside the household who matter to them, for good or ill.</summary>
    public IReadOnlyList<Tie> Ties => _ties ??= new();
    internal List<Tie> Tied => _ties ??= new();
}

public sealed partial class Realm
{
    public const int TiesKept = 12;
    /// <summary>Above this they are friends, below its negative they do not speak.</summary>
    public const double Friend = 0.3;
    const double TieHalves = 2.0 * World.DaysPerYear, AnEvening = 0.03;
    /// <summary>The last day whose meetings were reckoned, so that a day looked at twice is lived once.</summary>
    public int TiesDay { get; internal set; } = -1;

    /// <summary>How two natures get on, from -1 to 1: like takes to like, and beyond that it is as it falls between those two and nobody else.</summary>
    public static double Suits(Soul a, Soul b)
    {
        var x = a.Nature; var y = b.Nature; double alike = 1 - (Math.Abs(x.Sociable - y.Sociable) + Math.Abs(x.Diligent - y.Diligent) + Math.Abs(x.Steady - y.Steady)) / 1.5;
        return Math.Clamp(0.1 + 0.6 * alike + (World.Own(Math.Min(a.Seed, b.Seed), Math.Max(a.Seed, b.Seed), 171) - 0.5), -1, 1);
    }
    double Faded(Tie t) => t.Feeling * Math.Pow(0.5, Math.Max(0, Day - t.Day) / TieHalves);
    /// <summary>What one feels about another today, from -1 to 1; nothing for a stranger.</summary>
    public double FeelingAbout(Soul a, int who) { if (a.Ties.Count > 0) foreach (var t in a.Tied) if (t.Who == who) return Faded(t); return 0; }
    /// <summary>They spent a while in each other's company.</summary>
    public void Together(Soul a, Soul b, double weight = 1)
    {
        if (a == b || a.Family == b.Family || !a.Alive || !b.Alive) return; double suits = Suits(a, b), by = AnEvening * weight * (suits < 0 ? 2 * suits : suits); Moves(a, b.Id, by); Moves(b, a.Id, by);      // an evening beside somebody one cannot stand is a long one
        if (a.Family >= 0 && b.Family >= 0) Gossip(Families[a.Family], Families[b.Family]);       // and whoever sits together talks
    }
    /// <summary>Something moves what one feels about another: time together, or a deed.</summary>
    public void Moves(Soul a, int who, double by)
    {
        var ties = a.Tied; int i = ties.FindIndex(t => t.Who == who);
        if (i < 0)
        {
            ties.RemoveAll(t => !Souls[t.Who].Alive);
            if (ties.Count >= TiesKept) { int least = 0; for (int k = 1; k < ties.Count; k++) if (Math.Abs(Faded(ties[k])) < Math.Abs(Faded(ties[least]))) least = k; if (Math.Abs(Faded(ties[least])) >= Math.Abs(by)) return; ties.RemoveAt(least); }
            ties.Add(new Tie { Who = who, Day = Day }); i = ties.Count - 1;
        }
        var tie = ties[i]; tie.Feeling = (float)Math.Clamp(Faded(tie) + by, -1, 1); tie.Day = Day;
    }
    /// <summary>How often a grudge was carried as far as another's store, how often of those it was seen, and how often two came to blows.</summary>
    public int GrudgeThefts, GrudgeTheftsSeen, GrudgeBlows;
    const double Bitter = 0.6, Hateful = 0.75;
    /// <summary>
    /// How far a grudge goes. Most stop at not speaking and not dealing. A bitter one, in somebody careless of what is thought of them and
    /// whose own house is short, goes as far as the other's store; a hateful one between two quick tempers comes to blows. Whoever is seen
    /// at it pays it back double and is talked of, as anybody would be.
    /// </summary>
    // shortcut: nobody is wounded badly or killed by it and no guard is called; bring it under the same law as a played person's wrongs when villagers can be charged.
    void GrudgesDay()
    {
        foreach (var p in Souls)
        {
            if (!p.Alive || p.Clan >= 0 || p.Family < 0 || p.Ties.Count == 0 || p.Played || p.Years(Day) < 16) continue; var f = Families[p.Family]; if (f.Gone) continue;
            foreach (var t in p.Tied)
            {
                double feels = Faded(t); if (feels > -Bitter) continue; var o = Souls[t.Who]; if (!o.Alive || o.Family < 0 || o.Played || o.Years(Day) < 16) continue; var g = Families[o.Family]; if (g.Gone || g.Place != f.Place || g == f) continue;
                double mood = Own(p.Seed, Day, 181 + (o.Id & 7));
                if (feels < -Hateful && mood < 0.02 * (1 - p.Nature.Steady) * (1.5 - o.Nature.Steady))
                {
                    GrudgeBlows++; p.Health = Math.Max(0.3, p.Health - 0.05 - 0.1 * Own(o.Seed, Day, 183)); o.Health = Math.Max(0.3, o.Health - 0.05 - 0.1 * Own(p.Seed, Day, 184)); Moves(p, o.Id, -0.1); Moves(o, p.Id, -0.2);
                    CallsOn(p, g, $"Goes to have it out with {o.Name}", 16); Tell("fight", $"{p.Name} and {o.Name} of {Places[f.Place].Name} come to blows."); break;
                }
                if (mood > 1 - 0.03 * (1 - p.Nature.Careful) * (0.3 + Math.Min(1, f.Hunger * 4)))
                {
                    int w = (int)(g.Stock[(int)Ware.Bread] >= 2 ? Ware.Bread : Ware.Grain); float n = Math.Min(6, g.Stock[w] * 0.2f); if (n < 1) continue;
                    g.Stock[w] -= n; f.Stock[w] += n; GrudgeThefts++; CallsOn(p, g, $"Slips off to the {NameOf(g)} family's store", ByNight); if (Own(p.Seed, Day, 185) > 0.35 + 0.4 * p.Nature.Careful) break;       // nobody saw
                    GrudgeTheftsSeen++; float back = Math.Min(f.Stock[w], n * 2); f.Stock[w] -= back; g.Stock[w] += back; if (Head(g) is { } wronged) Moves(wronged, p.Id, -0.3);
                    Tell("theft", $"{p.Name} of {Places[f.Place].Name} is seen at the {NameOf(g)} family's store, and gives it back twice over."); break;
                }
            }
        }
    }
    /// <summary>A wrong is held against whoever did it by everybody who knew them at it, and most by the one it was done to.</summary>
    void HeldAgainst(Wrong c)
    {
        if (PersonOf(c.By) is not { } did) return; foreach (int id in c.Knew) if (id != did.Id) Moves(Souls[id], did.Id, id == c.Victim ? -0.5 : -0.15);
    }
    /// <summary>What somebody of the land thinks of a played person, in a few words, or null when it is nothing either way.</summary>
    public string? ThinksOf(Soul p, Settler who) => PersonOf(who) is not { } me || me == p ? null : FeelingAbout(p, me.Id) switch { > Friend => "Counts you a friend", > 0.1 => "Thinks well of you", < -Friend => "Will not speak to you", < -0.1 => "Does not care for you", _ => null };
    /// <summary>What the head of one household feels about the head of another; nothing where either has none.</summary>
    double Feels(Family a, Family about) => a != about && Head(a) is { } x && Head(about) is { } y ? FeelingAbout(x, y.Id) : 0;
    /// <summary>What one household did moves what the head of another feels about its head: a deed counts whoever's nature it was done by.</summary>
    void Deed(Family felt, Family about, double by) { if (felt != about && Head(felt) is { } a && Head(about) is { } b) Moves(a, b.Id, by); }
    /// <summary>Corn given on trust and still owed after a whole year is held against whoever owes it, each year again.</summary>
    void TiesYear() { foreach (var d in _seedDebts) if (Day - d.Day >= World.DaysPerYear && !Families[d.Who].Gone && !Families[d.To].Gone) Deed(Families[d.To], Families[d.Who], -0.2); }
    /// <summary>Those who stood in one line against what came for the village do not forget each other: each remembers the few beside them.</summary>
    void StoodTogether(List<Soul> line) { for (int i = 0; i < line.Count; i++) for (int k = i + 1; k < Math.Min(line.Count, i + 5); k++) if (line[i].Family != line[k].Family) { Moves(line[i], line[k].Id, 0.08); Moves(line[k], line[i].Id, 0.08); } }
    /// <summary>Whoever stood in the line holds it against a couple of those who could have and kept their door shut.</summary>
    void StayedHome(List<Soul> line, List<Soul> able)
    {
        if (line.Count == 0) return; var home = able.Where(p => !line.Contains(p)).ToList(); if (home.Count == 0) return;
        foreach (var p in line) for (int k = 0; k < 2; k++) { var o = home[(int)(Own(p.Seed, Day, 191 + k) * home.Count) % home.Count]; if (o.Family != p.Family) Moves(p, o.Id, -0.12); }
    }
    /// <summary>The friend they hold dearest who lives in another household of the same place, or null.</summary>
    public Soul? BestFriend(Soul p, int place)
    {
        Soul? best = null; double most = Friend; if (p.Ties.Count == 0) return null;
        foreach (var t in p.Tied) if (Souls[t.Who] is { Alive: true } o && o.Family >= 0 && o.Family != p.Family && Families[o.Family].Place == place && Faded(t) is var feels && feels > most) { most = feels; best = o; }
        return best;
    }
    /// <summary>Whom they count as friends and whom they will not speak to, in a line or two, or null.</summary>
    public string? TiesInWords(Soul p)
    {
        if (p.Ties.Count == 0) return null; var known = p.Tied.Where(t => Souls[t.Who].Alive).Select(t => (Souls[t.Who].Name, Feels: Faded(t))).OrderByDescending(x => Math.Abs(x.Feels)).ToList();
        static string List(List<string> names) => names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        var friends = known.Where(x => x.Feels > Friend).Take(3).Select(x => x.Name).ToList(); var foes = known.Where(x => x.Feels < -Friend).Take(2).Select(x => x.Name).ToList(); var said = new List<string>();
        if (friends.Count > 0) said.Add($"Friends with {List(friends)}"); if (foes.Count > 0) said.Add($"Does not speak to {List(foes)}");
        return said.Count > 0 ? string.Join(". ", said) : null;
    }
}
