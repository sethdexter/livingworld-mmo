using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LivingWorld.Sim;

namespace LivingWorld.View;

/// <summary>
/// Building by hand in the wider land: the same pieces, the same rules of what fits where and the same cost in
/// planks and blocks from the pack as in the first town. B on foot takes up the builder's hand and puts it down.
/// What is built is kept in a file of its own beside the land's.
/// </summary>
public partial class RealmMain
{
    Built _built = null!;
    BuildPanel _buildPanel = null!;
    bool _building;
    int _builtFor = int.MinValue;
    string _buildSaid = "";

    void BeginBuild()
    {
        AddChild(_built = new Built { Name = "Built", Town = false, Ladders = _me.Ladders });
        // The stalls on a market place are the village's to let, and whoever tries to stand one there is told how to have one.
        _built.Ground = at => { if (_self == null) return null; lock (_gate) return _realm.WhyNotBuild(_self, at) is { } no ? no.StartsWith("That is the market place") ? no + $" A stall of your own there is had from the village: press J and take one ({Realm.StallPlanks} planks)." : no : null; };
        _hud.AddChild(_buildPanel = new BuildPanel { Theme = _hud.Look, Visible = false });
        _buildPanel.Chosen += piece => { _built.Part = _built.Parts.Find(p => p.Piece == piece) ?? _built.Part; _built.Turns = 0; };
        BeginRaise();
    }

    string BuiltFile => $"user://lands/built-{_seed}.json";

    /// <summary>Call every frame, after the walker has moved.</summary>
    void Building(float delta)
    {
        if (_builtFor != _seed)
        {
            // Another land: what was built in the last one stays in its own file, and this one's is read.
            _builtFor = _seed; _built.SavedIn = BuiltFile; _built.Clear();
            if (_keeps) _built.Load();
            _buildPanel.Fill(_built.Parts.Where(p => p.Piece != "camp_tent").ToList()); _toldBuilt = -1;      // a tent is pitched in the shared land only: here it would be a prop that costs nothing
        }
        // The land is told what ground is taken once there is somebody to have taken it, and again whenever it changes.
        if (_self != null && _skip == null) { PulledDown(); LyingFound(); }
        if (_self != null && _skip == null) BrokenDoors();
        if (_self != null && _toldBuilt != _built.Lots.Version && _skip == null) TellBuilt();
        if (_building && !_afoot) SetBuilding(false);
        if (_building)
        {
            var mouse = GetViewport().GetMousePosition();
            _built.Point(_rig.Cam.ProjectRayOrigin(mouse), _rig.Cam.ProjectRayNormal(mouse), _me.Feet);
            var part = _built.Part;
            string has = _self == null ? "" : $"You carry {_self.Has(Stuff.Plank)} planks and {_self.Has(Stuff.Block)} dressed blocks.";
            string takes = part == null ? "" : OwnCost(part.Piece) is { } own ? $"{part.Label} takes {own}." : part.Planks + part.Blocks == 0 ? $"{part.Label} takes nothing." : $"{part.Label} takes {(part.Planks > 0 ? $"{part.Planks} planks" : "")}{(part.Planks > 0 && part.Blocks > 0 ? " and " : "")}{(part.Blocks > 0 ? $"{part.Blocks} blocks" : "")}.";
            string rent = "";
            if (_self != null && _built.Pointed is { } on)
            {
                double aDay; lock (_gate) aDay = _realm.GroundRent(new Point(on.X, -on.Z));
                if (aDay > 0) rent = $" Ground here costs {aDay:0.#} coins a day for each square.";
            }
            string said = $"{takes} {has}\nFloor {_built.Floor}.{rent} {_built.Problem ?? ""}";
            if (_plan == null && said != _buildSaid) _buildPanel.Say(_buildSaid = said);
        }
        Planning(); Raising(delta);
        _built.Look(_afoot ? _me.Feet : null, delta);
    }

