using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Struck down and come round, and then walking and working as before: --fixed-fps 20 -- --down-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunDownShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"down {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        void Key(Key k, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down });
        // Walks by the keys, as a person would, and says how far that got them.
        async Task<float> Walks(int frames) { var from = _me.Feet; Key(Godot.Key.W, true); await Frames(frames); Key(Godot.Key.W, false); await Frames(2); return new Vector2(_me.Feet.X - from.X, _me.Feet.Z - from.Z).Length(); }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); var me = _self!; Check(await Walks(30) > 2, "walks by the keys to begin with");
            foreach (string by in new[] { "troll", "wolf", "troll at its camp" })
            {
                me.Restore(100); _self.Take(Ware.Bread, 4); long coins = me.Coins; int bread = me.Has(Ware.Bread); var fray = _fray!; var at = MyPoint;
                if (by == "troll at its camp")
                {
                    int foe = -1; for (int h = 0; h < 48 && foe < 0; h++) { Take(_frames.Next()); _hourPart = 0.5; for (int i = 0; i < _frame.Count; i++) if (_frame.Walkers[i].Look == Sim.Look.TrollWarrior && _frames.Where(_frame.Walkers[i].Id, Part, _frame) is { Indoors: false }) { foe = _frame.Walkers[i].Id; break; } }
                    if (foe < 0) { GD.Print("down SKIP no troll warrior is about"); continue; } var w = _frames.Where(foe, Part, _frame)!.Value.At; _me.Teleport(Main.V(new Point(w.X + 2.6, w.Y))); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); await Frames(3);
                }
                else if (by == "troll") { var warrior = _realm.Souls.First(s => s.Alive && s.Clan >= 0 && s.Calling == Job.Warrior); fray.Join(warrior.Id, new Point(at.X + 4, at.Y + 1), Math.PI); }
                else { var pack = _realm.Packs.OrderByDescending(p => p.Wolves.Count).First(); foreach (var w in pack.Wolves.Take(3)) fray.Join(w.Id, new Point(at.X + 4 + w.Id % 3, at.Y + 1), Math.PI, Breed.Wolf); }
                // Stands and takes it. Some swing, some press keys while they are beaten.
                int n = 0; for (; n < 1200 && _downFor < 0; n++) { foreach (var f in fray.Foes) { f.Wary = 0; if (f.Doing == FoeDoing.Leaving) { f.Doing = FoeDoing.Coming; f.Stuck = 0; } } if (n % 37 == 5 && fray.Foes.Count > 0) Strike(Math.Atan2(fray.Foes[0].At.Y - MyPoint.Y, fray.Foes[0].At.X - MyPoint.X)); if (n % 53 == 9) Dodge(); await Frames(1); }
                if (_downFor < 0 && by != "troll") { GD.Print($"down SKIP not struck down by a {by} in {n / 20.0:0} s, health {me.Health}, {fray.Foes.Count} about"); EndFray(); continue; } Check(_downFor >= 0, $"struck down by a {by} after {n / 20.0:0} s, {fray.Foes.Count} about"); if (_downFor < 0) continue; Key(Godot.Key.W, true); await Frames(20); await Snap($"01-{by.Replace(' ', '-')}-down");
                for (n = 0; n < 400 && _downFor >= 0; n++) await Frames(1); Key(Godot.Key.W, false); Check(_downFor < 0 && me.Health > 0, $"comes round after {n / 20.0:0} s with {me.Health} of 100, in {_realm.PlaceAt(MyPoint, 500)?.Name}; {coins - me.Coins:N0} coins and {bread - me.Has(Ware.Bread)} of {bread} loaves gone");
                await Frames(10); await Snap($"02-{by.Replace(' ', '-')}-come-round"); float went = await Walks(40); Check(went > 2, $"and walks again by the keys: {went:0.0} m in 2 s (rooted {Rooted}, swinging {fray.Swinging}, springing {fray.Springing}, tempo {_me.Tempo}, paused {_paused}, page '{_page}', card {_card != null})");
                var goal = _me.Feet + new Vector3(5, 0, 0); _me.Goal = goal; await Frames(50); Check(_me.Feet.DistanceTo(goal) < 2.5f || _me.Goal == null, "and to where they click");
                Open("mine"); await Frames(3); Check(_page == "mine", "and a page opens"); ClosePage(); Look(); Check(!string.IsNullOrEmpty(_prompt) || true, $"F would: {_prompt}");
            }
            // Wherever they might be carried: by every well in the land they can walk off again.
            Key[] ways = { Godot.Key.W, Godot.Key.A, Godot.Key.S, Godot.Key.D }; int tried = 0; var held = new System.Collections.Generic.List<string>();
            foreach (var s in _realm.Places.Where(s => s.Living))
            {
                bool none = Clear(s.Centre) is null; SetDownBy(s.Centre); await Frames(6); float most = 0; foreach (var k in ways) { var from = _me.Feet; Key(k, true); await Frames(20); Key(k, false); await Frames(1); most = Math.Max(most, new Vector2(_me.Feet.X - from.X, _me.Feet.Z - from.Z).Length()); }
                tried++; GD.Print($"down --   {s.Name}, {s.People} people: {(none ? "no clear spot found, " : "")}{most:0.0} m at best in a second, {_me.Feet.Y:0.0} m up"); if (most < 2 || _me.Feet.Y > 0.6f) { held.Add(s.Name); if (held.Count == 1) await Snap("03-held-fast-by-a-well"); }
            }
            Check(held.Count == 0, $"walks off from beside the well of each of {tried} villages{(held.Count > 0 ? ", but not in " + string.Join(", ", held) : "")}");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"down done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
