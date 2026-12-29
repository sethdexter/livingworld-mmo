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
    /// <summary>The pace the world was going at before the player stepped down into it.</summary>
    int _paceAbove = 1;
    /// <summary>Set while the game is driving itself for screenshots or for its own test, when the mouse is left out of it.</summary>
    bool _paused, _shots, _testing;

    Rig _rig = null!;
    Scenery _scenery = null!;
    Houses _houses = null!;
    Crowd _crowd = null!;
    Hud _hud = null!;
    Player _player = null!;
    readonly Ladders _ladders = new();
    Built _built = null!;
    /// <summary>True while the player is on foot in the town; false while they look down on it from above.</summary>
    bool _walking;
    /// <summary>True while the player on foot has a building piece in hand.</summary>
    bool _building;
    /// <summary>True in an ordinary game: what is built by hand is written down and is there again next time.</summary>
    bool _keeps;
    /// <summary>Where a newcomer first stands: on the market square, clear of the stalls.</summary>
    static readonly Point Arrival = new(14, -26);
    readonly List<WorldEvent> _news = new();
    readonly List<string> _diary = new();

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        // The game opens on the wider land, at its first day. The one walled town of before is still there to walk and build in.
        if (!args.Contains("--old-town") && !args.Contains("--selftest") && !args.Contains("--shots"))
        {
            SetProcess(false); SetProcessUnhandledInput(false);
            Node3D land = NetCheck.Wanted(args) ? new NetCheck { Name = "Online check" } : HostMain.Wanted(args) ? new HostMain { Name = "Host" } : OnlineMain.Wanted(args) ? new OnlineMain { Name = "Online" } : new RealmMain { Name = "Realm" };
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, land);
            if (Array.IndexOf(args, "--together") is >= 0 and var run && run + 1 < args.Length) GetTree().Root.CallDeferred(Node.MethodName.AddChild, new DoorRun { Name = "Door run", Dir = args[run + 1], Closes = args.Contains("--closes"), Own = args.Contains("--own"), Far = args.Contains("--far"), New = args.Contains("--new"), Password = Array.IndexOf(args, "--password") is >= 0 and var pw && pw + 1 < args.Length ? args[pw + 1] : "", Join = Array.IndexOf(args, "--join") is >= 0 and var j && j + 1 < args.Length ? args[j + 1] : null });
            QueueFree();
            return;
        }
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
        AddChild(_gather = new Gather { Name = "Gather" });     // before the scenery, which tells it of every tree and rock it plants
        AddChild(_scenery = new Scenery { Name = "Scenery" });
        AddChild(_houses = new Houses { Name = "Houses" });
        AddChild(_built = new Built { Name = "Built" });
        AddChild(_crowd = new Crowd { Name = "Crowd" });
        AddChild(_player = new Player { Name = "Player", Position = V(Arrival) });
        _player.Ladders = _houses.Ladders = _built.Ladders = _ladders;
        AddChild(_hud = new Hud { Name = "Hud" });
        _hud.Command = Do;
        _hud.SetParts(_built.Parts);
        _keeps = shots == null && !selftest;
        if (_keeps) _built.Load();
        Settle();
        StartFray();
        _rig.Moved = () => { if (_follow >= 0) Follow(-1); };
        _rig.Jump(V(Map.Market), 190, 0.5f, false);

        _maker.Skip(6);     // open at first light
        Take(_maker.Next());
        _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking, _building);
        if (shots != null) { _shots = true; RunShots(shots, only); }
        if (selftest) { _testing = true; SelfTest(); }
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
    /// <summary>
    /// The next hour is worked out as late as it can be: this many seconds before it is wanted, or half the hour
    /// when hours fly by. What the player does in the hour on screen, such as bringing down a troll of a band that
    /// is about to strike, is then part of the world the next hour starts from.
    /// </summary>
    const double QueueLead = 1.5;

    /// <summary>Makes an hour the one on screen. Only called while the simulation thread is idle.</summary>
    void Take(Frame f)
    {
        _frame = f;
        _news.AddRange(f.News);
        if (_news.Count > 7) _news.RemoveRange(0, _news.Count - 7);
        if (f.DiaryOf == _follow) foreach (var line in f.Diary) _diary.Add($"{f.Hour:00}:00  {line}");
        if (_diary.Count > 8) _diary.RemoveRange(0, _diary.Count - 8);
        _scenery.UpdateHouses(f);
        RestTo(f);
        Meet(f);
        Heed(f);
        if (f.Day != _dayKnown) { _dayKnown = f.Day; _gather.NewDay(f.Day); }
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
                _next = null;
                _afterSkip?.Invoke();
                _afterSkip = null;
            }
        }
        else if (!_shots && !_broken)
        {
            if (_next is { IsFaulted: true }) Broke(_next.Exception);       // and nothing more is asked of a world that broke half way
            else Play(delta);
        }

        _framesDrawn++;
        Present(delta);
    }

    /// <summary>Moves the hour on screen along, asks for the next one shortly before it is needed, and takes it when this one is over.</summary>
    void Play(double delta)
    {
        if (!_paused) _hourPart += delta / SecondsPerHour[_speed];
        if (_next == null && _hourPart >= 1 - Math.Min(0.5, QueueLead / SecondsPerHour[_speed])) Queue();
        // While time stands still the hour does not turn, even if it had just run out.
        if (_hourPart < 1 || _paused) return;
        if (_next is { IsCompleted: true, IsFaulted: false })
        {
            var ready = _next.Result;
            _next = null;
            Take(ready);
            _hoursPlayed++;
            _hourPart = Math.Min(_hourPart - 1, 0.25);
        }
        else _hourPart = 1;     // the next hour is not worked out yet: everyone waits where they arrived
    }

    /// <summary>Carries the player's own fight on, then shows everyone and everything as they are at this moment.</summary>
    void Present(double delta)
    {
        Fraying(_shots ? 0 : (float)delta);
        _crowd.Draw(_frame, _hourPart, _time, Grow, _follow, _rig.Cam.GlobalPosition, SecondsPerHour[_speed], _walking ? _player.Feet : null, _hidden, _extras);
        if (_walking)
        {
            // A blow on its way roots whoever swings it, and so does lying on the ground.
            if (Rooted) _player.Goal = null;
            _player.Step((float)delta, Rooted ? Vector3.Zero : Wish(), Input.IsKeyPressed(Key.Shift));
            _rig.Goal = _player.Shown + new Vector3(0, 1.1f, 0);
            _houses.SetPlayer(_player.Feet);
            if (_building && !_shots && !_testing) PointAt(GetViewport().GetMousePosition());
        }
        else if (_follow >= 0 && _crowd.FollowAt is { } at) _rig.Goal = new Vector3(at.X, 0, at.Z);
        float hour = _frame.Hour + (float)_hourPart;
        _rig.SetTime(hour);
        _scenery.SetTime(_rig.Day);
        _houses.SetTime(hour % 24, _rig.Day);
        _houses.Look(_rig.Cam, (float)delta);
        _built.Look(_walking ? _player.Feet : null, (float)delta);
        _scenery.ThinLeaves(_walking ? _player.Feet : null, _rig.Dist);
        // While screenshots are taken nothing moves on by itself: each picture sets the pose it wants.
        _gather.Look(_walking ? _player.Feet : null, _shots ? 0 : (float)delta);
        Toiling(_shots ? 0 : (float)delta);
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
        // Whoever leaves while struck down has come round first, on the market square, and goes up from there.
        if (!on && _down >= 0) ComeRound();
        _walking = on;
        _rig.OnFoot = on;
        // Down among the townsfolk the world goes at the pace of someone walking. Back above, it goes as fast as it did.
        if (on) { _paceAbove = _speed; _speed = 0; }
        else if (_speed == 0) _speed = _paceAbove;
        if (on)
        {
            Follow(-1);
            _rig.Tactical = false;
            // For now, stepping down sets the player where the view above was looking, if that is some way from where
            // they stood. The game itself is to have no fast travel: this stands in for the journey while there is
            // little on the road to meet.
            var look = new Vector3(_rig.Goal.X, 0, _rig.Goal.Z);
            if (!_shots && !_testing && look.DistanceTo(new Vector3(_player.Feet.X, 0, _player.Feet.Z)) > 60 && CanStandAt(look))
            {
                _player.Teleport(look);
                _houses.SetPlayer(look);
                _houses.MakeSolid();
            }
            _rig.Fly(_player.Feet + new Vector3(0, 1.1f, 0), 24);
        }
        else
        {
            Build(false);
            StopWork(null);
            CloseTrade();
            StopTask(); ClosePage(); _hud.SetWay(null);
            EndFray();
            _hud.SetPrompt(null);
            _player.Goal = null;
            _houses.SetPlayer(null);
            _rig.Fly(new Vector3(_player.Feet.X, 0, _player.Feet.Z), Mathf.Max(_rig.GoalDist, 150));
        }
        ShowModes();
    }

    void ShowModes()
    {
        _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking, _building);
        _hud.SetBuild(_building, _built.Part, _built.Floor);
        _hud.SetPack(_walking ? _settler : null);
        _hud.SetPrice(_built.Part, _settler, _free);
    }

    /// <summary>Takes a building piece in hand, or puts it away. Building is done on foot.</summary>
    void Build(bool on)
    {
        if (on == _building) return;
        if (on) { Walk(true); _player.Goal = null; StopWork(null); CloseTrade(); StopTask(); ClosePage(); if (_arm != Arm.None) TakeUp(Arm.None, false); }
        _building = _built.Building = on;
        ShowModes();
    }

    /// <summary>Points the builder's hand along the line from the eye through a spot on the screen.</summary>
    void PointAt(Vector2 mouse) => _built.Point(_rig.Cam.ProjectRayOrigin(mouse), _rig.Cam.ProjectRayNormal(mouse), _player.Feet);

    /// <summary>Writes down what stands, after a piece has gone up or come down.</summary>
    /// <summary>Writes down what is built and, with it, what the builder carries, so that the two never tell different stories.</summary>
    void Keep() { if (_keeps) { _built.Save(); KeepSettler(); } }

    /// <summary>Puts the player somewhere at once, with the houses round about already solid.</summary>
    void Place(Vector3 feet, float? distance = null, float? yaw = null)
    {
        _player.Teleport(feet);
        _houses.SetPlayer(feet);
        _houses.MakeSolid();
        _rig.Jump(feet + new Vector3(0, 1.1f, 0), distance ?? _rig.GoalDist, yaw ?? _rig.Yaw, false);
    }

    /// <summary>A spot to stand at a tree or a rock, close enough to work it and clear of its neighbours. For the self-test and the screenshots.</summary>
    Vector3? StandBy(Gather.Standing thing)
    {
        for (int k = 0; k < 8; k++)
        {
            var spot = thing.At + new Vector3(Mathf.Cos(k * Mathf.Pi / 4), 0, Mathf.Sin(k * Mathf.Pi / 4)) * (thing.Girth + 0.7f);
            if (_gather.Nearest(spot, 0.75f) == thing) return new Vector3(spot.X, 0, spot.Z);
        }
        return null;
    }

    /// <summary>The simulation threw. Its world may be half changed, so nothing steps it again.</summary>
    void Broke(Exception? error)
    {
        GD.PrintErr(error?.ToString());
        _broken = true; _paused = true; _next = null;
        _hud.Flash(Stopped);
        _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking, _building);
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
        // Struck down, there is nothing to be done until they come round.
        if (_down >= 0 && (what is "build" or "use" or "strike" || what.StartsWith("arm") || what.StartsWith("trade") || what.StartsWith("own") || what.StartsWith("part"))) return;
        switch (what)
        {
            case "pause": _paused = !_paused; break;
            case "speed0" or "speed1" or "speed2" or "speed3": _speed = what[^1] - '0'; _paused = false; break;
            case "tactical": _rig.Tactical = !_rig.Tactical; break;
            case "walk": Walk(!_walking); break;
            case "town": Walk(false); Follow(-1); _rig.Fly(V(Map.Market), 420); break;
            case "woods": Walk(false); Follow(-1); _rig.Fly(V(Map.WoodYard), 130); break;
            case "quarry": Walk(false); Follow(-1); _rig.Fly(V(Map.QuarryYard), 130); break;
            case "use": UseNearest(); break;
            case "free": _free = !_free; _packShown = _packKept = -1; break;      // shown and saved afresh
            case "camp": Walk(false); Follow(-1); _rig.Fly(V(Map.Camp), 520); break;
            case "gate": Walk(false); Follow(-1); _rig.Fly(V(StrikeSpot()), 150); break;
            case "arm": TakeUp((Arm)(((int)_arm + 1) % Combat.Weapons.Length)); break;
            case "strike": Strike(_player.Facing); break;
            case "band": Walk(false); FindBand(); break;
            case "unfollow": Follow(-1); break;
            case "someone":
                if (_crowd.SeenIds.Count > 0) Follow(_crowd.SeenIds[(int)(GD.Randi() % (uint)_crowd.SeenIds.Count)]);
                break;
            case "day": case "month": case "year":
                // The same rules run, only unwatched: what is there afterwards was built and worn in the meantime.
                Walk(false);
                _hud.Flash(what == "day" ? "A day goes by." : what == "month" ? "A month goes by. This takes a few seconds." : "A year goes by. This takes a little while.");
                StartSkip(24 * (what == "day" ? 1 : what == "month" ? 30 : World.DaysPerYear), null, () => _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking, _building));
                break;
            case "attack":
                Walk(false);
                StartSkip(24 * 400, w => w.Bands.Any(b => b.State == BandState.Marching && b.Goal != BandGoal.HoldBridge && b.HoursLeft <= 3),
                    () =>
                    {
                        if (_speed > 2) _speed = 2;
                        _paused = false;
                        FindBand();
                        if (_frame.Bands.Length > 0) _hud.Flash("A warband is three hours' march from where it means to strike. East gate shows the place: Tab there to stand with the town.");
                        _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking, _building);
                    });
                break;
            case "build": Build(!_building); break;
            case "turn": _built.Turns++; break;
            case "floor+": _built.Floor = Math.Min(Lots.TopFloor, _built.Floor + 1); break;
            case "floor-": _built.Floor = Math.Max(0, _built.Floor - 1); break;
            case "undo": if (_built.Undo() is { } back) Reclaim(back); else _hud.Flash("Nothing of yours is left to take back."); break;
            default:
                if (what.StartsWith("part:")) { _built.Part = _built.Parts.Find(p => p.Piece == what[5..]) ?? _built.Part; _built.Turns = 0; }
                else if (what.StartsWith("trade:")) Trade(what[6..]);
                else if (what.StartsWith("own:")) Town(what[4..]);
                else if (what.StartsWith("arm:") && Enum.TryParse<Arm>(what[4..], out var arm)) TakeUp(arm);
                break;
        }
        ShowModes();
    }

    void FindBand()
    {
        var bands = _frame.Bands;
        if (bands.Length == 0) { _hud.Flash("No warband is on the road or at a bridge."); return; }
        var band = bands.OrderByDescending(b => (b.State is BandState.Marching or BandState.Forming ? 2 : 0) + (b.Goal != BandGoal.HoldBridge ? 1 : 0)).First();
        Follow(-1);
        _rig.Fly(V(Map.Between(band.From, band.To, _hourPart)), 300);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } click)
        {
            if (click.ButtonIndex == MouseButton.WheelUp) _rig.Zoom(1 / 1.12f);
            else if (click.ButtonIndex == MouseButton.WheelDown) _rig.Zoom(1.12f);
            else if (click.ButtonIndex == MouseButton.Left)
            {
                // The hand is pointed afresh at the click itself: the piece or the mouse may have changed since the last frame.
                if (_building) { PointAt(click.Position); PutPiece(); }
                else if (_walking && _arm != Arm.None) StrikeAt(click.Position);     // with something in hand to fight with, a click is a blow
                else if (!Pick(click.Position) && _walking) WalkTo(click.Position);
            }
            else if (click.ButtonIndex == MouseButton.Right)
            {
                if (_building) { PointAt(click.Position); Reclaim(_built.TakeDown(_player.Feet)); }
                else if (!(_walking && _arm == Arm.SwordAndShield)) { Follow(-1); _player.Goal = null; }      // with a shield, the right button raises it and nothing else
            }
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
                case Key.B: Do(_walking ? "build" : "band"); break;
                case Key.H: Do("town"); break;
                case Key.C: Do("camp"); break;
                case Key.R: Do(_building ? "turn" : "someone"); break;
                case Key.Tab: Do("walk"); break;
                case Key.F: Do("use"); break;
                case Key.J: if (_walking) Do("own:panel"); break;
                case Key.G: Do("arm"); break;
                case Key.V: Do("strike"); break;
                case Key.Escape: Do(_building ? "build" : _page != "" ? "own:close" : "unfollow"); break;
                case Key.Pageup: Do("floor+"); break;
                case Key.Pagedown: Do("floor-"); break;
                case Key.Z: if (key.CtrlPressed && _building) Do("undo"); break;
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
            Check(_speed == 0, "and slows the world to a walking pace");
            var people = Moves.Of("human"); var trolls = Moves.Of("troll");
            Check(Enum.GetValues<Clip>().All(c => people.Length(c) > 0 && trolls.Length(c) > 0), "people and trolls have every movement, from the art thread's poses");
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
            // Sent to one end of a ladder, the player takes it, and is let go at the other end.
            async Task<bool> Ladder(Vector3 end, float height)
            {
                // A crooked tower's ladders are not quite where its plan has them: the click goes on the ladder's own end, as a player's would.
                if (_ladders.Near(end, false, 0.9f) is { } up && height > end.Y) end = up.Foot;
                else if (_ladders.Near(end, true, 0.9f) is { } down) end = down.Top;
                _player.Goal = end;
                for (double until = _time + 9; _time < until && (_player.Climbing || Mathf.Abs(_player.Feet.Y - height) > 0.3f);) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await Wait(0.2);
                if (_player.Climbing || Mathf.Abs(_player.Feet.Y - height) >= 0.3f) GD.Print($"selftest      ladder toward {end:0.00} for height {height:0.00}: feet {_player.Feet:0.00}, climbing {_player.Climbing}, goal {_player.Goal}; ladders near: {string.Join(" | ", _ladders.All.Where(l => l.Top.DistanceTo(end) < 5 || l.Foot.DistanceTo(end) < 5).Select(l => $"foot {l.Foot:0.00} top {l.Top:0.00} off {l.Off:0.00}"))}");
                return !_player.Climbing && Mathf.Abs(_player.Feet.Y - height) < 0.3f;
            }
            if (_houses.Visit("home_2", V(new Point(150, 60)), 3) is { } spots)
            {
                Place(spots.BehindBackWall); await Wait(0.5);
                Check(_houses.SolidCount > 0, $"houses near the player can be touched: {_houses.SolidCount} of them");
                bool through = await WalkTo(spots.Room, 3, true);
                Check(!through, "a wall stops the player");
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
            // Building by hand: a hut goes up piece by piece on open ground, and is then walked through like any house.
            var open = OpenGround();
            var (up, refused) = Hut(open.X, open.Z);
            Check(up > 60 && refused == 0, $"a hut goes up by hand on open ground: {up} pieces, {refused} refused");
            var taken = V(TownPlan.Plots[3].At);
            Check(!_built.PutAt("floor_plank", taken.X, taken.Z) && !_built.PutAt("floor_plank", open.X - 1, open.Z - 1), "nothing can be built on a house of the town, or where a piece already is");
            Place(new Vector3(open.X - 1, 0, open.Z + 6)); await Wait(0.5);
            var lot = _built.Lots.All[^1];
            Vector3 In(float x, float y, float z) => _built.Real(lot, new Vector3(open.X + x - lot.X, y, open.Z + z - lot.Z));
            Check(_built.SolidCount == 1, "what is built by hand can be touched");
            bool blocked = !await WalkTo(In(1, 0, 1), 3, true);
            Check(blocked, "its walls stop the player");
            Place(new Vector3(open.X - 1, 0, open.Z + 6)); await Wait(0.3);
            bool entered = await WalkTo(In(-1, 0, 3.2f) with { Y = 0 }) && await WalkTo(In(-1, 0, 1.4f));
            Check(entered && Mathf.Abs(_player.Feet.Y - Houses.Footing) < 0.1f, $"the player walks in through its door: feet {_player.Feet.Y:0.00} m up");
            bool upstairs = await WalkTo(In(0.9f, 0, -0.5f)) && await WalkTo(In(-1.41f, 3, -0.5f), 12) && await WalkTo(In(-1, 3, 1));
            await Wait(0.3);
            Check(upstairs && Mathf.Abs(_player.Feet.Y - In(-1, 3, 1).Y) < 0.4f, $"and up its stairs: feet {_player.Feet.Y:0.00} m up, upper floor {In(-1, 3, 1).Y:0.00}");
            Do("build");
            _built.Part = _built.Parts.Find(p => p.Piece == "bed"); _built.Floor = 1;
            var spot = In(1.25f, 3, -0.8f);
            _built.Point(spot + new Vector3(0, 8, 0), Vector3.Down, _player.Feet);
            await Wait(0.2);
            int standing = _built.Lots.Count;
            Check(_building && _built.Aimed != null && _built.Put() && _built.Lots.Count == standing + 1, "in build mode a bed is put down upstairs");
            _built.Part = _built.Parts.Find(p => p.Piece == "barrel");
            _built.Point(_player.Feet + new Vector3(0.1f, 8, 0.1f), Vector3.Down, _player.Feet);
            Check(_built.Problem is { } why && why.Contains("standing") && !_built.Put(), $"nothing can be put down where the builder stands: {_built.Problem}");
            _built.Point(spot + new Vector3(0, 8, 0), Vector3.Down, _player.Feet);
            Check(_built.TakeDown(_player.Feet) != null && _built.Undo() != null && _built.Lots.Count == standing - 1, "pieces come down again, by hand and by taking back the last");
            var again = Lots.Load(_built.Lots.Save());
            Check(again.Count == _built.Lots.Count, "what is built can be written down and read back");
            Do("build");
            Check(!_building, "the piece in hand is put away");

            // The angled pieces: a house with a cut corner, a hipped roof, stairs up the outside and a balcony, beside
            // an open shed under a low roof, in a fenced yard.
            var cut = OpenGround(6);
            var (angled, turnedAway) = Angled(cut.X, cut.Z);
            Check(angled >= 95 && turnedAway == 0, $"a house with a cut corner, a hipped roof and outside stairs goes up by hand: {angled} pieces, {turnedAway} refused");
            if (_built.Lots.Near(cut.X - 3, cut.Z - 1, 0) is { } stands)
            {
                var own = stands.Lot;
                Vector3 On(float x, float y, float z) => _built.Real(own, new Vector3(cut.X + x - own.X, y, cut.Z + z - own.Z));
                Place(On(-4.65f, 0, -3.4f) with { Y = 0 }); await Wait(0.5);
                bool landing = await WalkTo(On(-4.65f, 0, -2.4f) with { Y = 0 }) && await WalkTo(On(-4.65f, 3, 1), 12);
                await Wait(0.3);
                Check(landing && Mathf.Abs(_player.Feet.Y - On(-4.65f, 3, 1).Y) < 0.4f, $"the player climbs its outside stairs: feet {_player.Feet.Y:0.00} m up, landing {On(-4.65f, 3, 1).Y:0.00}");
                bool through = await WalkTo(On(-3, 3, 1)) && await WalkTo(On(-1, 3, 1));
                bool onto = through && await WalkTo(On(-1, 3, 2.7f));
                await Wait(0.3);
                Check(onto && Mathf.Abs(_player.Feet.Y - On(-1, 3, 2.7f).Y) < 0.4f, $"and goes in at the upper door and out onto the balcony: feet {_player.Feet.Y:0.00} m up");
                // The cut corner is a wall like any other: from the room, the way out across it is shut.
                bool held = await WalkTo(On(-1, 3, 1)) && await WalkTo(On(1, 3, -1)) && !await WalkTo(On(2.2f, 3, 2.2f), 3, true);
                Check(held && _player.Feet.Y > On(1, 3, -1).Y - 0.4f, "and the diagonal wall across the corner keeps them in");
                // Out at the back door, and down the flight that climbs the other way.
                bool down = await WalkTo(On(1, 3, -1)) && await WalkTo(On(1, 3, -2.65f)) && await WalkTo(On(-2.7f, 0, -2.65f) with { Y = 0 }, 12);
                await Wait(0.3);
                Check(down && Mathf.Abs(_player.Feet.Y) < 0.4f, $"and leaves by the back door, down the stairs that climb the other way: feet {_player.Feet.Y:0.00} m up");
                // Indoors again, in the back room: up the ladder put there by hand, through the hatch in the floor above, and down.
                Place(On(-2.3f, 0, -0.3f)); await Wait(0.4);
                bool rungs = await Ladder(On(-3.5f, 0, -0.3f), On(-3.5f, 3, -0.5f).Y);
                Check(rungs, $"a ladder built by hand is climbed through the hatch over it: feet {_player.Feet.Y:0.00} m up");
                rungs = rungs && await Ladder(On(-3.5f, 3, -1.3f), On(-3.5f, 0, -0.3f).Y);
                Check(rungs, $"and climbed down again: feet {_player.Feet.Y:0.00} m up");
            }
            else Check(false, "the angled house stands where it was put");
            // The townsfolk draw up their own houses: low ones and tall ones, each put together from the same pieces.
            string[] shapes = { "home_1", "home_2" };
            Check(shapes.All(s => _houses.Count(s) > 0), $"the townsfolk have built houses of their own drawing: {string.Join(", ", shapes.Append("home_3").Select(s => $"{_houses.Count(s)} {s}"))}");
            Check(_houses.Furnished > 0, $"their houses are furnished inside: {_houses.Furnished} beds, tables and the like");

            // The town's own buildings: a market hall on the square, a chapel facing it, towers, waystations, mills and barns.
            string[] marks = { "market_hall", "chapel", "watchtower", "waystation", "windmill", "barn" };
            Check(marks.Select(_houses.Count).SequenceEqual(new[] { 1, 1, TownPlan.Gates.Length + 2, 2, 3, 14 }), $"the town has its landmarks: {string.Join(", ", marks.Select(m => $"{_houses.Count(m)} {m}"))}");
            var square = V(Map.Market);
            Vector3? Hall(float x, float y, float z) => _houses.Spot("market_hall", square, new Vector3(x, y, z));
            if (Hall(1, 0, 4.5f) is { } hallFront && Hall(1, 0, 0.8f) is { } underHall && Hall(4.65f, 0, 3.6f) is { } hallStairs && Hall(4.65f, 3, -1) is { } hallLanding && Hall(3, 3, -1) is { } hallRoom)
            {
                Place(hallFront with { Y = 0 }); await Wait(0.3);
                bool atHall = await WalkTo(underHall with { Y = 0 });
                await Wait(0.3);
                Check(atHall && _houses.Inside >= 0, "the market hall is open underneath: the player walks in between its posts");
                atHall = await WalkTo(hallFront with { Y = 0 }) && await WalkTo(hallStairs with { Y = 0 }) && await WalkTo(hallLanding, 12);
                Check(atHall && Mathf.Abs(_player.Feet.Y - hallLanding.Y) < 0.4f, $"and climbs the stairs up its end: feet {_player.Feet.Y:0.00} m up, landing {hallLanding.Y:0.00}");
                atHall = atHall && await WalkTo(hallRoom);
                await Wait(0.3);
                Check(atHall && _houses.Inside >= 0 && _player.Feet.Y > hallRoom.Y - 0.4f, "and goes in at the door to the room above the market");
            }
            else Check(false, "the market hall stands on the square");
            // Up the watchtower inside the east gate, ladder by ladder, out onto its lookout, and down again.
            var byGate = V(TownPlan.Gate(0));
            Vector3 Tower(float x, float y, float z) => _houses.Spot("watchtower", byGate, new Vector3(x, y, z)) ?? Vector3.Zero;
            if (_houses.Count("watchtower") > 0)
            {
                Place(Tower(0, 0, 3) with { Y = 0 }); await Wait(0.5);
                bool climbed = await WalkTo(Tower(0.2f, 0, 0.4f));
                float lookout = Tower(-0.5f, 9, 0.5f).Y;
                climbed = climbed && await Ladder(Tower(-0.5f, 0, 0.7f), Tower(0.25f, 3, -0.5f).Y) && await Ladder(Tower(0.5f, 3, -0.7f), Tower(0.5f, 6, -0.5f).Y) && await Ladder(Tower(-0.5f, 6, 0.7f), lookout);
                Check(climbed, $"the player climbs the three ladders of the watchtower by the east gate: feet {_player.Feet.Y:0.00} m up, lookout {lookout:0.00}");
                bool out9 = climbed && await WalkTo(Tower(0.25f, 9, 0.3f)) && await WalkTo(Tower(0, 9, 1.55f));
                await Wait(0.3);
                Check(out9 && Mathf.Abs(_player.Feet.Y - lookout) < 0.4f, $"and steps out onto the balcony round its top: feet {_player.Feet.Y:0.00} m up");
                bool back = out9 && await WalkTo(Tower(0.25f, 9, 0.3f)) && await Ladder(Tower(-0.5f, 9, -0.3f), Tower(-0.5f, 6, 0.7f).Y) && await Ladder(Tower(0.5f, 6, 0.3f), Tower(0.5f, 3, -0.7f).Y) && await Ladder(Tower(-0.5f, 3, -0.3f), Tower(-0.5f, 0, 0.7f).Y);
                Check(back, $"and comes down again by the hatches: feet {_player.Feet.Y:0.00} m up");
            }
            else Check(false, "a watchtower stands inside the east gate");
            if (_houses.Visit("chapel", square) is { } chapel)
            {
                Place(chapel.Street); await Wait(0.3);
                bool inChapel = await WalkTo(chapel.Doorstep) && await WalkTo(chapel.Hall) && await WalkTo(chapel.Room);
                await Wait(0.3);
                Check(inChapel && _houses.Inside >= 0, "the chapel's doors stand open and the player walks in");
                int graves = _built.Common.All.Sum(lot => lot.Pieces.Count(p => p.Piece is "gravestone" or "grave_cross"));
                Check(graves == Graves, $"and it has its graveyard beside it: {graves} graves");
                // The ground it stands on is the town's: nobody builds against it.
                Do("build");
                _built.Part = _built.Parts.Find(p => p.Piece == "floor_plank"); _built.Floor = 0;
                _built.Point(chapel.Doorstep + new Vector3(0, 8, 0), Vector3.Down, _player.Feet);
                Check(_built.Problem is { } no && no.Contains("chapel") && !_built.Put(), $"nothing can be built on the town's ground by the chapel: {_built.Problem}");
                Do("build");
            }
            else Check(false, "there is a chapel to visit");

            // A working day: fell a tree and saw it, quarry a rock and dress the stone, sell at the market, and build with what was made.
            async Task<bool> Work(double most)
            {
                for (double until = _time + most; _toil != Toil.None && _time < until;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                return _toil == Toil.None;
            }
            var world = _maker.World;
            var yard = V(Map.WoodYard);
            if (_gather.Find(yard, 70, true) is { } oak && StandBy(oak) is { } atTree)
            {
                int logs = _settler.Has(Stuff.Log), down = _gather.Down, level = _settler.Practice[(int)Calling.Resources];
                Place(atTree); await Wait(0.4);
                Check(_use == Use.Fell && _useOn == oak, $"standing at a tree, F would fell it: {_use}");
                Do("use");
                Check(_toil == Toil.Fell && _player.Held == Tool.Axe, "F takes up the axe");
                bool done = await Work(25);
                int got = _settler.Has(Stuff.Log) - logs;
                Check(done && oak.Down && _gather.Down == down + 1 && got == Labour.LogsIn(oak.Size), $"the tree comes down and its logs are in the pack: {got} logs from a tree of size {oak.Size:0.0}");
                Check(_player.Held == Tool.Axe, "the last swing is seen through with the axe still in hand");
                await Wait(0.8);
                Check(_player.Held == Tool.None, "and then the axe is put away");
                Check(_settler.Practice[(int)Calling.Resources] == level + Labour.FellPractice, "felling is practice in the Resources profession");
                await Wait(0.3);
                Check(_useOn != oak, "a felled tree cannot be felled again");

                Place(new Vector3(yard.X - 3, 0, yard.Z + 0.4f)); await Wait(0.4);
                int planks = _settler.Has(Stuff.Plank), sawing = _settler.Has(Stuff.Log);
                Check(_use == Use.Saw, $"at the yard's sawhorse, F would saw: {_use}");
                Do("use");
                done = await Work(30);
                Check(done && _settler.Has(Stuff.Log) == 0 && _settler.Has(Stuff.Plank) == planks + sawing * Labour.PlanksPerLog, $"the logs are sawn into planks: {sawing} logs made {_settler.Has(Stuff.Plank) - planks} planks");
            }
            else Check(false, "there is a tree to fell by the sawyers' yard");

            var masons = V(Map.QuarryYard);
            if (_gather.Find(V(Map.Quarry), 90, false) is { } rock && StandBy(rock) is { } atRock)
            {
                int stone = _settler.Has(Stuff.Stone);
                Place(atRock); await Wait(0.4);
                Check(_use == Use.Quarry && _useOn == rock, $"standing at a rock, F would quarry it: {_use}");
                Do("use");
                Check(_player.Held == Tool.Pick, "F takes up the pick");
                for (double until = _time + 20; _settler.Has(Stuff.Stone) < stone + 2 * Labour.StonePerLoad && _toil != Toil.None && _time < until;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Do("use");      // F again puts the pick down
                Check(_toil == Toil.None && _settler.Has(Stuff.Stone) >= stone + Labour.StonePerLoad && rock.Left < 1, $"the rock gives stone and is the smaller for it: {_settler.Has(Stuff.Stone) - stone} stone, {rock.Left:0.00} of the rock left");

                Place(new Vector3(masons.X - 3, 0, masons.Z + 0.6f)); await Wait(0.4);
                int blocks = _settler.Has(Stuff.Block), rough = _settler.Has(Stuff.Stone);
                Check(_use == Use.Dress, $"at the masons' bench, F would dress stone: {_use}");
                Do("use");
                bool done = await Work(40);
                Check(done && _settler.Has(Stuff.Stone) == 0 && _settler.Has(Stuff.Block) == blocks + rough * Labour.BlocksPerStone, $"the stone is dressed into blocks: {_settler.Has(Stuff.Block) - blocks} blocks");
            }
            else Check(false, "there is a rock to quarry at the old quarry");

            Place(V(Scenery.StallFront(5))); await Wait(0.4);
            Check(_use == Use.Trade, $"at a market stall, F would trade: {_use}");
            Do("use");
            Check(_stall == 5 && _hud.Trading && _wood != null, $"the stall opens and a stallholder is there: {_wood?.Name}");
            long coins = _settler.Coins; int pairs = _settler.Has(Stuff.Plank) / 2;
            Do("trade:sell:Plank:1");
            Check(_settler.Coins > coins && _settler.Has(Stuff.Plank) / 2 == pairs - 1, $"two planks are sold to them for {_settler.Coins - coins} coins");
            long whole; lock (_gate) whole = world.CountCoins();
            Check(whole == world.CoinsAtStart, "and every coin in the world is still accounted for");
            Do("trade:close");
            Check(_stall < 0 && !_hud.Trading, "the stall is left");

            // Building now uses what is in the pack, and gives it back when a piece comes down.
            Place(new Vector3(open.X - 1, 0, open.Z + 9)); await Wait(0.3);
            Do("build");
            _built.Part = _built.Parts.Find(p => p.Piece == "floor_plank"); _built.Floor = 0;
            var plot = new Vector3(open.X - 5, 0, open.Z + 11);
            _built.Point(plot + new Vector3(0, 8, 0), Vector3.Down, _player.Feet);
            int had = _settler.Has(Stuff.Plank), cost = _built.Part!.Planks;
            PutPiece();
            Check(_settler.Has(Stuff.Plank) == had - cost && cost > 0, $"a floor uses up {cost} planks from the pack");
            _built.Point(plot + new Vector3(0, 8, 0), Vector3.Down, _player.Feet);
            Reclaim(_built.TakeDown(_player.Feet));
            Check(_settler.Has(Stuff.Plank) == had, "and taking it down gives them back");
            _settler.Spend(Stuff.Plank, _settler.Has(Stuff.Plank));
            _built.Point(plot + new Vector3(0, 8, 0), Vector3.Down, _player.Feet);
            int stood = _built.Lots.Count;
            PutPiece();
            Check(_built.Lots.Count == stood, "with no planks in the pack, nothing goes up");
            Do("free");
            PutPiece();
            Check(_free && _built.Lots.Count == stood + 1, "unless building is set free");
            Do("free");
            _built.Point(plot + new Vector3(0, 8, 0), Vector3.Down, _player.Feet);
            Reclaim(_built.TakeDown(_player.Feet));
            Check(!_free && _built.Lots.Count == stood && _settler.Has(Stuff.Plank) == 0, "a piece that cost nothing gives nothing back, even with free building off again");
            Do("build");

            await TownTest(Check, Wait, open);

            // A fight. Troll warriors are fetched to open ground at the edge of town, as if they had walked there from the camp.
            Place(new Vector3(open.X - 1, 0, open.Z + 18)); await Wait(0.3);
            var here = new Point(_player.Feet.X, -_player.Feet.Z);
            int[] warriors;
            lock (_gate) warriors = world.People.Where(p => p.Alive && p.Side == LivingWorld.Sim.Side.Trolls && p.Job == Job.Warrior).Take(2).Select(p => p.Id).ToArray();
            bool timed = warriors.Length == 2;
            foreach (var w in Combat.Weapons)
                if (w.Arm != Arm.None) { var (clip, share) = SwingOf(w.Arm); timed &= Mathf.Abs(Moves.HitAt(clip) / share - (float)w.LandsAt) < 0.01f; }
            Check(timed, "every blow lands at the moment the art shows it landing");
            // The way they come from must be clear of walls: the first of eight ways round that is.
            double toward = -1;
            for (int k = 0; k < 8 && toward < 0; k++)
                if (Clear(here, new Point(here.X + 9 * Math.Cos(k * Math.PI / 4), here.Y + 9 * Math.Sin(k * Math.PI / 4)))) toward = k * Math.PI / 4;
            Check(toward >= 0, "there is open ground to fight on");
            Point Off(double metres) => new(here.X + metres * Math.Cos(toward), here.Y + metres * Math.Sin(toward));
            if (warriors.Length == 2 && toward >= 0)
            {
                Do("arm");
                Check(_arm == Arm.Spear && _player.Held == Tool.Spear && _hud.InHand.Arm == Arm.Spear, "G takes up a spear");
                _player.Face(V(Off(1)) with { Y = _player.Feet.Y });
                bool came = _fray.Join(warriors[0], Off(7), toward + Math.PI);
                _hidden.Add(warriors[0]);
                long purse = _settler.Coins;
                int blows = 0;
                // Standing their ground, and thrusting whenever the troll is within the spear's reach and the thrust
                // will land before its club can: it works, and it costs a blow or two. Timed like this the fight goes
                // the same way on a slow computer as on a quick one.
                var spear = Combat.Of(Arm.Spear);
                for (double until = _time + 40; _time < until && _fray.Find(warriors[0]) is { } foe;)
                {
                    if (!_fray.Swinging && _fray.Winded <= 0 && Map.Distance(foe.At, here) <= spear.Reach - 0.05 && foe.ClubIn(here) > spear.Seconds * spear.LandsAt + 0.08)
                    {
                        Do("strike");
                        if (_fray.Swinging) blows++;
                    }
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                for (double until = _time + 2; _time < until && _toTell.Count > 0;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                bool dead;
                lock (_gate) dead = !world.People[warriors[0]].Alive;
                Check(came && dead && _felled.Contains(warriors[0]) && _fray.Foes.Count == 0, $"a troll that comes for the player is brought down with the spear: {blows} thrusts, and the player has {_settler.Health} of 100 left");
                Check(_settler.Coins == purse + World.TrollBounty, $"the town pays for it: {_settler.Coins - purse} coins");
                lock (_gate) whole = world.CountCoins();
                Check(whole == world.CoinsAtStart, "and every coin in the world is still accounted for");
                await Wait(0.2);
                Check(_extras.Any(x => x.Id == warriors[0] && x.Clip == Clip.Fall), "the troll lies where it fell");

                _settler.Restore(100);
                Do("arm:SwordAndShield");
                Check(_arm == Arm.SwordAndShield && _player.Held == Tool.Sword, "the sword comes with its shield");
                _guardAsked = true;
                _fray.Join(warriors[1], Off(5), toward + Math.PI);
                _hidden.Add(warriors[1]);
                for (double until = _time + 15; _time < until && _settler.Health == 100;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                int through = 100 - _settler.Health;
                Check(through > 0 && through < Combat.TrollHarm / 3, $"a raised shield takes most of a blow: {through} of {Combat.TrollHarm} gets through");
                _guardAsked = false;

                _settler.Restore(Combat.TrollHarm - 4);     // the next blow will be one too many
                await Wait(0.1);
                Check(_player.Wounded, "badly hurt, the player limps");
                int carried = _settler.Weight;
                purse = _settler.Coins;
                for (double until = _time + 15; _time < until && _down < 0;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Check(_down >= 0 && _settler.Health == 0, "a blow too many strikes the player down");
                await Wait(DarkSeconds + 0.6);
                var woke = _player.Feet - V(Arrival);
                Check(_down < 0 && _settler.Health == Combat.WakesWith && new Vector2(woke.X, woke.Z).Length() < 2 && _fray.Foes.Count == 0, $"they come round on the market square, badly hurt: health {_settler.Health}");
                Check(_settler.Weight == carried && _settler.Coins == purse, "with everything they carried");
                _settler.Restore(100);
                Do("arm:None");
                Check(_arm == Arm.None && _player.Held == Tool.None, "what was in hand is put away");
            }

            Do("walk");
            await Wait(0.2);
            Check(!_walking && _houses.SolidCount == 0, "back above the town, the houses are let go");
            Check(_speed == 1, "and the world goes at the pace it had");

            _rig.Jump(V(Map.Market), 190, 0.5f, false);
            Do("speed3");
            await Wait(10);
            Check(_hoursPlayed >= 1, $"time runs: {_hoursPlayed} hours played in 10 s at the fastest pace");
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

            // The middle of the day at the market, where the crowd is thickest: what the round figures cost.
            Do("unfollow"); Do("speed3");
            for (double until = _time + 90; _time < until && !(_frame.Hour is >= 10 and <= 15);) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Do("speed0");
            _rig.Jump(V(Map.Market), 70, 0.5f, false);
            await Wait(1);
            drawn = _framesDrawn; since = _time;
            await Wait(3);
            Check(_crowd.RoundCount > 0, $"people near the camera are drawn round and dressed by trade: {_crowd.RoundCount} of them at the market at {_frame.Hour:00}h, {(_framesDrawn - drawn) / Math.Max(0.001, _time - since):0} frames a second");
            Do("speed1");
            Check(true, $"slowest hour took {_slowestHourMs:0} ms to work out; {_framesDrawn / Math.Max(1, _time):0} frames a second here");
        }
        catch (Exception e) { problems.Add(e.ToString()); GD.PrintErr(e.ToString()); }
        GD.Print(problems.Count == 0 ? "selftest passed" : $"selftest failed: {problems.Count} problems");
        GetTree().Quit(problems.Count == 0 ? 0 : 1);
    }

    /// <summary>Open ground at the edge of town: an empty plot well past the ones the town will build on next. On the building grid.</summary>
    /// <param name="further">How many plots further along the same street, each nine metres on: room for a second and a third building.</param>
    Vector3 OpenGround(int further = 0)
    {
        // Common land inside the wall: nowhere near a house plot, a street or a landmark. The town is grown, so it is looked for.
        _open ??= Enumerable.Range(0, 3600).Select(i => new Point(-580 + i % 60 * 20, -580 + i / 60 * 20))
            .Where(p => TownPlan.Radius(p) > 150 && TownPlan.Radius(p) < TownPlan.WallAt(Math.Atan2(p.Y, p.X)) - 40 && TownPlan.LandmarkAt(p, 30) == null && !_houses.OnPlot(p, 24))
            .OrderBy(p => TownPlan.Radius(p)).ToList();
        return V(_open[further % _open.Count]);
    }
    List<Point>? _open;

    /// <summary>
    /// Puts up a small two-storey hut the way a builder would, one piece at a time: stone below, timber above,
    /// a door to the south, stairs in the back corner and a slate roof. For the self-test and the screenshots.
    /// </summary>
    /// <returns>How many pieces went up and how many were refused.</returns>
    (int Up, int Refused) Hut(float x, float z)
    {
        int up = 0, refused = 0;
        void Put(string piece, float px, float pz, int floor = 0, int turns = 0) { if (_built.PutAt(piece, x + px, z + pz, floor, turns)) up++; else { refused++; GD.Print($"hut: {piece} at {px}, {pz} on floor {floor} was refused"); } }
        var sides = new[] { (-1f, 2.2f), (1f, 2.2f), (-1f, -2.2f), (1f, -2.2f), (2.2f, -1f), (2.2f, 1f), (-2.2f, -1f), (-2.2f, 1f) };     // each wall, pointed at from just outside
        for (int floor = 0; floor < 2; floor++)
        {
            foreach (float cx in new[] { -1f, 1f })
                foreach (float cz in new[] { -1f, 1f })
                    if (floor == 0 || cx > 0 || cz > 0) Put("floor_plank", cx, cz, floor);       // the stairs come up through the back corner
            foreach (float px in new[] { -2f, 0, 2 })
                foreach (float pz in new[] { -2f, 0, 2 })
                    if (px != 0 || pz != 0) Put("post_oak", px, pz, floor);
            string wall = floor == 0 ? "wall_stone" : "wall_timber";
            for (int i = 0; i < sides.Length; i++)
            {
                string kind = i == 0 && floor == 0 ? "_door" : i is 1 or 5 || (i == 0 && floor == 1) || (i == 3 && floor == 1) ? "_window" : "";
                Put(wall + kind, sides[i].Item1, sides[i].Item2, floor);
                Put("beam_oak", sides[i].Item1, sides[i].Item2, floor);
            }
        }
        Put("stairs_plank_steep", -0.5f, -0.5f, 0, 1);
        Put("roof_slate_slope_end_l", -1, 1, 2); Put("roof_slate_slope_end_r", 1, 1, 2);
        Put("roof_slate_slope_end_r", -1, -1, 2, 2); Put("roof_slate_slope_end_l", 1, -1, 2, 2);
        Put("roof_ridge", -1, 0.1f, 2); Put("roof_ridge", 1, 0.1f, 2);
        foreach (float gx in new[] { -2.1f, 2.1f }) { Put("gable_timber", gx, 1, 2); Put("gable_timber", gx, -1, 2); }
        Put("chimney_stone", 1, -1, 2);
        Put("barrel", 1.5f, 1.5f); Put("sack", 1.5f, 0.8f); Put("crate", 1.45f, -1.5f);
        Put("table", 0.9f, 1.1f, 1, 2); Put("bench", 0.9f, 0.4f, 1);
        return (up, refused);
    }

    /// <summary>
    /// Puts up a house that uses the angled pieces, as a builder would: two storeys with the south-east corner cut
    /// off at 45 degrees, a hipped slate roof with a dormer, stairs up the outside of the west wall to an upper door
    /// and a second flight, climbing the other way, up the back, a balcony to the south on knee braces, an open shed
    /// under a low thatch roof beside it and a fenced yard in front.
    /// For the self-test and the screenshots.
    /// </summary>
    /// <param name="x">A corner of the grid: the house stands four metres to its west and two to its east.</param>
    /// <returns>How many pieces went up and how many were refused.</returns>
    (int Up, int Refused) Angled(float x, float z)
    {
        int up = 0, refused = 0;
        void Put(string piece, float px, float pz, int floor = 0, int turns = 0) { if (_built.PutAt(piece, x + px, z + pz, floor, turns)) up++; else { refused++; GD.Print($"angled house: {piece} at {px}, {pz} on floor {floor} was refused"); } }
        // Each straight wall, pointed at from just outside: two to the south, one east, three north, two west.
        var sides = new[] { (-3f, 2.2f), (-1f, 2.2f), (2.2f, -1f), (-3f, -2.2f), (-1f, -2.2f), (1f, -2.2f), (-4.2f, -1f), (-4.2f, 1f) };
        string[][] walls =
        {
            new[] { "wall_stone_door_porch", "wall_stone_window_small", "wall_stone", "wall_stone", "wall_stone_window_shuttered", "wall_stone", "wall_stone", "wall_stone_window" },
            new[] { "wall_timber_window_shuttered", "wall_timber_door", "wall_timber_window_tall", "wall_timber", "wall_timber_window_small", "wall_timber_door", "wall_timber_window_wide", "wall_timber_door" },
        };
        for (int floor = 0; floor < 2; floor++)
        {
            foreach (float cx in new[] { -3f, -1f, 1f })
                foreach (float cz in new[] { -1f, 1f })
                    if (cx < 0 || cz < 0) Put(floor == 1 && cx == -3 && cz < 0 ? "floor_plank_hatch" : "floor_plank", cx, cz, floor);     // a hatch over the back room
            Put("floor_plank_corner", 0.4f, 0.4f, floor);        // pointed at anywhere in the cell, it cuts off the house's own corner
            foreach (var (px, pz) in new[] { (-4f, -2f), (-4f, 0f), (-4f, 2f), (-2f, -2f), (-2f, 2f), (0f, -2f), (0f, 2f), (2f, -2f), (2f, 0f) }) Put("post_oak", px, pz, floor);
            for (int i = 0; i < sides.Length; i++)
            {
                Put(walls[floor][i], sides[i].Item1, sides[i].Item2, floor);
                Put("beam_oak", sides[i].Item1, sides[i].Item2, floor);
            }
            Put(floor == 0 ? "wall_stone_diagonal_window" : "wall_timber_diagonal_window", 1, 1, floor);
            Put("beam_oak_diagonal", 1, 1, floor);
        }
        Put("ladder_plank", -3, -1);                             // in the back room, lining itself up with the hatch over it
        Put("stairs_outside", -4, 0, 0, 3);                      // along the west wall, its landing at the upper door
        Put("stairs_outside_r", 0, -2, 0, 2);                    // and the other hand along the back, up to the door at its east end
        Put("balcony_plank", -1, 2.2f, 1);
        Put("brace_oak_knee", -1, 2.2f);                         // under the beam the balcony rests on
        Put("hanging_sign", 2.2f, -1);
        // The roof: a hip at three corners, the cut corner at the fourth, a dormer to the south and a plain slope to the north.
        Put("roof_slate_hip", -3, 1, 2, 3); Put("roof_slate_hip", -3, -1, 2, 2); Put("roof_slate_hip", 1, -1, 2, 1);
        Put("gable_timber_diagonal", 1, 1, 2); Put("roof_slate_hip_chamfer", 1, 1, 2);
        Put("dormer_slate", -1, 1, 2); Put("roof_slate_slope", -1, -1, 2, 2);
        Put("roof_ridge", -1, 0.1f, 2);
        Put("chimney_stone_tall", -1, -1, 2);
        // The shed: three timber walls, open to the south, its low roof falling to the back.
        Put("wall_timber", 5, -2.2f); Put("wall_timber", 7, -2.2f); Put("wall_timber", 3.8f, -1); Put("wall_timber", 8.2f, -1);
        Put("roof_thatch_slope_low", 5, -1, 1, 2); Put("roof_thatch_slope_low", 7, -1, 1, 2);
        Put("gable_timber_low", 4.1f, -1, 1); Put("gable_timber_low", 7.9f, -1, 1);
        Put("log_pile", 5, -1.1f); Put("sawhorse", 7, -0.9f);
        // The yard: a rail fence with a gate along the front, wattle to the west and a hedge to the east.
        Put("fence_rail", -3, 6.1f); Put("fence_gate", -1, 6.1f); Put("fence_rail", 1, 6.1f);
        Put("fence_wattle", -4.1f, 3); Put("fence_wattle", -4.1f, 5);
        Put("hedge", 2.1f, 3); Put("hedge", 2.1f, 5);
        return (up, refused);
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
            Vector3 Home(int house) => V(_frame.Homes[house % _frame.Homes.Length].Place.At);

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
                _crowd.Draw(_frame, 0.5, 0, 1, _follow, _rig.Cam.GlobalPosition, SecondsPerHour[_speed]);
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
                // The newer shapes: a house with a wing, one with a turret, one with a hipped roof, one with stairs up the outside.
                Jump(w => w.Hour == 11);
                int shot = 55;
                foreach (string shape in new[] { "home_1", "home_2", "home_3" })
                {
                    if (_houses.Visit(shape, V(new Point(150, 60))) is not { } stands) { GD.Print($"shot of {shape}: the town has none"); shot++; continue; }
                    float street = Mathf.Atan2(stands.Street.X - stands.Middle.X, stands.Street.Z - stands.Middle.Z);
                    _rig.Jump(stands.Middle with { Y = 3 }, 48, street + 0.55f, false); await Snap($"{shot++}-{shape.Replace('_', '-')}", 0.55);
                }
            }
            if (only is null or "landmarks")
            {
                // The town's own buildings, each from its front: the hall and the chapel at the market, a tower at the
                // east gate and one at the bridge beyond it, the waystation on that road, and a mill and a barn in the fields.
                Jump(w => w.Hour == 11);
                int shot = 66;
                foreach (var (plan, near, away) in new[]
                {
                    ("market_hall", Map.Market, 44f), ("chapel", Map.Market, 50f), ("watchtower", TownPlan.Gate(0), 46f), ("watchtower", Map.EastBridge, 60f),
                    ("waystation", Map.EastBridge, 50f), ("windmill", Map.Farms, 58f), ("barn", Map.Farms, 40f),
                })
                {
                    if (_houses.Stands(plan, V(near)) is not { } stands) { GD.Print($"shot of {plan}: the town has none"); shot++; continue; }
                    _rig.Jump(stands.Middle with { Y = 3 }, away, Mathf.Atan2(stands.Front.X, stands.Front.Z) + 0.5f, false); await Snap($"{shot++}-{plan.Replace('_', '-')}", 0.55);
                }
                _rig.Jump(V(Map.Market), 150, 0.6f, false); await Snap("73-the-market-with-its-hall-and-chapel", 0.6);
                // On foot at the top of the tower by the east gate, out on its balcony.
                if (_houses.Spot("watchtower", V(TownPlan.Gate(0)), new Vector3(0, 9, 1.55f)) is { } balcony)
                {
                    Walk(true);
                    Place(balcony + new Vector3(0, 0.05f, 0), 40, 0.7f); await Snap("74-on-the-watchtower-by-the-east-gate", 0.6);
                    Walk(false);
                }
            }
            if (only is null or "walk")
            {
                Jump(w => w.Hour == 11);
                await Frames(2);
                Walk(true);
                if (_houses.Visit("home_2", V(new Point(150, 60)), 3) is { } spots)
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
            if (only is null or "build")
            {
                Jump(w => w.Hour == 15);
                await Frames(2);
                Walk(true);
                var open = OpenGround();
                Hut(open.X, open.Z);
                // A second one is under way next door: a floor, a few walls, and the next wall in the builder's hand.
                float nx = open.X + 8;
                foreach (float cx in new[] { -1f, 1f }) foreach (float cz in new[] { -1f, 1f }) _built.PutAt("floor_plank", nx + cx, open.Z + cz);
                foreach (float px in new[] { -2f, 0, 2 }) foreach (float pz in new[] { -2f, 0, 2 }) if (px != 0 || pz != 0) _built.PutAt("post_oak", nx + px, open.Z + pz);
                _built.PutAt("wall_timber", nx - 1, open.Z - 2.2f); _built.PutAt("wall_timber_window", nx + 1, open.Z - 2.2f); _built.PutAt("wall_timber", nx + 2.2f, open.Z - 1);
                Place(new Vector3(open.X + 4, 0, open.Z + 4.5f), 44, 0.5f); await Snap("28-a-hut-built-by-hand", 0.5);
                _built.Part = _built.Parts.Find(p => p.Piece == "wall_timber_door");
                Build(true);
                _built.Point(new Vector3(nx + 2.2f, 8, open.Z + 1), Vector3.Down, _player.Feet);
                Place(new Vector3(nx + 1, 0, open.Z + 5.5f), 24, 0.75f); await Snap("29-the-next-piece-in-hand", 0.5);
                Build(false);
                var lot = _built.Lots.All[0];
                Place(_built.Real(lot, new Vector3(open.X + 0.6f - lot.X, 0.05f, open.Z + 0.9f - lot.Z)), 17, 0.6f); await Snap("30-indoors-in-your-own-hut", 0.5);
                // The angled pieces: the house with the cut corner from two sides, and a diagonal wall in the builder's hand.
                var cut = OpenGround(6);
                Angled(cut.X, cut.Z);
                if (_built.Lots.Near(cut.X - 3, cut.Z - 1, 0) is { } stands)
                {
                    var own = stands.Lot;
                    Vector3 On(float x, float y, float z) => _built.Real(own, new Vector3(cut.X + x - own.X, y, cut.Z + z - own.Z));
                    Place(On(-1, 3, 2.7f) + new Vector3(0, 0.05f, 0), 36, 0.55f); await Snap("62-an-angled-house-built-by-hand", 0.5);          // on its balcony
                    Place(On(-4.65f, 3, 1) + new Vector3(0, 0.05f, 0), 32, -1.0f); await Snap("63-its-outside-stairs-and-hipped-roof", 0.5);     // at the top of its stairs
                    Place(On(1.3f, 0, -5) with { Y = 0 }, 40, 2.6f); await Snap("65-the-angled-house-from-behind", 0.5);
                }
                // A third, just begun: a floor with one corner cut, two walls, and the diagonal wall for that corner in hand.
                var begun = OpenGround(10);
                foreach (float cx in new[] { -1f, 1f }) foreach (float cz in new[] { -1f, 1f }) if (cx < 0 || cz < 0) _built.PutAt("floor_plank", begun.X + cx, begun.Z + cz);
                _built.PutAt("floor_plank_corner", begun.X + 1, begun.Z + 1);
                _built.PutAt("wall_timber", begun.X - 1, begun.Z - 2.2f); _built.PutAt("wall_timber_window_tall", begun.X + 1, begun.Z - 2.2f); _built.PutAt("wall_timber", begun.X - 2.2f, begun.Z - 1);
                _built.Part = _built.Parts.Find(p => p.Piece == "wall_timber_diagonal_window");
                Place(new Vector3(begun.X - 1, 0, begun.Z + 4.5f), 24, 0.5f);
                Build(true);
                _built.Point(new Vector3(begun.X + 1, 8, begun.Z + 1), Vector3.Down, _player.Feet);
                await Snap("64-a-diagonal-wall-in-hand", 0.5);
                Build(false);
                Walk(false);
            }
            if (only is null or "town-panel")
            {
                Jump(w => w.Hour == 11);
                await Frames(2);
                Walk(true);
                await TownShots(Snap, Frames);
                Walk(false);
            }
            if (only is null or "work")
            {
                Jump(w => w.Hour == 12);
                await Frames(2);
                Walk(true);
                var yard = V(Map.WoodYard);
                // A tree already down beside the one being felled, so the picture shows the stump, the fall and the axe.
                if (_gather.Find(yard, 70, true) is { } first && StandBy(first) is { } spot)
                {
                    Place(spot, 24, 0.9f); await Frames(3);
                    _gather.Fell(first, _player.Feet, _frame.Day);
                    _settler.Take(Stuff.Log, Labour.LogsIn(first.Size));
                    _gather.Look(_player.Feet, 0.95f);       // caught half way down
                    if (_gather.Find(_player.Feet, 40, true) is { } second && StandBy(second) is { } next)
                    {
                        Place(next, 24, 0.9f); await Frames(3);
                        UseNearest();
                        _stroke = 0.4f; Stroke(0);       // the axe at the top of its swing
                    }
                    await Snap("31-felling-in-the-woods", 0.5);
                    StopWork(null);
                }
                _gather.Look(_player.Feet, 5);              // the fallen tree is cleared away
                _settler.Take(Stuff.Log, 9);
                Place(new Vector3(yard.X - 3, 0, yard.Z + 0.4f), 26, 0.6f); await Frames(3);
                UseNearest();
                _stroke = 0.3f; Stroke(0);
                await Snap("32-sawing-at-the-yard", 0.5);
                StopWork(null);

                Jump(w => w.Hour == 14);
                if (_gather.Find(V(Map.Quarry), 90, false) is { } rock && StandBy(rock) is { } atRock)
                {
                    Place(atRock, 34, 0.4f); await Frames(3);
                    for (int i = 0; i < 2; i++) { var (stone, ore) = _gather.Quarry(rock, _frame.Day); _settler.Take(Stuff.Stone, stone); if (ore) _settler.Take(Stuff.Ore, 1); }
                    _settler.Take(Stuff.Ore, 2);
                    Place(StandBy(rock) ?? atRock, 34, 0.4f); await Frames(3);
                    UseNearest();
                    _stroke = 0.4f; Stroke(0);
                    await Snap("33-quarrying-over-the-east-bridge", 0.5);
                    StopWork(null);
                }
                var masons = V(Map.QuarryYard);
                Place(new Vector3(masons.X - 3, 0, masons.Z + 0.6f), 26, 0.6f); await Frames(3);
                UseNearest();
                _stroke = 0.16f; Stroke(0);
                await Snap("34-dressing-stone-at-the-masons-yard", 0.5);
                StopWork(null);

                Jump(w => w.Hour == 16);
                _settler.Take(Stuff.Log, 4); _settler.Take(Stuff.Plank, 10);
                float turn = Mathf.Atan2(-V(Scenery.StallFront(5)).X, -V(Scenery.StallFront(5)).Z);      // look outward, at the stall
                Place(V(Scenery.StallFront(5)), 30, turn); await Frames(3);
                UseNearest();
                await Snap("35-selling-at-the-market", 0.5);
                Trade("sell:Log:all");
                await Snap("36-sold", 0.5);
                CloseTrade();
                Walk(false);
            }
            if (only is null or "people")
            {
                // A parade on the market square, for the picture only: every trade in a row, then some at their work,
                // some on the move, and a fight. The real townsfolk step aside while it is taken.
                Jump(w => w.Hour == 11);
                await Frames(2);
                var real = (_frame.Walkers, _frame.Count, _frame.Bodies);
                _hud.Visible = false;
                var cast = new List<Walker>();
                int next = 5000;
                // Someone whose looks, which are all told from their number, are the ones asked for. Arms: 0 a spear, 1 a sword and shield, 2 a maul.
                int Id(bool woman, bool? porter = null, int arms = -1)
                {
                    while (true)
                    {
                        uint h = Pal.Hash((uint)++next);
                        if (((h >> 9 & 1) != 0) == woman && (porter == null || ((h >> 6 & 1) != 0) == porter) && (arms < 0 || (h >> 11) % 3 == arms)) return next;
                    }
                }
                const float toCamera = -Mathf.Pi / 2;       // facing south, where the camera stands
                Walker Stand(Look look, Job job, bool woman, double x, double y, float facing = toCamera, bool? porter = null, int arms = -1) =>
                    new() { Id = Id(woman, porter, arms), Look = look, Job = job, From = new(x, y), To = new(x, y), Facing = facing, FallsAt = 2, Stop = 0 };
                Walker Going(Walker who, double dx, double dy)
                {
                    who.Path = new List<Point> { who.From, new(who.From.X + dx, who.From.Y + dy) };
                    who.To = who.Path[1]; who.Metres1 = TownPlan.Length(who.Path); who.Start = 0; who.Stop = 1;
                    return who;
                }
                var trades = new (Look Look, Job Job, bool Woman)[]
                {
                    (Look.Commoner, Job.None, false), (Look.Commoner, Job.None, true), (Look.Child, Job.None, false), (Look.Child, Job.None, true),
                    (Look.Commoner, Job.Farmer, false), (Look.Commoner, Job.Farmer, true), (Look.Commoner, Job.Baker, false), (Look.Commoner, Job.Innkeeper, true),
                    (Look.Commoner, Job.Woodcutter, false), (Look.Commoner, Job.Miner, false), (Look.Commoner, Job.Smith, false), (Look.Commoner, Job.Builder, false),
                    (Look.Commoner, Job.Healer, false), (Look.Commoner, Job.Carter, false), (Look.Guard, Job.Guard, false),
                };
                const double left = -16, row = 36;
                for (int i = 0; i < trades.Length; i++) cast.Add(Stand(trades[i].Look, trades[i].Job, trades[i].Woman, left + i * 1.7, row));
                cast.Add(Stand(Look.Troll, Job.Forager, false, left + trades.Length * 1.7 + 1.6, row, porter: false));
                cast.Add(Stand(Look.Troll, Job.Forager, false, left + trades.Length * 1.7 + 5.4, row, porter: true));
                cast.Add(Stand(Look.TrollWarrior, Job.Warrior, false, left + trades.Length * 1.7 + 9.2, row));
                // At their work, a few of each so that the swing is caught at different moments.
                var working = new[] { Job.Woodcutter, Job.Woodcutter, Job.Miner, Job.Miner, Job.Smith, Job.Builder, Job.Baker, Job.Innkeeper, Job.Farmer, Job.Farmer };
                for (int i = 0; i < working.Length; i++)
                {
                    var w = Stand(Look.Commoner, working[i], working[i] == Job.Innkeeper, left + i * 2.2, row - 6, toCamera + 0.8f);
                    w.Works = true;
                    cast.Add(w);
                }
                // On the move: walking, a child, running to arms, a porter under its load and a warrior.
                cast.Add(Going(Stand(Look.Commoner, Job.None, false, left + 23, row - 6), 8, -3));
                cast.Add(Going(Stand(Look.Commoner, Job.None, true, left + 25, row - 5), 8, -3));
                cast.Add(Going(Stand(Look.Child, Job.None, true, left + 26.5, row - 5.6), 8, -3));
                var runner = Going(Stand(Look.Commoner, Job.Baker, false, left + 22, row - 9), 9, -2); runner.Fights = true; cast.Add(runner);
                cast.Add(Going(Stand(Look.Troll, Job.Forager, false, left + 31, row - 7, porter: true), 7, -4));
                cast.Add(Going(Stand(Look.TrollWarrior, Job.Warrior, false, left + 35, row - 3), 6, -5));
                // A fight: the town's line facing east, the trolls facing west, and two caught as they fall.
                double hour = SecondsPerHour[_speed];
                var line = new[] { Job.Guard, Job.None, Job.Woodcutter, Job.Farmer, Job.Guard, Job.Miner, Job.None, Job.None };
                for (int i = 0; i < line.Length; i++)
                {
                    // The three who have no trade's tool to fight with are given the town's arms: a sword and shield, a maul, a spear.
                    var w = Stand(line[i] == Job.Guard ? Look.Guard : Look.Commoner, line[i], false, left + 4 + i % 2 * 0.9, row - 13 - i * 1.5, 0, arms: i == 1 ? 1 : i == 6 ? 2 : i == 7 ? 0 : -1);
                    w.Fights = true;
                    if (i == 3) w.FallsAt = (float)(0.5 - 0.5 * 1.1 / hour);
                    cast.Add(w);
                }
                for (int i = 0; i < 3; i++)
                {
                    var w = Stand(Look.TrollWarrior, Job.Warrior, false, left + 8.2 + i % 2, row - 13.5 - i * 3.6, Mathf.Pi);
                    w.Fights = true;
                    if (i == 2) w.FallsAt = (float)(0.5 - 0.45 * 1.65 / hour);
                    cast.Add(w);
                }
                _frame.Walkers = cast.ToArray(); _frame.Count = cast.Count;
                _frame.Bodies = new[] { new Body(new(left + 1.5, row - 16), Look.Commoner, 0.4f, 0), new Body(new(left + 13, row - 20), Look.TrollWarrior, 2.6f, 0), new Body(new(left + 1, row - 20.5), Look.Guard, 5f, 0) };
                void Frame(double x, double y, float dist, float yaw = 0) => _rig.Jump(V(new Point(x, y)), dist, yaw, false);
                Frame(left + 18, row - 0.5, 46); await Snap("37-the-trades-in-a-row", 0.5);
                Frame(left + 6, row - 0.2, 16); await Snap("38-townsfolk-up-close", 0.5);
                Frame(left + 18.5, row - 0.2, 16); await Snap("39-trades-up-close", 0.5);
                Frame(left + 9, row - 6.5, 22, 0.25f); await Snap("40-at-their-work", 0.5);
                Frame(left + 29, row - 7.5, 26, 0.3f); await Snap("41-on-the-move", 0.5);
                Frame(left + 7, row - 17.5, 27, 0.6f); await Snap("42-a-fight", 0.5);
                Frame(left + 16, row - 9, 190); await Snap("43-the-same-from-far-off", 0.5);

                // Every movement laid out moment by moment: eight people in a row are an eighth of a turn apart.
                cast.Clear();
                int IdAt(double phase, bool? porter = null)
                {
                    while (true)
                    {
                        uint h = Pal.Hash((uint)++next);
                        double own = next * 0.618034 % 1, off = Math.Abs(own - phase);
                        if ((h >> 9 & 1) == 0 && (porter == null || ((h >> 6 & 1) != 0) == porter) && Math.Min(off, 1 - off) < 0.006) return next;
                    }
                }
                const double x0 = -10, y0 = 36;
                var rows = new (Look Look, Job Job, bool Walks, bool Works, bool Fights, bool Falls)[]
                {
                    (Look.Commoner, Job.None, true, false, false, false), (Look.Commoner, Job.Woodcutter, true, false, true, false),
                    (Look.Commoner, Job.Woodcutter, false, true, false, false), (Look.Commoner, Job.Miner, false, true, false, false),
                    (Look.Commoner, Job.Smith, false, true, false, false), (Look.Commoner, Job.Farmer, false, true, false, false),
                    (Look.Commoner, Job.Baker, false, true, false, false), (Look.Commoner, Job.Innkeeper, false, true, false, false),
                    (Look.Guard, Job.Guard, false, false, true, false), (Look.Commoner, Job.None, false, false, false, true),
                };
                for (int r = 0; r < rows.Length; r++)
                    for (int k = 0; k < 8; k++)
                    {
                        var set = rows[r];
                        var w = new Walker { Id = IdAt(k / 8.0), Look = set.Look, Job = set.Job, From = new(x0 + k * 2.1, y0 - r * 2.7), Facing = 0, FallsAt = 2, Works = set.Works, Fights = set.Fights };
                        w.To = w.From;
                        if (set.Walks) w = Going(w, 0.2, 0);
                        if (set.Falls) w.FallsAt = (float)(0.5 - k / 8.0 * 1.1 / hour);
                        cast.Add(w);
                    }
                for (int k = 0; k < 8; k++)
                {
                    var walks = new Walker { Id = IdAt(k / 8.0, porter: k >= 4), Look = Look.Troll, Job = Job.Forager, From = new(x0 + 19 + k * 4.2, y0 - 1), FallsAt = 2 };
                    cast.Add(Going(walks, 0.2, 0));
                    var fights = new Walker { Id = IdAt(k / 8.0), Look = Look.TrollWarrior, Job = Job.Warrior, From = new(x0 + 19 + k * 4.2, y0 - 8), FallsAt = 2, Fights = true };
                    fights.To = fights.From;
                    cast.Add(fights);
                    var falls = fights with { Id = IdAt(0), From = new(x0 + 19 + k * 4.2, y0 - 15), To = new(x0 + 19 + k * 4.2, y0 - 15), FallsAt = (float)(0.5 - k / 8.0 * 1.65 / hour) };
                    cast.Add(falls);
                }
                _frame.Walkers = cast.ToArray(); _frame.Count = cast.Count; _frame.Bodies = Array.Empty<Body>();
                Frame(x0 + 7.5, y0 - 13.5, 46); await Snap("46-every-movement-moment-by-moment", 0.5);
                Frame(x0 + 34, y0 - 9, 52); await Snap("47-the-trolls-movements", 0.5);
                _hud.Visible = true;
                (_frame.Walkers, _frame.Count, _frame.Bodies) = real;

                // The real town, close enough to tell who is who.
                _rig.Jump(V(new Point(-8, 44)), 34, 0.7f, false); await Snap("44-market-day-up-close", 0.6);
                Walk(true);
                Place(V(new Point(6, 40)), 13, 0.5f); await Snap("45-the-player-among-them", 0.6);
                Walk(false);
            }
            if (only is null or "siege")
            {
                // The trolls in line before the east gate in the hour before they strike, and the player out in front of the town's side.
                Follow(-1);
                // The jump stops as the band comes up, and the hour it then shows is the one in which it stands in line.
                Jump(w => w.Bands.Any(b => b.Goal == BandGoal.Siege && b.State == BandState.Forming && b.HoursLeft == World.FormsUpHours));
                if (world.Bands.FirstOrDefault(b => b.State == BandState.Forming) is { } band && band.Members.Count > 20)
                {
                    var gate = Map.EastGate;
                    _rig.Jump(V(new Point(gate.X + 4, 0)), 95, -0.7f, false); await Snap("48-the-trolls-form-up-before-the-gate", 0.5);
                    _rig.Jump(V(new Point(gate.X - 40, 0)), 520, 0, true); await Snap("49-the-line-from-above", 0.5);
                    _rig.Tactical = false;
                    Walk(true);
                    var stand = new Point(gate.X - 6, 0);
                    Place(V(stand), 21, -0.9f);
                    // Three of the front rank have come for the player. Each picture sets them as it wants them.
                    var three = Enumerable.Range(0, band.Members.Count).OrderBy(i => Map.Distance(Ranks.Spot(Site.Town, i, band.Members.Count, false).At, new Point(gate.X, 0))).Take(3).Select(i => band.Members[i]).ToArray();
                    foreach (int id in three) { _fray.Join(id, new Point(stand.X + 6, 0), Math.PI); _hidden.Add(id); }
                    void Set(int k, double dx, double dy, FoeDoing doing, double clock, int health = Combat.TrollHealth)
                    {
                        var f = _fray.Find(three[k])!;
                        f.At = new Point(stand.X + dx, stand.Y + dy); f.Facing = Math.Atan2(-dy, -dx);
                        f.Doing = doing; f.Clock = clock; f.Swung = clock >= Combat.TrollSwing * Combat.TrollLandsAt; f.Health = health; f.Walked += 0.4 + k * 0.37;
                    }
                    _player.Face(_player.Feet + new Vector3(1, 0, 0));
                    TakeUp(Arm.Spear, false);
                    _fray.Strike(Arm.Spear, 0);
                    _fray.Step(0.3, stand, 0, false);
                    Set(0, 3.0, 0.2, FoeDoing.Coming, 0.3); Set(1, 5.2, -3.0, FoeDoing.Coming, 0.2); Set(2, 6.0, 3.4, FoeDoing.Coming, 0.1);
                    await Snap("50-a-spear-keeps-a-club-out-of-reach", 0.5);
                    _fray.Step(1, stand, 0, false);
                    TakeUp(Arm.SwordAndShield, false);
                    _guardAsked = true;
                    Set(0, 2.2, 0.1, FoeDoing.Swinging, Combat.TrollSwing * 0.47); Set(1, 3.6, -2.8, FoeDoing.Swinging, 0.12); Set(2, 4.6, 3.0, FoeDoing.Coming, 0.4);
                    await Snap("51-the-shield-takes-the-blow", 0.5);
                    _guardAsked = false;
                    TakeUp(Arm.Maul, false);
                    _fray.Strike(Arm.Maul, 0);
                    Set(0, 2.3, 0, FoeDoing.Coming, 0.1); Set(1, 5.0, -3.2, FoeDoing.Coming, 0.2); Set(2, 5.5, 3.4, FoeDoing.Coming, 0.4);
                    _fray.Step(Combat.Of(Arm.Maul).Seconds * 0.8, stand, 0, false);
                    Set(0, 2.3, 0, FoeDoing.Down, 0.75, 66); Set(1, 4.4, -3.0, FoeDoing.Coming, 0.2, 30); Set(2, 5.0, 3.2, FoeDoing.Reeling, 0.3);
                    await Snap("52-a-maul-lays-a-troll-on-its-back", 0.5);
                    // One is down for good and the player is hurt: the pack panel says how badly, and what is in hand.
                    _fray.Step(1, stand, 0, false);
                    var fallen = _fray.Find(three[0])!;
                    _fray.Foes.Remove(fallen);
                    Lay(fallen.Id, fallen.At, fallen.Facing);
                    _fallen[^1] = _fallen[^1] with { Since = _time - 10 };
                    _settler.Restore(32);
                    Set(1, 6.5, -2.0, FoeDoing.Coming, 0.2, 30); Set(2, 7.0, 3.0, FoeDoing.Coming, 0.3);
                    TakeUp(Arm.Axe, false);
                    Place(V(stand), 22, -0.75f);
                    await Snap("53-hurt-with-one-troll-down", 0.5);
                    // The hour turns and the two sides meet, with the player in the town's line.
                    EndFray();
                    _settler.Restore(100);
                    TakeUp(Arm.Spear, false);
                    Take(_maker.Next());
                    Place(V(new Point(gate.X - 5, 2)), 30, -1.0f);
                    await Snap("54-the-town-meets-them-at-the-gate", 0.55);
                    TakeUp(Arm.None, false);
                    Walk(false);
                }
                else { failed++; GD.PrintErr("no siege band formed up to be pictured"); }
            }
        }
        catch (Exception e) { failed++; GD.PrintErr(e.ToString()); }
        GetTree().Quit(failed == 0 ? 0 : 1);
    }
}
