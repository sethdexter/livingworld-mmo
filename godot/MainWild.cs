using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Wolves and boar as they are met with on foot. Where they are, how many, how hungry, and whether they come for somebody is the land's own
// business (RealmWolves.cs), and how they fight is Fray's. This part walks them from where they were to where they are, and draws them.
public partial class RealmMain
{
    /// <summary>One of them near the player: where it stands just now, and where it has a mind to be.</summary>
    sealed class Roamer
    {
        public int Id, Pack; public Point At, Home; public double Facing, Walked, Drawn, Pace, Bolts; public float Size; public bool Gone;
        public bool Wolf => Realm.IsWolf(Id);
    }
    readonly Dictionary<int, Roamer> _roam = new();
    /// <summary>Packs that have made up their minds to come for the player, and until when those that have not will not think of it again.</summary>
    readonly HashSet<int> _hunting = new(); readonly Dictionary<int, double> _shy = new();
    readonly List<(bool Wolf, Point At, double Facing, float Size, double Since, int Until)> _carcasses = new();
    readonly HashSet<int> _slain = new();
    MultiMesh[]? _wildMesh; Moves _wildMoves = null!; int _roamHour = -1, _howled = -1; Point _roamAt; double _mindAt; int _tracked = -1;
    /// <summary>How far off they are kept up with, how near a pack takes notice of somebody, and how near they let anybody come whom they do not want.</summary>
    const double KeepsUp = 420, Scents = 75, Shies = 24;

    static bool IsBeast(int id) => Realm.IsWolf(id) || Realm.IsBoar(id);
    static bool IsBeast(Foe f) => f.Breed != Breed.Troll;
    /// <summary>What those in a fight amount to, in trolls, for whoever is thinking of joining it.</summary>
    static int Weigh(Fray fray) => (int)Math.Ceiling(fray.Foes.Where(f => f.Doing != FoeDoing.Leaving).Sum(f => f.Breed == Breed.Wolf ? 0.35 : f.Breed == Breed.Boar ? 0.5 : 1));

