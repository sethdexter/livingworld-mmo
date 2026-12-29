namespace LivingWorld.Sim;

// Whoever plays is a person of the land: a son or daughter of a household that was there before them, with an age, a mother and a father.
public sealed partial class Settler
{
    /// <summary>The person of the land they are, counted from one, so that a land kept from before this was so reads as none.</summary>
    int _person;
    /// <summary>The person of the land they are, or -1 for somebody who came as a grown stranger.</summary>
    public int Soul { get => _person - 1; internal set => _person = value + 1; }
    /// <summary>The day whoever plays them last went away.</summary>
    internal int LeftOn;
}

public sealed partial class Realm
{
    /// <summary>The age somebody new begins at, and the age under which people may not strike or rob them, nor they people.</summary>
    public const int BeginsAt = World.OfAge, ShieldedUnder = 14;
    public Soul? PersonOf(Settler who) => who.Soul >= 0 && who.Soul < Souls.Count ? Souls[who.Soul] : null;
    /// <summary>The household they are a son or daughter of, while it is still there.</summary>
    public Family? KinOf(Settler who) => PersonOf(who) is { Family: >= 0 } p && !Families[p.Family].Gone ? Families[p.Family] : null;
    /// <summary>Too young for people to strike or rob, or to strike or rob people.</summary>
    public bool Child(Settler who) => PersonOf(who) is { } p && p.Years(Day) < ShieldedUnder;
    /// <summary>Whether night finds them at their family's house, where there is a place at table and a bed for them.</summary>
    bool AtKin(Settler who, out Family kin) { kin = KinOf(who)!; return kin != null && (Roofed(kin) || Season != 3) && who.Stood is { } at && Map.Distance(at, HomeOf(kin)) < HomeWithin; }

    /// <summary>
    /// Somebody new is a grown son in a household that is already there: under a roof, in a living place, with a parent
    /// old enough to have had them. What they begin with is what that household spares them. Null if no household can take one.
    /// </summary>
    public Settler? SettleAsChild() { if (BornInto() is not { } p) return null; var who = new Settler { Soul = p.Id }; _settlers.Add(who); Spared(who, Families[p.Family]); return who; }
    /// <summary>The grown son that somebody new is, in the household that can best take one.</summary>
    Soul? BornInto()
    {
        Family? home = null; double least = double.MaxValue;
        bool Parent(int k) => Souls[k] is { Alive: true } m && m.Years(Day) >= BeginsAt + World.OfAge && m.Years(Day) < BeginsAt + 45;
        foreach (var f in Families)
        {
            if (f.Gone || !Roofed(f) || !Places[f.Place].Living || !f.Members.Exists(Parent)) continue;
            // The best fed, with the fewest at table, and not two newcomers to one house while another will do.
            double fits = 10 * f.Hunger + f.Members.Count + 3 * _settlers.Count(s => PersonOf(s)?.Family == f.Id) + _rng.Unit();
            if (fits < least) { least = fits; home = f; }
        }
        if (home == null) return null;
        var parents = home.Members.Where(Parent).Select(k => Souls[k]).ToList(); var mother = parents.Find(m => m.Woman); var father = parents.Find(m => !m.Woman && (mother == null || mother.Spouse < 0 || mother.Spouse == m.Id));
        string name = (mother ?? father)!.Name; var p = Born(name[(name.LastIndexOf(' ') + 1)..], BeginsAt, home, false); ManNamed(p); p.Played = true; p.Mother = mother?.Id ?? -1; p.Father = father?.Id ?? -1; p.At = HomeOf(home); return p;
    }
    void ManNamed(Soul p) { if (!World.Mens.Contains(p.Name[..p.Name.IndexOf(' ')])) p.Name = World.Mens[_rng.Next(World.Mens.Length)] + p.Name[p.Name.IndexOf(' ')..]; }
    /// <summary>Somebody begun as a child, before everybody new began grown, is a grown man from now on, and their parents old enough for it. Whoever lives on as their own child stays the age that child is.</summary>
    public void GrowUp(Settler who)
    {
        if (who.Lives > 0 || PersonOf(who) is not { } p || p.Years(Day) >= BeginsAt) return;
        p.Woman = false; ManNamed(p); p.BornDay = Day - BeginsAt * World.DaysPerYear; who.Touch();
        foreach (int k in new[] { p.Mother, p.Father }) if (k >= 0) Souls[k].BornDay = Math.Min(Souls[k].BornDay, p.BornDay - World.OfAge * World.DaysPerYear);
    }
    void Spared(Settler who, Family home)
    {
        // Three days' bread if the larder has that for each of them, and a twentieth of the purse, a day's small wage at most. Nothing comes from nowhere.
        int bread = (int)Math.Min(3, home.Stock[(int)Ware.Bread] / home.Members.Count); if (bread > 0) home.Stock[(int)Ware.Bread] -= who.Take(Ware.Bread, bread);
        long coins = Math.Min(home.Coins / 20, 20); if (coins > 0) { home.Coins -= coins; who.Pay(coins); }
        Stands(who, HomeOf(home));
    }

    /// <summary>The days somebody who is away lies asleep before they get up and live on in their household as anybody there does.</summary>
    public const int LivesOnAfter = 3;
    /// <summary>Whoever has been away that long gets up: the land walks them with their household until whoever plays them is back.</summary>
    void KinDay()
    {
        foreach (var who in _settlers) if (who.LiesAt != null && Day - who.LeftOn >= LivesOnAfter && PersonOf(who) is { Played: true, Alive: true } p && KinOf(who) is { } kin) { p.Played = false; p.At = HomeOf(kin); who.LiesAt = null; who.LiesAtHome = false; who.Touch(); }
    }
    /// <summary>The person the land has been walking for somebody who was away, if it has: whoever plays them takes them up again as they are. Null if they only slept.</summary>
    public Soul? LivedOn(Settler who) => PersonOf(who) is { Played: false, Alive: true } p ? p : null;
    /// <summary>Whoever plays them is back at the controls. Says how long they lived on without them.</summary>
    public string TakeUp(Settler who)
    {
        if (LivedOn(who) is not { } p) return ""; p.Played = true; who.Restore(Math.Clamp((int)Math.Round(p.Health * 100), 1, 100)); int days = Day - who.LeftOn;
        return $"You have been away {days} days. After the first {LivesOnAfter} you got up and lived on at home as anybody there does, and here you are.";
    }

    /// <summary>Who they are, in a line: name, age, and whose son or daughter.</summary>
    public string? WhoIs(Settler who)
    {
        if (PersonOf(who) is not { } p) return null; string child = p.Woman ? "daughter" : "son";
        string of = p.Mother >= 0 && p.Father >= 0 ? $"{First(p.Mother)} and {Souls[p.Father].Name}" : p.Mother >= 0 ? Souls[p.Mother].Name : p.Father >= 0 ? Souls[p.Father].Name : "nobody living";
        string where = KinOf(who) is { } kin ? $" Your family's house is at {Places[kin.Place].Name}: there is a bed and a place at table for you there." : " Your household is no more.";
        return $"You are {p.Name}, {p.Years(Day)} years old, {child} of {of}.{where}{(Child(who) ? $" Until you are {ShieldedUnder} nobody may strike or rob you, nor you them." : "")}";
        string First(int id) => Souls[id].Name[..Souls[id].Name.IndexOf(' ')];
    }
}
