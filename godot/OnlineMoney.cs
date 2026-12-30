using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace LivingWorld.View;

/// <summary>
/// For pictures taken without hands, of money. On a server started with --mint: the mint and its scales, a player's purse, coin struck at a forge of
/// their own, coin in the hand, and money buried. On one without, a young land: goods paid in place of coin.
/// </summary>
public partial class OnlineMain
{
    async Task Paying(Func<string, Task> snap)
    {
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); return so(); }
        Task Real(double seconds) => Till(() => false, seconds);
        async Task Walk(Vector3 to, float near, double seconds) { _me.Goal = to; await Till(() => _me.Feet.DistanceTo(to) < near, seconds); _me.Goal = null; }
        Knob? Offered(string id) => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith(id)).Cast<Knob?>().FirstOrDefault();
        async Task Purse() { _visit.Do("close"); await Real(0.5); _visit.Do("mine"); await Till(() => Offered("purse") != null, 6); _visit.Do("purse"); await Till(() => _visit.Page?.Title == "Your purse", 6); await Real(0.5); }
        void Note(string at) => GD.PrintErr($"money: {at}: purse '{_visit.Stands.Purse}', shows {_visit.Stands.Shows}, hands {_visit.Stands.Hands}, told '{_told.LastOrDefault()}'");
        await Till(() => _visit.Stands.Purse != "" && _frame != null, 20); await Real(2);
        _rig.Zoom(0.55f);
        if (_visit.Things.Where(t => t.Own == Own.Scales).Cast<Thing?>().FirstOrDefault() is { } scales)
        {
            // Their own forge is the one they start beside, so that comes first.
            foreach (var (forge, turn) in _visit.Things.Where(t => t.Craft == Job.Smith).OrderBy(t => Map.Distance(new(t.X, t.Y), MyPoint)).Take(2).SelectMany(t => new[] { 0f, 1.57f, -1.57f, 3.14f }.Select(a => (t, a))).ToArray())
            {
                await Walk(new Vector3(forge.X + 1.3f * Mathf.Sin(turn), 0, -forge.Y + 1.3f * Mathf.Cos(turn)), 0.6f, 5); _me.Face(new Vector3(forge.X, 0, -forge.Y)); await Real(0.4); await Purse(); if (Offered("strike:80:-1") != null) break;
            }
            Note("purse with silver"); await snap("1-a-purse-with-silver");
            if (Offered("strike:80:-1") is { } strike) { _rig.Yaw += Mathf.Pi * 0.8f; await Real(0.8); _visit.Do(strike.Id); await Real(0.3); _visit.Do("close"); await Till(() => _visit.Stands.Hands == Does.Hammer, 1.5); await Real(0.2); Note("strikes"); await snap("2-striking-coin"); } else GD.PrintErr("money: no forge to strike at");
            _me.Face(_me.Feet + new Vector3(Mathf.Sin(_rig.Yaw), 0, Mathf.Cos(_rig.Yaw)) * 4); await Purse(); _visit.Do("weigh"); await Till(() => _visit.Stands.Shows == Palm.Coins, 1); await Real(0.3); Note("weighed"); await snap("3-weighed-and-in-the-hand");
            var mint = _frame!.Works.OrderBy(w => Map.Distance(w.Place.At, new(scales.X, scales.Y))).First().Place; var stand = Main.V(new Point(scales.X + 1.4 * Math.Cos(mint.Facing) + 0.8 * Math.Sin(mint.Facing), scales.Y + 1.4 * Math.Sin(mint.Facing) - 0.8 * Math.Cos(mint.Facing)));
            await Walk(stand, 0.7f, 20); _me.Face(new Vector3(scales.X, 0, -scales.Y)); await Real(1); Note("at the mint"); await snap("4-the-mint-and-its-scales");
        }
        else GD.PrintErr("money: no mint in sight");
        await Purse(); Note("purse"); await snap("5-the-purse");
        // A few steps off, in the open, some of it goes into the ground.
        for (int i = 0; i < 6 && !_visit.Things.Any(t => t.Own == Own.Dug); i++) { _visit.Do("close"); var to = _me.Feet + new Vector3(3 * Mathf.Cos(i), 0, 3 * Mathf.Sin(i)); _me.Goal = to; await Till(() => _me.Feet.DistanceTo(to) < 0.5f, 5); _me.Goal = null; await Purse(); if (Offered("bury:50") is { } bury) _visit.Do(bury.Id); else if (Offered("bury:1000000") is { } all) _visit.Do(all.Id); await Till(() => _visit.Things.Any(t => t.Own == Own.Dug), 2); }
        _visit.Do("close"); await Real(0.5); if (_visit.Things.Where(t => t.Own == Own.Dug).Cast<Thing?>().FirstOrDefault() is { } dug) { var by = new Vector3(dug.X + 1.4f, 0, -dug.Y - 0.6f); _me.Goal = by; await Till(() => _me.Feet.DistanceTo(by) < 0.5f, 5); _me.Goal = null; _me.Face(new Vector3(dug.X, 0, -dug.Y)); await Real(0.8); } Note("buried"); await snap("6-the-earth-was-turned");
        // To somebody of the land who is out of doors near by, to trade: the box, and what is in the hand after it.
        for (int i = 0; i < 12; i++)
        {
            if (_visit.Stands.Prompt.StartsWith("F  speak") || _visit.Stands.Prompt.StartsWith("F  look over the stall")) { _visit.Do("use"); if (await Till(() => _visit.Page?.Box is { Take: true, Theirs.Length: > 0 }, 3)) break; _visit.Do("close"); }
            var stall = _frame!.Counters.OrderBy(c => Map.Distance(c.At, MyPoint)).Cast<Counter?>().FirstOrDefault(); var near = i % 2 == 0 && stall is { } s && Map.Distance(s.At, MyPoint) < 250 ? Main.V(new Point(s.At.X + 1.6 * Math.Cos(s.Facing), s.At.Y + 1.6 * Math.Sin(s.Facing))) : _folkSeen.Values.Where(b => b.Is.Does is not (Does.Sleep or Does.Down)).OrderBy(b => b.Shown.DistanceTo(_me.Feet)).Skip(i / 2).Select(b => (Vector3?)b.Shown).FirstOrDefault() ?? _me.Feet;
            _me.Goal = near; await Till(() => _me.Feet.DistanceTo(near) < 1.2f || _visit.Stands.Prompt.StartsWith("F  speak"), 45); _me.Goal = null; _me.Face(stall is { } st && i % 2 == 0 ? Main.V(st.At) : near); await Real(0.6);
        }
        if (_visit.Page?.Box is not { } box || box.Theirs.Length == 0) { GD.PrintErr($"money: nobody to trade with, prompt '{_visit.Stands.Prompt}'"); return; }
        _visit.Do($"lift:{(int)box.Theirs[0].What}:1"); await Real(0.6); _visit.Do("even"); await Real(0.8); Note("a trade"); await snap("7-the-trade-box"); if (_visit.Page?.Box is { Can: true } last) _visit.Do($"shake:{last.Stamp}"); await Real(0.5); _visit.Do("close"); await Till(() => _visit.Stands.Shows != Palm.Nothing, 1); Note("paid"); await snap("8-paid");
    }
}
