using LivingWorld.Sim;
namespace LivingWorld.Net;

// Eating what they carry whenever they like, and sharing it round a fire: they sit down to it, food in hand, for all to see.
sealed partial class Dealings
{
    /// <summary>How long a meal is seen to last, in milliseconds.</summary>
    internal const int MealTakes = 8000;
    int _bites = -1; long _eatsUntil;
    /// <summary>They have food in hand.</summary>
    bool Eating => Environment.TickCount64 < _eatsUntil && _busy is Busy.None or Busy.Sit or Busy.Ride;
    /// <summary>They ate, by their own hand or out of somebody else's.</summary>
    void Dines(double now)
    {
        if (Me.Mouthfuls == _bites) return; bool ate = _bites >= 0; _bites = Me.Mouthfuls; if (!ate) return; _eatsUntil = Environment.TickCount64 + MealTakes;
        if (_busy == Busy.None && !Me.Riding && !Bound) { _busy = Busy.Sit; _busyUntil = now + 1e9; _busyAt = At; }
    }
    /// <summary>The burning fire they are at: one on the ground, a hearth somebody built, or one a household or the village has lit.</summary>
    Point? Fireside()
    {
        if (_realm.FireBy(At) is { } f && _realm.Burns(f, Hour)) return f.At; if (_realm.HearthAt(At) is { } h && _realm.Burns(h, Hour)) return h.At;
        foreach (var x in Now.Fires) if (x.From <= Part && x.Until > Part && Map.Distance(x.At, At) < Realm.FireReach) return x.At; return null;
    }
    string Share(Ware w)
    {
        if (Fireside() is not { } fire) return "A meal is shared round a burning fire. There is none here."; double round = Realm.FireReach + 1;
        var players = Near.Where(n => n.Deals._busy == Busy.Sit && Map.Distance(n.Deals.At, fire) < round).Select(n => n.Deals).ToList();
        // Whoever is played is asked as a player, and sits down for it; the hour's frame may still walk them about.
        var folk = Saw().Where(i => !_realm.Settlers.Any(s => !s.Lodges && s.Soul == i) && _frames.Reach(i, Part, Now) is { } at && Map.Distance(at, fire) < round);
        var (say, ate, fed) = _realm.ShareMeal(Me, w, players.Select(p => p.Me), folk); foreach (var p in players) if (ate.Contains(p.Me)) p.Say($"Somebody shares their {Realm.Named(w)} with you.");
        foreach (int i in fed) _frames.Meals[i] = (w, Environment.TickCount64 + MealTakes); if (ate.Count + fed.Count > 0) _page = ""; return say;
    }
    /// <summary>On a fire's page: what they carry that would go round.</summary>
    void MealRow(List<Line> rows)
    {
        var food = Enum.GetValues<Ware>().Where(w => Realm.Eatable(w) && Me.Has(w) > 0).ToArray(); if (Fireside() == null) return;
        rows.Add(new("A meal shared goes round everybody who sits by the fire, one each." + (food.Length == 0 ? "\n" + Faint("You carry nothing to eat.") : ""), food.Select(w => new Knob($"bag:share:{(int)w}", $"Share your {Realm.Named(w)}", Me.Has(w) > 1)).ToArray()));
    }
    /// <summary>On a villager's page while they are at their meal.</summary>
    void PlaceRow(List<Line> lines, int id)
    {
        if (!AtMeal(id)) return; var no = _realm.WhyNoPlace(Me, id); lines.Add(new("They are eating." + (no != null ? " " + Faint(no) : ""), new Knob($"eatwith:{id}", "Share their meal", no == null)));
    }
    bool AtMeal(int id) { foreach (ref readonly var w in Now.Walkers.AsSpan(0, Now.Count)) if (w.Id == id) return (w.At(Part, out _, out _, out bool moving) ? moving ? Pose.None : w.PoseAt(Part) : w.Inside(Part, 0, out var nook, out _) ? nook.Pose : Pose.None) is Pose.Eats or Pose.Dines; return false; }
}
