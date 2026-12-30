using LivingWorld.Sim;
namespace LivingWorld.Net;

// A knock is only a knock. If one of the household is in, they get up, walk to the door and open it, and can be spoken to there like anybody else.
public sealed partial class Host
{
    sealed class Caller
    {
        public required Guest By; public required int Who, Key, Household; public required Point Door, From, Stand; public required double Up, Faces, Starts; public required List<Point> Way;
        public Point At; public double Facing, Gone, Idle; public bool There, Goes, Opened; public readonly List<(Frame In, int Hour, Walker Was)> Was = new();
    }
    readonly List<Caller> _answers = new(); readonly List<(Guest By, int Household, double At)> _unheard = new();
    const double Unhurried = 1.3, WaitsAtDoor = 15;
    bool AtADoor(int id) => _answers.Exists(a => a.Who == id);

    void Knocked(Guest g, int key, int household, Point door)
    {
        if (_answers.Exists(a => a.Household == household)) return; var f = Realm.Families[household];
        if (_frames.AtHome(f, _part, _now) is not (>= 0 and var who) || Loose(who) || Realm.Settlers.Any(s => s.Soul == who)) { _unheard.Add((g, household, _time + 2.5)); return; }
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (w.Id != who) continue; bool outside = w.At(_part, out var from, out _, out _); double up = 0; bool abed = false; if (!outside && w.Inside(_part, 0, out var nook, out _)) (from, up, abed) = (nook.At, nook.Up, nook.Pose == Pose.Sleeps);
            var middle = Realm.Houses[key].Pitch.Middle; double far = Math.Max(0.1, Map.Distance(door, middle)); var stand = new Point(door.X + (middle.X - door.X) / far * 0.35, door.Y + (middle.Y - door.Y) / far * 0.35);
            var way = outside ? Realm.Way(from, door).Append(stand).ToList() : new List<Point> { from, stand };
            _answers.Add(new() { By = g, Who = who, Key = key, Household = household, Door = door, From = from, Stand = stand, Up = up, Faces = Math.Atan2(door.Y - middle.Y, door.X - middle.X), Starts = _time + (abed ? 4 : 0.8), Way = way, At = from }); return;
        }
        _unheard.Add((g, household, _time + 2.5));
    }

    /// <summary>Those who were knocked for come to the door, wait there while they are spoken to, and go back to what they were at.</summary>
    void AnswerDoors(double delta)
    {
        foreach (var n in _unheard.ToList()) if (_time >= n.At) { _unheard.Remove(n); n.By.Deals.Unanswered(n.Household); }
        foreach (var a in _answers.ToList())
        {
            var d = a.By.Deals; if (!Realm.Souls[a.Who].Alive || _guests.Values.Any(o => o.Brawl.Fray.Side(a.Who) != null || o.Brawl.Chasers.ContainsKey(a.Who))) { Shuts(a); _answers.Remove(a); continue; }
            if (a.There)
            {
                // The hour may turn while they stand there.
                Keeps(a, _now); if (_hasReady) Keeps(a, _ready); bool near = !a.By.Gone && Map.Distance(a.By.At, a.Door) < 5; if (near && d.Reading) a.Idle = 0; else a.Idle += delta; if (near && a.Idle < WaitsAtDoor) continue;
                foreach (var (frame, hour, was) in a.Was) if (frame.Day * 24 + frame.Hour == hour) for (int i = 0; i < frame.Count; i++) if (frame.Walkers[i].Id == a.Who) frame.Walkers[i] = was;
                Shuts(a); a.There = false; a.Goes = true; a.Gone = 0; a.Way.Reverse(); continue;
            }
            if (_time < a.Starts) continue; double all = TownPlan.Length(a.Way); a.Gone += Unhurried * delta; var before = a.At; a.At = TownPlan.Along(a.Way, Math.Min(a.Gone, all)); if (Map.Distance(before, a.At) > 0.001) a.Facing = Math.Atan2(a.At.Y - before.Y, a.At.X - before.X);
            if (a.Gone < all) continue; if (a.Goes) { _answers.Remove(a); continue; }
            a.There = true; a.Opened = _houses.Open.Add(a.Key); _yardsAt = 0; bool shuns = Realm.Shuns(Realm.Families[a.Household], d.Me); d.Answering = shuns ? -1 : a.Who; if (shuns) a.Idle = WaitsAtDoor - 4; Keeps(a, _now); if (_hasReady) Keeps(a, _ready);
            Says(a.Who, a.At, shuns ? "You? Be off with you." : Dealings.BarredHours(_now.Hour) ? "Who is it, at this hour?" : ((a.Who + _now.Day) % 3) switch { 0 => "Yes? What is it?", 1 => "Good day to you. What can we do for you?", _ => "I heard you. What do you want?" }, 1);
        }
    }
    void Keeps(Caller a, Frame f)
    {
        int hour = f.Day * 24 + f.Hour; if (a.Was.Exists(w => w.In == f && w.Hour == hour)) return;
        for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Id == a.Who) { a.Was.Add((f, hour, f.Walkers[i])); StaysIn(f, a.Who, a.Stand, a.Faces, Pose.None); return; }
    }
    void Shuts(Caller a) { if (a.By.Deals.Answering == a.Who) a.By.Deals.Answering = -1; if (a.There && a.Opened && !_guests.Values.Any(o => Map.Distance(o.At, a.Door) < Dealings.InTheWay)) { _houses.Open.Remove(a.Key); _yardsAt = 0; } }
}
