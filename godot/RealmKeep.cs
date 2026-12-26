using Godot;
using LivingWorld.Sim;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Keeping the land. Each land has a file of its own, written on leaving and every few minutes, and the one last left is opened
// again at the start. How a land becomes a file is in the simulation library (Keeping); this part says when, and puts back the view.
public partial class RealmMain
{
    const double KeepEvery = 180;
    /// <summary>The file the next land is to be opened from, when it is not the one last left.</summary>
    static string? _openNext;
    bool _keeps, _opened; double _keptAt; Task? _keeping; string? _told;

    static string LandsDir => ProjectSettings.GlobalizePath("user://lands");
    string LandFile => Path.Combine(LandsDir, $"land-{_seed}.land");
    /// <summary>Every land there is, the one last left first.</summary>
    static string[] Lands() => Directory.Exists(LandsDir) ? Directory.GetFiles(LandsDir).Select(f => f.EndsWith(".older") ? f[..^6] : f).Where(f => f.EndsWith(".land")).Distinct().OrderByDescending(f => File.GetLastWriteTimeUtc(File.Exists(f) ? f : Keeping.Older(f))).ToArray() : Array.Empty<string>();
    static int SeedIn(string file) => int.TryParse(Path.GetFileNameWithoutExtension(file).Replace("land-", ""), out int n) ? n : 0;
    static int FreeSeed() => Lands().Select(SeedIn).DefaultIfEmpty(0).Max() + 1;

    /// <summary>The land to go on with, or null for a new one. Runs that take pictures or measure neither open one nor leave one behind.</summary>
    Kept? OpenKept(string[] args)
    {
        string? file = _openNext; _openNext = null; _opened = file != null; _keeps = !args.Any(a => a is "--folk-shots" or "--feel-shots" or "--wild-shots" or "--roof-shots" or "--land-shots" or "--trade-shots" or "--stall-shots" or "--realm-shots" or "--realm-fps");
        if (file == null) { if (!_keeps || _nextSeed != 1) return null; file = args.Contains("--seed") ? LandFile : Lands().FirstOrDefault(); }
        if (file == null) return null;
        try
        {
            if (Keeping.Load(file, out bool older) is not { } kept) return null;
            _seed = kept.Seed; _frames = kept.Land; _realm = _frames.Realm; if (older) _told = "The last save of this land was damaged, so this is the one from before it."; return kept;
        }
        catch (Exception e)
        {
            GD.PrintErr(e); _told = $"The land you left could not be opened: {e.Message} It has been set aside, not deleted, and this is a new one.";
            try { Keeping.SetAside(file); } catch (Exception x) { GD.PrintErr(x); _keeps = false; }
            _seed = Math.Max(SeedIn(file), FreeSeed() - 1) + 1; return null;
        }
    }

    /// <summary>Puts the view and the player back where they were.</summary>
    void CarryOn(Kept? kept)
    {
        if (kept != null)
        {
            _next = kept.Ahead is { } ahead ? Task.FromResult(ahead) : null; _hourPart = kept.Part; _speed = kept.Pace; _dead.UnionWith(kept.Dead); _self = kept.You; _heading = kept.Heading;
            _rig.Jump(Main.V(kept.Over), (float)kept.Far, (float)kept.Yaw, false);
            if (_self != null)
            {
                _me.Teleport(Main.V(kept.At, (float)kept.Up), (float)kept.Facing);
                if (kept.Afoot) { _speed = kept.PaceAbove; Walk(true); _speed = kept.Pace; }
                if (kept.InHand != Arm.None) TakeUp(kept.InHand);
            }
            _hud.SetButtons(_speed, _paused, _running); _hud.Flash("The land is as you left it.");
        }
        if (_told != null) _hud.Flash(_told);
        Opening(kept != null);
    }

    Kept Now() => new()
    {
        Land = _frames, Shown = _frame, Ahead = _next?.Result, Part = Math.Min(_hourPart, 1), Seed = _seed, You = _self, At = _self != null ? MyPoint : default, Up = _me.Feet.Y, Facing = _me.Facing, Afoot = _afoot, InHand = _arm, Heading = _heading,
        Dead = new(_dead), Over = new(_rig.Goal.X, -_rig.Goal.Z), Far = _rig.Dist, Yaw = _rig.Yaw, Pace = _speed, PaceAbove = _paceAbove,
    };

