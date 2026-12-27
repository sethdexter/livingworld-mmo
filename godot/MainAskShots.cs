using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Work is heard of from people and agreed with whoever wants it, never asked of a well: --fixed-fps 20 -- --ask-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunAskShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"ask {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        async Task To(Point p) { _me.Teleport(Main.V(p)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, 22, _rig.Yaw, false); await Frames(6); Look(); }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); var me = _self!;
            // A village where some household wants something a newcomer could do.
            Settlement? s = null; RealmJob? job = null; foreach (var p in _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People)) if (_realm.Board(p.Id).FirstOrDefault(j => j.Client >= 0 && _realm.WhyNot(me, j, listed: true) == null) is { } j) { s = p; job = j; break; }
            Check(job != null, $"somebody wants something done: {job?.Text} ({s?.Name})"); if (job == null || s == null) return;
            // By the well, with nobody in reach: nothing is asked of it.
            var well = s.Works.Where(w => w is { Plan: "well", Done: true }).Select(w => w.Place.At).DefaultIfEmpty(s.Centre).First(); Point? by = null; for (int i = 0; i < 40 && by == null; i++) { var q = new Point(well.X + 3.5 * Math.Cos(i * 0.7), well.Y + 3.5 * Math.Sin(i * 0.7)); await To(q); if (_hand != Hand.Person && _hand != Hand.Stall && _hand != Hand.Door) by = q; }
            Check(by != null && !(_prompt ?? "").Contains("well"), $"by the well F {(string.IsNullOrEmpty(_prompt) ? "does nothing" : "would: " + _prompt)}"); await Snap("01-by-the-well");
            // Somebody out of doors is asked what is wanted.
            int who = -1; Point stood = default; for (int h = 0; h < 30 && who < 0; h++) { for (int i = 0; i < _frame.Count && who < 0; i++) if (_realm.Souls[_frame.Walkers[i].Id] is { Alive: true, Clan: < 0, Family: >= 0 } soul && soul.Years(_realm.Day) >= 14 && _realm.Families[soul.Family].Place == s.Id && soul.Family != job.Client && _frames.Where(soul.Id, Part, _frame) is { Indoors: false } there && Map.Distance(there.At, s.Centre) < s.Streets.Reach && !_frame.Counters.Any(c => Map.Distance(c.At, there.At) < 7)) { who = soul.Id; stood = there.At; } if (who < 0) { Take(_frames.Next()); _hourPart = 0.5; await Frames(2); } }
            Check(who >= 0, who >= 0 ? $"{_realm.Souls[who].Name} is out of doors at {_frame.Hour}:00" : "nobody is out of doors"); if (who < 0) return;
            job = _realm.Board(s.Id).FirstOrDefault(j => j.Client >= 0 && _realm.Souls[who].Family != j.Client && _realm.WhyNot(me, j, listed: true) == null) ?? job;
            await To(new Point(stood.X + 1.2, stood.Y)); for (int i = 0; i < 40 && _hand != Hand.Person; i++) { if (_frames.Where(who, Part, _frame) is { } now) await To(new Point(now.At.X + 1.2, now.At.Y)); await Frames(2); Look(); }
            Check(_hand == Hand.Person, $"F would: {_prompt}"); Open("person:" + (_hand == Hand.Person ? _handId : who)); await Frames(3); await Snap("02-somebody-to-ask"); FolkDo("folk:jobs"); await Frames(3); await Snap("03-what-is-wanted-here");
            Check(_page == "jobs" && (_box == null || !_box.Pledges.Any(t => t.Id.StartsWith($"job.{(int)job.Kind}.{job.Client}."))), "what a household wants cannot be agreed behind its back");
            string key = $"folk:seek:{job.Client}:{(int)job.Kind}:{(int)job.What}:{job.Target}"; FolkDo(key); await Frames(3); var f = _realm.Families[job.Client]; var door = DoorOf(f);
            Check(_toward != null && Map.Distance(_toward.At, door) < 1, $"the arrow leads to the {_realm.NameOf(f)} family's door, {Map.Distance(door, MyPoint):0} m off"); await Snap("04-the-way-to-their-door");
            for (int i = 0; i < 5; i++) { Prospecting(true); await Frames(10); } Check(_toward != null && Map.Distance(_toward.At, door) < 1, "and still does a little later");
            // At their door it is agreed in the one box, as anything is.
            await To(door); await Frames(10); Prospecting(true); int had = _realm.Tasks.Count(t => t.Who == me && t.State == JobState.Open); Open($"trade:{job.Client}"); await Frames(3);
            var term = _realm.Terms(me, job.Client, MyPoint).FirstOrDefault(t => t.Job != null && t.Job.Kind == job.Kind && t.Job.What == job.What); Check(term != null, $"the {_realm.NameOf(f)} family ask it themselves: {term?.Name} {term?.Worth}");
            if (term != null) { FolkDo($"want:{term.Id}"); FolkDo("even"); await Frames(3); await Snap("05-agreed-with-them"); FolkDo($"shake:{_box?.Stamp}"); await Frames(3); Check(_realm.Tasks.Count(t => t.Who == me && t.State == JobState.Open) == had + 1, $"and it is taken on: {_realm.Tasks.LastOrDefault(t => t.Who == me)?.Job.Text}"); }
            ClosePage(); await Frames(5); await Snap("06-the-work-is-yours");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"ask done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
