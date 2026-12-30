using LivingWorld.Sim;

namespace LivingWorld.Net;

public sealed partial class Host
{
    /// <summary>Those who have stopped to stare at a thief and call out: at whom, until when, and whether they had been on their way and go home after.</summary>
    readonly Dictionary<int, (Guest At, double Until, bool Leaves)> _stares = new();
    /// <summary>What is still to be called out, one voice after another, and by whom.</summary>
    readonly List<(double When, int Soul, string Text, byte Loud)> _cries = new();
    /// <summary>Whoever runs for a guard: which guard, about whom, where it happened, and when they are there.</summary>
    sealed class Runner { public int Soul, Guard, Hour, Tries; public required Guest Thief; public Point Where, At; public double There; }
    readonly List<Runner> _runners = new();
    /// <summary>For how many seconds they stare, how long after one voice the next is heard, and how far somebody runs for a guard.</summary>
    const double StaresFor = 14, VoiceAfter = 0.7, RunsForGuard = 400, Warns = 3;

    static readonly string[] CriesThief = { "Thief! Stop, thief!", "I saw that! Put it back!", "Thief! Somebody stop them!", "Hey! That is not yours!" }, CriesHelp = { "Help! Thieves!", "I want no part of this!" },
        CriesChild = { "Mam! There's a thief!", "A thief! A thief!" }, CriesBold = { "Put that back, thief!", "You'll not walk off with that!" }, CriesKin = { "That's ours! Get your hands off it!", "Thief! That's our own!" }, CriesDip = { "That's the village's money!", "We all saw that!", "So that is where our taxes go!" };

    /// <summary>
    /// Nobody watches a theft and goes on with what they were at. Whoever saw it stops, turns and cries out; children and the timid run home;
    /// the bold, and whoever it belongs to, come for the thief; guards who saw it or hear the cry come, and where none is in earshot somebody
    /// runs to fetch one. Who does which comes of who they are and what the odds are, as in a fight.
    /// </summary>
    void Outcries()
    {
        if (Realm.Caughts is { Count: > 0 } all) { Realm.Caughts = null; foreach (var one in all.GroupBy(c => (c.Who, c.Dip))) if (_guests.Values.FirstOrDefault(g => g.Deals.Me == one.Key.Who) is { } g && one.Where(c => c.Kind is CrimeKind.Theft or CrimeKind.Robbery or CrimeKind.BreakingIn).SelectMany(c => c.Saw).Distinct().ToList() is { Count: > 0 } saw) Outcry(g, saw, one.Key.Dip); }
        for (int i = _cries.Count - 1; i >= 0; i--) if (_time >= _cries[i].When) { var c = _cries[i]; _cries.RemoveAt(i); if (Realm.Souls[c.Soul].Alive && Whereabouts(c.Soul) is { } at) Says(c.Soul, at, c.Text, c.Loud); }
        for (int i = _runners.Count - 1; i >= 0; i--)
        {
            var r = _runners[i]; if (!Realm.Souls[r.Soul].Alive) { _runners.RemoveAt(i); continue; }
            // A new hour lays everybody out afresh: whoever is still running goes on from where they were.
            if (r.Hour != _now.Hour) { Bolts(r.Soul, r.At, Whereabouts(r.Guard)); r.Hour = _now.Hour; }
            if (Whereabouts(r.Soul) is not { } at) { _runners.RemoveAt(i); continue; } r.At = at;
            if (!Realm.Souls[r.Guard].Alive || !_guests.ContainsValue(r.Thief) || r.Thief.Brawl.Rooted(_time) || Loose(r.Guard) || Whereabouts(r.Guard) is not { } to) { _runners.RemoveAt(i); Flies(r.Soul, at); continue; }
            if (Map.Distance(at, to) > 6)
            {
                // The guard has moved on: after them, but not for ever.
                if (_time < r.There) continue; if (++r.Tries > 3) { _runners.RemoveAt(i); Flies(r.Soul, at); continue; }
                Bolts(r.Soul, at, to); r.There = _time + TownPlan.Length(Realm.Way(at, to)) / Runs + 1; continue;
            }
            _runners.RemoveAt(i); Says(r.Soul, at, "Come quick! There's a thief!", 2); Realm.TellsGuard(r.Thief.Deals.Me, r.Soul, r.Guard); Sends(r.Thief, r.Guard, to, r.Where); Stays(r.Soul, at, 0); _stares[r.Soul] = (r.Thief, _time + 3, true);
        }
    }
    Point? Whereabouts(int id) { foreach (var g in _guests.Values) if (g.Brawl.Chasers.TryGetValue(id, out var c)) return c.At; else if (g.Brawl.Rivals.TryGetValue(id, out var r)) return r.Goes.At; return _frames.Where(id, _part, _now)?.At; }
    void Sends(Guest g, int guard, Point from, Point where) => g.Brawl.Chasers[guard] = new() { At = from, Looks = true, Goal = where, Until = _time + Duel.GuardLooks };