    void SetBuilding(bool on)
    {
        _building = _built.Building = on && _afoot;
        _buildPanel.Visible = _building;
        if (_building) _hud.Flash("Building. Click puts the piece up, right click takes one down, R turns it, PgUp and PgDn change the floor, Ctrl+Z takes back the last, B puts the hand down.");
    }

    /// <summary>True if the builder's hand took the key or the click.</summary>
    bool BuildInput(InputEvent e)
    {
        if (!_afoot) return false;
        if (e is InputEventKey { Pressed: true } key)
        {
            if (key.Keycode == Key.B && !key.Echo) { SetBuilding(!_building); return true; }
            if (!_building) return false;
            switch (key.Keycode)
            {
                case Key.R: _built.Turns++; return true;
                case Key.Pageup: _built.Floor = Math.Min(Lots.TopFloor, _built.Floor + 1); return true;
                case Key.Pagedown: _built.Floor = Math.Max(0, _built.Floor - 1); return true;
                case Key.Z when key.CtrlPressed: if (Held()) _hud.Flash("The village holds this for the rent you owe."); else if (_built.Undo() is { } back) Reclaim(back); else _hud.Flash("Nothing of yours is left to take back."); return true;
                case Key.Escape: SetBuilding(false); return true;
            }
            return false;
        }
        if (_building && e is InputEventMouseButton { Pressed: true } click)
        {
            if (click.ButtonIndex == MouseButton.Left) { if (_plan != null) MarkOut(); else PutPiece(); return true; }
            if (click.ButtonIndex == MouseButton.Right) { if (Held()) _hud.Flash("The village holds this for the rent you owe."); else if (!BreakChest()) Reclaim(_built.TakeDown(_me.Feet)); return true; }
        }
        return false;
    }

    /// <summary>Puts up the piece in hand, out of the planks and blocks in the pack.</summary>
    void PutPiece()
    {
        var part = _built.Part;
        if (part == null) return;
        if (_self == null) { _hud.Flash("There is nobody here to build yet."); return; }
        // A chest, a bed, a hearth and a bar are the land's own things, so that there is one of each and not two: the land keeps and draws them.
        if (OwnThing(part.Piece))
        {
            if (_built.Pointed is not { } on) return;
            var spot = new Point(on.X, -on.Z); string? no; string made;
            lock (_gate)
                switch (part.Piece)
                {
                    case var other when other != ChestPiece && Holder.Called(other) is { } kind: no = _realm.WhyNoChest(_self, spot, kind); if (no == null && _realm.MakeChest(_self, spot, kind) == null) no = "It could not be made there."; made = $"A {Holder.Of(kind).Name} of your own. J shows what is in it."; break;
                    case ChestPiece: no = _realm.WhyNoChest(_self, spot); if (no == null && _realm.MakeChest(_self, spot) == null) no = "No chest could be made there."; made = "You knock a chest together. J shows what is in it."; break;
                    case BedPiece: no = _realm.WhyNoBed(_self, spot); if (no == null && _realm.MakeBed(_self, spot) == null) no = "No bed could be made there."; made = "You make a bed. Near it at night, you sleep here for nothing."; break;
                    case BarPiece:
                        // A bar laid out wants more days of work before it serves: clicking on one not yet done works on it.
                        if (_realm.BarOf(_self, spot) is { Ready: false })
                        {
                            double left = _realm.WorkOnBar(_self, spot);
                            no = null; made = left > 0.01 ? $"You work on the bar. {left:0.#} days of work are still to do." : "The bar is done. With ale in a chest nearby and somebody to serve, it sells cheer.";
                            break;
                        }
                        no = _realm.WhyNoBar(_self, spot); if (no == null && _realm.MakeBar(_self, spot) == null) no = "No bar could be laid out there."; made = "You lay out a bar. Click on it again to work on it; J shows how it stands."; break;
                    default: no = _realm.WhyNoHearth(_self, spot); if (no == null && _realm.MakeHearth(_self, spot) == null) no = "No hearth could be laid there."; made = "You lay a hearth. It saves logs in winter."; break;
                }
            _hud.Flash(no ?? made);
            return;
        }
        // A cart is no part of a building: whoever puts one together has it by the shafts, and it goes with them.
        if (part.Piece == "cart")
        {
            string said; lock (_gate) { if (_self.HasCart) said = "You have a cart already. L: your cart."; else if (!_self.CanPutUp(part)) said = $"{part.Label} takes {part.Planks} planks, and you carry {_self.Has(Stuff.Plank)}."; else { _self.PutUp(part); said = _realm.CartBuilt(_self) ? $"You have a cart, by the shafts. It holds {Settler.ByHandOnTheCart} kg more. L sets it down." : "You have a cart. L: your cart."; } }
            _hud.Flash(said); return;
        }
        if (!_self.CanPutUp(part)) { _hud.Flash($"{part.Label} takes {part.Planks} planks and {part.Blocks} blocks, and you carry {_self.Has(Stuff.Plank)} and {_self.Has(Stuff.Block)}."); return; }
        if (_built.Put(true))
        {
            lock (_gate) _self.PutUp(part);
            KeepBuilt();
            // Ground newly taken may lie on somebody's way to the well. They say so before they act on it.
            var more = GroundCells().Where(c => !_toldCells.Contains(c)).Select(Middle).ToArray();
            if (more.Length > 0) { string? warn; var walls = Lots.Shut(_built.Lots.All); var doors = Realm.DoorsIn(_built.Lots.All); lock (_gate) warn = _realm.WouldBeInTheWay(_self, more, walls, doors); if (warn != null) _hud.Flash(warn); }
        }
        else if (_built.Problem is { } why) _hud.Flash(why);
    }

