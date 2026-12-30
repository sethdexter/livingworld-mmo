using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// How the game begins. Whoever wants to play is set down on foot in a village that is already at its work, instead of over a bare field on
// the first day. The village is no scenery: the land is let run from its first families for some years, there and then, and is a different one each time.
public partial class RealmMain
{
    /// <summary>Whether the card has been shown since the game was started: a land made or opened later goes straight on.</summary>
    static bool _asked;
    /// <summary>The next land is to be grown and lived in, and not watched from its first day.</summary>
    static bool _liveNext;
    /// <summary>What is said a moment after they have come, once the first things that happen to them have been said.</summary>
    string _arrival = ""; float _arrived;
    Control? _card; int _growTo = -1; bool _wasPaused; string _talk = "";
    /// <summary>How many years a land has behind it when somebody new comes into it, and how large a place has to be for them to turn up there.</summary>
    const int GrownYears = 8, Peopled = 25;

    /// <summary>They chose, at the door of the shared land, a land of their own to watch and to try things in: what can be done there, and where the new things are.</summary>
    public void Alone(bool kept) { OnlineDoor.Alone = true; _asked = false; Opening(kept); _hud.Flash("A land on your own, to watch and to try things. What is new goes into the shared land only: \"Play with others\" leads back there."); }

    void Opening(bool kept)
    {
        if (_liveNext) { _liveNext = false; BeginLife(); return; } if (_shots != null) return;
        // The game is a shared one: started plainly, it goes straight into the shared land, and whoever leaves that stands at its door again.
        // Nobody plays alone by mistake: a land of one's own, to watch and to test, is behind a button at that door which says so.
        if (OnlineDoor.Plain && !OnlineDoor.Alone) { Together(!_asked, kept); _asked = true; return; }
        if (_asked || _opened) return; _asked = true;
        _wasPaused = _paused; _paused = true; _hud.ClearFlash(); void Off() { _card?.QueueFree(); _card = null; _paused = _wasPaused; _hud.SetButtons(_speed, _paused, _running); }
        var life = ("Begin a new life", "A land grows from a few families for some years, which takes about half a minute, and you walk into one of its villages with 500 coins and an axe.", (Action)(() => { Off(); if (!kept) { BeginLife(); return; } _liveNext = true; Do("new"); }));
        var others = ("Play with others", "Join a land on a server, or open yours to others.", (Action)(() => { Off(); Together(); }));
        var watch = ("Watch a land from its first day", "Four places with a few families each. Let the years run and see what becomes of them.", (Action)(() => { Off(); if (kept) Do("new"); }));
        _card = kept ? _hud.Card("The land goes on", $"Year {_frame.Day / World.DaysPerYear + 1}, {_frame.Places.Sum(p => p.People):N0} people in {_frame.Places.Length} places.", ("Go on where you left off", _self != null ? $"{_self.Coins:N0} coins, and everything as it was." : "You have not set foot in this land yet.", () => { Off(); }), life, others, watch)
            : _hud.Card("A living land", "Nobody here follows a script. People eat, build, trade, steal and starve by their own needs, and so will you.", life, others, watch);
    }

    void BeginLife() { _asked = true; _growTo = GrownYears * World.DaysPerYear; _hud.Plain(true); _hud.ClearFlash(); _rig.Yaw = 0.5f; _talk = ""; if (_frame.Places.Length > 0) _rig.Jump(Main.V(_frame.Places[0].Centre), 200, 0.5f, false); }