    void Outcry(Guest g, List<int> saw, bool dip)
    {
        var b = g.Brawl; var me = g.Deals.Me; if (b.Rooted(_time)) return; var where = g.At; int with = Beside(g), voice = 0; var theirs = Realm.Wrongs.Where(c => c.By == me && c.Day == Realm.Day && c.Family >= 0).Select(c => c.Family).ToHashSet();
        var fetching = _runners.ConvertAll(r => r.Soul);
        var here = new List<(int Id, Point At, double Facing, Look Look, Job Job, bool Moving, bool Out)>();
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (!saw.Contains(w.Id) || _part >= w.FallsAt || Loose(w.Id) || _stares.ContainsKey(w.Id) || fetching.Contains(w.Id) || Realm.Souls[w.Id] is not { Alive: true, Clan: < 0, Gang: < 0, Jail: < 0, Family: >= 0 }) continue;
            bool outside = w.At(_part, out var at, out double facing, out bool moving); if (!outside && w.Inside(_part, 0, out var nook, out _)) at = nook.At; here.Add((w.Id, at, facing, w.Look, w.Job, moving, outside));
        }
        void Cry(int id, string[] of, byte loud) { _cries.Add((_time + 0.2 + VoiceAfter * voice, id, of[(id + voice) % of.Length], loud)); voice++; }
        var called = new List<int>(); int grown = here.Count(w => Realm.Souls[w.Id].Years(Realm.Day) >= 16);
        foreach (var w in here.OrderBy(w => theirs.Contains(Realm.Souls[w.Id].Family) ? -1 : Map.Distance(w.At, where)))
        {
            var p = Realm.Souls[w.Id]; bool ours = theirs.Contains(p.Family);
            if (dip) { if (w.Look == Look.Guard || p.Years(Realm.Day) < 16) continue; Cry(w.Id, CriesDip, 1); Stares(w); continue; }
            if (w.Look == Look.Guard) { b.Chasers[w.Id] = new() { At = w.At, Facing = w.Facing, Knew = true }; Cry(w.Id, new[] { "Stop there! I saw that!" }, 2); called.Add(w.Id); continue; }
            if (p.Years(Realm.Day) < 16) { Cry(w.Id, CriesChild, 2); if (w.Out) Flies(w.Id, w.At); continue; }
            // Whoever comes for the thief calls out first, and gives them that long to be gone.
            called.Add(w.Id); double nerve = Realm.Spite(w.Id, ours ? new[] { w.Id } : Array.Empty<int>(), b.Rivals.Keys, grown - 1, me, b.Arm, with, w.At);
            if (nerve > Realm.Helps && b.Rivals.Count < PeopleToATroll) { b.Rivals[w.Id] = new() { Goes = { At = w.At, Facing = w.Facing }, Look = w.Look, Job = w.Job, Doing = AllyDoing.Resting, Clock = 1.4 - Warns, Since = _time + Warns }; _set[(me, w.Id)] = _time; Cry(w.Id, ours ? CriesKin : CriesBold, 2); }
            else if (nerve < Realm.Falters && !ours) { Cry(w.Id, CriesHelp, 2); if (w.Out) Flies(w.Id, w.At); }
            else { Cry(w.Id, ours ? CriesKin : CriesThief, 2); Stares(w); }
        }
        if (dip || called.Count == 0) return;
        // A guard who hears the cry comes to where it is. Only if no guard saw or hears it does somebody run for one.
        bool comes = here.Any(w => w.Look == Look.Guard); (int Id, Point At, double Far)? near = null;
        for (int j = 0; j < _now.Count; j++)
        {
            ref readonly var w = ref _now.Walkers[j]; if (w.Look != Look.Guard || w.Id < 0 || !Realm.Souls[w.Id].Alive || Loose(w.Id) || called.Contains(w.Id) || !w.At(_part, out var from, out _, out _)) continue;
            int by = called.MinBy(id => Whereabouts(id) is { } q ? Map.Distance(q, from) : 1e9); double far = Whereabouts(by) is { } at ? Map.Distance(at, from) : 1e9;
            if (far <= Duel.GuardHears) { Realm.TellsGuard(me, by, w.Id); Sends(g, w.Id, from, where); comes = true; } else if (far < (near?.Far ?? RunsForGuard)) near = (w.Id, from, far);
        }
        if (comes || near is not { } guard) return;
        foreach (var w in here.Where(w => w.Out && _stares.ContainsKey(w.Id)).OrderBy(w => Map.Distance(w.At, guard.At)).Take(1))
        {
            _stares.Remove(w.Id); Bolts(w.Id, w.At, guard.At); _runners.Add(new() { Soul = w.Id, Guard = guard.Id, Thief = g, Where = where, At = w.At, Hour = _now.Hour, There = _time + TownPlan.Length(Realm.Way(w.At, guard.At)) / Runs + 1 }); _cries.Add((_time + 0.3 + VoiceAfter * voice, w.Id, "I'm fetching the guard!", 2));
        }
        void Stares((int Id, Point At, double Facing, Look Look, Job Job, bool Moving, bool Out) w) { if (w.Out && w.Moving) Stays(w.Id, w.At, Math.Atan2(where.Y - w.At.Y, where.X - w.At.X)); _stares[w.Id] = (g, _time + StaresFor, w.Out && w.Moving); _turned[w.Id] = where; }
    }
}
