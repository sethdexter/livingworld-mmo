using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Looks = LivingWorld.Net.Figure;
using Sky = LivingWorld.Sim.Sky;
namespace LivingWorld.View;

// What is heard of the land round the player. Nothing is sent for it: each sound comes of what is drawn, at the moment it is drawn. A smith
// rings as the hammer comes down, a herd calls from where it grazes, a brook is heard from its bank. The music follows the hour and the place.
public partial class OnlineMain
{
    /// <summary>How far each has gone since their last footfall, and how far they were through the stroke in hand.</summary>
    readonly Dictionary<int, (float Gone, float Phase, Vector3 At, Does Does)> _heard = new();
    double _lookedAt = -9, _calls = 3, _sings = 4, _inInnAt = -99; float _byWater, _woods; bool _byInn; string _purseWas = ""; Vector3 _hoofAt; float _ownPhase;

    void Hearing(float delta, float hour)
    {
        var me = MyPoint; var sky = Sky.At(_visit.Seed, me, _frame!.Day * 24.0 + hour); hour %= 24; bool day = hour is > 5 and < 20.5f; float talk = 0, fire = 0;
        foreach (int id in _heard.Keys.Where(id => !_folkSeen.ContainsKey(id)).ToList()) _heard.Remove(id);
        foreach (var (id, b) in _folkSeen)
        {
            float far = b.Shown.DistanceTo(_me.Feet); if (far > 45 || b.Is.Beast) { _heard.Remove(id); continue; }
            bool known = _heard.TryGetValue(id, out var h); float went = known ? b.Shown.DistanceTo(h.At) : 0; h.Gone += went < 3 ? went : 0; bool fresh = known && h.Does != b.Is.Does; var along = b.Is.Along;
            if (h.Gone > (along.Horse || along.ByHorse ? 1.5f : b.Is.Troll ? 2 : 1.05f))
            {
                h.Gone = 0; if (along.Horse || along.ByHorse) _sounds.Play(Noise.Hoof, 0.7f, far); else if (b.Is.Troll) _sounds.Play(Noise.Step, 1, far, 0.5f); else if (far < 15 && b.Is.Does != Does.Sneak) _sounds.Play(Noise.Step, 0.3f, far * 2);
                if ((along.Cart || b.Is.Figure is Looks.Wagon or Looks.HorseWagon or Looks.Coach) && GD.Randf() < 0.3f) _sounds.Play(Noise.Axle, 0.5f, far);
            }
            if (known && b.Is.Does < Does.Fray) Stroke(b.Is.Does, b.Clip, h.Phase, b.LastPhase, far, b.Is.Figure == Looks.Smith);
            // The player's own blows are heard already, by what the server says came of them.
            if (fresh && !b.Is.Troll) { if (b.Is.Does == Does.Strike) _sounds.Play(Noise.Swish, 0.7f, far); else if (b.Is.Does is Does.Reel or Does.Fall && _time > _swungAt + 1.5) _sounds.Play(b.Is.Does == Does.Fall ? Noise.Hurt : Noise.Hit, 0.8f, far); }
            if (b.Is.Does is Does.Talk or Does.Chat or Does.Dine or Does.Drink or Does.Play) talk += 1 / (1 + far * far / 30); if (b.Is.Does is Does.Warm or Does.Cook) fire = Math.Max(fire, 1 / (1 + far * far / 12));
            _heard[id] = (h.Gone, b.LastPhase, b.Shown, b.Is.Does);
        }

        // One's own work, horse and purse. The axe in a tree, the raising of a house and the splitting of logs are heard where they are done.
        var stands = _visit.Stands;
        if (_busySince >= 0 && stands.Doing is not (Busy.None or Busy.Mine or Busy.Fell or Busy.Raise or Busy.Split)) { var does = stands.Doing is Busy.Craft or Busy.Sit && stands.Hands is not Does.Stand and var hands ? hands : Folk.At(stands.Doing); var (clip, phase) = WorkAt(does, _time - _busySince); Stroke(does, clip, _ownPhase, phase, 0, stands.Doing != Busy.Knock, stands.Doing == Busy.Fish); _ownPhase = phase; }
        if (_hoofAt.DistanceTo(_me.Feet) > 1.5f) { if (stands.Along.Riding || stands.Along.Horse) _sounds.Play(Noise.Hoof, 0.7f); _hoofAt = _me.Feet; }
        if (stands.Purse != _purseWas) { if (_purseWas != "" && stands.Purse != "") _sounds.Play(Noise.Coin, 0.7f); _purseWas = stands.Purse; }

        if (_time > _lookedAt + 0.5)
        {
            _lookedAt = _time; _byWater = _woods = 0; int cells = 0;
            foreach (int c in Sim.Land.Round(me, 70)) { cells++; _woods += _frame.Trees.Length > c ? _frame.Trees[c] / 255f : 0; float loud = _visit.Land.Kind[c] switch { Terrain.River or Terrain.Sea => 1, Terrain.Brook => 0.6f, _ => 0 }; if (loud > 0) { double far = Math.Max(0, Map.Distance(Sim.Land.Middle(c), me) - 8); _byWater = Math.Max(_byWater, (float)(loud / (1 + far * far / 250))); } }
            _woods /= Math.Max(1, cells); _byInn = _frame.Works.Any(w => w.Plan is "inn" or "waystation" && w.Standing >= w.Pieces && Map.Distance(w.Place.At, me) < 9);
        }
        foreach (var t in _visit.Things) if (t.Own == Own.Fire || t.Own == Own.Hearth && t.Logs > 0) { double far = Map.Distance(new(t.X, t.Y), me); fire = Math.Max(fire, (float)(1 / (1 + far * far / 12))); }
        bool wet = sky.Rain > 0.2, cold = _frame.Season == 3 || sky.Frost > 0.2;
        _sounds.Hum(Drone.Wind, 0.1f + 0.1f * _woods + 0.12f * (float)sky.Cloud + 0.5f * (float)sky.Storm); _sounds.Hum(Drone.Water, 0.5f * _byWater); _sounds.Hum(Drone.Fire, 0.45f * fire);
        _sounds.Din = talk < 1.2f ? 0 : Math.Min(0.8f, 0.2f * talk); _sounds.Hum(Drone.Crickets, day || wet || cold ? 0 : 0.1f);

        if ((_calls -= delta) < 0)
        {
            _calls = GD.RandRange(2.0, 7.0) * (day ? 1 : 4); var near = _frame.Herds.Where(h => h.Beasts > 0 && Map.Distance(h.At, me) < 70).ToList();
            if (near.Count > 0) { var h = near[(int)(GD.Randi() % (uint)near.Count)]; float far = (float)Math.Max(0, Map.Distance(h.At, me) - h.Reach * GD.Randf()); var (noise, pitch) = h.Kind switch { Beast.Cow => (Noise.Moo, 1f), Beast.Ox => (Noise.Moo, 0.8f), Beast.Goat => (Noise.Baa, 1.25f), Beast.Pig => (Noise.Grunt, 1.4f), Beast.Horse => (Noise.Neigh, 1f), _ => (Noise.Baa, 1f) }; _sounds.Play(noise, 0.7f, far, pitch * (GD.Randf() * (h.Young + 1) > 1 ? 1.35f : 1)); }
        }
        if ((_sings -= delta) < 0) { _sings = GD.RandRange(0.6, 5.0) / (0.4 + _woods * 2) * (cold ? 5 : 1) * (hour is > 4.5f and < 8 ? 0.5 : 1); if (!wet) { if (day) _sounds.Play(Noise.Bird, 0.2f + 0.5f * GD.Randf()); else if (_woods > 0.15f && GD.Randf() < 0.25f) _sounds.Play(Noise.Owl, 0.5f); } }

        if (_byInn && talk > 0.7f) _inInnAt = _time;
        _sounds.Mood = _time < _foughtAt + 8 ? Mood.Fight : _time < _inInnAt + 6 ? Mood.Inn : day ? Mood.Day : Mood.Night;
    }