    /// <summary>What comes down goes back in the pack, if it was paid for when it went up.</summary>
    /// <summary>Whether the village holds what stands where the player points or stands, for rent long unpaid.</summary>
    bool Held()
    {
        if (_self == null) return false;
        var at = _built.Pointed ?? _me.Feet;
        lock (_gate) return _realm.GroundHeld(_self, new Point(at.X, -at.Z)) || _realm.GroundHeld(_self, new Point(_me.Feet.X, -_me.Feet.Z));
    }

    const string ChestPiece = "chest_ironbound", BedPiece = "bed", HearthPiece = "fireplace_stone", BarPiece = "bar_counter";
    /// <summary>What the land's own things really take, which is more than planks and blocks.</summary>
    static string? OwnCost(string piece) => piece switch
    {
        ChestPiece => "4 planks and a tool",
        BedPiece => "4 planks, 1 cloth and a tool",
        HearthPiece => "8 blocks and 1 plank",
        BarPiece => "14 planks, 8 pots, a tool and 3 days of work",
        _ => Holder.Called(piece) is { } kind ? Holder.Of(kind).Costs : null,
    };
    static bool OwnThing(string piece) => piece is ChestPiece or BedPiece or HearthPiece or BarPiece || Holder.Called(piece) != null;

    /// <summary>With a chest, bed, hearth or bar chosen, the right button breaks up the player's own where the hand points.</summary>
    bool BreakChest()
    {
        if (_self == null || _built.Part?.Piece is not { } piece || !OwnThing(piece) || _built.Pointed is not { } on) return false;
        var spot = new Point(on.X, -on.Z); bool had, broke;
        lock (_gate)
            switch (piece)
            {
                case var other when Holder.Called(other) is { } kind: had = _realm.ChestOf(_self, spot, kind) != null; broke = had && _realm.BreakUp(_self, spot, kind); break;
                case BedPiece: had = _realm.BedOf(_self, spot) != null; broke = had && _realm.BreakUpBed(_self, spot); break;
                case BarPiece: had = _realm.BarOf(_self, spot) != null; broke = had && _realm.BreakUpBar(_self, spot); break;
                default: had = _realm.HearthOf(_self, spot) != null; broke = had && _realm.BreakUpHearth(_self, spot); break;
            }
        if (had) _hud.Flash(broke ? "You break it up." : Holder.Called(piece) != null ? "It must be empty before it is broken up." : "It would not come apart.");
        return had;
    }

