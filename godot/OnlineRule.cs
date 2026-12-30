using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// The staff of whoever leads a village: taller than they are, with a gilt head and a red ribbon, held upright at their side.
/// shortcut: like the bow it is a shape made here and stands beside the body, not in the fingers; put it in the hand when the art has one.
/// </summary>
public partial class OnlineMain
{
    readonly Dictionary<int, (Node3D Staff, ulong Frame)> _staffs = new(); static StandardMaterial3D? _ribbon;
    /// <summary>Whether somebody who leads has a hand for it. While they work or eat it stands in the ground behind them; whoever fights, falls or sleeps has it put away.</summary>
    static bool CarriesStaff(Does does) => does is Does.Stand or Does.Walk or Does.Run or Does.Talk or Does.Chat or Does.Warm;
    static bool PutsStaffAway(Does does) => does is Does.Climb or Does.Stab or Does.Fray or Does.Guard or Does.Strike or Does.Reel or Does.Fall or Does.Down or Does.Sleep or Does.Creep or Does.Bound or Does.Stocks;

    void ShowStaff(int id, Vector3 feet, float facing, bool carried = true)
    {
        if (!_staffs.TryGetValue(id, out var s))
        {
            _wood ??= new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.24f, 0.13f), Roughness = 0.9f }; _gold ??= new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.72f, 0.2f), Metallic = 0.8f, Roughness = 0.4f }; _ribbon ??= new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.08f, 0.08f), Roughness = 1 };
            var staff = new Node3D(); staff.AddChild(Stick(Vector3.Zero, new(0, 2.1f, 0), 0.05f, _wood)); staff.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.09f, Height = 0.18f }, MaterialOverride = _gold, Position = new(0, 2.16f, 0) });
            staff.AddChild(Stick(new(0, 1.86f, 0), new(0, 1.98f, 0), 0.075f, _ribbon)); staff.AddChild(Stick(new(-0.03f, 1.9f, 0), new(-0.14f, 1.5f, 0.03f), 0.045f, _ribbon)); AddChild(staff); s = (staff, 0);
        }
        var way = WayOf(facing); s.Staff.Position = Rise.Up(feet + new Vector3(-way.Z, 0, way.X) * (carried ? 0.4f : 0.55f) + way * (carried ? 0.18f : -0.35f)); s.Staff.Rotation = new Vector3(0, facing, 0); _staffs[id] = (s.Staff, Engine.GetProcessFrames());
    }
    void Staffs() { ulong now = Engine.GetProcessFrames(); foreach (var (id, s) in _staffs.Where(s => s.Value.Frame + 1 < now).ToList()) { s.Staff.QueueFree(); _staffs.Remove(id); } }

    /// <summary>For looking at it without hands: the tax asked for at the doors, whoever leads, and the notice board; or, for one who leads, what they can tell people.</summary>
    async Task Ruling(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); return so(); }
        async Task Go(Func<Seen?> to, float near) { for (int i = 0; i < 60 && to() is { } q && Map.Distance(new(q.X, q.Y), MyPoint) > near; i++) { var way = Round(MyPoint, new(q.X, q.Y)); _me.Goal = way.Count < 2 ? new Vector3(q.X, 0, -q.Y) : Main.V(way[Math.Min(way.Count - 1, 3)]); await wait(0.3); } _me.Goal = null; if (to() is { } p) _me.Face(new Vector3(p.X, 0, -p.Y)); }
        void Note(string what) => GD.PrintErr($"rule: {_frame!.Hour}h {what}: leads {_visit.Stands.Leads}; {_visit.Stands.Prompt}; {string.Join(" / ", _told.TakeLast(3))}; {string.Join(" | ", _visit.Page?.Lines.Select(l => $"{l.Text} [{string.Join(", ", l.Knobs.Select(k => k.Label))}]") ?? Array.Empty<string>())}");
        _rig.Zoom(0.3f); _rig.Zoom(1.3f); string heard = ""; _visit.Spoke += (_, _, text) => { if (heard == "" && text.StartsWith("The tax for")) heard = text; };
        Seen? Work(string plan) => _frame!.Works.Where(w => w.Plan == plan).OrderBy(w => Map.Distance(w.Place.At, MyPoint)).Select(w => (Seen?)new Seen(0, default, 0, (float)(w.Place.At.X + 1.6 * Math.Cos(w.Place.Facing)), (float)(w.Place.At.Y + 1.6 * Math.Sin(w.Place.Facing)), 0, 0, default, 0, default)).FirstOrDefault();
        if (_visit.Stands.Leads)
        {
            await wait(1); await snap("5-leading-the-village"); var tried = new HashSet<int>(); bool asked = false, told = false;
            for (int i = 0; i < 24 && !(asked && told); i++)
            {
                if (_visit.About.Values.Where(q => !tried.Contains(q.Id) && !q.Beast && !q.Troll && q.Figure is not (LivingWorld.Net.Figure.Girl or LivingWorld.Net.Figure.Boy) && q.Does != Does.Sleep).OrderBy(q => Map.Distance(new(q.X, q.Y), MyPoint)).Cast<Seen?>().FirstOrDefault() is not { } who) { Note("nobody about"); await wait(3); continue; }
                tried.Add(who.Id); await Go(() => _visit.About.TryGetValue(who.Id, out var q) ? q : null, 1.4f); if (!await Till(() => _visit.Stands.Prompt.Contains("speak to"), 2)) { Note($"out of reach, {who.Does}"); continue; } _visit.Do("use"); if (!await Till(() => _visit.Page != null, 4)) continue;
                Knob? Has(string id) => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith(id)).Cast<Knob?>().LastOrDefault();
                if (!asked && Has("follow") is { } follow) { asked = true; Note("may ask"); await snap("6-asking-them-to-follow"); _visit.Do(follow.Id); await wait(1.5); Note("asked"); await snap("7-what-they-say"); }
                if (!told && Has("tax") is { } more) { told = true; Note("may order"); _visit.Do(more.Id.Replace(":1:", ":0:")); await wait(1.5); Note("ordered"); await snap("8-setting-the-tax"); }
                _visit.Do("close"); await wait(0.5);
            }
            return;
        }
        Seen? Gatherer() => _visit.About.Values.Where(q => q.Shows is Palm.Coins or Palm.Goods && !q.Leads).Cast<Seen?>().FirstOrDefault();
        if (await Till(() => Gatherer() != null, 60)) { var g = Gatherer()!.Value.Id; await Go(() => _visit.About.TryGetValue(g, out var q) ? q : null, 3); for (int i = 0; i < 2; i++) { heard = ""; for (int k = 0; k < 120 && heard == ""; k++) { await Go(() => _visit.About.TryGetValue(g, out var q) ? q : null, 3.5f); await wait(0.5); } await wait(0.4); await snap($"{i + 1}-the-tax-is-asked-for"); await wait(3.2); Note($"at a door: {heard}"); await snap($"{i + 1}-what-they-answer"); } }
        else Note("nobody gathers here");
        Seen? Leader() => _visit.About.Values.Where(q => q.Leads).Cast<Seen?>().FirstOrDefault();
        if (await Till(() => Leader() != null, 20)) { await Go(Leader, 2.5f); await wait(1); Note($"the leader, {Leader()?.Does}"); await snap("3-who-leads"); _rig.Yaw += Mathf.Pi; await wait(1); await snap("3-who-leads-from-behind"); _rig.Yaw -= Mathf.Pi; } else Note("no leader in sight");
        await Go(() => Work(Realm.NoticeBoard), 1); await Till(() => _visit.Stands.Prompt.Contains("board"), 3); Note("by the board"); if (_visit.Stands.Prompt.Contains("board")) { _visit.Do("use"); await wait(1.5); await snap("4-the-board"); }
    }
}
