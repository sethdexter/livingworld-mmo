using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
using Looks = LivingWorld.Net.Figure;
namespace LivingWorld.View;

/// <summary>
/// For pictures taken without hands, with two games joined to one server that was started with --outfit: one player does one
/// thing after another and says which, and the other stands by and takes a picture of each as it looks from outside. Whatever is
/// in those pictures came over the wire, so it is what any other player sees.
/// </summary>
public partial class OnlineMain
{
    async Task Seeing(Func<double, Task> wait, Func<string, Task> snap, bool shows)
    {
        // Only the pictures are drawn: it needs --fixed-fps, and must go if the game gets GPU particles.
        async Task Shoot(string name) { RenderingServer.RenderLoopEnabled = true; for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); RenderingServer.RenderLoopEnabled = false; }
        // The server keeps the time of day, so whatever waits on it is counted on the wall clock and not in frames.
        async Task Real(double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); return so(); }
        async Task Go(Vector3 to, float near) { for (int i = 0; i < 900 && new Vector2(to.X - _me.Feet.X, to.Z - _me.Feet.Z).Length() > near; i++) { if (i % 8 == 0) { var way = Round(MyPoint, new(to.X, -to.Z)); _me.Goal = way.Count < 2 ? to : Main.V(way[Math.Min(way.Count - 1, 3)]); } await wait(0.05); } _me.Goal = null; }
        // What is said is kept here for good: the game's own list forgets a line after twenty seconds of its clock, which runs fast while nothing is drawn.
        var said = new System.Collections.Generic.List<string>(); _visit.Said += (_, text) => said.Add(text); bool Heard(string cue) => said.Any(t => t.Contains(cue));
        RenderingServer.RenderLoopEnabled = false; _rig.Zoom(0.3f); _rig.Zoom(1.4f);
        // They find each other by speaking, which only a player does unasked. Until then the one who watches goes towards whoever
        // else wears mail and is no guard: in a land where everybody new is given mail that is the other.
        for (int i = 0; i < 200 && Friend == null; i++)
        {
            if (i % 4 == 0) _visit.Say(shows ? "Over here." : "Coming.");
            if (!shows && _visit.About.Values.Where(q => q.Armour == 2 && q.Figure != Looks.Guard).Cast<Seen?>().FirstOrDefault() is { } other) _me.Goal = Main.V(new Point(other.X - 3, other.Y));
            await Real(0.3);
        }
        _me.Goal = null; if (Friend is not { } friend) { GD.PrintErr($"seen: nobody else came; {_visit.About.Count} in sight"); return; }
        if (shows)
        {
            // The other says when they stand where the pictures are taken from.
            if (!await Till(() => Heard("Ready"), 150)) GD.PrintErr("seen: the watcher never said they were ready"); await Real(2);
            _visit.Say("Look at my mail."); await Real(6);
            for (int i = 0; i < 8 && _visit.Stands.Arm != Arm.Longbow; i++) { var had = _visit.Stands.Arm; _visit.Do("arm"); await Till(() => _visit.Stands.Arm != had, 2); }
            GD.PrintErr($"seen: in hand {_visit.Stands.Arm}, arrows {_visit.Stands.Arrows}, armour {_visit.Stands.Armour}, a shot takes {_visit.Body.Seconds:0.00} s");
            // Each shot twice: once for the other's picture, and once for a picture of their own.
            foreach (var (word, toward) in new[] { ("north", Math.PI / 2), ("south", -Math.PI / 2) })
            {
                await Real(1); _visit.Say($"I shoot {word}."); await Real(2); Strike(toward); await Real(5);
                Strike(toward); RenderingServer.RenderLoopEnabled = true; await Till(() => Swinging && (_time - _swungAt) / _visit.Body.Seconds > 0.3, 3); await snap($"own-shoots-{word}"); await snap($"own-shoots-{word}-2"); RenderingServer.RenderLoopEnabled = false; await Real(3);
            }
            _visit.Say("I write a paper."); await Real(2); _visit.Say("/write I owe nothing."); await Real(6);
            _visit.Say("I go low."); await Real(1.5); _crouch = true; _me.Goal = _me.Feet + new Vector3(0, 0, 7); await Real(6); _me.Goal = null; _crouch = false;
            await Real(1); _visit.Say("That is all."); await Real(75);
        }
        else
        {
            // Three metres west of the other and turned to them: they stand in the open right half of the picture, clear of the list on
            // the left, and a shot north or south crosses it.
            // Where a wall is in the way of that, from the south-west or the south of them instead.
            foreach (var off in new[] { new Vector3(-3, 0, 0), new Vector3(-2.1f, 0, 2.1f), new Vector3(0, 0, 3) }) { await Go(friend.Shown + off, 0.7f); if (new Vector2(friend.Shown.X + off.X - _me.Feet.X, friend.Shown.Z + off.Z - _me.Feet.Z).Length() < 1.2f) break; }
            _me.Face(friend.Shown); GD.PrintErr($"seen: in place, {new Vector2(friend.Shown.X - _me.Feet.X, friend.Shown.Z - _me.Feet.Z).Length():0.0} m from the other, who is {(friend.Shown.X > _me.Feet.X ? "east" : "west")} of here");
            for (int i = 0; i < 40 && !Heard("my mail"); i++) { _visit.Say("Ready."); await Real(2); }
            async Task See(string cue, Func<Body, bool> seen, string name, double within = 12, int more = 0)
            {
                if (!await Till(() => Heard(cue), 120)) { GD.PrintErr($"seen: never heard '{cue}'"); return; }
                RenderingServer.RenderLoopEnabled = true; bool ok = await Till(() => Friend is { } f && seen(f), within);
                ulong at = Time.GetTicksMsec(); await snap(name); for (int i = 0; i < more; i++) await snap($"{name}-{i + 2}");
                GD.PrintErr($"seen: {name} {(ok ? "seen" : "NOT seen")}: does {Friend?.Is.Does}, figure {Friend?.Is.Figure}, armour {Friend?.Is.Armour}, shows {Friend?.Is.Shows}, limbs {Friend?.Is.Limbs}, facing {Friend?.Is.Facing:0.00}; pictures took {Time.GetTicksMsec() - at} ms");
                RenderingServer.RenderLoopEnabled = false;
            }
            await See("my mail", f => f.Is.Armour == 2, "1-mail-on-another-player", 3);
            await See("shoot north", f => f.Is.Does == Does.Strike, "2-shoots-north", 12, 2);
            await See("shoot south", f => f.Is.Does == Does.Strike, "3-shoots-south", 12, 2);
            await See("write a paper", f => f.Is.Shows == Palm.Paper, "4-paper-held-out");
            await See("go low", f => f.Is.Does == Does.Creep, "5-going-low");
            // Then the nearest guard of the land who is out of doors, wherever they stand.
            await Till(() => Heard("That is all"), 60);
            var guards = _visit.About.Values.Where(q => q.Figure == Looks.Guard && q.Does != Does.Fall).OrderBy(q => Map.Distance(new(q.X, q.Y), MyPoint)).ToList();
            GD.PrintErr($"seen: hour {_frame?.Hour}, guards in sight: {string.Join("; ", guards.Select(q => $"{Map.Distance(new(q.X, q.Y), MyPoint):0} m {q.Does} armour {q.Armour}"))}");
            if (guards.Count > 0)
            {
                // South-west of where the guard stands now, so that they are up and to the right in the picture.
                int id = _visit.About.First(q => q.Value.Equals(guards[0])).Key; Seen g = guards[0];
                for (int i = 0; i < 3; i++) { if (_visit.About.TryGetValue(id, out var now)) g = now; if (Map.Distance(new(g.X - 2.5, g.Y - 2.5), MyPoint) < 1.2) break; await Go(Main.V(new Point(g.X - 2.5, g.Y - 2.5)), 0.8f); }
                _me.Face(Main.V(new Point(g.X, g.Y))); await Real(1);
                await Shoot("6-guard-on-post"); _rig.Zoom(2.2f); await Real(2); await Shoot("7-guard-on-post-from-further-off"); _rig.Zoom(0.45f);
            }
            // Last the notice board of the place, and what stands on it.
            if (_frame!.Works.Where(w => w.Plan == "notice_board").OrderBy(w => Map.Distance(w.Place.At, MyPoint)).Cast<Work?>().FirstOrDefault() is { } board)
            {
                var front = new Point(board.Place.At.X + 1.6 * Math.Cos(board.Place.Facing), board.Place.At.Y + 1.6 * Math.Sin(board.Place.Facing));
                await Go(Main.V(front), 0.5f); _me.Face(Main.V(board.Place.At)); await Real(1.5); await Shoot("8-notice-board");
                _visit.Do("use"); await Real(2); await Shoot("9-notice-board-read"); GD.PrintErr($"seen: board {Map.Distance(board.Place.At, MyPoint):0.0} m off, prompt '{_visit.Stands.Prompt}'");
            }
            else GD.PrintErr($"seen: no notice board among {_frame.Works.Length} works");
        }
    }
}