    void Reclaim((BuildPart Part, bool Paid)? down)
    {
        if (down is not { } piece) return;
        if (piece.Paid && _self != null) lock (_gate) _self.TakeDown(piece.Part);
        KeepBuilt();
    }

    /// <summary>Puts up a small two-storey hut, one piece at a time, as a builder would. For the pictures.</summary>
    (int Up, int Refused) Hut(float x, float z)
    {
        int up = 0, refused = 0;
        void Put(string piece, float px, float pz, int floor = 0, int turns = 0) { if (_built.PutAt(piece, x + px, z + pz, floor, turns)) up++; else { refused++; GD.Print($"hut: {piece} at {px}, {pz} on floor {floor} was refused"); } }
        var sides = new[] { (-1f, 2.2f), (1f, 2.2f), (-1f, -2.2f), (1f, -2.2f), (2.2f, -1f), (2.2f, 1f), (-2.2f, -1f), (-2.2f, 1f) };
        for (int floor = 0; floor < 2; floor++)
        {
            foreach (float cx in new[] { -1f, 1f }) foreach (float cz in new[] { -1f, 1f }) if (floor == 0 || cx > 0 || cz > 0) Put("floor_plank", cx, cz, floor);
            foreach (float px in new[] { -2f, 0, 2 }) foreach (float pz in new[] { -2f, 0, 2 }) if (px != 0 || pz != 0) Put("post_oak", px, pz, floor);
            string wall = floor == 0 ? "wall_stone" : "wall_timber";
            for (int i = 0; i < sides.Length; i++)
            {
                string kind = i == 0 && floor == 0 ? "_door" : i is 1 or 5 || (i == 0 && floor == 1) || (i == 3 && floor == 1) ? "_window" : "";
                Put(wall + kind, sides[i].Item1, sides[i].Item2, floor);
                Put("beam_oak", sides[i].Item1, sides[i].Item2, floor);
            }
        }
        Put("stairs_plank_steep", -0.5f, -0.5f, 0, 1);
        Put("roof_slate_slope_end_l", -1, 1, 2); Put("roof_slate_slope_end_r", 1, 1, 2);
        Put("roof_slate_slope_end_r", -1, -1, 2, 2); Put("roof_slate_slope_end_l", 1, -1, 2, 2);
        Put("roof_ridge", -1, 0.1f, 2); Put("roof_ridge", 1, 0.1f, 2);
        foreach (float gx in new[] { -2.1f, 2.1f }) { Put("gable_timber", gx, 1, 2); Put("gable_timber", gx, -1, 2); }
        Put("chimney_stone", 1, -1, 2);
        return (up, refused);
    }