    /// <summary>Call every frame while on foot, before the fight.</summary>
    void Wilding(float delta)
    {
        if (_self is not { } me || _fray == null) return; int hour = _frame.Day * 24 + _frame.Hour; var at = MyPoint;
        if (hour != _roamHour || Map.Distance(at, _roamAt) > 80) Look();
        bool there = me.Health > 0 && _downFor < 0 && _houses.Inside < 0 && _me.Feet.Y < OutOfReach;
        if (_time >= _mindAt) { _mindAt = _time + 0.7; Minds(me, at, there); }
        int close = _fray.Foes.Count(f => f.Doing != FoeDoing.Leaving);
        foreach (var r in _roam.Values.ToArray())
        {
            if (_fray.Find(r.Id) is { } foe) { r.At = foe.At; r.Facing = foe.Facing; r.Pace = delta > 0 ? (foe.Walked - r.Drawn) / delta : 0; r.Walked += foe.Walked - r.Drawn; r.Drawn = foe.Walked; r.Home = r.Wolf ? r.Home : foe.At; continue; }
            r.Drawn = 0; double far = Map.Distance(r.At, at), away = Math.Atan2(r.At.Y - at.Y, r.At.X - at.X); var to = r.Home; double pace = 1.6; if (r.Gone && far > 130) { _roam.Remove(r.Id); continue; }
            if (r.Wolf && there && _hunting.Contains(r.Pack))
            {
                // They come on together and spread out, and those there is no room for go round and wait.
                if (far < Breed.Wolf.Notice * 0.75 && _fray.Join(r.Id, r.At, r.Facing, Breed.Wolf)) { close++; if (_page != "") ClosePage(); continue; }
                double a = r.Id * 2.4 + _time * 0.45 * (r.Id % 2 == 0 ? 1 : -1), off = far > 26 ? 0 : 9; to = new Point(at.X + off * Math.Cos(a), at.Y + off * Math.Sin(a)); pace = 6.5;
            }
            else if (!r.Wolf && there && far < Breed.Boar.Notice && (r.Bolts > 0 ? far < 2.6 : HoldsGround(r)) && _fray.Join(r.Id, r.At, away + Math.PI, Breed.Boar)) { if (_page != "") ClosePage(); continue; }
            else if (r.Wolf ? far < Shies : r.Bolts > 0 || far < 10.5 && !HoldsGround(r)) { if (!r.Wolf && r.Bolts <= 0) { r.Bolts = 5; _sounds.Play(Noise.Grunt, 0.8f, (float)far, 1.2f); } to = new Point(r.At.X + 20 * Math.Cos(away), r.At.Y + 20 * Math.Sin(away)); pace = r.Wolf ? 5 : 6.4; }
            else if (Map.Distance(r.At, r.Home) > 25) pace = r.Wolf ? 4.5 : 3;
            if (r.Bolts > 0 && (r.Bolts -= delta) <= 0) { r.Home = r.At; r.Bolts = 0; }
            Goes(r, to, pace * delta, delta);
        }
        EyesToTheDark(); _hunting.RemoveWhere(p => !_roam.Values.Any(r => r.Pack == p && r.Wolf)); _carcasses.RemoveAll(c => c.Until <= hour); DrawWild();

        void Look()
        {
            List<Creature>? all = null; double howls = 0; int h = _frame.Hour; if (!Ask(() => { all = _realm.Creatures(at, KeepsUp, h); howls = _realm.NearestPack(at, h); }, wait: false)) return;
            bool first = _roamHour < 0; _roamHour = hour; _roamAt = at; var here = new HashSet<int>();
            foreach (var c in all!)
            {
                if (_slain.Contains(c.Id) && Realm.IsWolf(c.Id)) continue; here.Add(c.Id);
                if (_roam.TryGetValue(c.Id, out var r)) { if (r.Wolf) r.Home = c.At; r.Gone = false; r.Size = (float)c.Size; }
                else _roam[c.Id] = new Roamer { Id = c.Id, Pack = c.Pack, At = c.At, Home = c.At, Size = (float)c.Size, Facing = c.Id * 2.4 % (2 * Math.PI) };
            }
            // One that the land now has elsewhere walks off, and is let go once it is out of sight.
            foreach (var r in _roam.Values) if (!here.Contains(r.Id) && !r.Gone) { r.Gone = true; double a = Math.Atan2(r.At.Y - at.Y, r.At.X - at.X); r.Home = new Point(r.At.X + 200 * Math.Cos(a), r.At.Y + 200 * Math.Sin(a)); }
            if (h is < 5 or >= 20 && howls < 2200 && hour >= _howled + 2 && !first) { _howled = hour; _sounds.Play(Noise.Howl, Mathf.Lerp(0.7f, 0.12f, (float)(howls / 2200))); }
        }
    }
    bool HoldsGround(Roamer r) => _realm.BoarStands(r.Id);

    void Goes(Roamer r, Point to, double step, double delta)
    {
        double dx = to.X - r.At.X, dy = to.Y - r.At.Y, d = Math.Sqrt(dx * dx + dy * dy); r.Pace = 0; if (d < 0.7 || step <= 0) return; step = Math.Min(step, d); double way = Math.Atan2(dy, dx);
        foreach (double turn in new[] { 0, 0.7, -0.7, 1.4, -1.4 })
        {
            var next = new Point(r.At.X + step * Math.Cos(way + turn), r.At.Y + step * Math.Sin(way + turn)); if (_realm.Land.Wet(next) && !_realm.Land.Wet(r.At) && Deep(next) || !Free(r.At, new Point(next.X + 0.6 * Math.Cos(way + turn), next.Y + 0.6 * Math.Sin(way + turn)))) continue;
            double t = Mathf.AngleDifference((float)r.Facing, (float)(way + turn)); r.Facing += t * Math.Min(1, delta * 7); r.At = next; r.Walked += step; r.Pace = step / delta; return;
        }
    }

