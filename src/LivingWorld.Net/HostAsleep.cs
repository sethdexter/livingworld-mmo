using LivingWorld.Sim;
namespace LivingWorld.Net;

// Whoever plays and is away lies asleep in the land. They are seen like anybody else lying down, can be gone through,
// and wake to cry out, strike or move off. What happened is told to them when they come back.
public sealed partial class Host
{
    /// <summary>The number each sleeper goes by among everybody about, so that a sleeper cannot be told from one visit to the next.</summary>
    readonly Dictionary<Settler, long> _abed = new();
    /// <summary>How far a sleeper's cry carries to other players, in metres, and what a woken sleeper's blow does.</summary>
    const double CryCarries = 40; const int WokenBlow = 14; internal const float BedHigh = 0.55f;

    /// <summary>Whoever plays them is here. They may lie asleep all the same, of their own will.</summary>
    bool Here(Settler s) { foreach (var g in _guests.Values) if (g.Deals.Me == s) return true; return false; }
    bool Awake(Settler s) => s.RestsFrom <= 0 && Here(s);

    /// <summary>Everybody asleep is laid among those about, for all to see alike.</summary>
    void SeeAsleep(Action<long, Glimpse, Point> lay)
    {
        foreach (var s in Realm.Settlers)
        {
            if (s.LiesAt is not { } at || Here(s)) continue; if (!_abed.TryGetValue(s, out long key)) _abed[s] = key = ++_faces;       // whoever is here and lies down is seen as themselves
            ushort seed = OwnSeed(Realm.Settlers.ToList().IndexOf(s), s);
            lay(key, Glimpse.Of(Realm.Child(s) ? Realm.PersonOf(s)!.Woman ? Figure.Girl : Figure.Boy : Folk.With(Arm.None, seed), seed, at, s.LiesUp > 0 ? s.LiesUp : s.LiesAtHome ? 0.55 : 0, s.LiesFacing, s.Health > 0 ? Does.Sleep : Does.Fall, 5, hooded: s.Hooded, armour: s.ArmourLeft > 0 ? (int)s.Armour : 0, limbs: Lost.Bits(s.LostLimbs)), at);
        }
    }

    /// <summary>Who lies asleep within a player's reach, with no wall of somebody's locked house between.</summary>
    List<Settler> AsleepBy(Guest g)
    {
        var near = new List<Settler>();
        foreach (var s in Realm.Settlers) if (s != g.Deals.Me && s.LiesAt is { } at && s.Health > 0 && Map.Distance(at, g.At) < Realm.HandsReach && !Awake(s) && !(s.LiesAtHome && Realm.LockedOut(g.Deals.Me, s, at))) near.Add(s);
        return near;
    }

    /// <summary>A sleeper wakes under a thief's hands: they cry out for all near to hear, and then strike if they have something to strike with, or get up and bed down elsewhere.</summary>
    string Stirs(Guest thief, Settler sleeper)
    {
        var woken = _guests.Values.FirstOrDefault(o => o.Deals.Me == sleeper);
        foreach (var o in _guests.Values) if (o != thief && o != woken && Map.Distance(o.At, thief.At) < CryCarries) o.Deals.Say("Somebody near by cries \"Thief!\"");
        // Whoever lay down of their own will and is here wakes, and what they do about it is theirs to choose.
        if (woken != null) { woken.Deals.Roused("A hand at your belt wakes you, and you cry out."); return "They wake, and cry out. You had better not be here."; }
        var arm = Enum.GetValues<Arm>().Where(a => a != Arm.None && sleeper.Owns(a)).OrderByDescending(a => Combat.Of(a).Harm).FirstOrDefault(Arm.None);
        if (arm != Arm.None) { Realm.Hurt(thief.Deals.Me, WokenBlow); Tell(thief, Blow.Struck); thief.Brawl.HitAt = _time; Realm.TellAsleep(sleeper, "You struck at the thief and lay down again."); return $"They strike you with {Combat.Of(arm).Name} before you are clear."; }
        if (sleeper.LiesAtHome) return "They are on their feet, and you had better not be here.";
        Realm.MovesOff(sleeper, thief.At); return "They scramble up and are gone into the dark.";
    }

    /// <summary>Those who died for good and still lie where they fell, for a day of the land.
    /// shortcut: a land that is shut and opened again has forgotten them; keep them with the land when there are graves.</summary>
    readonly List<(long Key, Figure Figure, ushort Seed, Point At, double Facing, double Until)> _dead = new();
    void LiesDead(long key, Figure figure, ushort seed, Point at, double facing) => _dead.Add((key, figure, seed, at, facing, _time + 24 * _o.SecondsPerHour));

    /// <summary>A blow that lands on a sleeper. Returns true if one was in the way of it.</summary>
    bool StrikesAsleep(Guest g, double toward, Weapon with)
    {
        Settler? hit = null; double least = double.MaxValue; Point lay = default;
        foreach (var s in Realm.Settlers) if (s != g.Deals.Me && s.LiesAt is { } at && s.Health > 0 && !Here(s) && !Realm.Child(s) && Map.Distance(at, g.At) is var d && d < least && Ahead(g.At, toward, at, with.Reach, Combat.ArcOf(with.Arm)) && Between(g.At, at)) { least = d; hit = s; lay = at; }
        if (hit == null) return false; var me = g.Deals.Me; int harm = Math.Max(1, (int)Math.Round(with.Harm * Duel.PersonTakes * 1.5)); var saw = g.Deals.Saw(); Landed(g, with.Harm);
        foreach (var o in _guests.Values) if (o != g && Map.Distance(o.At, g.At) < CryCarries) o.Deals.Say("Somebody near by cries out in pain.");
        if (Realm.StrikeAsleep(me, hit, harm))
        {
            if (_o.DeathIsFinal) { ushort seed = OwnSeed(Realm.Settlers.ToList().IndexOf(hit), hit); LiesDead(++_faces, Folk.With(Arm.None, seed), seed, lay, hit.LiesFacing); Realm.Edge(hit, "a blow in your sleep"); } else Realm.Fall(hit, lay, _o.Falls, false); string law = Realm.Wronged(CrimeKind.Killing, me, hit, g.At, 0, saw, true).Say;
            g.Deals.Say("They will not wake from that. To kill a sleeper is the worst there is. " + law); return true;
        }
        g.Deals.Say("You strike somebody in their sleep. " + Realm.Wronged(CrimeKind.Blows, me, hit, g.At, 0, saw, true).Say); if (!hit.LiesAtHome) Realm.MovesOff(hit, g.At); return true;
    }
}
