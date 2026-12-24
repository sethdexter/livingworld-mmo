using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// Runs the simulation an hour ahead on another thread and plays each hour back smoothly.
/// The simulation is plain C# and knows nothing about Godot, so the same code can run on a server.
/// </summary>
public partial class Main : Node3D
{
    /// <summary>Simulation metres to Godot: east is +X, north is -Z, up is +Y.</summary>
    public static Vector3 V(Point p, float y = 0) => new((float)p.X, y, (float)-p.Y);

    /// <summary>Real seconds for one game hour. The first is the pace a live server would run at.</summary>
    static readonly double[] SecondsPerHour = { 900, 120, 20, 3 };

    FrameMaker _maker = null!;
    readonly object _gate = new();
    Frame _frame = null!;
    Task<Frame>? _next;
    Task? _skip;
    Action? _afterSkip;
    double _hourPart, _time;
    int _speed = 1, _follow = -1;
    bool _paused, _shots;

    Rig _rig = null!;
    Scenery _scenery = null!;
    Houses _houses = null!;
    Crowd _crowd = null!;
    Hud _hud = null!;
    Player _player = null!;
    /// <summary>True while the player is on foot in the town; false while they look down on it from above.</summary>
    bool _walking;
    /// <summary>Where a newcomer first stands: on the market square, clear of the stalls.</summary>
    static readonly Point Arrival = new(14, -26);
    readonly List<WorldEvent> _news = new();
    readonly List<string> _diary = new();

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        string? shots = null, only = null;
        bool selftest = false;
        var options = new WorldOptions();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--selftest") selftest = true;
            if (i + 1 >= args.Length) break;
            if (args[i] == "--shots") shots = args[i + 1];
            if (args[i] == "--only") only = args[i + 1];
            if (args[i] == "--seed") options.Seed = ulong.Parse(args[i + 1]);
            if (args[i] == "--people") options.People = int.Parse(args[i + 1]);
            if (args[i] == "--trolls") options.Trolls = int.Parse(args[i + 1]);
        }
        _maker = new FrameMaker(new World(options));

        AddChild(_rig = new Rig { Name = "Rig" });
        AddChild(_scenery = new Scenery { Name = "Scenery" });
        AddChild(_houses = new Houses { Name = "Houses" });
        AddChild(_crowd = new Crowd { Name = "Crowd" });
        AddChild(_player = new Player { Name = "Player", Position = V(Arrival) });
        AddChild(_hud = new Hud { Name = "Hud" });
        _hud.Command = Do;
        _rig.Moved = () => { if (_follow >= 0) Follow(-1); };
        _rig.Jump(V(Map.Market), 190, 0.5f, false);

        _maker.Skip(6);     // open at first light
        Take(_maker.Next());
        _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking);
        if (shots != null) { _shots = true; RunShots(shots, only); }
        else Queue();
        if (selftest) SelfTest();
    }

    void Queue() => _next = Task.Run(() =>
    {
        lock (_gate)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var frame = _maker.Next();
            _slowestHourMs = Math.Max(_slowestHourMs, watch.Elapsed.TotalMilliseconds);
            return frame;
        }
    });
    double _slowestHourMs;
    int _hoursPlayed, _framesDrawn;

    /// <summary>Makes an hour the one on screen. Only called while the simulation thread is idle.</summary>
    void Take(Frame f)
    {
        _frame = f;
        _news.AddRange(f.News);
        if (_news.Count > 7) _news.RemoveRange(0, _news.Count - 7);
        if (f.DiaryOf == _follow) foreach (var line in f.Diary) _diary.Add($"{f.Hour:00}:00  {line}");
        if (_diary.Count > 8) _diary.RemoveRange(0, _diary.Count - 8);
        _scenery.UpdateHouses(f);
        _houses.Take(f);
        _scenery.SetSeason(f.Season);
        _hud.SetNews(_news);
        ShowPerson();
    }

    void ShowPerson()
    {
        if (_follow < 0) { _hud.SetPerson(null, _diary); return; }
        (string, string, string[]) who;
        lock (_gate) who = _maker.Describe(_follow);
        _hud.SetPerson(who, _diary);
    }

    void Follow(int id)
    {
        if (id >= 0 && _skip != null) return;      // days are passing: the simulation holds its lock until they are done
        _follow = _maker.Follow = id;
        _diary.Clear();
        ShowPerson();
        if (id >= 0 && _rig.GoalDist > 160 && !_walking) _rig.GoalDist = 110;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_skip != null)
        {
            if (!_skip.IsCompleted) return;
            var skipped = _skip;
            _skip = null;
            _hud.SetWaiting(false);
            if (skipped.IsFaulted) { _afterSkip = null; Broke(skipped.Exception); }
            else
            {
                _news.Clear();
                Take(_maker.Next());
                _hourPart = 0;
                Queue();
                _afterSkip?.Invoke();
                _afterSkip = null;
            }
        }
        else if (!_shots && !_broken)
        {
            if (_next is { IsFaulted: true }) Broke(_next.Exception);
            if (!_paused) _hourPart += delta / SecondsPerHour[_speed];
            if (_hourPart >= 1)
            {
                if (_next is { IsCompleted: true, IsFaulted: false })
                {
                    var ready = _next.Result;
                    Take(ready);
                    Queue();
                    _hoursPlayed++;
                    _hourPart = Math.Min(_hourPart - 1, 0.25);
                }
                else _hourPart = 1;     // the next hour is not worked out yet: everyone waits where they arrived
            }
        }

        _framesDrawn++;
        _crowd.Draw(_frame, _hourPart, _time, Grow, _follow);
        if (_walking)
        {
            _player.Step((float)delta, Wish(), Input.IsKeyPressed(Key.Shift));
            _rig.Goal = _player.Shown + new Vector3(0, 1.1f, 0);
            _houses.SetPlayer(_player.Feet);
        }
        else if (_follow >= 0 && _crowd.FollowAt is { } at) _rig.Goal = new Vector3(at.X, 0, at.Z);
        float hour = _frame.Hour + (float)_hourPart;
        _rig.SetTime(hour);
        _scenery.SetTime(_rig.Day);
        _houses.SetTime(hour % 24, _rig.Day);
        _houses.Look(_rig.Cam, (float)delta);
        _hud.SetClock(_frame, _hourPart);
    }

    /// <summary>Which way the movement keys point, as seen through the camera.</summary>
    Vector3 Wish()
    {
        var keys = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) keys.Y += 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) keys.Y -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) keys.X += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) keys.X -= 1;
        if (keys == Vector2.Zero) return Vector3.Zero;
        float yaw = _rig.Yaw;
        var right = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        var ahead = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
        return (right * keys.X + ahead * keys.Y).Normalized();
    }
    /// <summary>Steps down into the town as a person, or back up to the view from above.</summary>
    void Walk(bool on)
    {
        if (on == _walking) return;
        _walking = on;
        _rig.OnFoot = on;
        if (on)
        {
            Follow(-1);
            _rig.Tactical = false;
            _rig.Fly(_player.Feet + new Vector3(0, 1.1f, 0), 24);
        }
        else
        {
            _player.Goal = null;
            _houses.SetPlayer(null);
            _rig.Fly(new Vector3(_player.Feet.X, 0, _player.Feet.Z), Mathf.Max(_rig.GoalDist, 150));
        }
    }

    /// <summary>Puts the player somewhere at once, with the houses round about already solid.</summary>
    void Place(Vector3 feet, float? distance = null, float? yaw = null)
    {
        _player.Teleport(feet);
        _houses.SetPlayer(feet);
        _houses.MakeSolid();
        _rig.Jump(feet + new Vector3(0, 1.1f, 0), distance ?? _rig.GoalDist, yaw ?? _rig.Yaw, false);
    }

    /// <summary>The simulation threw. Its world may be half changed, so nothing steps it again.</summary>
    void Broke(Exception? error)
    {
        GD.PrintErr(error?.ToString());
        _broken = true; _paused = true; _next = null;
        _hud.Flash(Stopped);
        _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking);
    }
    bool _broken;
    const string Stopped = "The simulation hit an error and has stopped. See the log.";

    /// <summary>People are drawn a little larger than life from far off, as pieces on a board are, so a crowd still reads.</summary>
    float Grow => Mathf.Clamp(_rig.Dist / 90f, 1, 4);

    void StartSkip(int hours, Func<World, bool>? until, Action? then)
    {
        if (_skip != null || _shots || _broken) return;
        var pending = _next;
        _next = null;
        _afterSkip = then;
        _diary.Clear();
        _hud.SetWaiting(true);
        _skip = Task.Run(() => { pending?.Wait(); lock (_gate) _maker.Skip(hours, until); });
    }

    void Do(string what)
    {
        if (_broken && (what == "pause" || what == "attack" || what.StartsWith("speed"))) { _hud.Flash(Stopped); return; }
        switch (what)
        {
            case "pause": _paused = !_paused; break;
            case "speed0" or "speed1" or "speed2" or "speed3": _speed = what[^1] - '0'; _paused = false; break;
            case "tactical": _rig.Tactical = !_rig.Tactical; break;
            case "walk": Walk(!_walking); break;
            case "town": Walk(false); Follow(-1); _rig.Fly(V(Map.Market), 420); break;
            case "camp": Walk(false); Follow(-1); _rig.Fly(V(Map.Camp), 520); break;
            case "band": Walk(false); FindBand(); break;
            case "unfollow": Follow(-1); break;
            case "someone":
                if (_crowd.SeenIds.Count > 0) Follow(_crowd.SeenIds[(int)(GD.Randi() % (uint)_crowd.SeenIds.Count)]);
                break;
            case "attack":
                Walk(false);
                StartSkip(24 * 400, w => w.Bands.Any(b => b.State == BandState.Marching && b.Goal != BandGoal.HoldBridge && b.HoursLeft <= 3),
                    () => { if (_speed > 2) _speed = 2; _paused = false; FindBand(); _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking); });
                break;
        }
        _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking);
    }

    void FindBand()
    {
        var bands = _frame.Bands;
        if (bands.Length == 0) { _hud.Flash("No warband is on the road or at a bridge."); return; }
        var band = bands.OrderByDescending(b => (b.State == BandState.Marching ? 2 : 0) + (b.Goal != BandGoal.HoldBridge ? 1 : 0)).First();
        Follow(-1);
        _rig.Fly(V(Map.Between(band.From, band.To, _hourPart)), 300);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } click)
        {
            if (click.ButtonIndex == MouseButton.WheelUp) _rig.Zoom(1 / 1.12f);
            else if (click.ButtonIndex == MouseButton.WheelDown) _rig.Zoom(1.12f);
            else if (click.ButtonIndex == MouseButton.Left) { if (!Pick(click.Position) && _walking) WalkTo(click.Position); }
            else if (click.ButtonIndex == MouseButton.Right) { Follow(-1); _player.Goal = null; }
        }
        else if (e is InputEventMouseMotion drag && (drag.ButtonMask & MouseButtonMask.Middle) != 0)
        {
            if (_walking) _rig.Yaw -= drag.Relative.X * 0.006f;
            else
            {
                _rig.Pan(new Vector2(-drag.Relative.X, drag.Relative.Y) * 0.0012f);
                if (_follow >= 0) Follow(-1);
            }
        }
        else if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            switch (key.Keycode)
            {
                case Key.Space: Do("pause"); break;
                case Key.Key1: Do("speed0"); break;
                case Key.Key2: Do("speed1"); break;
                case Key.Key3: Do("speed2"); break;
                case Key.Key4: Do("speed3"); break;
                case Key.T: Do("tactical"); break;
                case Key.N: Do("attack"); break;
                case Key.B: Do("band"); break;
                case Key.H: Do("town"); break;
                case Key.C: Do("camp"); break;
                case Key.R: Do("someone"); break;
                case Key.Tab: Do("walk"); break;
                case Key.Escape: Do("unfollow"); break;
                case Key.F11: var window = GetWindow(); window.Mode = window.Mode == Window.ModeEnum.Fullscreen ? Window.ModeEnum.Windowed : Window.ModeEnum.Fullscreen; break;
            }
        }
    }

    /// <summary>Sends the player to the spot on the ground under the mouse.</summary>
    void WalkTo(Vector2 mouse)
    {
        Vector3 from = _rig.Cam.ProjectRayOrigin(mouse), way = _rig.Cam.ProjectRayNormal(mouse);
        if (way.Y > -0.001f) return;
        // Aim at the level the player stands on, so a click upstairs stays upstairs.
        var hit = from + way * ((_player.Feet.Y - from.Y) / way.Y);
        if (hit.DistanceTo(_player.Feet) < 400) _player.Goal = hit;
    }

    /// <summary>Follows whoever is nearest to the click, if anyone is close. False if nobody was.</summary>
    bool Pick(Vector2 mouse)
    {
        Vector3 from = _rig.Cam.ProjectRayOrigin(mouse), way = _rig.Cam.ProjectRayNormal(mouse);
        if (way.Y > -0.001f) return false;
        float grow = Grow;
        var hit = from + way * ((0.9f * grow - from.Y) / way.Y);      // aim at chest height, not at the feet
        float reach = Mathf.Max(1.6f * grow, _rig.Dist * 0.025f), best = reach * reach;
        int id = -1;
        for (int i = 0; i < _crowd.SeenIds.Count; i++)
        {
            float dx = _crowd.SeenAt[i].X - hit.X, dz = _crowd.SeenAt[i].Z - hit.Z, d = dx * dx + dz * dz;
            if (d < best) { best = d; id = _crowd.SeenIds[i]; }
        }
        if (id >= 0) Follow(id);
        return id >= 0;
    }

    // ---- checks that run without a person at the keyboard ----

    /// <summary>Presses every control in turn at full speed and reports what happened. Run with: -- --selftest</summary>
    async void SelfTest()
    {
        var problems = new List<string>();
        async Task Wait(double seconds) { double until = _time + seconds; while (_time < until) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        void Check(bool ok, string what) { if (!ok) problems.Add(what); GD.Print($"selftest {(ok ? "ok  " : "FAIL")} {what}"); }
        try
        {
            _rig.Jump(V(new Point(150, 60)), 110, 0.4f, false);
            await Wait(1);
            Check(_houses.NearCount > 5, $"houses near the camera are drawn in full: {_houses.NearCount} of them, {_houses.NearTriangles / 1000}k triangles");
            int drawn = _framesDrawn; double since = _time;
            await Wait(3);
            GD.Print($"selftest      {(_framesDrawn - drawn) / Math.Max(0.001, _time - since):0} frames a second over a street of full houses");
            _rig.Jump(V(Map.Market), 900, 0.5f, false);
            await Wait(1);
            Check(_houses.NearCount == 0, "houses far from the camera are drawn as stand-ins");

            Do("walk");
            await Wait(0.5);
            Check(_walking && _player.OnGround, "stepping down into the town puts the player on the ground");
            async Task<bool> WalkTo(Vector3 to, double most = 9, bool mayStop = false)
            {
                _player.Goal = to;
                for (double until = _time + most; _player.Goal != null && _time < until;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var gap = to - _player.Feet;
                bool arrived = _player.Goal == null && new Vector2(gap.X, gap.Z).Length() < 0.2f;
                _player.Goal = null;
                if (!arrived && !mayStop) GD.Print($"selftest      could not walk to {to:0.00}, stopped at {_player.Feet:0.00}");
                return arrived;
            }
            if (_houses.Visit("house_small", V(new Point(150, 60))) is { } spots)
            {
                Place(spots.BehindBackWall); await Wait(0.5);
                Check(_houses.SolidCount > 0, $"houses near the player can be touched: {_houses.SolidCount} of them");
                bool through = await WalkTo(spots.Room, 3, true);
                Check(!through && _houses.Inside < 0, "a wall stops the player");
                Place(spots.Street); await Wait(0.3);
                bool indoors = await WalkTo(spots.Doorstep) && await WalkTo(spots.Hall);
                await Wait(0.2);
                Check(indoors && _houses.Inside >= 0, "the player walks in through the door");
                bool room = await WalkTo(spots.Room);
                await Wait(0.3);
                Check(room && Mathf.Abs(_player.Feet.Y - spots.Room.Y) < 0.3f, $"and across the floor: feet {_player.Feet.Y:0.00} m up, floor {spots.Room.Y:0.00}");
                bool climbed = await WalkTo(spots.StairFoot) && await WalkTo(spots.StairTop, 12) && await WalkTo(spots.Upstairs);
                await Wait(0.3);
                Check(climbed && Mathf.Abs(_player.Feet.Y - spots.Upstairs.Y) < 0.4f, $"and up the stairs: feet {_player.Feet.Y:0.00} m up, upper floor {spots.Upstairs.Y:0.00}");
                bool down = await WalkTo(spots.StairTop) && await WalkTo(spots.StairFoot, 12) && await WalkTo(spots.Hall) && await WalkTo(spots.Doorstep) && await WalkTo(spots.Street);
                await Wait(0.3);
                Check(down && _houses.Inside < 0 && _player.Feet.Y < 0.1f, "and down again and out into the street");
            }
            else Check(false, "there is a small house to visit");
            Do("walk");
            await Wait(0.2);
            Check(!_walking && _houses.SolidCount == 0, "back above the town, the houses are let go");

            _rig.Jump(V(Map.Market), 190, 0.5f, false);
            Do("speed3");
            await Wait(10);
            Check(_hoursPlayed >= 2, $"time runs: {_hoursPlayed} hours played in 10 s at the fastest pace");
            Do("someone");
            Check(_follow >= 0, "follow someone picks a person");
            await Wait(4);
            Check(_crowd.FollowAt != null, "the followed person can be found");
            Do("tactical"); await Wait(1);
            Check(_rig.Tactical, "tactical view switches on");
            Do("tactical"); Do("pause"); int before = _hoursPlayed; await Wait(4);
            Check(_hoursPlayed == before, "pause stops time");
            Do("pause"); Do("attack");
            for (int i = 0; i < 600 && _skip != null; i++) await Wait(0.2);
            Check(_skip == null, "skip to next attack finishes");
            Check(_frame.Bands.Any(b => b.Goal != BandGoal.HoldBridge), $"a warband is on the march on day {_frame.Day + 1}");
            await Wait(12);
            Do("band"); Do("camp"); Do("town"); Do("unfollow"); Do("speed0"); await Wait(1); Do("speed1");
            Pick(GetViewport().GetVisibleRect().Size / 2);
            await Wait(1);
            Check(true, $"slowest hour took {_slowestHourMs:0} ms to work out; {_framesDrawn / Math.Max(1, _time):0} frames a second here");
        }
        catch (Exception e) { problems.Add(e.ToString()); GD.PrintErr(e.ToString()); }
        GD.Print(problems.Count == 0 ? "selftest passed" : $"selftest failed: {problems.Count} problems");
        GetTree().Quit(problems.Count == 0 ? 0 : 1);
    }

    // ---- screenshots for checking the look ----

    /// <param name="only">A group of shots to take on its own, such as "town", or null for all of them.</param>
    async void RunShots(string dir, string? only)
    {
        int failed = 0;
        try
        {
            DirAccess.MakeDirRecursiveAbsolute(dir);
            var world = _maker.World;
            async Task Frames(int count) { for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
            await Frames(2);        // let the first frame lay the town out before anything asks where its houses are
            void Jump(Func<World, bool> until, int most = 24 * 400) { _maker.Skip(most, until); _news.Clear(); _diary.Clear(); Take(_maker.Next()); }
            async Task Snap(string name, double part)
            {
                _hourPart = part;
                await Frames(5);
                await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
                var saved = GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png");
                if (saved != Error.Ok) { failed++; GD.PrintErr($"shot {name} could not be saved: {saved}"); }
                GD.Print($"shot {name}: day {_frame.Day + 1} {_frame.Hour:00}h, {_crowd.SeenIds.Count} people in sight, {_houses.NearCount} houses drawn in full ({_houses.NearTriangles / 1000}k triangles), {_houses.BeingBuilt} being built");
            }
            Vector3 Home(int house) => V(TownPlan.Plots[(house + TownPlan.InnPlots) % TownPlan.Plots.Length].At);

            if (only is null or "world")
            {
                Jump(w => w.Day == 2 && w.Hour == 10);
                _rig.Jump(V(Map.Market), 150, 0.6f, false); await Snap("01-market-morning", 0.7);
                _rig.Jump(V(new Point(10, 30)), 62, -0.5f, false); await Snap("02-market-close", 0.7);
                Jump(w => w.Hour == 12);
                _rig.Jump(V(new Point(300, 250)), 4300, 0, true); await Snap("03-tactical-midday", 0.5);
                _rig.Jump(V(Map.Farms), 620, 0.3f, false); await Snap("04-farms", 0.5);
                _rig.Jump(V(Map.Forest), 420, -0.4f, false); await Snap("05-forest", 0.5);
                Jump(w => w.Hour == 17);
                _rig.Jump(V(Map.Market), 1500, 0, false); await Snap("06-town-evening", 0.6);
                Jump(w => w.Hour == 20);
                _rig.Jump(V(new Point(150, 170)), 300, 0.8f, false); await Snap("07-streets-night", 0.4);
                _rig.Jump(V(Map.Camp), 560, 0.4f, false); await Snap("08-troll-camp-night", 0.4);

                Jump(w => w.Hour == 13 && (w.Held(Site.NorthBridge) || w.Held(Site.EastBridge)), 24 * 200);
                _rig.Jump(V(world.Held(Site.NorthBridge) ? Map.NorthBridge : Map.EastBridge), 190, 0.5f, false); await Snap("09-bridge-held", 0.5);

                Jump(w => w.Bands.Any(b => b.Goal == BandGoal.Siege && b.State == BandState.Marching && b.HoursLeft == 3));
                if (_frame.Bands.Any(b => b.Goal == BandGoal.Siege))
                {
                    var band = _frame.Bands.First(b => b.Goal == BandGoal.Siege);
                    _rig.Jump(V(Map.Between(band.From, band.To, 0.5)), 230, -0.5f, false); await Snap("10-warband-marching", 0.5);
                    for (int i = 0; i < 8 && !_frame.Battles.Any(b => b.Site == Site.Town); i++) Take(_maker.Next());
                    _rig.Jump(V(new Point(Map.EastGate.X + 6, 0)), 175, -0.7f, false); await Snap("11-siege-at-the-east-gate", 0.62);
                    _rig.Jump(V(new Point(Map.EastGate.X - 60, 0)), 620, 0, true); await Snap("12-siege-tactical", 0.62);
                    await Snap("13-siege-aftermath", 0.97);
                }

                Jump(w => w.Hour == 7);
                for (int i = 0; i < _frame.Count; i++)
                    if (_frame.Walkers[i].Job == Job.Farmer && _frame.Walkers[i].Look == Look.Commoner) { Follow(_frame.Walkers[i].Id); break; }
                for (int i = 0; i < 6; i++) Take(_maker.Next());
                _crowd.Draw(_frame, 0.5, 0, 1, _follow);
                if (_crowd.FollowAt is { } at) _rig.Jump(new Vector3(at.X, 0, at.Z), 75, 0.4f, false);
                await Snap("14-following-a-farmer", 0.5);
            }
            if (only is null or "town")
            {
                Follow(-1);     // or the camera drifts back to the farmer of the shot before
                Jump(w => w.Hour == 10);
                _rig.Jump(V(new Point(150, 60)), 70, 0.4f, false); await Snap("15-street-morning", 0.6);
                _rig.Jump(Home(12) + new Vector3(0, 2, 0), 26, 2.2f, false); await Snap("16-doorstep", 0.6);
                _rig.Jump(V(new Point(70, -70)), 120, -0.9f, false); await Snap("17-inns-round-the-market", 0.6);
                _rig.Jump(Home(1900), 85, 1.1f, false); await Snap("18-cottages-at-the-edge", 0.6);
                Jump(w => w.Hour == 19);
                _rig.Jump(V(new Point(-120, 110)), 95, -0.3f, false); await Snap("19-street-at-dusk", 0.3);
                Jump(w => w.Hour == 13 && w.Houses.Any(h => h.Stage is > 0 and < House.Finished), 24 * 120);
                int site = world.Houses.FindIndex(h => h.Stage is > 0 and < House.Finished);
                if (site >= 0)
                {
                    _rig.Jump(Home(site), 40, 0.7f, false); await Snap("20-building-site", 0.5);
                    _rig.Jump(Home(site), 300, 0.7f, false); await Snap("21-building-site-from-afar", 0.5);
                }
                _rig.Jump(V(new Point(150, 60)), 225, 0.4f, false); await Snap("22-where-stand-ins-take-over", 0.5);
            }
            if (only is null or "walk")
            {
                Jump(w => w.Hour == 11);
                await Frames(2);
                Walk(true);
                if (_houses.Visit("house_small", V(new Point(150, 60))) is { } spots)
                {
                    static float Toward(Vector3 from, Vector3 to) => Mathf.Atan2(to.X - from.X, to.Z - from.Z);     // the turn that puts the camera on that side
                    float street = Toward(spots.Middle, spots.Street);
                    Place(spots.Street, 22, street + 0.5f); await Snap("23-on-foot-in-the-street", 0.5);
                    Place(spots.Street, 60, street - 0.9f); await Snap("24-on-foot-from-further-back", 0.5);
                    Place(spots.Room + new Vector3(0, 0.05f, 0), 17, street + 0.35f); await Snap("25-indoors", 0.5);
                    Place(spots.Upstairs + new Vector3(0, 0.05f, 0), 17, street + 0.35f); await Snap("26-upstairs", 0.5);
                    Place(spots.BehindBackWall, 24, street); await Snap("27-seen-through-a-house", 0.5);
                }
                Walk(false);
            }

        }
        catch (Exception e) { failed++; GD.PrintErr(e.ToString()); }
        GetTree().Quit(failed == 0 ? 0 : 1);
    }
}
