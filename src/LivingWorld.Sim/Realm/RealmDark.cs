namespace LivingWorld.Sim;

public enum Threat { Goblin, Bear, Werewolf, Vampire }

public sealed partial class Realm
{
    public bool DarkThings { get => Options.Dark; set => Options.Dark = value; }
    public const int NightFrom = 20, DawnAt = 6;
    public const double NightSeconds = 720, DaySeconds = 1500, Grace = 45;
    const int RaidGap = 2, Floor = 16;
    const double RoadChance = 0.035, FatalRoad = 0.01, FatalRaid = 0.01, HurtRaid = 0.2, RaidShare = 0.01;
    const long MostTaken = 5;
    const int DarkIds = 4_000_000;
    public static bool IsDark(int id) => id >= DarkIds;
    public static Threat KindOf(int id) => (Threat)(id % 4);
    public static int Band(Threat kind, int roll) => kind == Threat.Goblin ? 3 + roll % 4 : 1;
    public static Threat ThreatAt(bool night, int roll) => night ? (roll % 3) switch { 1 => Threat.Werewolf, 2 => Threat.Vampire, _ => Threat.Goblin } : roll % 2 == 0 ? Threat.Bear : Threat.Goblin;

    public sealed class Incursion
    {
        public int Place, Hour, First, Count, Slain;
        public bool Standing(int id) => id >= First && id < First + Count * 4 && (Slain & (1 << ((id - First) / 4))) == 0;
    }
    // A land kept before there were any has no list.
    List<Incursion>? _incursions; public List<Incursion> Incursions => _incursions ??= new();
    int _nextDark;
    public int DarkRaids, DarkRoads, DarkDeaths;
    public int NewBand(Threat kind) => DarkIds + 24 * _nextDark++ + (int)kind;
    public void FellDark(int id)
    {
        foreach (var x in Incursions) if (x.Standing(id)) x.Slain |= 1 << ((id - x.First) / 4);
    }
    static string BandName(Threat kind) => kind == Threat.Goblin ? "Goblins" : $"A {kind.ToString().ToLowerInvariant()}";

    void DarkDay()
    {
        Incursions.Clear(); if (!DarkThings) return;
        foreach (var s in Places)
        {
            if (!s.Living || (Day + (int)(Own(s.Id, Options.Seed, 801) * RaidGap)) % RaidGap != 0) continue;
            var kind = (Threat)(int)(4 * Own(s.Id, Day, 802)); int hour = kind == Threat.Bear ? 11 : 21;
            Incursions.Add(new() { Place = s.Id, Hour = hour, First = NewBand(kind), Count = Band(kind, (int)(4 * Own(s.Id, Day, 803))) });
            DarkRaids++;
        }
    }
    void FinishDark(int hour)
    {
        foreach (var x in Incursions) if (hour >= x.Hour + 2 && x.Count > 0)
        {
            var s = Places[x.Place]; var kind = KindOf(x.First); x.Count = 0;
            if (!s.Living) continue;
            if (x.Slain != 0) { Tell("raid", $"The raiders are driven from {s.Name}.", x.Hour + 2, Day - 1); continue; }
            var folk = s.Families.SelectMany(i => Families[i].Members).Select(i => Souls[i]).Where(p => p.Alive && p.Grown(Day) && !p.Played && Families[p.Family].Trip == null).ToList();
            if (folk.Count == 0) continue;
            var p = folk[(int)(Own(s.Id, Day, 804) * folk.Count)];
            long took = Math.Min(MostTaken, (long)(Math.Max(0, s.Treasury) * RaidShare)); s.Treasury -= took; CoinsBrought -= took;
            double hit = Own(s.Id, Day, 805); string fate = "";
            if (hit < FatalRaid && CanLose(s)) { Die(p, $"in the raid on {s.Name}"); if (!p.Alive) { DarkDeaths++; fate = $" {p.Name} is dead."; } }
            else if (hit < HurtRaid) { p.Health *= 0.88; fate = $" {p.Name} is hurt."; }
            Tell("raid", $"{BandName(kind)} fell on {s.Name}{(took > 0 ? $" and carried off {took} coins" : "")}.{fate}", x.Hour + 2, Day - 1);
        }
    }
    bool CanLose(Settlement s) => s.Families.Sum(i => Families[i].Members.Count) > Floor;

    bool DarkRoad(Family f, Journey t)
    {
        if (Own(t.Who, Day, 806) >= RoadChance) return false;
        DarkRoads++; var p = Souls[t.Who]; var kind = ThreatAt(false, (int)(2 * Own(p.Id, Day, 807)));
        var key = (Math.Min(t.From, t.To), Math.Max(t.From, t.To));
        _peril[key] = Math.Min(0.95, _peril.GetValueOrDefault(key) + 0.18);
        double hit = Own(p.Id, Day, 808); string fate = "wounded";
        if (hit < FatalRoad && CanLose(Places[f.Place])) { Die(p, "on the road"); if (!p.Alive) { DarkDeaths++; fate = "killed"; } }
        if (p.Alive)
        {
            if (kind == Threat.Goblin) { long took = Math.Min(20L, Math.Max(0L, f.Coins / 20)); f.Coins -= took; CoinsBrought -= took; fate = "robbed"; }
            else p.Health *= 0.85;
        }
        Tell("robbery", $"{BandName(kind)} on the road from {Places[t.From].Name} to {Places[t.To].Name}. {p.Name} was {fate}.");
        return true;
    }
}