    /// <summary>The sound of a piece of work, as the tool comes down: halfway through the stroke.</summary>
    void Stroke(Does does, Clip clip, float was, float now, float far, bool iron, bool water = false)
    {
        if (!(was < 0.5f && now >= 0.5f)) return;
        switch (does)
        {
            case Does.Chop: _sounds.Play(Noise.Chop, 0.8f, far); break;
            case Does.Mine: _sounds.Play(Noise.Pick, 0.8f, far); break;
            case Does.Hammer: if (iron) _sounds.Play(Noise.Anvil, 0.8f, far); else _sounds.Play(Noise.Chop, 0.4f, far, 1.6f); break;
            case Does.Saw: _sounds.Play(Noise.Saw, 0.7f, far); break;
            case Does.Knead: _sounds.Play(Noise.Knead, 0.6f, far); break;
            case Does.Fork: _sounds.Play(Noise.Hay, 0.6f, far); break;
            case Does.Stab when clip == Clip.Thrust: _sounds.Play(water ? Noise.Splash : Noise.Swish, 0.6f, far); break;
            case Does.Drink or Does.Dine when GD.Randf() < 0.25f: _sounds.Play(Noise.Mug, 0.5f, far); break;
        }
    }

    /// <summary>For trying it without hands: a minute of what the game sounds like where the player stands, kept in a file, and what it was made of.</summary>
    async Task Listening(Func<double, Task> wait, Func<string, Task> snap, string dir)
    {
        var tape = new AudioEffectRecord(); AudioServer.AddBusEffect(0, tape); _rig.Zoom(0.4f); await wait(4); tape.SetRecordingActive(true); await snap("1-heard");
        RenderingServer.RenderLoopEnabled = false; double until = Time.GetTicksMsec() + 60_000; while (Time.GetTicksMsec() < until) { await wait(6); GD.PrintErr($"heard: {_frame!.Hour}h, music {_sounds.Playing}, {_sounds.Humming}; one-offs {string.Join(" ", _sounds.Told.Select(t => $"{t.Key} {t.Value}"))}"); }
        // A few steps, and then as if something had struck: the feet are heard and the music turns.
        _me.Goal = _me.Feet + new Vector3(8, 0, 8); await wait(3); _foughtAt = _time; await wait(5); GD.PrintErr($"heard: steps {_sounds.Told.GetValueOrDefault(Noise.Step)}, music {_sounds.Playing} once there is a fight");
        tape.SetRecordingActive(false); tape.GetRecording().SaveToWav(System.IO.Path.Combine(dir, "heard.wav")); RenderingServer.RenderLoopEnabled = true;
    }
}