    /// <summary>Whether each pack near by has a mind to come for the player, now and then thought over again.</summary>
    void Minds(Settler me, Point at, bool there)
    {
        int folk = Backers(), h = _frame.Hour;
        foreach (var pack in _roam.Values.Where(r => r.Wolf && !r.Gone).GroupBy(r => r.Pack))
        {
            var near = pack.OrderBy(r => Map.Distance(r.At, at)).First(); if (Map.Distance(near.At, at) > Scents || !there) { _hunting.Remove(pack.Key); continue; } if (_hunting.Contains(pack.Key) || _shy.GetValueOrDefault(pack.Key) > _time) continue;
            int mates = pack.Count(r => Map.Distance(r.At, near.At) < 30) - 1; bool comes = false; if (!Ask(() => comes = _realm.WolfComes(near.Id, 1, mates, me, _arm, folk, at, h), wait: false)) continue;
            if (!comes) { _shy[pack.Key] = _time + 3; continue; } _hunting.Add(pack.Key); _sounds.Play(Noise.Howl, 0.9f, 0, 1.1f); _hud.Flash($"Wolves. {(mates == 0 ? "One, and it has" : $"{mates + 1} of them, and they have")} your scent.");
        }
    }
    /// <summary>People close enough for a wolf to think of them as with the player.</summary>
    int Backers() { int n = 0; foreach (var v in _crowd.SeenAt) if (v.DistanceTo(_me.Feet) < Stands) n++; return n; }

    /// <summary>In a fight each thinks again as it is hurt and as the others fall. When one of a pack has had enough, so have the rest before long. Only with the land held still.</summary>
    void NerveOfBeasts(Settler me, int folk)
    {
        foreach (var f in _fray!.Foes)
        {
            if (f.Breed != Breed.Wolf || f.Doing is FoeDoing.Leaving or FoeDoing.Swinging || !_roam.TryGetValue(f.Id, out var r)) continue; int mates = _roam.Values.Count(o => o.Wolf && o.Pack == r.Pack && o.Id != r.Id && Map.Distance(o.At, r.At) < 30);
            if (!_realm.WolfGoes(f.Id, f.Health / (double)f.Breed.Health, mates, me, _arm, folk, MyPoint, _frame.Hour)) continue; f.Doing = FoeDoing.Leaving; f.Clock = 0; f.Wary = 20; if (f.Hurt && mates > 0) continue;
            if (_hunting.Remove(r.Pack)) { _shy[r.Pack] = _time + 40; _hud.Flash("The wolves have had enough."); }
        }
    }

    void Killed(Settler me, FrayEvent n)
    {
        bool wolf = Realm.IsWolf(n.Foe); float size = _roam.TryGetValue(n.Foe, out var r) ? r.Size : 1; _roam.Remove(n.Foe); _slain.Add(n.Foe); if (_tracked == n.Foe) _tracked = -1; _carcasses.Add((wolf, n.At, n.Facing, size, _time, _frame.Day * 24 + _frame.Hour + 10));
        if (n.By >= 0) { Ask(() => _realm.KilledBy(n.By, n.Foe), wait: true); _hud.Flash($"{_realm.Souls[n.By].Name} kills the {(wolf ? "wolf" : "boar")}."); return; }
        Realm.Spoils? got = null; Ask(() => got = _realm.Kill(me, n.Foe), wait: true); if (got is not { } g) return; string level = g.Level > 0 ? $" You are getting better at hunting (level {g.Level})." : "";
        _hud.Flash(wolf ? $"The wolf is dead.{(g.Hide > 0 ? " You take its skin." : "")}{(g.Place >= 0 ? $" {_realm.Places[g.Place].Name} would pay for that: ask at the well." : "")}{level}" : $"The boar is dead. {(g.Meat + g.Hide > 0 ? $"You take {g.Meat} meat and {g.Hide} hide." : "You cannot carry any of it.")}{level}");
    }

    /// <summary>Beasts leave whoever lies still. Somebody finds the player in time.</summary>
    void ComeRoundFrom(int by)
    {
        string where = ""; int meat = 0; Point to = default; Ask(() => { var (s, n) = _realm.Mauled(_self!, by, MyPoint); where = s.Name; to = s.Centre; meat = n; }, wait: true);
        _downFor = -1; EndFray(); _hunting.Clear(); _roam.Clear(); _roamHour = -1; _me.Rest(); _me.Teleport(Main.V(Clear(to) ?? to)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Shown + new Vector3(0, 1.1f, 0), _rig.GoalDist, _rig.Yaw, false);
        _hud.Flash($"You come round by the well in {where}, where they carried you. {(meat > 0 ? "The wolves had the meat out of your pack. " : "")}Only time mends a wound.");
    }

