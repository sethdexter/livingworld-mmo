using LivingWorld.Sim;
namespace LivingWorld.Net;

// A home is not walked into. Whoever opens its door or steps inside without being known there alarms whoever is in, and is thought the worse of.
public sealed partial class Host
{
    readonly Dictionary<(Settler, int), (double Again, int Day)> _intruded = new();
    /// <summary>For how long they face the intruder, how long before they cry out again, and what it costs in their regard.</summary>
    const double Glares = 8, CriesAgain = 45, Affront = -0.1;
    static readonly string[] CriesIntruder = { "Who are you? Get out!", "What are you doing in our house?", "Out! You were not asked in!", "Do you never knock?" }, CriesIntruderChild = { "Mam! Somebody's come in!", "Who's that?" };

    void WalkedIn()
    {
        foreach (var g in _guests.Values)
        {
            // The plot is bigger than the house: behind and beside it is out of doors.
            int i = Realm.Houses.FindIndex(h => h is { Household: >= 0, Stage: House.Finished } && h.Pitch.Covers(g.At));
            if (i >= 0 && _houses.Inside(i, g.At, _now)) Intrudes(g, Realm.Houses[i].Household, true);
        }
    }

    /// <summary><paramref name="inside"/>: they have stepped in, which wakes whoever sleeps unless they creep; a door only opened does not.</summary>
    void Intrudes(Guest g, int household, bool inside)
    {
        var me = g.Deals.Me; var key = (me, household); var last = _intruded.GetValueOrDefault(key, (0, -1)); if (_time < last.Again) return;
        if (Realm.Houses.Find(h => h.Household == household) is not { } home || Realm.KinOf(me)?.Id == household || me.Bed == household || me.DealingsWith(household) > 0 || g.Deals.LetIn(household)) return;
        var mine = Realm.PersonOf(me); var there = new List<(int Id, Point At, bool Asleep)>();
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (w.Id < 0 || _part >= w.FallsAt || Loose(w.Id) || Realm.Souls[w.Id] is not { Alive: true, Clan: < 0 }) continue;
            bool outside = w.At(_part, out var at, out _, out _), asleep = false; if (!outside && w.Inside(_part, 0, out var nook, out _)) (at, asleep) = (nook.At, nook.Pose == Pose.Sleeps);
            if (!home.Pitch.Covers(at)) continue; if (mine != null && Realm.FeelingAbout(Realm.Souls[w.Id], mine.Id) > 0.1) return;      // somebody here thinks well of them: a welcome guest
            if (asleep && (!inside || g.Deals.Stirs == Stir.Soft) || !_frames.Notices(in w, _part, g.At, _now.Hour, g.Deals.Stirs, me.TorchLit, g.Deals.Low)) continue; there.Add((w.Id, at, asleep));
        }
        if (there.Count == 0) return; _intruded[key] = (_time + CriesAgain, Realm.Day); int voice = 0;
        foreach (var t in there)
        {
            var p = Realm.Souls[t.Id]; bool child = p.Years(Realm.Day) < 16; _stares[t.Id] = (g, _time + Glares, false); _turned[t.Id] = g.At;
            if (mine != null && !child && last.Day != Realm.Day) Realm.Moves(p, mine.Id, Affront);
            if (voice < 2) { var of = child ? CriesIntruderChild : CriesIntruder; _cries.Add((_time + 0.2 + VoiceAfter * voice, t.Id, of[(t.Id + Realm.Day) % of.Length], 1)); voice++; }
        }
    }
}
