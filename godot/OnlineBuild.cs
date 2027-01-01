using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// The builder's hand, as a guest of a server. This shows where a piece would go and asks for it; the server puts it up, takes the planks and blocks, and tells everybody near.
public partial class OnlineMain
{
    Built _built = null!; BuildPanel _buildPanel = null!; bool _building; int _builtSeen = -1, _yard = -1; (int, int) _marksSeen; string _buildSaid = "";
    /// <summary>What the land has said of the spots pointed at, for the yard in hand, and when it was asked.</summary>
    readonly Dictionary<(int X, int Z), (string? Why, double At, float Rent)> _sites = new(); (int X, int Z)? _toAsk; double _askedLast; string? _siteFor;
    /// <summary>How near a friend's house somebody has to stand for their hand to be on it and not on a house of their own.</summary>
    const float ByAHouse = 12;

    void BeginBuild()
    {
        AddChild(_built = new Built { Name = "Built", Ladders = _me.Ladders });
        _built.Ground = at =>
        {
            var cell = ((int)Math.Floor(at.X), (int)Math.Floor(-at.Y)); if (_sites.TryGetValue(cell, out var known) && _time < known.At + 5) return known.Why; _toAsk = cell; return known.Why;
        };
        _hud.AddChild(_buildPanel = new BuildPanel { Theme = _hud.Look, Visible = false }); _buildPanel.Made += TakeMarked; _buildPanel.Here += () => { SetBuilding(false); _visit.Do("here"); }; _buildPanel.Chosen += piece => { _built.Part = _built.Parts.Find(p => p.Piece == piece) ?? _built.Part; _built.Turns = 0; }; _buildPanel.Fill(_built.Parts); BeginRaise();
    }
    void Answered(float x, float z, string why, float rent) { _sites[((int)Math.Floor(x), (int)Math.Floor(z))] = (why == "" ? null : why, _time, rent); _built?.AskAgain(); }

    /// <summary>Call every frame, after the walker has moved.</summary>
    void Building(float delta)
    {
        _built.DoorIs ??= _visit.Door; _built.DoorLocked ??= _visit.DoorLocked;
        int yard = YardInHand();
        if (yard != _yard || _builtSeen != _visit.BuiltVersion)
        {
            if (yard != _yard) _sites.Clear(); _yard = yard; _builtSeen = _visit.BuiltVersion;
            _built.Bring(_visit.Built.Where(b => b.Key.Yard == yard).Select(b => b.Value.Lot), _visit.Built.Where(b => b.Key.Yard != yard).Select(b => b.Value.Lot)); _built.AskAgain();
        }
        if (_marksSeen != (_visit.MarksVersion, yard) || _built.MarksStale) { _marksSeen = (_visit.MarksVersion, yard); _built.ShowMarks(_visit.Marks, yard); _built.AskAgain(); }
        if (_building && (Rooted || _visit.Gone != null)) SetBuilding(false);
        if (_building)
        {
            if (_shots == null) { var mouse = GetViewport().GetMousePosition(); PointAt(_rig.Cam.ProjectRayOrigin(mouse), _rig.Cam.ProjectRayNormal(mouse)); }
            if (_toAsk is { } cell && _time >= _askedLast + 0.15) { _askedLast = _time; _toAsk = null; _visit.AskSite(_yard, cell.X + 0.5f, cell.Z + 0.5f, _siteFor); }
            string? kind = _built.Part?.Piece is { } inHand && Realm.IsWorkPiece(inHand) ? inHand : null; if (kind != _siteFor) { _siteFor = kind; _sites.Clear(); _built.AskAgain(); }
            var part = _built.Part; var s = _visit.Stands; _buildPanel.Wanted(HasBuildingJob && Marked() is { } next ? $"Marked for today: {Lots.PartOf(LivingWorld.Sim.Raising.InMenu(next.Piece))?.Label.ToLowerInvariant()}. Take one in hand" : null);
            bool tentIs = part?.Piece == "camp_tent"; string takes = part == null ? "" : part.Piece == "camp_tent" ? $"A tent takes {Realm.ClothForATent} lengths of cloth or {Realm.ClothForATent} hides, and {Realm.PolesForATent} logs for its poles. R turns it. A right click strikes it." : $"{part.Label} takes {part.Takes}.";
            // Nobody has to have all of it at once: what is lacking is brought to the outline.
            if (_built.OnMark is { } mark) takes = $"{mark.Part.Label} is marked out here, and {new Makings(mark.Planks, mark.Blocks, mark.Many, mark.Of).Said} of the {mark.Part.Takes} it takes lies by it. Click lays down what you have for it."; else if (part != null && !tentIs && part.Planks + part.Blocks + part.Many > 0) takes += " If you have not all of it, click marks it out with what you have, and you or anybody can bring the rest.";
            if (_onSite != null && part != null) takes = part.Planks == 0 ? $"{part.Label}: what it takes lies by the house." : $"{part.Label} takes {part.Planks} planks: theirs if enough lie by the house, or your own, which they pay for.";
            bool tent = tentIs;      // no part of any house, and no ground rent is asked for it
            string said = tent ? $"{takes}\n{_built.Problem ?? ""}" : $"{takes} You carry {s.Planks} planks and {s.Blocks} dressed blocks.\n{(_yard == _visit.Who ? "" : "This goes on your friend's house. ")}Floor {_built.Floor}. {(_onSite != null ? _fits ?? "It goes there. Click puts it up." : _built.Problem ?? "")}{(_onSite == null && _built.Problem == null && _built.Floor == 0 && _built.Aimed is { } aim && _sites.TryGetValue(((int)Math.Floor(aim.X), (int)Math.Floor(aim.Z)), out var site) && site.Rent >= 0.05f ? $"The village wants {site.Rent:0.0} a day for this square." : "")}"; if (_plan == null && said != _buildSaid) _buildPanel.Say(_buildSaid = said);
        }
        else _onSite = null;
        // What is marked glows as soon as a piece of the kind is in hand, so that the builder sees where to take it.
        _houses.InHand(!_building ? null : _onSite?.Place.At ?? (HasBuildingJob ? Near()?.Place.At : null), _built.Part?.Piece, _onSite != null ? _shownAs : null, _fits == null); _built.Aside = _onSite != null; Planning();
        _built.Look(_me.Feet, delta);
    }