    // ---- hunting ----

    /// <summary>Looks for tracks. True if there are any fresh ones, and then an arrow follows them; where there are none it is a matter of patience and snares, as before.</summary>
    bool Track()
    {
        if (_self is not { } me || LivingWorld.Sim.Land.At(MyPoint) < 0) return false; Creature? got = null; int h = _frame.Hour; Ask(() => got = _realm.Tracks(MyPoint, h), wait: true); if (got is not { } c) return false; _tracked = c.Id; var at = Trail(c.At);
        double way = Math.Atan2(at.Y - MyPoint.Y, at.X - MyPoint.X); string[] winds = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        _hud.Flash($"Boar tracks, and fresh. They lead {winds[((int)Math.Round(way / (Math.PI / 4)) + 8) % 8]}. {(_arm == Arm.None ? "Take something in your hand first." : "It will come straight at you: step aside, then strike.")}"); _trailAt = c.At; return true;
    }
    Point _trailAt; Point Trail(Point known) => _roam.TryGetValue(_tracked, out var r) ? r.At : known;
    bool PointToTrail()
    {
        if (_tracked < 0) return false; var at = Trail(_trailAt); if (Map.Distance(at, MyPoint) is < 14 or > 900) { _tracked = -1; return false; }
        var to = Main.V(at) - _me.Feet; float yaw = _rig.Yaw; _hud.SetWay("Boar tracks", Mathf.Atan2(to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw))); return true;
    }

    // ---- drawing them ----

    /// <summary>In a fight the view draws back and leans toward those who are in it, so that nobody comes from out of sight. Afterwards it is as it was.</summary>
    Vector3 Regards()
    {
        var sum = Vector3.Zero; int n = 0; var at = MyPoint; void Add(Point p) { if (Map.Distance(p, at) < 22) { sum += Main.V(p) - Main.V(at); n++; } }
        if (_fray != null) foreach (var f in _fray.Foes) if (f.Doing != FoeDoing.Leaving && !_roam.ContainsKey(f.Id)) Add(f.At); foreach (var r in _roam.Values) if (r.Wolf ? _hunting.Contains(r.Pack) : _fray?.Find(r.Id) != null) Add(r.At);
        if (n > 0 && _calm < 0 && _rig.GoalDist < Back) { _calm = _rig.GoalDist; _rig.GoalDist = Back; } else if (n == 0 && _calm >= 0) { if (Math.Abs(_rig.GoalDist - Back) < 0.1f) _rig.GoalDist = _calm; _calm = -1; }
        return n == 0 ? Vector3.Zero : (sum / n * 0.35f).LimitLength(2.6f);
    }
    float _calm = -1; const float Back = 22;
    /// <summary>Eyes grow used to the dark: at night whoever is on foot makes out what is close about them, and no more.</summary>
    OmniLight3D? _eyes;
    void EyesToTheDark()
    {
        if (_eyes == null) _me.AddChild(_eyes = new OmniLight3D { TopLevel = true, OmniRange = 26, OmniAttenuation = 0.7f, LightColor = new Color(0.55f, 0.66f, 0.9f), ShadowEnabled = false, LightSpecular = 0 });
        float h = _frame.Hour + (float)Part, dark = Mathf.Clamp(h > 12 ? (h - 18.5f) / 2 : (6.5f - h) / 2, 0, 1); _eyes.Visible = dark > 0; _land.Eyes(_me.Shown, dark * 0.6f); _eyes.LightEnergy = 1.6f * dark; _eyes.GlobalPosition = _me.Shown + new Vector3(0, 9, 0);
    }

    void DrawWild()
    {
        if (_wildMesh == null)
        {
            var everywhere = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000)); _wildMesh = new MultiMesh[2];
            for (int i = 0; i < 2; i++)
            {
                var figure = Figures.Load(Figures.Jointed, i == 0 ? "wolf" : "boar", 1f); _wildMoves = figure.Moves;
                _wildMesh[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = figure.Mesh, CustomAabb = everywhere };
                _me.AddChild(new MultiMeshInstance3D { TopLevel = true, Multimesh = _wildMesh[i], MaterialOverride = figure.Material, CustomAabb = everywhere });
            }
        }
        for (int i = 0; i < 2; i++)
        {
            var b = new List<float>(); bool wolf = i == 0;
            foreach (var r in _roam.Values) if (r.Wolf == wolf) { var (clip, phase) = Movement(r); Put(r.At, r.Facing, r.Size, clip, phase, 0.84f + 0.16f * Pal.Unit(Pal.Hash((uint)r.Id))); }
            foreach (var c in _carcasses) if (c.Wolf == wolf) Put(c.At, c.Facing, c.Size, Clip.Fall, Mathf.Min(0.999f, (float)((_time - c.Since) / _wildMoves.Length(Clip.Fall))), 0.8f);
            int n = b.Count / 20; if (_wildMesh[i].InstanceCount != n) _wildMesh[i].InstanceCount = n; if (n > 0) _wildMesh[i].Buffer = b.ToArray();
            void Put(Point at, double facing, float size, Clip clip, float phase, float shade)
            {
                var m = new Basis(Vector3.Up, (float)facing).Scaled(Vector3.One * size); var v = Main.V(at, 0.02f);
                b.AddRange(new[] { m.X.X, m.Y.X, m.Z.X, v.X, m.X.Y, m.Y.Y, m.Z.Y, v.Y, m.X.Z, m.Y.Z, m.Z.Z, v.Z, shade, shade, shade, 1, (int)clip, phase, 0, 0 });
            }
        }
    }
    (Clip, float) Movement(Roamer r)
    {
        if (_fray?.Find(r.Id) is { } f)
            switch (f.Doing)
            {
                case FoeDoing.Swinging: return f.Clock < f.Breed.Gathers ? (Clip.Idle, 0.3f) : (Clip.Attack, (float)Math.Min(0.999, (f.Clock - f.Breed.Gathers) / (f.Breed.Swing - f.Breed.Gathers)));
                case FoeDoing.Down: return (Clip.Fall, Mathf.Min(0.999f, (float)(f.Clock / _wildMoves.Length(Clip.Fall)))); case FoeDoing.Reeling: return (Clip.Attack, (float)(0.9 - 0.9 * Math.Min(1, f.Clock / Math.Max(0.1, f.Lasts))));
            }
        if (r.Pace > 0.3) { var clip = r.Pace > 2.8 ? Clip.Run : Clip.Walk; return (clip, (float)(r.Walked / (clip == Clip.Run ? 1.9 : 0.95) % 1)); }
        bool lies = r.Wolf && _frame.Hour is >= 9 and < 16 && !_hunting.Contains(r.Pack), roots = !r.Wolf && r.Id % 3 != 0; var still = lies ? Figures.Rest : roots ? Figures.Graze : Clip.Idle;
        return (still, (float)((_time / _wildMoves.Length(still) + r.Id * 0.618) % 1));
    }

    // ---- without a person, checked and pictured: --fixed-fps 20 -- --wild-shots <dir> [--seed n] ----

    async void RunWildShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = true;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"wild {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        // Fights as somebody does who watches them: aside as they come, and a blow when one is near and has just missed.
        async Task<(int Blows, int Slips, int Frames)> Fight(Func<bool> goes, string shot, int most)
        {
            var fray = _fray!; int blows = 0, slips = 0, n = 0; double was = 0; bool leap = false, open = false, round = false;
            for (; n < most && _downFor < 0 && goes(); n++)
            {
                var foes = fray.Foes.Where(f => f.Doing != FoeDoing.Leaving).OrderBy(f => Map.Distance(f.At, MyPoint)).ToList(); _me.Goal = null;
                var comes = foes.FirstOrDefault(f => f.Doing == FoeDoing.Swinging && !f.Swung && f.Clock > f.Breed.Gathers && Map.Distance(f.At, MyPoint) < f.Breed.Reach + 1.1);
                if (comes != null && !leap) { leap = true; await Snap(shot + "-comes"); }
                if (comes != null && !fray.Springing && fray.Spring(Math.Atan2(MyPoint.Y - comes.At.Y, MyPoint.X - comes.At.X) + 1.4)) { } if (fray.Opening > was) { slips++; if (!open) { open = true; await Snap(shot + "-past-you"); } }
                if (foes.Count > 0 && Map.Distance(foes[0].At, MyPoint) is var gap && (gap < 2.4 || gap < 3.2 && foes[0].Doing == FoeDoing.Swinging && foes[0].Breed == Breed.Wolf) && !fray.Springing && !fray.Swinging) { Strike(Math.Atan2(foes[0].At.Y - MyPoint.Y, foes[0].At.X - MyPoint.X)); if (fray.Swinging) blows++; }
                else if (foes.Count > 0 && (fray.Opening > 0.3 || foes[0] is { Doing: FoeDoing.Resting, Off: true }) && !fray.Springing && !fray.Swinging) _me.Goal = Main.V(foes[0].At);
                was = fray.Opening; if (n % 80 == 0 && fray.Foes.Count > 0) GD.Print($"wild --   {n}: {string.Join(", ", fray.Foes.Select(f => $"{f.Doing} {Map.Distance(f.At, MyPoint):0.0} m, {f.Health}, stuck {f.Stuck:0.0}, clear {Free(f.At, MyPoint)}"))}; player {_self!.Health}, breath {fray.Breath:0.00}"); if (n == 60 && !round) { round = true; await Snap(shot); } await Frames(1);
            }
            return (blows, slips, n);
        }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            await Frames(5); BeginLife(); _growTo = 3 * World.DaysPerYear; while (_growTo >= 0) await Frames(1); await Frames(30); var me = _self!; GD.Print($"wild --   {_realm.Packs.Count} packs of {string.Join(" ", _realm.Packs.Select(p => p.Wolves.Count))}, {_realm.WolfKills} beasts taken"); Check(_realm.Packs.Count > 3, "there are packs in the land");
            foreach (var e in _realm.Events.Where(e => e.Kind == "wolves").TakeLast(3)) GD.Print($"wild --   {e.Text}"); foreach (var p in _prospects) GD.Print($"wild --   {p.Kind}: {p.What}: {p.Why}"); TakeUp(Arm.Axe); _rig.Jump(_me.Shown, 17, _rig.Yaw, false);

            // A boar: its tracks, and then the thing itself.
            Seek(Wild.Game); Check(_tracked >= 0 && _seeking <= 0, $"there are tracks to follow from the village, {Map.Distance(Trail(_trailAt), MyPoint):0} m off"); await Frames(3); await Snap("01-tracks");
            Creature boar = default; Ask(() => boar = _realm.Creatures(MyPoint, 900, _frame.Hour).Where(c => Realm.IsBoar(c.Id) && _realm.BoarStands(c.Id)).OrderBy(c => Map.Distance(c.At, MyPoint)).First(), wait: true);
            _me.Teleport(Main.V(new Point(boar.At.X + 12, boar.At.Y + 3))); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); await Frames(25); Check(_roam.ContainsKey(boar.Id), "it is there"); _rig.Jump(_me.Shown, 14, _rig.Yaw, false); await Snap("02-boar"); int meat = me.Has(Ware.Meat);
            _me.Goal = Main.V(boar.At); for (int i = 0; i < 200 && _fray!.Foes.Count == 0; i++) { _me.Goal = Main.V(_roam.TryGetValue(boar.Id, out var r) ? r.At : boar.At); await Frames(1); } Check(_fray!.Foes.Exists(f => f.Breed == Breed.Boar), "it turns on whoever comes near");
            var (blows, slips, took) = await Fight(() => _fray.Foes.Count > 0, "03-boar", 1600); Check(_downFor < 0 && me.Has(Ware.Meat) > meat, $"dead after {blows} blows in {took / 20.0:0} s with {slips} charges slipped, {me.Health} of 100 left and {me.Has(Ware.Meat) - meat} meat in the pack"); await Frames(30); await Snap("04-boar-down");

            // A small pack at dusk, in its own woods.
            while (_downFor >= 0) await Frames(1); me.Restore(100); int night = (19 - _frame.Hour + 24) % 24; StartSkip(night); while (_skip != null) await Frames(1); await Frames(5); var pack = _realm.Packs.Where(p => p.Wolves.Count is 3 or 4).OrderByDescending(p => p.Wolves.Count).FirstOrDefault() ?? _realm.Packs[0]; Creature wolf = default; double fed = pack.Fed;
            Ask(() => { pack.Fed = 0.2; wolf = _realm.Creatures(pack.At, 5, _frame.Hour).First(c => c.Pack == pack.Id); }, wait: true); _me.Teleport(Main.V(Clear(new Point(wolf.At.X + 38, wolf.At.Y)) ?? new Point(wolf.At.X + 38, wolf.At.Y))); _roamHour = -1; EndFray();
            int before = pack.Wolves.Count; await Frames(4); _rig.Jump(_me.Shown, 20, _rig.Yaw, false); Check(_roam.Values.Count(r => r.Wolf) >= before, $"a pack of {before}, {fed:0.00} fed and starved to 0.2 for the picture"); int wait = 0; for (; wait < 200 && _hunting.Count == 0; wait++) await Frames(1); Check(_hunting.Count > 0, "hungry, they come"); await Frames(45); await Snap("05-wolves");
            var fought = await Fight(() => _hunting.Count > 0 || _fray.Foes.Count > 0, "06-wolves", 2400); int left = pack.Wolves.Count; Check(left < before || _downFor >= 0, $"{before - left} wolves down after {fought.Blows} blows in {fought.Frames / 20.0:0} s, {fought.Slips} slipped, {me.Health} of 100 left{(_downFor >= 0 ? ", and the player is down" : left > 0 ? ", the rest have gone" : "")}"); await Snap("07-after-the-wolves");
            if (_downFor >= 0) { for (int i = 0; i < 200 && _downFor >= 0; i++) await Frames(1); await Frames(5); Check(_downFor < 0 && me.Health > 0, "they are carried to a village and come round"); }

            StartSkip((23 - _frame.Hour + 24) % 24); while (_skip != null) await Frames(1); await Frames(5); await Snap("07b-night"); Check(_downFor < 0 && _me.Feet.Y < 0.5f && !_frame.Homes.Any(h => Map.Distance(h.Place.At, MyPoint) < 5), $"on the ground and out of doors, {_me.Feet.Y:0.0} m up");
            // And fed ones, that want nothing to do with anybody.
            me.Restore(100); _hunting.Clear(); _shy.Clear(); EndFray(); if (_realm.Packs.Where(p => p != pack).OrderByDescending(p => p.Fed).FirstOrDefault() is { } calm)
            {
                int day = (12 - _frame.Hour + 24) % 24; StartSkip(day); while (_skip != null) await Frames(1); Ask(() => calm.Fed = 1, wait: true); _me.Teleport(Main.V(new Point(calm.Den.X + 32, calm.Den.Y))); _roamHour = -1; await Frames(30); await Snap("08-by-the-den"); bool young = calm.Wolves.Exists(w => _realm.Day - w.Born < 60);
                for (int i = 0; i < 120; i++) { if (_roam.Values.Where(r => r.Wolf).OrderBy(r => Map.Distance(r.At, MyPoint)).FirstOrDefault() is { } near) _me.Goal = Main.V(near.At); await Frames(1); } Check(young || _hunting.Count == 0 && _fray.Foes.Count == 0 && _roam.Values.Where(r => r.Wolf).All(r => Map.Distance(r.At, MyPoint) > 8), "fed wolves keep away by day");
            }
        }
        catch (Exception e) { GD.PrintErr(e); RenderingServer.RenderLoopEnabled = true; GetTree().Quit(1); return; }
        GD.Print($"wild done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1);
    }
}
