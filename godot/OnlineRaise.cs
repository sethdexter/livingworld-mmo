using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// Raising a house from a plan, as a guest of a server. This shows where it would stand, walks them up to it and shows them at work; the server
// says whether it may stand there, puts up one piece after another for as long as they stay, and takes the planks.
public partial class OnlineMain
{
    HousePlan? _plan; string _planSaid = ""; Chalk _wasMarked; double _markedAt = -9, _toSiteTill = -1; int _hammered;
    const float HammerSeconds = 0.62f, SplitStroke = 0.8f;

    void BeginRaise()
    {
        _buildPanel.Plans(HousePlan.All); _buildPanel.Planned += id => { _plan = HousePlan.All.First(p => p.Id == id); _built.Whole = true; _built.Turns = 0; _built.Floor = 0; }; _buildPanel.Chosen += _ => { _plan = null; _built.Whole = false; _planSaid = ""; };
    }

    /// <summary>Every frame: the plan under the mouse while it is in hand, or what is still to do where it was marked out.</summary>
    void Planning()
    {
        var s = _visit.Stands; var chalk = s.Chalk;
        if (_building && _plan is { } plan)
        {
            if (_built.Pointed is not { } on) { _built.Outline(null, true); return; }
            var (x, z) = plan.MiddleAt(on.X, on.Z); var all = plan.At(x, z, _built.Turns).ToList(); string? no = all.Select(p => _built.WhyNot(p, null)).FirstOrDefault(w => w != null) ?? (new Vector2(x - _me.Feet.X, z - _me.Feet.Z).Length() > Built.ArmsReach + 6 ? "Too far away. Walk closer." : null); _built.Outline(all, no == null);
            float rent = all.Where(p => p.Floor == 0 && p.Piece.StartsWith("floor")).Sum(p => _sites.TryGetValue(((int)Math.Floor(p.X), (int)Math.Floor(p.Z)), out var site) ? site.Rent : 0);
            string said = $"{plan.Label} takes {plan.Planks} planks, and you carry {s.Planks}. Click to mark it out, R turns it. You can begin with what you have.{(_yard == _visit.Who ? "" : " This goes on your friend's ground.")}{(rent >= 0.05f ? $" The ground costs {rent:0.0} coins a day." : "")} {no}"; if (said != _planSaid) _buildPanel.Say(_buildSaid = _planSaid = said);
        }
        else { _planSaid = ""; _built.Outline(chalk.Plan > 0 && !_building && _yard == chalk.Yard ? chalk.Pieces.Where(p => !_built.Stands(p)).ToList() : null, true); }
        // Once the server has taken the mark, they walk to the front of it by themselves and set to.
        if (chalk != _wasMarked) { if (chalk.Plan > 0 && _time < _markedAt + 4) { _toSiteTill = _time + 12; _me.Goal = InFront(chalk); } else if (chalk.Plan == 0) _toSiteTill = -1; _wasMarked = chalk; }
        if (_toSiteTill < 0) return; if (Rooted || chalk.Plan == 0 || Wish() != Vector3.Zero) { _toSiteTill = -1; return; }
        var side = InFront(chalk) - _me.Feet; side.Y = 0; if (side.Length() > 0.4f && _time < _toSiteTill && _me.Goal != null) return; _toSiteTill = -1; _me.Goal = null; _me.Face(new Vector3(chalk.X, _me.Feet.Y, chalk.Z)); _visit.Do("raise");
    }
    static Vector3 InFront(Chalk c) { float dx = 0, dz = c.House!.Half + 1.5f; for (int i = 0; i < c.Turns; i++) (dx, dz) = (dz, -dx); return new(c.X + dx, 0, c.Z + dz); }

    /// <summary>Asks for the plan to be marked out where it is shown.</summary>
    void MarkOut() { if (_plan is not { } plan || _built.Pointed is not { } on) return; _markedAt = _time; _wasMarked = default; _visit.MarkOut(_yard, plan, on.X, on.Z, _built.Turns); SetBuilding(false); }

    /// <summary>Their own hammer and axe, seen and heard blow by blow. True if that is what they are at.</summary>
    bool Hammering(Busy doing, double since)
    {
        if (doing is not (Busy.Raise or Busy.Split)) return false; bool raise = doing == Busy.Raise; double gone = since / (raise ? HammerSeconds : SplitStroke); _me.Work(raise ? Clip.Hammer : Clip.Chop, (float)(gone % 1));
        int blows = (int)(gone + 0.5); if (blows == _hammered) return true; bool last = blows % (raise ? 3 : 2) == 0; if (blows > 0) _sounds.Play(last ? Noise.CleanChop : Noise.Chop, 0.8f, pitch: raise ? last ? 1.15f : 1.6f : last ? 1.2f : 1); if (raise && last && blows > 0) Shake(0.05f); _hammered = blows; return true;
    }

    /// <summary>For trying it without hands: finds room for a house near by, marks it out, and raises it with the planks they were given; then splits logs.</summary>
    async System.Threading.Tasks.Task Raising(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap, string which)
    {
        async System.Threading.Tasks.Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        var plan = HousePlan.All.First(p => p.Id == which); await Till(() => _visit.Stands.Planks > 0, 20); _rig.Zoom(0.7f); SetBuilding(true); _buildPanel.Press(plan.Id); await wait(0.3); bool fits = false;
        for (int i = 0; i < 80 && !fits; i++)
        {
            double r = 5 + i * 0.12, a = i * 2.4; var on = _me.Feet + new Vector3((float)(r * Math.Cos(a)), 0, (float)(r * Math.Sin(a))); _built.Point(on + Vector3.Up * 20, Vector3.Down, _me.Feet); var (x, z) = plan.MiddleAt(on.X, on.Z); var all = plan.At(x, z, 0).ToList();
            foreach (var p in all) { _visit.AskSite(_yard, p.X, p.Z); await wait(0.04); } await wait(0.3); fits = all.All(p => _built.WhyNot(p, null) == null);
        }
        await wait(0.3); await snap("1-the-plan"); MarkOut(); await Till(() => _visit.Stands.Doing == Busy.Raise, 14); int all0 = plan.Pieces.Count; int Up() => _visit.Stands.Chalk.Pieces.Count(p => _built.Stands(p));
        await Till(() => Up() >= all0 / 2, 40); await snap("2-half-up"); string at = _visit.Stands.Prompt; await Till(() => _visit.Stands.Doing == Busy.None, 40); await wait(0.4); await snap("3-it-stands"); int stands = _visit.Built.Values.Sum(b => b.Lot.Pieces.Count), planks = _visit.Stands.Planks;
        _visit.Do("split"); await wait(4); await snap("4-splitting"); await Till(() => _visit.Stands.Doing == Busy.None, 20); GD.Print($"raise: fits {fits}, at work '{at}', {stands} of {all0} pieces stand, planks {planks} then {_visit.Stands.Planks}, told '{string.Join(" / ", _told)}'");
    }
}
