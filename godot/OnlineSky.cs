using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
using Sky = LivingWorld.Sim.Sky;
namespace LivingWorld.View;

// The weather where the player stands. Nothing about it is sent: this game works it out from the land's seed and the hour as the server does.
public partial class OnlineMain
{
    float _wet, _flash; bool _flashHeld; double _snowedAt = -1e9; float _snow; Point _snowedOn; double _boltAt = -1, _thunderAt = -1; int _parchedOf = -2; double? _poseSky; Point? _poseAt;

    void Skies(float hour, float delta)
    {
        int seed = _visit.Seed; var here = _poseAt ?? MyPoint; double now = _poseSky ?? _frame!.Day * 24.0 + hour; var s = Sky.At(seed, here, now); float rain = (float)s.Rain, storm = (float)s.Storm;
        // Snow is reckoned again every hour, or when the player has gone far.
        if (Math.Abs(now - _snowedAt) >= 1 || Map.Distance(here, _snowedOn) > 300) { _snowedAt = now; _snowedOn = here; _snow = (float)Sky.Snow(seed, here, now); RenderingServer.GlobalShaderParameterSet("snow_lies", _snow); }
        bool iced = Sky.Iced(seed, (int)(now / 24)); if (iced != Rise.Iced) { Rise.Iced = iced; RenderingServer.GlobalShaderParameterSet("ice_bears", iced ? 1f : 0f); }
        bool snows = Sky.Snows(now); float wets = snows ? 0 : rain;
        // The ground takes a while to get wet and longer to dry.
        _wet = Mathf.MoveToward(_wet, wets, delta * (wets > _wet ? 0.05f : 0.01f));
        if (storm < 0.3f) _boltAt = -1; else if (_boltAt < 0) _boltAt = _time + GD.RandRange(1.0, 6.0);
        if (_boltAt >= 0 && _time >= _boltAt) { _flash = 1; _thunderAt = _time + GD.RandRange(0.4, 3.0); _boltAt = _time + GD.RandRange(5.0, 22.0); }
        if (_thunderAt >= 0 && _time >= _thunderAt) { _thunderAt = -1; _sounds.Play(Noise.Thunder, 0.9f); }
        _flash = _flash < 0.01f ? 0 : _flash * Mathf.Exp(-7 * delta);
        if (_flashHeld) _flash = 1; _rig.Weathered(rain, (float)s.Cloud, storm, _flash, snows); _sounds.Raining = wets + storm;
        _land.Weathered(_wet, (float)s.Frost, (float)s.Drought); _land.Huddles = Sky.StormIn(seed, here, now, 4) >= 0;
        int day = (int)(now / 24), year = day / World.DaysPerYear, of = day % World.DaysPerYear / 30 == 1 ? year : -1;
        if (of != _parchedOf) { _parchedOf = of; _land.Parch(of < 0 ? null : (Point at) => Sky.Kind(seed, at, of) < Sky.Dry); }
    }

    /// <summary>For trying it without hands: the land under each kind of weather that it really has within the year, at the hour it has it.</summary>
    async Task Weathers(Func<double, Task> wait, Func<string, Task> snap)
    {
        bool live = OS.GetCmdlineUserArgs().Contains("--live"); async Task Shoot(string name) { RenderingServer.RenderLoopEnabled = true; for (int i = 0; i < (live ? 5 : 14); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); RenderingServer.RenderLoopEnabled = false; }
        if (live) { await Living(wait, Shoot); return; }
        RenderingServer.RenderLoopEnabled = false; _rig.Zoom(1.6f); double from = _frame!.Day * 24.0 + _frame.Hour; await Shoot("0-now"); var home = MyPoint;
        async Task Find(string name, Func<Skies, double, bool> want)
        {
            for (double h = from; h < from + 24 * World.DaysPerYear * 3; h += 0.5)
                if (h % 24 is > 5.5 and < 17 && want(Sky.At(_visit.Seed, home, h), h)) { _poseSky = h; var s = Sky.At(_visit.Seed, home, h); _wet = (float)s.Rain; await wait(0.3); await Shoot(name); GD.Print($"weather: {name} on day {(int)(h / 24) % World.DaysPerYear}, {h % 24:0.0} h: {s}"); return; }
            GD.Print($"weather: no {name} here in three years");
        }
        bool Bright(double h) => h % 24 is > 9 and < 15;
        await Find("1-clear", (s, h) => s.Cloud < 0.02 && s.Frost == 0 && s.Drought == 0 && Bright(h)); await Find("2-rain", (s, h) => s.Rain > 0.8 && s.Storm < 0.1 && Bright(h));
        await Find("3-storm-coming", (s, h) => s.Storm < 0.1 && s.Rain < 0.3 && Bright(h) && Sky.StormIn(_visit.Seed, home, h, 3) > 0); await Find("4-storm", (s, h) => s.Storm > 0.9 && Bright(h)); _flashHeld = true; await Shoot("5-lightning"); _flashHeld = false;
        await Find("6-frost", (s, h) => s.Frost > 0.6 && h % 24 > 6.5); await Find("7-drought", (s, h) => s.Drought > 0.6 && Bright(h)); _poseSky = null;
    }

