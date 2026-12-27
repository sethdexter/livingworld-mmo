using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What being on foot feels like: springing aside, being out of breath, a blow that is felt and heard, and always knowing something worth
// doing near by. Everything that counts is decided in the simulation (Fray, Mastery, Realm.Prospects); this part passes on what the player
// means to do and makes what comes of it plain to eye and ear.
public partial class RealmMain
{
    Sounds _sounds = null!;
    /// <summary>Seconds for which everything stands still because a blow has landed, and seconds for which it goes slowly because one has missed.</summary>
    float _stop, _slow, _shake; double _heldAt = -9, _held, _aimedAt = -9; float _strode; long _coinsHad = -1; bool _winded;
    readonly Dictionary<int, FoeDoing> _foeWas = new(); Puffs _puffs = null!;
    List<Prospect> _prospects = new(); string? _aim; Prospect? _toward, _doorTold; int _aimPart;

    void BeginFeel(string[] args)
    {
        AddChild(_sounds = new Sounds { Name = "Sounds" }); AddChild(_puffs = new Puffs { Name = "Puffs" }); _hud.AddFeel(Picks); _land.Landed = (at, size) => { float far = at.DistanceTo(_me.Feet); _sounds.Play(Noise.Crash, 1, far); Shake(0.35f * size / (1 + far / 12)); _puffs.Leaves(at); };
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--stall-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunTradeShots(_shots, "stall", 30)).CallDeferred(); } else if (args[i] == "--trade-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunTradeShots(_shots)).CallDeferred(); } else if (args[i] == "--land-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunLandShots(_shots)).CallDeferred(); } else if (args[i] == "--roof-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunRoofShots(_shots)).CallDeferred(); } else if (args[i] == "--wild-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunWildShots(_shots)).CallDeferred(); }
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--travel-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunTravelShots(_shots)).CallDeferred(); } else if (args[i] == "--hold-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunHoldShots(_shots)).CallDeferred(); } else if (args[i] == "--indoor-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunIndoorShots(_shots)).CallDeferred(); } else if (args[i] == "--life-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunLifeShots(_shots)).CallDeferred(); } else if (args[i] == "--walk-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunWalkShots(_shots)).CallDeferred(); } else if (args[i] == "--home-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunHomeShots(_shots)).CallDeferred(); } else if (args[i] == "--wayin-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunWayInShots(_shots)).CallDeferred(); } else if (args[i] == "--door-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunDoorShots(_shots)).CallDeferred(); } else if (args[i] == "--bed-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunBedShots(_shots)).CallDeferred(); } else if (args[i] == "--ask-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunAskShots(_shots)).CallDeferred(); } else if (args[i] == "--down-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunDownShots(_shots)).CallDeferred(); } else if (args[i] == "--feel-shots" && !_asked) { _asked = true; _shots = args[i + 1]; Callable.From(() => RunFeelShots(_shots)).CallDeferred(); }
    }

    // ---- time, and the camera ----

    /// <summary>How much of a frame passes for whoever is on foot: next to none while a blow lands, less while there is an opening.</summary>
    float Felt(float delta)
    {
        _land.Fall(delta);
        _shake = _shake < 0.002f ? 0 : _shake * Mathf.Exp(-9 * delta); _rig.Cam.HOffset = _shake * Mathf.Sin((float)_time * 71) * _rig.Dist / 24; _rig.Cam.VOffset = _shake * Mathf.Sin((float)_time * 89 + 1) * _rig.Dist / 24;
        _me.Tempo = _stop > 0 ? 0.05f : _slow > 0 ? 0.45f : 1; if (_stop > 0) _stop -= delta; else if (_slow > 0) _slow -= delta; return delta * _me.Tempo;
    }
    void Shake(float by) => _shake = Mathf.Min(0.6f, Mathf.Max(_shake, by));

    void Puff(Vector3 at, Color colour, int count, Vector3 toward, float size, float seconds, float wide = 0.1f) => _puffs.Burst(at, colour, count, toward, size, seconds, wide);

    // ---- fighting ----

    /// <summary>Springs aside the way the keys point, or else away from the nearest troll, or backwards.</summary>
    void Dodge()
    {
        if (!_afoot || _fray == null || _downFor >= 0 || _self is not { Riding: false }) return; var wish = Wish(); double toward = _me.Facing + Math.PI;
        if (wish != Vector3.Zero) toward = Math.Atan2(-wish.Z, wish.X); else if (_fray.Foes.Where(f => f.Doing != FoeDoing.Leaving).OrderBy(f => Map.Distance(f.At, MyPoint)).FirstOrDefault() is { } foe) toward = Math.Atan2(MyPoint.Y - foe.At.Y, MyPoint.X - foe.At.X);
        if (_fray.Spring(toward)) { StopFelling(); StopSeeking(); StopTilling(); _me.Goal = null; _sounds.Play(Noise.Spring, 0.8f); if (_page != "") ClosePage(); } else if (!_fray.Springing && _fray.Breath < Combat.SpringBreath) OutOfBreath();
    }
    void OutOfBreath() { _hud.Spent(); if (!_winded) { _winded = true; _sounds.Play(Noise.Winded, 0.9f); } }
    /// <summary>True while they are springing, with the way they go and how fast.</summary>
    bool Springs(ref Vector3 wish)
    {
        if (_card != null) { wish = Vector3.Zero; return false; }
        if (_fray is not { Springing: true } fray) return _raising > 0 ? ToSite(ref wish) : ToTree(ref wish); wish = new Vector3((float)Math.Cos(fray.SpringsToward), 0, -(float)Math.Sin(fray.SpringsToward)); _me.Swifter = (float)(Combat.SpringPace / Player.RunSpeed) - 1; _me.Slow = false; return true;
    }
    /// <summary>A blow asked for a moment too soon is not lost: it follows as soon as it can.</summary>
    void Holds(double toward) { if (_arm == Arm.None || _fray == null) return; _held = toward; _heldAt = _time; if (!_fray.Swinging && !_fray.Springing && _fray.Winded <= 0) OutOfBreath(); }
    void Swung() { _heldAt = -9; _sounds.Play(Noise.Swish, 0.7f, pitch: _arm == Arm.Maul ? 0.7f : _arm is Arm.Axe or Arm.Pick ? 0.85f : 1.1f); }

    /// <summary>Passes on what has happened in the fight, and lets it be seen and heard on the way.</summary>
    IEnumerable<FrayEvent> Told(IReadOnlyList<FrayEvent> news)
    {
        // The list is the fight's own and is written over the next time, so it is gone through now.
        foreach (var n in news.ToArray())
        {
            float far = (float)Map.Distance(n.At, MyPoint); var at = Main.V(n.At, 1.3f); var out_ = at - _me.Feet; out_.Y = 0; out_ = out_.Normalized();
            switch (n.What)
            {
                case FrayNews.FoeStruck or FrayNews.FoeFelled or FrayNews.FoeKilled:
                    bool mine = n.By < 0, heavy = n.What != FrayNews.FoeStruck || n.Harm > Combat.Of(_arm).Harm * 1.35; _sounds.Play(heavy ? Noise.HeavyHit : Noise.Hit, 1, far);
                    Puff(at, new Color(0.3f, 0.015f, 0.012f), heavy ? 34 : 16, out_ * 2.4f + Vector3.Up * 2.2f, 0.1f, 0.7f); if (mine) { _stop = heavy ? 0.12f : 0.06f; Shake(heavy ? 0.24f : 0.11f); if (n.What == FrayNews.FoeStruck && heavy) _hud.Word("Into the opening"); }
                    if (n.What == FrayNews.FoeKilled) _sounds.Play(IsBeast(n.Foe) ? Noise.Yelp : Noise.Down, 1, far); else if (Realm.IsWolf(n.Foe)) _sounds.Play(Noise.Yelp, 0.5f, far, 1.15f); break;
                case FrayNews.Slipped: _slow = 0.3f; _sounds.Play(Noise.Swish, 1, pitch: 0.55f); Shake(0.06f); _hud.Word("Past you. Strike now"); break;
                case FrayNews.Dodged: _sounds.Play(Noise.Swish, 0.8f, far, 0.6f); break;
                case FrayNews.Struck: _stop = 0.09f; Shake(0.4f); _sounds.Play(Noise.Hurt, 1); Puff(_me.Feet + new Vector3(0, 1.3f, 0), new Color(0.38f, 0.02f, 0.015f), 14, -out_ * 2 + Vector3.Up * 2, 0.08f, 0.6f); break;
                case FrayNews.Guarded: Shake(0.16f); _sounds.Play(Noise.Guard, 1); break;
                case FrayNews.StruckDown: _slow = 0.8f; Shake(0.5f); _sounds.Play(Noise.Hurt, 1, pitch: 0.75f); _sounds.Play(Noise.HeavyHit, 1); break;
                case FrayNews.AllyStruck: _sounds.Play(Noise.Hit, 0.8f, far); break;
                case FrayNews.Learnt: _sounds.Play(Noise.Better, 0.9f); _hud.Flash($"You are getting better with {Combat.Of(_arm).Name}: {Mastery.InWords(_self!.ArmSkill(_arm))} (level {n.Harm})."); break;
            }
            yield return n;
        }
    }

    // ---- every frame on foot ----

    void Feel(float delta)
    {
        if (_self is not { } me) return; var fray = _fray;
        if (fray != null)
        {
            if (_time - _heldAt < 0.35 && !fray.Swinging && !fray.Springing) Strike(_held);
            if (fray.Breath > 0.45) _winded = false;
            // A troll gives itself away as it lifts its club.
            foreach (var f in fray.Foes) { if (f.Doing == FoeDoing.Swinging && _foeWas.GetValueOrDefault(f.Id) != FoeDoing.Swinging) _sounds.Play(Realm.IsWolf(f.Id) ? Noise.Snarl : Realm.IsBoar(f.Id) ? Noise.Grunt : Noise.Growl, 0.9f, (float)Map.Distance(f.At, MyPoint)); _foeWas[f.Id] = f.Doing; }
            if (fray.Foes.Count == 0) _foeWas.Clear();
        }
        _strode += _walkedFrom.DistanceTo(_me.Feet) is < 3 and var went && _me.Seat <= 0 ? went : 0; _walkedFrom = _me.Feet; if (_strode > 1.05f) { _strode = 0; _sounds.Play(Noise.Step, 0.55f); }
        if (_coinsHad >= 0 && me.Coins != _coinsHad && _downFor < 0) _sounds.Play(Noise.Coin, me.Coins > _coinsHad ? 0.9f : 0.5f, pitch: me.Coins > _coinsHad ? 1 : 0.85f); _coinsHad = me.Coins;
        _hud.Body(me.Health / 100f, me.Limps, (float)(fray?.Breath ?? 1), _arm != Arm.None || fray is { Breath: < 0.99 }, (float)((fray?.Opening ?? 0) / Combat.OpeningSeconds));
        if (_time >= _aimedAt + 2.5) Prospecting(false);
        Bides();
    }
    Vector3 _walkedFrom;

    /// <summary>Keys that are only for whoever is on foot. True if it was one of them.</summary>
    bool FeelInput(InputEvent e)
    {
        if (_card != null) return e is InputEventKey or InputEventMouseButton;
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return false; if (key.Keycode == Key.F9) { _sounds.On = !_sounds.On; _hud.Flash(_sounds.On ? "Sound is on." : "Sound is off."); return true; }
        if (!_afoot) return false;
        switch (key.Keycode)
        {
            case Key.Space: Dodge(); return true;
            case Key.P: Do("pause"); return true;
            case Key.O: NextProspect(); return true;
            case Key.U: Cleaves(); return true;
            case Key.I: ShowAims(!_hud.AimsOpen); return true;
            case Key.Escape when _hud.AimsOpen: ShowAims(false); return true;
            case Key.F when _felling > 0: Presses(); return true;
        }
        return false;
    }

    // ---- what is worth doing near by ----

    void Prospecting(bool wait)
    {
        if (_self is not { } me || _frame.Places.Length == 0) return; _aimedAt = _time; var jobs = new List<(string, string, string, bool)>();
        if (!Ask(() =>
        {
            _prospects = _realm.Prospects(me, MyPoint, _frame.Hour); _longer = _realm.Ambitions(me, MyPoint);
            foreach (var t in _realm.Tasks.Where(t => t.Who == me && t.State == JobState.Open)) { int left = t.Due - _realm.Day; jobs.Add(($"job:{_realm.Tasks.ToList().IndexOf(t)}", t.Job.Text.TrimEnd('.'), $"{t.Job.Pay:N0} coins, {(left <= 0 ? "due today" : left == 1 ? "1 day left" : $"{left} days left")}. {(Ready2(t) ? "Go and " + Doing(t.Job) : $"You need {t.Job.Count - t.Did} {Realm.Named(t.Job.What)}")}.", _aim == null && _heading == t)); }
        }, wait)) return;
        // A door somebody was told of is kept to though it is not on the list, until they are at it.
        if (_doorTold != null && (_aim != _doorTold.Id || Map.Distance(_doorTold.At, MyPoint) < 4)) _doorTold = null;
        if (_aim != null) { _toward = _prospects.FirstOrDefault(p => p.Id == _aim) ?? _toward; if (_toward != null && _prospects.All(p => p.Id != _aim) && _doorTold == null) { _aim = null; _toward = null; } }
        Reached(me); _hud.SetProspects(jobs, _prospects, _aim, Realm.Foremost(_longer, me));
    }
    void Picks(string id)
    {
        if (id.StartsWith("heart:")) { SetsHeart(id[6..]); return; }
        if (id == "longer") { ShowAims(!_hud.AimsOpen); return; }
        if (id.StartsWith("job:")) { _aim = null; _toward = null; Ask(() => { int n = int.Parse(id[4..]); if (n >= 0 && n < _realm.Tasks.Count) _heading = _realm.Tasks[n]; }, wait: true); }
        else if (_aim == id) { _aim = null; _toward = null; } else { _aim = id; _toward = _prospects.FirstOrDefault(p => p.Id == id); }
        Prospecting(false);
    }
    void NextProspect() { if (_prospects.Count == 0) Prospecting(true); if (_prospects.Count == 0) return; int i = _prospects.FindIndex(p => p.Id == _aim) + 1; if (i >= _prospects.Count) { _aim = null; _toward = null; Prospecting(false); } else Picks(_prospects[i].Id); }

    /// <summary>Points the way to what they picked from the list, until they are there.</summary>
    bool PointToProspect()
    {
        if (_toward is not { } p) return false; var to = Main.V(p.At) - _me.Feet; to.Y = 0; float yaw = _rig.Yaw, far = to.Length();
        if (far < 4.5f) { _hud.SetWay($"Here  ·  {p.What}"); return true; }
        float right = to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), ahead = -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw); _hud.SetWay($"{(far < 1000 ? $"{far:0} m" : $"{far / 1000:0.0} km")}  ·  {p.What}", Mathf.Atan2(right, ahead)); return true;
    }

    /// <summary>On the page about themselves: what they have learnt by doing it.</summary>
    void LearntRow(List<TownRow> rows) { var all = _self!.Learnt(); if (all.Count > 0) rows.Insert(0, new TownRow("What you have learnt: " + string.Join(", ", all.Select(l => $"{l.What} {Mastery.Level(l.Skill)} of {Mastery.Levels} ({Mastery.InWords(l.Skill)})")) + ".")); }
}