    /// <summary>Lets the years go by, half a one at a time so that they can be seen, and then sets the player down.</summary>
    void Growing(float delta)
    {
        if (_arrived > 0 && _growTo < 0 && (_arrived -= delta) <= 0) _hud.Flash(_arrival);
        if (_growTo < 0) return; _rig.Yaw += delta * 0.03f; if (_skip != null || _broken) return; int left = _growTo - _frame.Day;
        if (_chronicle.LastOrDefault() is { } last && last.Text != "") _talk = last.Text;
        if (left > 0) { _hud.Tale($"Year {_frame.Day / World.DaysPerYear + 1}: {_frame.Places.Sum(p => p.People):N0} people in {_frame.Places.Length} villages", _talk); StartSkip(24 * Math.Min(left, World.DaysPerYear / 2)); _hud.Plain(true); return; }
        int to = (8 - _frame.Hour + 24) % 24; if (to > 0) { StartSkip(to); _hud.Plain(true); return; }
        _growTo = -1; _hud.Tale(null); SetDown();
    }

    /// <summary>A play without a person begins in the same village every time, so that what it shows can be had again: the land's number, or --start n.</summary>
    static readonly bool Unattended = OS.GetCmdlineUserArgs().Any(a => a.EndsWith("-shots"));
    int StartAt { get { var args = OS.GetCmdlineUserArgs(); int i = Array.IndexOf(args, "--start"); return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int n) ? Math.Abs(n) : Math.Abs(_seed); } }

    /// <summary>Somewhere where people live and have something they need done, and no more than that is chosen: which one is chance.</summary>
    void SetDown()
    {
        var fit = _realm.Places.Where(p => p.Living && p.People >= Peopled && _realm.Board(p.Id).Count >= 2).ToList(); if (fit.Count == 0) fit = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).Take(1).ToList(); if (fit.Count == 0) { _hud.Plain(false); _hud.Flash("Nobody is left alive in this land. \"A new land\" makes another."); return; }
        var here = fit[Unattended ? StartAt % fit.Count : (int)(GD.Randi() % (uint)fit.Count)]; double a = Unattended ? 1 : GD.Randf() * Math.PI * 2, off = Math.Min(28, here.Streets.Reach * 0.4); var at = new Point(here.Centre.X + off * Math.Cos(a), here.Centre.Y + off * Math.Sin(a)); if (Clear(at) is null) at = here.Centre;
        _rig.Jump(Main.V(at), 60, _rig.Yaw, false); _hourPart = 0; _paused = false; Walk(true); _hud.Plain(true); _arrived = 1; Prospecting(true); if (_prospects.Count > 0) Picks(_prospects[0].Id);
        _arrival = ($"You walk into {here.Name}, {here.People} people, on a {new[] { "spring", "summer", "autumn", "winter" }[_frame.Season]} morning. You have {_self!.Coins:N0} coins, an axe, and nothing to eat. Nobody is waiting for you, but they all want something.");
    }

    // ---- the whole of it without a person, checked and pictured: -- --feel-shots <dir> [--seed n] ----

    async void RunFeelShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = true;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"feel {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        // Only the pictures are drawn, which makes the run several times quicker. It needs --fixed-fps, so that a frame that is not drawn still lasts as long.
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            // The card as a person has it, with its own buttons pressed.
            Button Way(Node at, string label) => at.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == label);
            var tree = GetTree(); await Frames(5); _asked = false; _shots = null; Opening(true); await Frames(3); await Snap("00-the-card-with-a-land"); Way(_card!, "Go on where you left off").EmitSignal(BaseButton.SignalName.Pressed); Check(_card == null && !_paused && _growTo < 0, "going on takes the card away and time runs");
            _asked = false; Opening(false); await Frames(3); await Snap("01-the-card"); Check(_paused, "time stands still behind the card"); var rain = Sounds.Rain(); Check(rain.All(float.IsFinite) && rain.Max(Math.Abs) > 0.5f, "it rains to be heard"); foreach (var (kind, list) in Sounds.All()) if (list.Any(x => x.Any(v => !float.IsFinite(v)) || x.Max(Math.Abs) is < 0.2f or > 1.01f)) Check(false, $"the sound of {kind}"); Sounds.Write($"{dir}/sounds.wav");
            ulong from = Time.GetTicksMsec(); Way(_card!, "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); int year = 0; while (_growTo >= 0) { await Frames(1); int y = _frame.Day / World.DaysPerYear; if (y != year) { year = y; if (y == 4) await Snap("02-the-years-go-by"); } } _shots = dir; Check(_afoot && _self != null, $"set down on foot after {(Time.GetTicksMsec() - from) / 1000.0:0} s of growing, at {_frame.Hour}:00");
            await Frames(50); await Snap("03-a-new-life"); Check(_prospects.Count >= 2 && _toward != null, $"{_prospects.Count} things worth doing, and an arrow to the first: {string.Join(" | ", _prospects.Select(p => p.What))}"); foreach (var p in _prospects) GD.Print($"feel --   {p.Kind}: {p.What}. {p.Why} ({p.Metres:0} m)");

            // A tree, first as whoever does nothing cuts it, then with every stroke timed.
            int c = Enumerable.Range(0, _frame.Trees.Length).Where(i => _frame.Trees[i] > 120 && !_realm.ByWater(LivingWorld.Sim.Land.Middle(i))).OrderBy(i => Map.Distance(LivingWorld.Sim.Land.Middle(i), MyPoint)).First(); _me.Teleport(Main.V(Clear(LivingWorld.Sim.Land.Middle(c)) ?? LivingWorld.Sim.Land.Middle(c))); await Frames(8);
            async Task<(int Frames, int Logs)> Fell(bool timed, string? shot) { int had = _self!.Has(Ware.Log), n = 0; Use(); bool shown = false; for (; n < 1300 && _felling > 0; n++) { if (timed && _atTree && !_pressed && !_bitten && _strokeAt >= Bites - 0.03) Presses(); await Frames(1); if (shot != null && !shown && _cut >= 3) { shown = true; await Snap(shot); } } return (n, _self.Has(Ware.Log) - had); }
            var slow = await Fell(false, "04-cutting"); await Frames(26); await Snap("05-it-falls"); await Frames(30); await Snap("06-down"); Check(slow.Logs > 0, $"a tree comes down by itself in {slow.Frames / 20.0:0.0} s for {slow.Logs} logs"); var quick = await Fell(true, null); Check(quick.Logs > 0 && _cut >= _needs, $"the next with every stroke timed in {quick.Frames / 20.0:0.0} s, walk and all, for {quick.Logs} logs");
            float size = _tree.Size; await Frames(10); Check(_land.TreeNear(_tree.At, 0.05f) == null, "and it is gone from where it stood");

            // Right behind a trunk, as the camera sees it.
            if (_land.TreeNear(_me.Feet, 40) is { } trunk) { var back = _rig.Cam.GlobalPosition - _me.Feet; back.Y = 0; _me.Teleport(trunk.At - back.Normalized() * 1.5f); await Frames(60); await Snap("06b-behind-a-trunk"); Check(_me.Feet.DistanceTo(trunk.At) < 4, "stands behind a trunk"); } else Check(false, "there is a trunk to stand behind");

            // A fight with one troll of the nearest camp: struck at, sprung from, and answered in the opening.
            var warrior = _realm.Souls.FirstOrDefault(s => s.Alive && s.Clan >= 0 && s.Calling == Job.Warrior); var fray = _fray!; if (warrior == null) { Check(false, "there is a troll to fight"); return; }
            TakeUp(Arm.Axe); var me = MyPoint; fray.Join(warrior.Id, new Point(me.X + 5, me.Y + 1), Math.PI); int slips = 0, struck = 100, blows = 0; _hud.ClearFlash(); bool one = false, two = false;
            for (int n = 0; n < 2400 && fray.Foes.Count > 0 && _downFor < 0; n++)
            {
                var foe = fray.Foes[0]; foe.Wary = 0; if (foe.Doing == FoeDoing.Leaving) { foe.Doing = FoeDoing.Coming; foe.Stuck = 0; } double lands = Combat.TrollSwing * Combat.TrollLandsAt; if (foe.Doing == FoeDoing.Swinging && !foe.Swung && foe.Clock > lands - 0.1 && !fray.Springing) Dodge();
                if (fray.Opening > 0 && !one) { one = true; await Snap("07-past-you"); } if (fray.Opening > 0.5) slips = Math.Max(slips, 1); double gap = Map.Distance(foe.At, MyPoint); double toward = Math.Atan2(foe.At.Y - MyPoint.Y, foe.At.X - MyPoint.X);
                if (fray.Opening > 0 && !fray.Springing && gap > 2.2) _me.Goal = Main.V(foe.At); else if (gap < 2.3 && (fray.Opening > 0 || fray.Breath > 0.55) && foe.Doing is FoeDoing.Resting or FoeDoing.Reeling && !fray.Swinging && !fray.Springing) { int h = foe.Health; Strike(toward); if (fray.Swinging) blows++; } else if (gap > 2.2 && foe.Doing == FoeDoing.Resting && !fray.Springing) _me.Goal = Main.V(foe.At); else if (foe.Doing != FoeDoing.Resting) _me.Goal = null;
                if (n % 100 == 0) GD.Print($"feel --   {n}: {foe.Doing} {gap:0.0} m, troll {foe.Health}, player {_self!.Health}, breath {fray.Breath:0.00}, stuck {foe.Stuck:0.0}, clear {Free(foe.At, MyPoint)}, troll at {foe.At.X:0.0} {foe.At.Y:0.0}, player at {MyPoint.X:0.0} {MyPoint.Y:0.0} up {_me.Feet.Y:0.0}, home {Map.Distance(foe.At, foe.Home):0.0}"); int was = foe.Health; await Frames(1); if (foe.Health < was && !two) { two = true; await Snap("08-a-blow-lands"); }
            }
            struck = _self!.Health; Check(fray.Foes.Count == 0 && _downFor < 0, $"the troll is down after {blows} blows, the player has {struck} of 100 left"); Check(one, "a club was slipped and left an opening"); await Frames(30); await Snap("09-after"); Open("mine"); await Frames(4); await Snap("10-what-you-have-learnt"); ClosePage();
            // What to work towards: the page, one of them picked, and it alone beside the day's work.
            ShowAims(true); await Frames(3); await Snap("11-what-to-work-towards"); Check(_hud.AimsOpen && _longer.Count == 6, $"{_longer.Count} things to work towards: {string.Join(" | ", _longer.Select(a => $"{a.What} {a.Steps} of {a.Rungs.Count}"))}");
            Check(_longer.First(a => a.Id == "feared").Rungs[3].Done, "the troll that fell counts"); Picks("heart:land"); Check(_self.HeartOn == "land", "one can be picked"); _self.Take(Ware.Plank, 10); ShowAims(false); Prospecting(true); await Frames(20); await Snap("12-kept-in-sight"); Check(!_hud.AimsOpen && Realm.Foremost(_longer, _self) is { Id: "land" }, "and stays in sight with the page put away"); Check(_self.Learnt().Count >= 2, $"learnt: {string.Join(", ", _self.Learnt().Select(l => $"{l.What} {l.Skill:0.00}"))}");
            // And from a land that is already there: a new one beside it, that begins to grow.
            _liveNext = true; Do("new"); for (int i = 0; i < 6; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame); var next = tree.Root.GetChildren().OfType<RealmMain>().LastOrDefault(r => r != this); if (next is not { _growTo: > 0 }) { GD.Print("feel FAIL a new life from an old land begins in a land of its own"); bad++; } else GD.Print($"feel ok   a new life from an old land begins in a land of its own, seed {next._seed}"); GD.Print($"feel done, {bad} failing"); tree.Quit(bad == 0 ? 0 : 1); return;
        }
        catch (Exception e) { GD.PrintErr(e); RenderingServer.RenderLoopEnabled = true; GetTree().Quit(1); return; }
        GD.Print($"feel done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1);
    }
}