    /// <summary>The nearest house we may build on, if we stand by one; otherwise our own.</summary>
    int YardInHand()
    {
        int best = _visit.Who; float least = ByAHouse; var feet = _me.Feet;
        foreach (var (key, (may, lot)) in _visit.Built)
        {
            if (!may || Mathf.Abs(lot.X - feet.X) > Lot.Reach + ByAHouse || Mathf.Abs(lot.Z - feet.Z) > Lot.Reach + ByAHouse) continue;
            foreach (var p in lot.Pieces) { float far = new Vector2(lot.X + p.X - feet.X, lot.Z + p.Z - feet.Z).Length(); if (far < least) { least = far; best = key.Yard; } }
        }
        return best;
    }

    void SetBuilding(bool on)
    {
        _building = _built.Building = on; _buildPanel.Visible = on; if (on) _visit.Do("close");
        if (on) _hud.Flash("Building. Click puts the piece up, right click takes one down, R turns it, PgUp and PgDn change the floor, Ctrl+Z takes back the last, B puts the hand down.");
    }
    /// <summary>The house somebody has going up that the builder's hand is over, how the piece in hand would stand on it, and why it cannot. It is aimed on that house's own grid, by the rules of a house of one's own.</summary>
    LivingWorld.Sim.Home? _onSite; Laid _shownAs; string? _fits;
    void PointAt(Vector3 from, Vector3 way)
    {
        _built.Point(from, way, _me.Feet); _onSite = null; if (_plan != null || _built.Part is not { } part || _built.Pointed is not { } on) return; var spot = new Point(on.X, -on.Z);
        foreach (var h in _frame!.Homes)
        {
            if (h.Wanted is not { Length: > 0 } wanted || Map.Distance(h.Place.At, spot) > 14) continue; var plot = new Pitch(h.Place, 0, 0, 0); var standing = (h.Standing ?? Array.Empty<Laid>()).ToList();
            if (!wanted.Concat(standing).Any(w => Map.Distance(plot.On(w.X, w.Z), spot) < 1.5)) continue;
            (_shownAs, _, _fits) = LivingWorld.Sim.Raising.Aim(h.Place, standing, wanted, part, spot, _built.Floor, _built.Turns); _onSite = h; if (_fits == null && Map.Distance(spot, MyPoint) > Realm.PieceReach) _fits = "Too far away. Walk closer."; return;
        }
    }
    /// <summary>Whether they have given their word on a day's building here. Somebody stepping up to them takes the prompt, but not the way they are shown.</summary>
    bool HasBuildingJob => _visit.Stands.Prompt.StartsWith("B  put up") || _visit.Stands.Way == "put in a day's building" && Near() is { } h && Map.Distance(h.Place.At, _visit.Stands.To) < 16;
    /// <summary>The nearest house that wants pieces, and the next of them.</summary>
    LivingWorld.Sim.Home? Near() => _frame!.Homes.Where(h => h.Wanted is { Length: > 0 } && Map.Distance(h.Place.At, MyPoint) < 20).OrderBy(h => Map.Distance(h.Place.At, MyPoint)).Cast<LivingWorld.Sim.Home?>().FirstOrDefault();
    Laid? Marked() => Near()?.Wanted![0];
    /// <summary>Takes such a piece in hand, as if picked from the list, on the floor it is wanted on. Where it goes, and which way round, is the builder's to find.</summary>
    void TakeMarked() { if (Marked() is not { } next) return; _buildPanel.Take(LivingWorld.Sim.Raising.InMenu(next.Piece)); _built.Floor = Lots.FloorOf(next); }
    void PutPiece()
    {
        if (_onSite != null && _fits is { } not) { _hud.Flash(not); return; }
        if (_built.Part is not { } part || _built.Pointed is not { } spot) return; if (_onSite == null && _built.Problem is { } why) { _hud.Flash(why); return; }
        _visit.PutUp(_yard, part.Piece, spot.X, spot.Z, _built.Floor, _built.Turns);
    }