    /// <summary>For trying it without hands, on a land with short hours where a storm is a day off: what beasts and people do before it, in it and after it.</summary>
    async Task Living(Func<double, Task> wait, Func<string, Task> shoot)
    {
        RenderingServer.RenderLoopEnabled = false; _rig.Zoom(1.9f); int n = 0; _visit.Spoke += (who, loud, text) => { GD.Print($"weather: said '{text}'"); if (text.Contains("storm") || text.Contains("Feel that")) n++; };
        double Now() => _frame!.Day * 24.0 + _frame.Hour + Math.Min(_visit.Part, 1); Point here = MyPoint; double In() => Sky.StormIn(_visit.Seed, here, Now(), 40);
        async Task Go(Point to, double near) { int was = n; for (int i = 0; i < 500 && n == was && Map.Distance(MyPoint, to) > near; i++) { if (i % 8 == 0) { var way = Round(MyPoint, to); _me.Goal = way.Count < 2 ? Main.V(to) : Main.V(way[Math.Min(way.Count - 1, 6)]); } await wait(0.1); } _me.Goal = null; }
        async Task Till(Func<bool> so) { ulong end = Time.GetTicksMsec() + 400_000; while (!so() && Time.GetTicksMsec() < end) await wait(0.1); }
        var town = _frame!.Places.OrderBy(p => Map.Distance(p.Centre, MyPoint)).First(); here = town.Centre; await Go(here, 6); GD.Print($"weather: at {town.Name}, {Map.Distance(MyPoint, town.Centre):0} m from its well, storm in {In():0.0} hours");
        var herd = _frame.Herds.Where(h => h.Beasts > 3 && !h.Ploughs).OrderBy(h => Map.Distance(h.At, MyPoint)).FirstOrDefault(); GD.Print($"weather: nearest herd {herd.Beasts} at {Map.Distance(herd.At, MyPoint):0} m");
        await Till(() => In() is > 0 and < 5.5); await shoot("live-1-before");
        // They go from one who works the land to the next until one of them says what is coming.
        for (int i = 0; n == 0 && In() is > 0.7; i++) { var land = _visit.About.Values.Where(s => s.Figure is LivingWorld.Net.Figure.Farmer or LivingWorld.Net.Figure.Farmwife && s.Does != Does.Sleep && Map.Distance(new(s.X, s.Y), MyPoint) < 60).OrderBy(s => s.Id).ToList(); if (land.Count == 0) { await wait(0.5); continue; } var to = land[i % land.Count]; await Go(new(to.X, to.Y), 4); for (int k = 0; k < 10 && n == 0; k++) await wait(0.5); }
        await shoot("live-2-warned"); GD.Print($"weather: warned {n} times, storm in {In():0.0}");
        await Go(town.Centre, 6); await Till(() => In() == 0); await shoot("live-3-breaks"); await Till(() => Sky.StormIn(_visit.Seed, MyPoint, Now() + 0.4, 0) < 0); await shoot("live-4-storm");
        await Till(() => Sky.At(_visit.Seed, MyPoint, Now()).Rain < 0.1); await wait(1); await shoot("live-5-after");
    }
}