    /// <summary>For the pictures: a hut by the first village, then one floor laid by the builder's own hand out of the pack.</summary>
    async System.Threading.Tasks.Task BuildShots(Func<string, System.Threading.Tasks.Task> snap)
    {
        if (_frame.Places.Length == 0) return;
        var c = _frame.Places[0].Centre; Point spot = c;
        for (int i = 1; i < 400; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (20 + i * 0.5), c.Y + Math.Sin(i * 0.7) * (20 + i * 0.5)); if (!_houses.OnPlot(p, 14) && _frame.Wall.All(w => Away(p, w.A, w.B) > 14) && !_realm.ByWater(p)) { spot = p; break; } }
        static double Away(Point p, Point a, Point b) { double dx = b.X - a.X, dy = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / Math.Max(1e-9, dx * dx + dy * dy), 0, 1); return Math.Sqrt((p.X - a.X - t * dx) * (p.X - a.X - t * dx) + (p.Y - a.Y - t * dy) * (p.Y - a.Y - t * dy)); }
        var at = Main.V(spot); at = new Vector3(Mathf.Round(at.X / 2) * 2, 0, Mathf.Round(at.Z / 2) * 2);
        var (up, refused) = Hut(at.X, at.Z);
        _rig.Jump(at, 26, 0.6f, false); Walk(true);
        for (int i = 0; i < 8; i++) { Present(0.05f); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        string hand = "not afoot";
        if (_afoot && _self != null)
        {
            lock (_gate) _self.Take(Ware.Plank, 40);
            int planks = _self.Has(Stuff.Plank);
            SetBuilding(true); _built.Part = _built.Parts.Find(p => p.Piece == "floor_plank"); _built.Floor = 0;
            var aim = _me.Feet + new Vector3(3, 0, 1);
            _built.Point(aim + new Vector3(0, 8, 0), Vector3.Down, _me.Feet);
            int before = _built.Lots.Count; PutPiece();
            hand = $"aimed {_built.Aimed != null}, problem {_built.Problem}, pieces {before} to {_built.Lots.Count}, planks {planks} to {_self.Has(Stuff.Plank)}, solid {_built.SolidCount}";
        }
        TellBuilt(); string? onHut, onStrip = null; lock (_gate) { onHut = _realm.WhyNotBuild(_self!, new Point(at.X + 9, -at.Z)); foreach (var f in _frame.Commons) { onStrip = _realm.WhyNotBuild(_self!, f.At); if (onStrip != null) break; } }
        GD.Print($"build ground: by the hut \"{onHut}\", on a shared field \"{onStrip}\"");
        GD.Print($"build: hut {up} up, {refused} refused; by hand: {hand}; self {_self != null}, afoot {_afoot}");
        await snap("28-building-by-hand");
        SetBuilding(false); Walk(false); _rig.Jump(at, 30, 0.6f, false);
        await snap("29-built");
    }

    int _toldBuilt = -1;
    /// <summary>Tells the land which ground has something built on it: the middle of every two-metre cell with a piece on the ground floor.</summary>
    Point[] _brokenDoors = System.Array.Empty<Point>();

    /// <summary>A door of the player's that was broken in is drawn without its leaf until it is mended.</summary>
    void BrokenDoors()
    {
        _built.DoorIs ??= (lot, piece) =>
        {
            if (Lots.FloorOf(piece) != 0) return LivingWorld.Net.DoorIs.Opens;
            double x = lot.X + piece.X, y = -(lot.Z + piece.Z);
            foreach (var d in _brokenDoors) if ((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) < 0.7 * 0.7) return LivingWorld.Net.DoorIs.Broken;
            return LivingWorld.Net.DoorIs.Opens;
        };
        Point[] now; lock (_gate) now = _realm.SteadOf(_self!)?.Doors.Where(d => d.Broken).Select(d => d.Middle).ToArray() ?? System.Array.Empty<Point>();
        if (!now.SequenceEqual(_brokenDoors)) { _brokenDoors = now; _built.Redraw(); }
    }

    HashSet<(int, int)> _toldCells = new();
    static Point Middle((int X, int Z) c) => new(c.X * 2 + 1, -(c.Z * 2 + 1));
    static (int, int) CellOf(Lot lot, Laid piece) => ((int)MathF.Floor((lot.X + piece.X) / 2), (int)MathF.Floor((lot.Z + piece.Z) / 2));

    /// <summary>The two-metre squares of ground that carry something the player built.</summary>
    HashSet<(int, int)> GroundCells()
    {
        var cells = new HashSet<(int, int)>();
        foreach (var lot in _built.Lots.All)
            foreach (var piece in lot.Pieces)
                if (Lots.FloorOf(piece) == 0) cells.Add(CellOf(lot, piece));
        return cells;
    }

    void TellBuilt()
    {
        _toldBuilt = _built.Lots.Version;
        _toldCells = GroundCells();
        var middles = _toldCells.OrderBy(c => c).Select(Middle).ToArray();
        var shut = Lots.Shut(_built.Lots.All); var doors = Realm.DoorsIn(_built.Lots.All); var roofed = Realm.RoofsIn(_built.Lots.All); var timber = Realm.TimberIn(_built.Lots.All);
        lock (_gate) _realm.SetBuilt(_self!, middles, shut, doors, roofed, timber);
    }

    /// <summary>What the people of a village pulled down because it stood in their way comes off the screen, on every floor, and its planks and blocks lie where they fell, still the builder's.</summary>
    void PulledDown()
    {
        Point[] down; lock (_gate) { var d = _realm.PulledDown(_self!); if (d.Count == 0) return; down = d.ToArray(); }
        var gone = new HashSet<(int, int)>(down.Select(p => ((int)Math.Floor(p.X / 2), (int)Math.Floor(-p.Y / 2))));
        int took = 0; var lies = new Dictionary<(int, int), (int Planks, int Blocks)>();
        foreach (var lot in _built.Lots.All.ToArray())
            foreach (var piece in lot.Pieces.ToArray())
            {
                var cell = CellOf(lot, piece);
                if (!gone.Contains(cell) || !_built.Lots.Take(lot, piece)) continue;
                took++;
                if (piece.Paid && Lots.PartOf(piece.Piece) is { } part) { lies.TryGetValue(cell, out var had); lies[cell] = (had.Planks + part.Planks, had.Blocks + part.Blocks); }
            }
        bool fell; int broke = 0;
        lock (_gate)
        {
            fell = _realm.FellIn(_self!);
            // The planks and blocks lie where the pieces stood, still the builder's, as they do online.
            foreach (var (cell, (planks, blocks)) in lies) _realm.LeaveLying(_self!, Middle(cell), planks, blocks);
            _realm.ClearedAway(_self!);
            if (_self!.BrokeOn == _realm.Day) broke = _self.BrokeWithHome;
        }
        if (took > 0) { KeepBuilt(); _hud.Flash((fell
            ? $"Your house fell in: nobody set a plank in it for years, and {took} pieces came down. What was sound of the planks and blocks lies there."
            : $"The people here pulled down {took} of your pieces that stood in their way. The planks and blocks lie there.")
            + (broke > 0 ? $" {broke} of what stood inside came apart with it; stand on the heap and open J to take it up." : "")); }
    }

    int _spillDay = -1;
    /// <summary>When the day turns, what has lain about for days is found by whoever near by is worst off, as it is online.</summary>
    void LyingFound() { lock (_gate) { if (_spillDay == _realm.Day) return; if (_spillDay >= 0) _realm.FindSpills(); _spillDay = _realm.Day; } }

    void KeepBuilt() { if (_keeps) { DirAccess.MakeDirRecursiveAbsolute("user://lands"); _built.Save(); } }
}