    /// <summary>True if the builder's hand took the key or the click.</summary>
    bool BuildInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true } key)
        {
            if (key.Keycode == Key.B && !key.Echo) { SetBuilding(!_building && !Rooted); return true; } if (!_building) return false;
            switch (key.Keycode)
            {
                case Key.R: _built.Turns++; return true;
                case Key.Pageup: _built.Floor = Math.Min(Lots.TopFloor, _built.Floor + 1); return true; case Key.Pagedown: _built.Floor = Math.Max(0, _built.Floor - 1); return true;
                case Key.Z when key.CtrlPressed: _visit.TakeBack(); return true; case Key.Escape: SetBuilding(false); return true;
            }
            return false;
        }
        if (!_building || e is not InputEventMouseButton { Pressed: true } click) return false;
        if (click.ButtonIndex == MouseButton.Left) { if (_plan != null) MarkOut(); else PutPiece(); return true; }
        if (click.ButtonIndex == MouseButton.Right) { if (_built.Pointed is { } spot) _visit.TakeDown(_yard, spot.X, spot.Z, _built.Floor, _built.Part?.Piece); return true; }
        return false;
    }

    /// <summary>For trying it without hands, with somebody at the server who puts up a hut near by and locks its door: up to the door, against it, and in once it is broken.</summary>
    async Task Doorstep(Func<double, Task> wait, Func<string, Task> snap)
    {
        int puts = 0; _visit.Put += _ => puts++;
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); }
        (Lot Lot, Laid Piece)? Barred() { foreach (var b in _visit.Built.Values) foreach (var p in b.Lot.Pieces) if (_visit.Door(b.Lot, p) == DoorIs.Barred) return (b.Lot, p); return null; }
        await Till(() => Barred() != null, 40); if (Barred() is not { } d) { GD.PrintErr("door: no locked door in sight"); return; } var door = new Vector3(d.Lot.X + d.Piece.X, 0, d.Lot.Z + d.Piece.Z); var before = door + new Vector3(0, 0, 1.4f); var inside = door - new Vector3(0, 0, 1.6f);
        async Task Go(Vector3 to, double seconds) { _me.Goal = to; await Till(() => _me.Feet.DistanceTo(to) < 0.4f, seconds); _me.Goal = null; await wait(0.3); }
        foreach (var p in Round(MyPoint, new(before.X, -before.Z))) await Go(Main.V(p), 3); await Go(before, 8); puts = 0; await snap("1-locked"); await Go(inside, 3); bool held = _me.Feet.Z > door.Z; GD.PrintErr($"door: walked at it and {(held ? "stayed out" : "went through")}, {_me.Feet - door}, put back {puts} times"); await Go(before, 3);
        await Till(() => _visit.Stands.Prompt.Contains("the door"), 4); _visit.Do("use"); await Till(() => _visit.Page?.Title == "A door", 4); await wait(0.3); await snap("2-its-page"); _visit.Do("doorbreak"); await Till(() => _visit.Door(Now().Lot, Now().Piece) == DoorIs.Broken, 5); await wait(0.5); _visit.Do("close"); await snap("3-broken-in"); await Go(inside, 4); await snap("4-inside");
        GD.PrintErr($"door: then {(_me.Feet.Z < door.Z ? "went in" : "did not get in")}, prompt '{_visit.Stands.Prompt}', told '{string.Join(" / ", _told)}'");
        (Lot Lot, Laid Piece) Now() { foreach (var b in _visit.Built.Values) if (b.Lot.X == d.Lot.X && b.Lot.Z == d.Lot.Z) foreach (var p in b.Lot.Pieces) if (p == d.Piece) return (b.Lot, p); return d; }
    }

    /// <summary>For trying it without hands, with somebody at the server who has wronged us: into the village, up to somebody, and the village is told.</summary>
    async Task Telling(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); }
        Knob? Tell() => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Id == "tellof").Cast<Knob?>().FirstOrDefault();
        await wait(6); var wells = _visit.Now!.Works.Where(w => w.Plan == "well").Select(w => w.Place.At).OrderBy(p => Map.Distance(p, MyPoint)).ToList(); if (wells.Count == 0) { GD.PrintErr("tell: no well"); return; }
        var by = new Point(wells[0].X + 2.5, wells[0].Y - 2.5); foreach (var p in Round(MyPoint, by).Append(by)) { _me.Goal = Main.V(p); await Till(() => Map.Distance(p, MyPoint) < 0.6, 5); } _me.Goal = null; await NearSomebody(wait);
        _visit.Do("mine"); await Till(() => Tell() != null, 5); await wait(0.4); await snap("1-to-tell"); if (Tell() is { Can: true }) _visit.Do("tellof"); await Till(() => Tell() is { Can: false }, 4); await wait(0.4); await snap("2-told"); GD.PrintErr($"tell: told '{string.Join(" / ", _told)}'");
    }

    /// <summary>For trying it without hands, with somebody at the server whom the village is looking for: they hear of it from whoever they ask, find them, and strike them down.</summary>
    async Task Bounty(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); }
        bool Offers(string id) => _visit.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Can && k.Id == id) == true;
        await wait(5); await AskAbout(wait); await Till(() => Offers("wanted"), 4); await wait(0.4); await snap("1-talk-of-the-village"); _visit.Do("wanted"); await Till(() => _visit.Page?.Title.StartsWith("Looked for") == true, 4); await wait(0.4); await snap("2-looked-for");
        _visit.Do("close"); _visit.Say("Where are they?"); var from = MyPoint; await Till(() => Map.Distance(from, MyPoint) > 5, 8); await wait(3); _visit.Do("use"); await Till(() => _visit.Page != null, 4); await wait(0.4); await snap("3-it-is-they"); _visit.Do("close"); _visit.Do("arm"); await wait(1);
        string had = _visit.Stands.Purse; for (int i = 0; i < 14 && !_told.Any(t => t.Contains("takes them")); i++) { _visit.Strike(0); await wait(1.2); if (i == 1) await snap("4-struck"); } await snap("5-brought-in"); await wait(1.5); await snap("6-paid");
        GD.PrintErr($"tell: purse '{had}' then '{_visit.Stands.Purse}', told '{string.Join(" / ", _told)}'");
    }

    /// <summary>For trying it without hands, with somebody at the server who keeps a bar near by: in at the door, and an evening at it.</summary>
    async Task Evening(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); }
        async Task Go(Vector3 to, double seconds) { _me.Goal = to; await Till(() => _me.Feet.DistanceTo(to) < 0.4f, seconds); _me.Goal = null; await wait(0.3); }
        await Till(() => _visit.Things.Any(t => t.Own == Own.Bar && t.Built >= 1), 60); var bar = _visit.Things.FirstOrDefault(t => t.Own == Own.Bar); var way = _visit.Built.Values.SelectMany(b => b.Lot.Pieces.Where(p => p.Piece.Contains("_door")).Select(p => new Vector3(b.Lot.X + p.X, 0, b.Lot.Z + p.Z))).FirstOrDefault(); if (bar.Own != Own.Bar || way == default) { GD.PrintErr("evening: no bar in sight"); return; }
        var before = way + new Vector3(0, 0, 1.6f); foreach (var p in Round(MyPoint, new(before.X, -before.Z))) await Go(Main.V(p), 3); await Go(before, 8); await Go(way - new Vector3(0, 0, 1.2f), 4); await Go(new Vector3(bar.X, 0, -bar.Y + 1.2f), 4); await Till(() => _visit.Stands.Prompt.Contains("the bar"), 4); await snap("1-at-the-bar");
        _visit.Do("use"); await Till(() => _visit.Page?.Title == "A bar", 4); await wait(0.3); await snap("2-the-price"); await Agree(wait, "cheer."); await wait(1); await snap("3-an-evening"); GD.PrintErr($"evening: prompt '{_visit.Stands.Prompt}', told '{string.Join(" / ", _told)}'");
    }

    /// <summary>For trying it without hands: put down by a ruin with a tool, they look it over and take timber from it until the day is done.</summary>
    async Task OldTimber(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); } Knob? Take() => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith("taketimber")).Cast<Knob?>().FirstOrDefault();
        await Till(() => _visit.Stands.Prompt.Contains("ruin"), 60); await wait(4); await snap("1-a-ruin"); int stood = Pieces(), spells = 0; string first = ""; _visit.Paged += p => first += (p?.Title ?? "none") + "; ";
        for (int i = 0; i < 8 && Take() == null; i++) { if (_visit.Page != null) { _visit.Do("close"); await wait(0.5); } if (!_visit.Stands.Prompt.Contains("ruin")) { await wait(1); continue; } _visit.Do("use"); await Till(() => _visit.Page != null, 2); }
        GD.Print($"chest: pages {first}"); await wait(0.5); await snap("2-its-page");
        for (; spells < 4 && Take() is { } k; spells++) { _visit.Do(k.Id); await wait(1.2); } await snap("3-after"); _visit.Do("close"); await wait(2); await snap("4-what-is-left");
        GD.Print($"chest: old timber, {spells} spells, {stood} pieces before and {Pieces()} after, planks {_visit.Stands.Planks}, told '{string.Join(" / ", _told)}'");
        int Pieces() => _frame!.Homes.Where(h => h.Standing != null).OrderBy(h => Map.Distance(h.Place.At, MyPoint)).First().Standing!.Length;
    }

    /// <summary>For trying it without hands, with somebody at the server who sees to it that there is something to put by, and that the chest is then another's: three walls and a floor, a chest on it, and a hand in it.</summary>
    async Task Peace(Func<double, Task> wait, Func<string, Task> snap)
    {
        // Whoever robbed this one stands before them, owns up, and is forgiven.
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); } string? Offered() => _visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Id.StartsWith("forgive:")).Id;
        await Till(() => _told.Any(t => t.Contains("owns up")), 60); await wait(1); await snap("1-they-own-up"); _visit.Do("use"); await Till(() => Offered() != null, 6); await wait(0.5); await snap("2-to-settle"); if (Offered() is { } id) _visit.Do(id); await wait(1.5); await snap("3-settled");
        GD.Print($"chest: peace, prompt '{_visit.Stands.Prompt}', told '{string.Join(" / ", _told)}'");
    }

    async Task Coffer(Func<double, Task> wait, Func<string, Task> snap)
    {
        ulong began = Time.GetTicksMsec(); int Stands() => _visit.Built.Values.Sum(b => b.Lot.Pieces.Count); Knob? Offered(string id) => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith(id)).Cast<Knob?>().FirstOrDefault();
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); }
        Vector3? site = null; var from = MyPoint; await wait(1);
        for (int ring = 1; ring < 14 && site == null; ring++) for (int k = 0; k < 12 && site == null; k++)
        {
            var c = new Vector3(Mathf.Round((float)(from.X + ring * 6 * Math.Cos(k * 0.5236)) / 2) * 2 + 1, 0, Mathf.Round((float)(-from.Y + ring * 6 * Math.Sin(k * 0.5236)) / 2) * 2 + 1); if (_houses.OnPlot(new(c.X, -c.Z), 6) || Round(MyPoint, new(c.X, -c.Z)).Count == 0) continue;
            _sites.Clear(); foreach (int dx in new[] { -2, 0, 2 }) foreach (int dz in new[] { -2, 0, 2 }) _visit.AskSite(_visit.Who, c.X + dx, c.Z + dz); await Till(() => _sites.Count == 9, 1.5); if (_sites.Count == 9 && _sites.Values.All(s => s.Why == null)) site = c;
        }
        if (site is not { } at) { GD.PrintErr("chest: no ground to build on"); return; }
        foreach (var p in Round(MyPoint, new(at.X, -at.Z))) { _me.Goal = Main.V(p); await Till(() => Map.Distance(p, MyPoint) < 0.6, 2); } _me.Goal = at; await Till(() => _me.Feet.DistanceTo(at) < 0.5f, 6); _me.Goal = null;
        foreach (int x in new[] { -2, 0, 2 }) foreach (int z in new[] { -2, 0, 2 }) { _visit.PutUp(_visit.Who, "floor_plank", at.X + x, at.Z + z, 0, 0); await wait(0.1); }
        foreach (int i in new[] { -2, 0, 2 }) { _visit.PutUp(_visit.Who, "wall_timber", at.X + i, at.Z - 3.2f, 0, 0); await wait(0.1); _visit.PutUp(_visit.Who, "wall_stone", at.X - 3.2f, at.Z + i, 0, 0); await wait(0.1); }
        if (OS.GetCmdlineUserArgs().Contains("--climb"))
        {
            // Up the steep stairs, across the floor above, and down; then up a ladder. Nobody honest is put back.
            await Till(() => Stands() >= 15, 8); int backs = 0; _visit.Put += _ => backs++; async Task Lay(string piece, float x, float z, int floor) { _visit.PutUp(_visit.Who, piece, at.X + x, at.Z + z, floor, 0); await wait(0.15); }
            await Lay("stairs_plank_steep", 0, 0, 0); await Lay("ladder_plank", 2, 2, 0); foreach (int x in new[] { -2, 0, 2 }) foreach (int z in new[] { -2, 0, 2 }) if (x != 0 || z != 0) await Lay(x == 2 && z == 2 ? "floor_plank_hatch" : "floor_plank", x, z, 1); await wait(1.5); GD.Print($"chest: {string.Join(" ", _visit.Built.Values.SelectMany(b => b.Lot.Pieces).Where(p => p.Y > 1 || p.Piece.Contains("stairs") || p.Piece.Contains("ladder")).Select(p => $"{p.Piece}@{p.X},{p.Y},{p.Z},{p.Turn}"))}"); await snap("2-to-climb");
            foreach (var (name, way) in new[] { ("stairs", new Vector3[] { new(0, 0, 2.4f), new(0, 0, -2), new(-2, 0, -2), new(-2, 0, 2), new(-2, 0, -2), new(0, 0, -2), new(0, 0, 2.4f) }), ("stairs the other way", new Vector3[] { new(0, 0, -2), new(0, 0, 2.4f), new(-2, 0, 2) }), ("ladder", new Vector3[] { new(4.5f, 0, 4.5f), new(2, 0, 3.8f), new(2, 0, 2), new(2, 0, -2) }) })
            { float top = 0; foreach (var goal in way) { _me.Goal = at + goal; if (name == "ladder" && goal == way[2]) { var (x, z) = (at.X + 2, at.Z + 2); _me.Goal = _me.Ladders!.All.OrderBy(l => new Vector2(l.Foot.X - x, l.Foot.Z - z).Length()).Select(l => (Vector3?)l.Foot).FirstOrDefault(); } for (int i = 0; i < 30; i++) { await wait(0.1); top = Mathf.Max(top, _me.Feet.Y); } if (_me.Feet.Y > 2) await snap("3-" + name.Replace(' ', '-')); } GD.Print($"chest: {name}, highest {top:0.0}, now {_me.Feet.Y:0.0}, put back {backs}"); }
            _me.Goal = null; return;
        }
        await Till(() => Stands() >= 15, 8); _visit.Do("here"); await Till(() => Offered("chestmake") != null, 5); await snap("1-you"); _visit.Do("chestmake"); await Till(() => _visit.Things.Any(t => t.Own == Own.Chest), 5); _visit.Do("close"); await wait(0.5);
        _me.Goal = at + new Vector3(2.1f, 0, -0.6f); await Till(() => _me.Feet.DistanceTo(at) > 2, 4); _me.Goal = null; await wait(0.5); await snap("2-it-stands");
        _visit.PutUp(_visit.Who, "bed", at.X - 2, at.Z - 2, 0, 0); await wait(0.2); _visit.PutUp(_visit.Who, "fireplace_stone", at.X, at.Z - 2, 0, 0); await Till(() => _visit.Things.Any(t => t.Own == Own.Bed) && _visit.Things.Any(t => t.Own == Own.Hearth), 5); await wait(0.5); await snap("2b-a-home");
        if (OS.GetCmdlineUserArgs().Contains("--bar"))
        {
            _visit.PutUp(_visit.Who, "bar_counter", at.X + 2, at.Z - 2, 0, 0); await Till(() => _visit.Things.Any(t => t.Own == Own.Bar && t.Built >= 1), 8); _me.Goal = at + new Vector3(1.7f, 0, -0.9f); await Till(() => _visit.Stands.Prompt.Contains("your bar"), 6); _me.Goal = null; await wait(0.4); _visit.Do("use"); await Till(() => Offered("barserve:1") != null, 5); await snap("3-ready");
            _visit.Do("barserve:1"); await Till(() => Offered("cheerprice:1") != null, 5); await wait(0.6); await snap("4-serving"); GD.PrintErr($"chest: bar, prompt '{_visit.Stands.Prompt}', told '{string.Join(" / ", _told)}'"); return;
        }
        _me.Goal = at + new Vector3(-1.3f, 0, -1.2f); await Till(() => _visit.Stands.Prompt.Contains("bed") || _me.Feet.DistanceTo(_me.Goal ?? at) < 0.3f, 4); _me.Goal = null; await wait(0.3); _visit.Do("use"); await Till(() => Offered("bedbreak") != null, 3); if (Offered("bedlet:1") is { } let) { _visit.Do(let.Id); await Till(() => Offered("bedprice:1") != null, 3); _visit.Do("bedprice:1"); await wait(0.8); } await snap("2c-you"); _visit.Do("close"); if (_visit.Things.Where(t => t.Own == Own.Chest).Cast<Thing?>().FirstOrDefault() is { } box) { var it = new Vector3(box.X, 0, -box.Y); _me.Goal = it + new Vector3(1.2f, 0, 0); await Till(() => _me.Feet.DistanceTo(it) < 1.4f && _me.Feet.X > it.X + 0.8f, 5); _me.Goal = null; _me.Face(it); } await wait(0.6); _visit.Do("use"); await Till(() => _opened, 5); await wait(0.3); await snap("3-opened");
        foreach (var w in Enum.GetValues<Ware>()) if (_visit.Bag!.Has(w) > 0 && _visit.Bag.Open?.Takes(w) == true) _visit.Do($"bag:in:{(int)w}:{(_visit.Bag.Has(w) + 1) / 2}"); await wait(0.3); _visit.Do($"bag:incoins:{_visit.Bag!.Coins / 2}"); await Till(() => _visit.Bag.Open is { Coins: > 0 }, 5); await wait(0.3); await snap("4-put-by"); _visit.Do("close");
        await Till(() => _visit.Stands.Prompt.Contains("not yours"), 30); await wait(0.3); await snap("5-not-yours"); _visit.Do("use"); await Till(() => _visit.Page?.Title == "A chest", 5); await wait(0.3); await snap("6-the-lock"); if (Offered("chestrob") is { } rob) _visit.Do(rob.Id); await wait(1); await snap("7-taken"); _visit.Do("close");
        _me.Goal = at + new Vector3(-1.3f, 0, -1.2f); await Till(() => _visit.Stands.Prompt.Contains("to let") || _visit.Stands.Prompt.Contains("friend's bed"), 8); _me.Goal = null; await wait(0.3); _visit.Do("use"); await Till(() => _visit.Page?.Title is "A bed to let" or "A friend's bed", 4); await wait(0.3); await snap("8-a-bed-to-let"); if (Offered("bunk") is { } night) _visit.Do(night.Id); else await Agree(wait, "guestbed."); await wait(1); await snap("9-for-tonight");
        GD.PrintErr($"chest: {(Time.GetTicksMsec() - began) / 1000} s, {Stands()} pieces, prompt '{_visit.Stands.Prompt}', told '{string.Join(" / ", _told)}'");
    }

    /// <summary>For trying it without hands, with a server started with --free-building: the first lays out a cottage and lets the other in on it, and they put it up between them, the walls by one and the roof by the other.</summary>
    async Task Raise(Func<double, Task> wait, Func<string, Task> snap, bool first)
    {
        int Standing() => _visit.Built.Values.Sum(b => b.Lot.Pieces.Count); int asked = 0;
        async Task Go(Vector3 to, float near) { for (int i = 0; i < 400 && new Vector2(to.X - _me.Feet.X, to.Z - _me.Feet.Z).Length() > near; i++) { if (i % 8 == 0) { var way = Round(MyPoint, new(to.X, -to.Z)); _me.Goal = way.Count < 2 ? to : Main.V(way[Math.Min(way.Count - 1, 3)]); } await wait(0.05); } _me.Goal = null; }
        async Task Put(int yard, string piece, float x, float z, int floor = 0, int turns = 0) { asked++; _visit.PutUp(yard, piece, x, z, floor, turns); await wait(0.12); }
        if (first)
        {
            // A clear spot out of the village: the server is asked of each corner before the first floor goes down.
            Vector3? site = null; var from = MyPoint;
            for (int ring = 3; ring < 14 && site == null; ring++) for (int k = 0; k < 12 && site == null; k++)
            {
                var c = new Vector3(Mathf.Round((float)(from.X + ring * 9 * Math.Cos(k * 0.5236)) / 2) * 2, 0, Mathf.Round((float)(-from.Y + ring * 9 * Math.Sin(k * 0.5236)) / 2) * 2); if (_houses.OnPlot(new(c.X, -c.Z), 9) || Round(MyPoint, new(c.X, -c.Z)).Count == 0) continue;
                _sites.Clear(); foreach (int dx in new[] { -3, 0, 3 }) foreach (int dz in new[] { -3, 0, 3 }) { _visit.AskSite(_visit.Who, c.X + dx + 0.5f, c.Z + dz + 0.5f); await wait(0.1); } await wait(0.3); if (_sites.Count == 9 && _sites.Values.All(s => s.Why == null)) site = c;
            }
            if (site is not { } at) { GD.Print("raise: no ground to build on"); await snap("x-no-ground"); GetTree().Quit(1); return; }
            // The other one first, hand to hand, while they still stand together.
            if (Friend is { } friend) { await Go(friend.Shown, 2); _visit.Do("use"); await wait(0.8); if (_visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Id.StartsWith("help:")) is { Id: not null } let) _visit.Do(let.Id); await wait(0.5); await snap("a-let-them"); _visit.Do("close"); }
            await Go(at + new Vector3(4.5f, 0, 4.5f), 1.5f); SetBuilding(true); _built.Part = _built.Parts.Find(p => p.Piece == "wall_stone_window");
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) await Put(_visit.Who, "floor_plank", at.X + x, at.Z + z);
            foreach (int x in new[] { -2, 0, 2 }) foreach (int z in new[] { -2, 0, 2 }) if (x != 0 || z != 0) await Put(_visit.Who, "post_oak", at.X + x, at.Z + z);
            _built.Point(at + new Vector3(1, 9, 2.2f), Vector3.Down, _me.Feet); await wait(0.8); _built.Point(at + new Vector3(1, 9, 2.2f), Vector3.Down, _me.Feet); await snap("b-first-wall");
            string[] walls = { "wall_stone_door", "wall_stone_window", "wall_stone", "wall_stone_window", "wall_stone", "wall_stone_window", "wall_stone_window", "wall_stone" }; var sides = new[] { (-1f, 2.2f), (1f, 2.2f), (-1f, -2.2f), (1f, -2.2f), (2.2f, -1f), (2.2f, 1f), (-2.2f, -1f), (-2.2f, 1f) };
            for (int i = 0; i < 8; i++) { await Put(_visit.Who, walls[i], at.X + sides[i].Item1, at.Z + sides[i].Item2); await Put(_visit.Who, "beam_oak", at.X + sides[i].Item1, at.Z + sides[i].Item2); }
            SetBuilding(false); await snap("c-walls"); for (int i = 0; i < 300 && Standing() < 39; i++) await wait(0.1); await wait(1); await snap("d-done"); await Go(at + new Vector3(-1, 0, 4.5f), 0.6f); _me.Goal = at + new Vector3(-1, 0, 0.6f); await wait(2.5); _me.Goal = null; await snap("e-inside"); GD.Print($"raise: feet {_me.Feet - at}");
        }
        else
        {
            for (int i = 0; i < 1800 && Standing() < 28; i++) await wait(0.1); if (_visit.Built.Count == 0) { GD.Print("raise: nothing was built"); GetTree().Quit(1); return; }
            var ((yard, _, _), (may, lot)) = _visit.Built.First(); var at = new Vector3(0, 0, 0); var floors = lot.Pieces.Where(p => p.Piece == "floor_plank").ToList(); at = new Vector3(lot.X + floors.Average(p => p.X), 0, lot.Z + floors.Average(p => p.Z));
            await Go(at + new Vector3(-5, 0, 5), 1.5f); await wait(0.5); await snap("c-walls"); GD.Print($"raise: may {may}, yard in hand {_yard}, theirs {yard}"); SetBuilding(true); _built.Floor = 1; _built.Part = _built.Parts.Find(p => p.Piece == "roof_thatch_slope");
            await Put(yard, "roof_thatch_slope_end_l", at.X - 1, at.Z + 1, 1); await Put(yard, "roof_thatch_slope_end_r", at.X + 1, at.Z + 1, 1); await snap("d-roofing"); await Put(yard, "roof_thatch_slope_end_r", at.X - 1, at.Z - 1, 1, 2); await Put(yard, "roof_thatch_slope_end_l", at.X + 1, at.Z - 1, 1, 2);
            foreach (int x in new[] { -1, 1 }) await Put(yard, "roof_ridge_thatch", at.X + x, at.Z + 0.1f, 1); foreach (float x in new[] { -2.1f, 2.1f }) foreach (int z in new[] { -1, 1 }) await Put(yard, "gable_timber", at.X + x, at.Z + z, 1); await Put(yard, "chimney_stone", at.X + 1, at.Z - 1, 1);
            await wait(1); SetBuilding(false); await wait(1); await snap("e-done"); await wait(6);
        }
        GD.Print($"raise: asked {asked}, standing {Standing()}, told '{string.Join(" / ", _told)}', gone {_visit.Gone ?? "no"}"); GetTree().Quit(0);
    }

    /// <summary>For trying it without hands: a stair and a wall marked out with too few planks for them, what is brought lying there, and somebody of the village paid to fetch the rest. HOST="--loads".</summary>
    async Task Outlining(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        await Till(() => _visit.Bag != null, 10); GD.PrintErr($"outline: {_visit.Stands.Planks} planks, {_visit.Stands.Blocks} blocks"); Vector3? site = null; var from = _me.Feet;
        for (int ring = 1; ring < 14 && site == null; ring++) for (int k = 0; k < 12 && site == null; k++)
        {
            var c = new Vector3(Mathf.Round((float)(from.X + ring * 6 * Math.Cos(k * 0.5236)) / 2) * 2, 0, Mathf.Round((float)(from.Z + ring * 6 * Math.Sin(k * 0.5236)) / 2) * 2); if (_houses.OnPlot(new(c.X, -c.Z), 5) || Round(MyPoint, new(c.X, -c.Z)).Count == 0) continue;
            _sites.Clear(); foreach (int dx in new[] { -3, 0, 3 }) foreach (int dz in new[] { -3, 0, 3 }) { _visit.AskSite(_visit.Who, c.X + dx + 0.5f, c.Z + dz + 0.5f); await wait(0.1); } await wait(0.3); if (_sites.Count == 9 && _sites.Values.All(s => s.Why == null)) site = c;
        }
        if (site is not { } at) { GD.PrintErr("outline: no ground"); return; }
        async Task Go(Vector3 to, float near) { for (int i = 0; i < 2400 && new Vector2(to.X - _me.Feet.X, to.Z - _me.Feet.Z).Length() > near; i++) { if (i % 8 == 0) { var way = Round(MyPoint, new(to.X, -to.Z)); _me.Goal = way.Count < 2 ? to : Main.V(way[Math.Min(way.Count - 1, 3)]); } await wait(0.05); } _me.Goal = null; }
        await Go(at + new Vector3(0, 0, 3.5f), 0.5f); _me.Face(at); _rig.Yaw = 0.35f; _rig.GoalDist = 11; _rig.Pitch = 28; SetBuilding(true); _built.Part = _built.Parts.Find(p => p.Piece == "stairs_outside"); _built.Point(at + new Vector3(0, 20, 0), Vector3.Down, _me.Feet); await wait(0.6); await snap("1-in-hand");
        _visit.PutUp(_visit.Who, "stairs_outside", at.X, at.Z, 0, 0); await wait(0.3); foreach (var (piece, x, z) in new[] { ("wall_timber", -1f, -2f), ("wall_timber_window", 1f, -2f), ("wall_timber", 3f, -2f) }) { _visit.PutUp(_visit.Who, piece, at.X + x, at.Z + z, 0, 0); await wait(0.3); } SetBuilding(false); await Till(() => _visit.Marks.Length > 3, 5); await wait(0.8); await snap("2-marked-out");
        GD.PrintErr($"outline: marked {string.Join(", ", _visit.Marks.Select(m => $"{m.Piece.Piece} {m.Planks} of {m.Part.Planks}"))}; prompt '{_visit.Stands.Prompt}'"); await Go(at + new Vector3(0, 0, 2.2f), 0.4f); _me.Face(at); await wait(0.6);
        for (int trips = 0; trips < 5 && _visit.Marks.Any(m => m.Piece.Piece == "stairs_outside"); trips++)
        {
            await Till(() => _visit.Stands.Prompt.Contains("marked out"), 4); _visit.Do("use"); await Till(() => _visit.Page != null, 3); await wait(0.4); if (trips == 0) await snap("3-its-page"); var pay = _visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Id.StartsWith("mark:send") && k.Can); if (pay?.Id == null) { GD.PrintErr($"outline: nobody to pay, '{string.Join(" / ", _visit.Page?.Lines.Select(l => l.Text) ?? Array.Empty<string>())}'"); break; }
            int lay = _visit.Marks.Sum(m => m.Planks), all = _visit.Marks.Length; _visit.Do(pay.Value.Id); await wait(0.5); _visit.Do("close"); bool Near() => _folkSeen.Values.Any(b => b.Is.Slung.Load == Shouldered.Planks && new Vector2(b.Is.X - _me.Feet.X, -b.Is.Y - _me.Feet.Z).Length() < 6);
            await Till(() => Near() || _visit.Marks.Length != all, 200); if (trips == 0) await snap("4-a-villager-brings-a-load"); await Till(() => _visit.Marks.Sum(m => m.Planks) != lay || _visit.Marks.Length != all, 30); await wait(0.6); if (trips == 0) await snap("5-laid-down");
        }
        await wait(1); await snap("6-up"); GD.PrintErr($"outline: left {_visit.Marks.Length}, stands {_visit.Built.Values.Sum(b => b.Lot.Pieces.Count)}, purse '{_visit.Stands.Purse}', told '{string.Join(" / ", _told)}'");
    }
}