    /// <summary>Every few minutes, once nobody is working the land out. Taking it down is quick; packing and writing it goes on by itself.</summary>
    void KeepNowAndThen()
    {
        if (!_keeps || _broken || _time < _keptAt + KeepEvery || _skip != null || _next is { IsCompletedSuccessfully: false } || _keeping is { IsCompleted: false } || _downFor >= 0) return;
        if (_keeping is { IsFaulted: true }) { GD.PrintErr(_keeping.Exception); _hud.Flash("The land could not be saved: " + _keeping.Exception!.InnerException?.Message); }
        _keptAt = _time;
        try { byte[] all; lock (_gate) all = Keeping.Write(Now()); string file = LandFile; _keeping = Task.Run(() => { Directory.CreateDirectory(LandsDir); Keeping.Save(all, file); }); }
        catch (Exception e) { GD.PrintErr(e); _hud.Flash("The land could not be saved: " + e.Message); }
    }

    /// <summary>On leaving: waits for whatever is being worked out, and writes it all down before going on. False if it could not.</summary>
    bool KeepNow()
    {
        if (!_keeps || _broken) return true; _gone = true;
        try
        {
            try { _keeping?.Wait(); } catch (AggregateException e) { GD.PrintErr(e); }
            if (_skip != null) { Frame got = _skip.Result; _skip = null; _next = null; _hourPart = 0; Take(got); }
            _next?.Wait(); if (_downFor >= 0) ComeRound();
            Directory.CreateDirectory(LandsDir); lock (_gate) Keeping.Save(Keeping.Write(Now()), LandFile); return true;
        }
        catch (Exception e) { GD.PrintErr(e); _gone = false; return false; }
    }
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest && _me != null) KeepNow(); }

    /// <summary>Leaves this land and goes on with the one that has waited longest.</summary>
    void Earlier()
    {
        if (Lands().LastOrDefault(f => f != LandFile) is not { } file) { _hud.Flash("This is the only land there is. \"A new land\" makes another, and this one is kept."); return; }
        if (!KeepNow()) { _hud.Flash("This land could not be saved, so it stays open. See the log."); return; }
        _openNext = file; GetTree().Root.CallDeferred(Node.MethodName.AddChild, new RealmMain { Name = "Land" + SeedIn(file) + "x" + Time.GetTicksMsec() }); QueueFree();
    }

    /// <summary>For the walk through all of it: writes the land down as it is, opens it beside this one, and looks whether it is the same.</summary>
    async Task KeptAndOpened(string dir, Action<bool, string> check, Func<int, Task> frames, Func<string, Task> snap)
    {
        string file = Path.Combine(ProjectSettings.GlobalizePath(dir), "kept.land"); File.Delete(file); await snap("13-before-saving"); ulong t0 = Time.GetTicksMsec(); var all = Keeping.Write(Now()); ulong t1 = Time.GetTicksMsec(); Keeping.Save(all, file); ulong t2 = Time.GetTicksMsec();
        _openNext = file; var it = new RealmMain { Name = "Opened" }; Visible = false; _hud.Visible = false; GetTree().Root.AddChild(it); check(it._opened && it._self != null, $"the land opens again: {all.Length / 1e6:0} MB, {new FileInfo(file).Length / 1e6:0} MB in the file, {t1 - t0} ms to take down, {t2 - t1} ms to write, {Time.GetTicksMsec() - t2} ms to open");
        for (int i = 0; i < 20; i++) { it.Present(0.05f); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        RenderingServer.RenderLoopEnabled = true; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); it.GetViewport().GetTexture().GetImage().SavePng($"{dir}/14-opened-again.png");
        check(it._afoot && it._me.Feet.DistanceTo(_me.Feet) < 0.5f && it._self!.Coins == _self!.Coins && it._arm == _arm && it._frame.Day == _frame.Day && it._frame.Hour == _frame.Hour, $"with the player where they were ({it._me.Feet.DistanceTo(_me.Feet):0.00} m off), {it._self!.Coins} coins, day {it._frame.Day}, {it._frame.Hour}:00");
        // The one on screen has a player standing about in it, whom people see and trolls come for. So it is a third, that nobody has looked at, that has to go on as this one does.
        // Written down afresh: since the first writing frames have gone by, in which the game told this land once more where the player stands, and far out on the map that place wobbles by its last digit.
        var third = Keeping.Read(Keeping.Write(Now())); for (int i = 0; i < 30; i++) { Take(_frames.Next()); third.Shown = third.Land.Next(); it.Take(it._frames.Next()); }
        check(Keeping.Write(new Kept { Land = third.Land, Shown = third.Shown }).AsSpan().SequenceEqual(Keeping.Write(new Kept { Land = _frames, Shown = _frame })), $"and 30 hours on, everything about all {_frame.Count} people is as it would have been"); GD.Print($"folk --   {it._realm.People} people in the one on screen, {_realm.People} in this");
        it.QueueFree(); Visible = true; _hud.Visible = true; _rig.Cam.MakeCurrent(); await frames(2);
    }
}