/// <summary>The builder's choice of pieces: the kinds along the top, the pieces of the kind chosen below.</summary>
public partial class BuildPanel : PanelContainer
{
    public event Action<string>? Chosen, Planned;
    /// <summary>Pressed to take in hand the piece somebody wants of whoever builds here today.</summary>
    public event Action? Made;
    readonly Button _wanted = new() { Visible = false, FocusMode = FocusModeEnum.None, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(420, 0) };
    /// <summary>What is wanted here today, as the button that takes one in hand, or nothing.</summary>
    public void Wanted(string? what) { _wanted.Visible = what != null; if (what != null && _wanted.Text != what) _wanted.Text = what; }
    readonly HFlowContainer _plans = new() { CustomMinimumSize = new Vector2(420, 0), Visible = false };
    readonly Label _planHead = new() { Text = "Build from a plan", Visible = false }, _pieceHead = new() { Text = "Build" };
    readonly HFlowContainer _groups = new() { CustomMinimumSize = new Vector2(420, 0) };
    readonly GridContainer _pieces = new() { Columns = 2 };
    readonly Label _says = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(420, 0) };
    IReadOnlyList<BuildPart> _parts = Array.Empty<BuildPart>();
    string _group = "", _inHand = "";

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, 14);
        GrowHorizontal = GrowDirection.Begin;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _wanted.Pressed += () => Made?.Invoke(); box.AddChild(_wanted);
        box.AddChild(_planHead);
        box.AddChild(_plans);
        box.AddChild(_pieceHead);
        box.AddChild(_groups);
        box.AddChild(_pieces);
        box.AddChild(_says);
        AddChild(box);
    }

    public void Fill(IReadOnlyList<BuildPart> parts)
    {
        _parts = parts;
        foreach (var c in _groups.GetChildren()) c.QueueFree();
        foreach (string g in parts.Select(p => p.Group).Distinct())
        {
            var b = new Button { Text = g, ToggleMode = true, FocusMode = FocusModeEnum.None };
            b.AddThemeFontSizeOverride("font_size", 13);
            b.Pressed += () => Show(g);
            _groups.AddChild(b);
        }
        if (parts.Count > 0) { _inHand = parts[0].Piece; Show(parts[0].Group); }
    }

    /// <summary>The houses there is a plan for. Only one thing is in hand at a time: a plan or a piece.</summary>
    public void Plans(IReadOnlyList<HousePlan> all)
    {
        _plans.Visible = _planHead.Visible = true; _pieceHead.Text = "Or piece by piece";
        foreach (var plan in all)
        {
            var b = new Button { Text = $"{plan.Label}  ({plan.Planks} planks)", ToggleMode = true, FocusMode = FocusModeEnum.None }; b.AddThemeFontSizeOverride("font_size", 15); _plans.AddChild(b); string id = plan.Id;
            b.Pressed += () => { Planned?.Invoke(id); _inHand = ""; Show(_group); foreach (var o in _plans.GetChildren()) if (o is Button ob) ob.ButtonPressed = ob == b; };
        }
        Chosen += _ => { foreach (var o in _plans.GetChildren()) if (o is Button ob) ob.ButtonPressed = false; };
    }

    /// <summary>Takes a plan in hand, as its button does.</summary>
    public void Press(string plan) { Planned?.Invoke(plan); _inHand = ""; }

    /// <summary>Takes a piece in hand as if it had been picked from the list.</summary>
    public void Take(string piece) { if (_parts.FirstOrDefault(p => p.Piece == piece) is not { } part) return; _inHand = piece; Show(part.Group); Chosen?.Invoke(piece); }

    void Show(string group)
    {
        _group = group;
        foreach (var c in _groups.GetChildren()) if (c is Button b) b.ButtonPressed = b.Text == group;
        foreach (var c in _pieces.GetChildren()) c.QueueFree();
        foreach (var part in _parts.Where(p => p.Group == group))
        {
            string cost = part.Planks + part.Blocks == 0 ? "" : $"  ({(part.Planks > 0 ? $"{part.Planks}p" : "")}{(part.Planks > 0 && part.Blocks > 0 ? " " : "")}{(part.Blocks > 0 ? $"{part.Blocks}b" : "")})";
            var b = new Button { Text = part.Label + cost, ToggleMode = true, ButtonPressed = part.Piece == _inHand, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
            b.AddThemeFontSizeOverride("font_size", 13);
            string piece = part.Piece;
            b.Pressed += () => { _inHand = piece; Chosen?.Invoke(piece); foreach (var o in _pieces.GetChildren()) if (o is Button ob) ob.ButtonPressed = ob == b; };
            _pieces.AddChild(b);
        }
    }

    public void Say(string text) => _says.Text = text;
}
