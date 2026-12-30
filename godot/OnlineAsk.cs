using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;
using Looks = LivingWorld.Net.Figure;

// Asking people what is wanted in a village, as a guest of a server: the pictures of it, and the same for the other runs that have something to ask.
public partial class OnlineMain
{
    /// <summary>Whether F would speak to somebody from here: one who stands about, or a household at its door or its tent.</summary>
    bool SomebodyToAsk => _visit.Stands.Prompt is var p && (p.Contains("speak to") || p.Contains("knock at") || p.Contains("call at"));

    /// <summary>For trying it without hands: goes up to one of the villagers who stand nearest, until F would speak to them. False if none is found. Players find their own way.</summary>
    async Task<bool> NearSomebody(Func<double, Task> wait, int nth = 0)
    {
        for (int n = nth; n < nth + 6 && (n > nth || nth > 0 || !SomebodyToAsk); n++)
        {
            var to = _visit.About.Where(q => q.Key != _spoke && q.Value.Figure < Looks.Troll && q.Value.Does is not (Does.Walk or Does.Run) && !_frame!.Counters.Any(c => Map.Distance(c.At, new(q.Value.X, q.Value.Y)) < 9)).Select(q => new Point(q.Value.X, q.Value.Y)).OrderBy(q => Map.Distance(q, MyPoint)).Skip(n % 4).Cast<Point?>().FirstOrDefault();
            if (to == null) { await wait(0.5); continue; }
            foreach (var p in Round(MyPoint, to.Value).Append(to.Value)) { _me.Goal = Main.V(p); for (int i = 0; i < 12 && Map.Distance(p, MyPoint) > 0.6 && _me.Goal != null && Map.Distance(MyPoint, to.Value) > 1.4; i++) await wait(0.1); }
            _me.Goal = null; await wait(0.4); if (SomebodyToAsk) return true;
        }
        return SomebodyToAsk;
    }

    /// <summary>For trying it without hands: asks whoever is nearest what is wanted in the village, and has the page of it open. False if nobody could be asked.</summary>
    async Task<bool> AskAbout(Func<double, Task> wait)
    {
        bool Offers(string id) => _visit.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Can && k.Id == id) == true;
        for (int n = 0; n < 4; n++)
        {
            if (_visit.Page != null) { _visit.Do("close"); await wait(0.4); }
            if (!await NearSomebody(wait, n)) continue; _visit.Do("use"); await wait(0.8);
            // Another player knows no more of the village than we do: then somebody else is asked.
            if (!Offers("jobs")) continue; _visit.Do("jobs"); await wait(0.8); if (_visit.Page?.Title.StartsWith("What is wanted") == true) return true;
        }
        return false;
    }

    /// <summary>For pictures, on a server with --daywork: a day in the field of a household that asked for help, a spell at a time, until it is paid.</summary>
    async Task DayWorking(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        await Till(() => _visit.Stands.Prompt.StartsWith("F  "), 20); string ask = _visit.Stands.Prompt, purse = _visit.Stands.Purse; await snap("1-their-field"); _visit.Do("use"); await Till(() => _visit.Stands.Doing != Busy.None, 5); await wait(1); var doing = _visit.Stands.Doing; await snap("2-at-work");
        await Till(() => _told.Any(t => t.Contains("coins")), 90); await wait(1); await snap("3-paid"); GD.Print($"daywork: asked '{ask}', doing {doing}, purse '{purse}' then '{_visit.Stands.Purse}', told '{string.Join(" / ", _told)}'");
    }

    /// <summary>
    /// For trying it without hands: by a well, where there is nothing to ask; beside somebody, who says what their neighbours want and shows the way to
    /// one of them; and at that door, where it is agreed. The server that is run for it puts the player there; what is done is done with the keys and buttons anybody has.
    /// </summary>
    async Task Asking(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        Knob? Offered(Func<Knob, bool> which) => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && which(k)).Cast<Knob?>().FirstOrDefault();
        await Till(() => _visit.Stands.Purse != "", 20); await wait(4); string byWell = _visit.Stands.Prompt; _visit.Do("use"); await wait(1.2); await snap("1-by-the-well"); bool opened = _visit.Page != null; _visit.Do("close"); _visit.Say("Whom do I ask for work?");
        await Till(() => _visit.Stands.Prompt.Contains("speak to"), 40); await wait(2); await snap("2-somebody-to-ask"); _visit.Do("use"); await Till(() => Offered(k => k.Id == "jobs") != null, 5); await wait(0.6); await snap("3-whoever-is-asked");
        _hud.Command!("jobs"); await Till(() => _visit.Page?.Title.StartsWith("What is wanted") == true, 5); await wait(0.6); await snap("4-what-is-wanted"); string title = _visit.Page?.Title ?? "", lines = string.Join(" | ", _visit.Page?.Lines.Select(l => $"{l.Text} [{string.Join(", ", l.Knobs.Select(k => k.Label))}]") ?? Array.Empty<string>());
        if ((Offered(k => k.Id.StartsWith("seek:") && k.Label.StartsWith("Show me")) ?? Offered(k => k.Id.StartsWith("seek:"))) is not { } show) { GD.PrintErr($"ask: nothing is wanted on '{title}': {lines}"); return; }
        _hud.Command!(show.Id); await Till(() => _visit.Page == null && _visit.Stands.Way != "", 5); await wait(2); await snap("5-the-way-to-them"); string led = _visit.Stands.Way; double far = Map.Distance(_visit.Stands.To, MyPoint);
        await Till(() => _visit.Stands.Prompt.Contains("knock at") || _visit.Stands.Prompt.Contains("call at"), 40); await wait(2); string there = _visit.Stands.Prompt, wayThere = _visit.Stands.Way; await snap("6-where-they-live"); if (there.Contains("knock at")) { _visit.Do("knock"); await Till(() => _visit.Stands.Prompt.Contains("speak to"), 20); } _visit.Do("use"); await Till(() => _visit.Page?.Box != null, 5); await wait(0.6); await snap("7-their-own-box");
        string? job = await Agree(wait, "job."); await wait(1.2); await snap("8-agreed"); _visit.Do("close"); await wait(1.5); await snap("9-the-work");
        GD.Print($"ask: by the well '{byWell}', a page there {opened}; '{title}': {lines}; pressed '{show.Label}', led to '{led}' {far:0} m off; there '{there}', way '{wayThere}'; agreed '{job}', told '{string.Join(" / ", _told)}', way now '{_visit.Stands.Way}', purse '{_visit.Stands.Purse}'");
    }
}
