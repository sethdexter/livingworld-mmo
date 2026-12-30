using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// The ground of the wider land and what stands on it besides houses: trees where the simulation has wood standing,
/// fields in the state they are in, tents, wells, market counters and bridges.
/// </summary>
public partial class Land : Node3D
{
    const int FarSide = 2000, NearSide = 1024;
    const float NearCell = 2, TreesWithin = 1500, TreesThick = 520, WoodsClose = 115;
    LivingWorld.Sim.Land _map = null!;
    Kit _kit = null!;
    ShaderMaterial _ground = null!;
    ImageTexture? _landTex, _treeTex, _farTex, _nearTex;
    readonly byte[] _far = new byte[FarSide * FarSide], _near = new byte[NearSide * NearSide];
    readonly Dictionary<(int, int), WearTile> _tiles = new();
    WearTile[] _wear = Array.Empty<WearTile>();
    byte[] _trees = Array.Empty<byte>();
    (int X, int Y) _nearAt = (int.MinValue, 0);
    bool _nearStale, _treesStale = true;
    Vector3 _plantedAt = new(1e9f, 0, 0);
    /// <summary>The woods: every kind of tree near by, at a middling distance and far off.</summary>
    MultiMesh[] _wood = Array.Empty<MultiMesh>(); static readonly string[] WoodNames = { "oak_1", "oak_2", "birch", "pine_1", "pine_2", "oak_mid", "birch_mid", "pine_mid", "oak_far", "pine_far" };
    float _plantedFrom = -1;
    MeshInstance3D _fields = null!, _bridges = null!, _wall = null!, _camps = null!, _hides = null!, _beds = null!;
    Bed[]? _bedsShown;
    MultiMesh[] _beasts = Array.Empty<MultiMesh>();
    static readonly string[] BeastNames = { "sheep", "cow", "goat", "pig", "ox", "horse" };
    Moves? _beastMoves;
    /// <summary>Each beast drawn: where it stands, which way it faces, what it is doing and when in that it began.</summary>
    readonly List<(int Kind, Vector3 At, float Turn, float Size, Clip Clip, float Start, Vector3 Shade)>[] _herd = BeastNames.Select(_ => new List<(int, Vector3, float, float, Clip, float, Vector3)>()).ToArray();
    float[][] _herdBuffer = BeastNames.Select(_ => Array.Empty<float>()).ToArray();
    double _beastClock;
    Herd[] _herdsShown = Array.Empty<Herd>(); int _herdsHour = -1;
    /// <summary>Whether something solid stands at a point, so that no beast is put inside a house.</summary>
    public Func<Point, bool>? Blocked;
    WallRun[] _wallShown = Array.Empty<WallRun>(); Gate[] _gatesShown = Array.Empty<Gate>(); Camp[] _campsShown = Array.Empty<Camp>();
    Field[] _fieldsShown = Array.Empty<Field>();
    readonly List<(Point[] Edge, Strip[] Strips)> _commonsShown = new();
    Crossing[] _crossingsShown = Array.Empty<Crossing>();
    ShaderMaterial _solid = null!, _wooden = null!, _furrows = null!;
    readonly Dictionary<string, KitBatch> _props = new();
    Frame _frame = new();
    bool _propsStale = true;

    /// <summary>The footprints on it.</summary>
    public Treads Treads { get; private set; } = null!;
    public void Begin(LivingWorld.Sim.Land map, Kit kit)
    {
        _map = map; _kit = kit;
        _ground = new ShaderMaterial { Shader = GD.Load<Shader>("res://land.gdshader") }; AddChild(Treads = new Treads());
        foreach (var (name, file) in new[] { ("grass_paint", "ground_grass"), ("earth_paint", "ground_mud_road"), ("stone_paint", "ground_scree") }) _ground.SetShaderParameter(name, GD.Load<Texture2D>($"res://kit/textures/{file}.png"));
        _ground.SetShaderParameter("painted", 1f);
        AddChild(_hills = new MeshInstance3D { Mesh = Net(), MaterialOverride = _ground, ExtraCullMargin = 16000, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Rise.Begin(map.Island ? map : null); if (map.Island) _ground.SetShaderParameter("lie", Rise.Lie());
        // Water has a top of its own, which goes along with the view as the ground does. Without hills it stays painted on the ground.
        _water = new ShaderMaterial { Shader = GD.Load<Shader>("res://water.gdshader"), RenderPriority = -10 }; _ground.SetShaderParameter("surface", map.Island ? 1f : 0f);
        if (map.Island) _hills.AddChild(new MeshInstance3D { Mesh = _hills.Mesh, MaterialOverride = _water, ExtraCullMargin = 16000, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); Paint();
        _solid = new ShaderMaterial { Shader = GD.Load<Shader>("res://solid.gdshader") };
        _solid.SetShaderParameter("rough", 0.9f); _solid.SetShaderParameter("snowed", 1f); _wooden = Woods.Paint(); _wooden.SetShaderParameter("shade", 0.8f);

        _wood = WoodNames.Select(name =>
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Woods.Of(name) };
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = _wooden, ExtraCullMargin = 4000, CastShadow = name.EndsWith("_far") ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On }); return mm;
        }).ToArray();
        Undergrowth();
        AddChild(_fields = new MeshInstance3D { MaterialOverride = _furrows = (ShaderMaterial)_solid.Duplicate(), ExtraCullMargin = Rise.Most, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); _furrows.SetShaderParameter("snowed", 2f); 
        AddChild(_bridges = new MeshInstance3D { MaterialOverride = _solid, ExtraCullMargin = Rise.Most });
        AddChild(_beds = new MeshInstance3D { MaterialOverride = _solid, ExtraCullMargin = Rise.Most });
        AddChild(_wall = new MeshInstance3D { MaterialOverride = _solid, ExtraCullMargin = Rise.Most });
        // Beasts, as the art thread modelled them, moved by the same means as people.
        var everywhere = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000));
        _beasts = new MultiMesh[BeastNames.Length];
        for (int i = 0; i < BeastNames.Length; i++)
        {
            var figure = Figures.Load(Figures.Jointed, BeastNames[i], 1f);
            _beasts[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = figure.Mesh, CustomAabb = everywhere };
            AddChild(new MultiMeshInstance3D { Multimesh = _beasts[i], MaterialOverride = figure.Material, CustomAabb = everywhere });
            _beastMoves = figure.Moves;
        }
        AddChild(_camps = new MeshInstance3D { MaterialOverride = _solid, ExtraCullMargin = Rise.Most }); AddChild(_hides = new MeshInstance3D { MaterialOverride = _solid, ExtraCullMargin = Rise.Most }); Shade();
    }

    MeshInstance3D _hills = null!; ShaderMaterial _water = null!; float _step = 1; int _risen = -1; Vector3 _tilledAt = new(1e9f, 0, 0);
    /// <summary>The ground as a net that goes along with the view: a dot every metre close by, wider and wider apart toward the edge of the world.</summary>
    static ArrayMesh Net()
    {
        var line = new List<float>(); for (int i = 0; i <= 80; i++) line.Add(i); for (float gap = 1.05f; line[^1] < 9000; gap *= 1.05f) line.Add(line[^1] + gap);
        int half = line.Count - 1, side = 2 * half + 1; float Spot(int i) => i < half ? -line[half - i] : line[i - half];
        var at = new Vector3[side * side]; for (int z = 0; z < side; z++) for (int x = 0; x < side; x++) at[z * side + x] = new Vector3(Spot(x), 0, Spot(z));
        var of = new int[(side - 1) * (side - 1) * 6]; int k = 0;
        for (int z = 0; z + 1 < side; z++) for (int x = 0; x + 1 < side; x++) { int a = z * side + x; of[k++] = a; of[k++] = a + 1; of[k++] = a + side + 1; of[k++] = a; of[k++] = a + side + 1; of[k++] = a + side; }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = at; arrays[(int)Mesh.ArrayType.Index] = of;
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays); return mesh;
    }

    static uint Mix(int a, int b) => Pal.Hash((uint)(a * 73856093 ^ b * 19349663));

    /// <summary>The colour of every cell of the map: what grows there, how good the soil is and how high it lies.</summary>
    /// <summary>Where the brooks have stopped running, if anywhere; say so again when that changes.</summary>
    Func<Point, bool>? Parched;
    public void Parch(Func<Point, bool>? where) { Parched = where; Paint(); }
    /// <summary>How dark the ground is, and the fields and undergrowth on it: 1 as light as they are painted.</summary>
    public void Shade(float ground = 0.64f, float fields = 0.68f, float growth = 0.68f) { _ground.SetShaderParameter("shade", ground); _furrows.SetShaderParameter("shade", fields); foreach (var look in _growthLooks) look.SetShaderParameter("shade", growth); }
    /// <summary>Whether the beasts feel a storm coming: they leave off grazing, crowd together and lie down.</summary>
    public bool Huddles; bool _huddled;
    /// <summary>How the ground looks in this weather: wet, white with frost, or burnt by a dry summer, each from 0 to 1.</summary>
    public void Weathered(float wet, float frost, float drought) { var on = new Vector3(wet, frost, drought); _ground.SetShaderParameter("sky_on", on); Treads.Paint.SetShaderParameter("wet", wet); _furrows.SetShaderParameter("sky_on", on); _wooden.SetShaderParameter("sky_on", on); foreach (var look in _growthLooks) look.SetShaderParameter("sky_on", on); }
    void Paint()
    {
        int side = LivingWorld.Sim.Land.Side;
        var bytes = new byte[side * side * 4];
        for (int c = 0; c < side * side; c++)
        {
            float soil = _map.Soil[c] / 255f, cold = Mathf.Clamp((_map.Cold[c] - 127) / 70f, 0, 1), dry = Mathf.Clamp((118 - _map.Moist[c]) / 45f, 0, 1), moist = Mathf.Clamp((_map.Moist[c] - 145) / 45f, 0, 1);
            var col = _map.Kind[c] switch
            {
                Terrain.Sea => new Color(0.09f, 0.2f, 0.23f).Lerp(new Color(0.045f, 0.09f, 0.15f), Mathf.Clamp(-_map.Height[c] / 22f, 0, 1)),
                Terrain.Forest => new Color(0.13f, 0.19f, 0.1f),
                Terrain.Heath => new Color(0.29f, 0.25f, 0.17f),
                Terrain.Marsh => new Color(0.15f, 0.19f, 0.14f),
                Terrain.Rock when !_map.Island => new Color(0.33f, 0.33f, 0.32f),
                _ => new Color(0.24f, 0.29f, 0.14f).Lerp(new Color(0.17f, 0.27f, 0.11f), soil),
            };
            bool wet = _map.Kind[c] is Terrain.Sea or Terrain.River or Terrain.Brook;
            if (_map.Kind[c] == Terrain.Brook && Parched?.Invoke(LivingWorld.Sim.Land.Middle(c)) == true) { wet = false; col = new Color(0.33f, 0.28f, 0.2f); }       // a dry bed
            // Each part of the island has its own cast: grey-green in the cold, straw where it is dry, dark and rank where it is wet.
            if (_map.Island && _map.Kind[c] != Terrain.Sea) col = col.Lerp(new Color(0.3f, 0.295f, 0.27f), Mathf.Clamp((_map.Rock[c] / 255f - 0.35f) * 1.6f, 0, 0.8f));
            if (_map.Kind[c] is not (Terrain.Sea or Terrain.Rock)) col = col.Lerp(new Color(0.2f, 0.235f, 0.18f), cold * 0.6f).Lerp(new Color(0.42f, 0.36f, 0.17f), dry * 0.6f).Lerp(new Color(0.12f, 0.18f, 0.1f), moist * 0.45f);
            bytes[c * 4] = (byte)(col.R * 255); bytes[c * 4 + 1] = (byte)(col.G * 255); bytes[c * 4 + 2] = (byte)(col.B * 255); bytes[c * 4 + 3] = (byte)(!wet ? 0 : _map.Kind[c] == Terrain.Brook ? 150 : 255);
        }
        // One kind of country runs into the next over a hundred metres or so: every cell takes in the colours of those about it. Water stays sharp.
        for (int turn = 0; _map.Island && turn < 3; turn++)
        {
            var had = (byte[])bytes.Clone();
            Parallel.For(1, side - 1, y =>
            {
                for (int x = 1; x < side - 1; x++)
                {
                    int c = y * side + x; if (_map.Kind[c] == Terrain.Sea) continue; int r = 0, g = 0, b = 0, n = 0;
                    for (int j = -side; j <= side; j += side) for (int i = -1; i <= 1; i++) { int k = c + i + j; if (_map.Kind[k] == Terrain.Sea) continue; r += had[k * 4]; g += had[k * 4 + 1]; b += had[k * 4 + 2]; n++; }
                    bytes[c * 4] = (byte)(r / n); bytes[c * 4 + 1] = (byte)(g / n); bytes[c * 4 + 2] = (byte)(b / n);
                }
            });
        }
        _landTex = ImageTexture.CreateFromImage(Image.CreateFromData(side, side, false, Image.Format.Rgba8, bytes));
        _ground.SetShaderParameter("land", _landTex); _water.SetShaderParameter("land", _landTex); Treads.Paint.SetShaderParameter("land", _landTex);
    }

    public void Take(Frame f)
    {
        _frame = f;
        if (!ReferenceEquals(f.Trees, _trees) && f.Trees.Length == LivingWorld.Sim.Land.Side * LivingWorld.Sim.Land.Side)
        {
            _trees = f.Trees; _treesStale = true;
            var image = Image.CreateFromData(LivingWorld.Sim.Land.Side, LivingWorld.Sim.Land.Side, false, Image.Format.R8, _trees);
            if (_treeTex == null) _ground.SetShaderParameter("trees", _treeTex = ImageTexture.CreateFromImage(image)); else _treeTex.Update(image);
        }
        if (!ReferenceEquals(f.Wear, _wear)) Tread(f.Wear);
        _propsStale = true;
    }

    /// <summary>Takes in the worn ground: every changed tile goes into the coarse picture of the whole land, and is ready for the fine one round the camera.</summary>
    void Tread(WearTile[] wear)
    {
        _wear = wear;
        bool changed = _farTex == null;
        foreach (var tile in wear)
        {
            if (_tiles.TryGetValue((tile.X, tile.Y), out var had) && ReferenceEquals(had, tile)) continue;
            // A path that has come or gone changes what stands in the fields.
            for (int i = 0; !_pathsMoved && i < tile.Cells.Length; i++) _pathsMoved = tile.Cells[i] > Bare != (had?.Cells[i] ?? 0) > Bare;
            _tiles[(tile.X, tile.Y)] = tile; changed = true; _nearStale = true;
            // A tile is 64 cells of 2 m each way; the coarse picture has a dot for every 8 m, the most worn of its sixteen cells.
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    byte most = 0;
                    for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) most = Math.Max(most, tile.Cells[(y * 4 + j) * 64 + x * 4 + i]);
                    int fx = tile.X * 16 + x, fy = tile.Y * 16 + y;
                    if (fx < FarSide && fy < FarSide) _far[fy * FarSide + fx] = most;
                }
        }
        if (!changed) return;
        var image = Image.CreateFromData(FarSide, FarSide, false, Image.Format.R8, _far);
        if (_farTex == null) _ground.SetShaderParameter("worn_far", _farTex = ImageTexture.CreateFromImage(image)); else _farTex.Update(image);
    }

    /// <summary>From where on ground is walked too bare for anything to be sown, as the land itself has it (<see cref="Realm.Path"/>).</summary>
    const float Bare = (float)Realm.Path * 255; bool _pathsMoved;
    /// <summary>Whether a spot is walked bare, smoothed between the cells so that a path has no steps in its sides.</summary>
    bool Trodden(double x, double y)
    {
        const int Fine = Treading.Fine, Tile = Treading.Tile;
        float cx = (float)((x - LivingWorld.Sim.Land.Corner) / Fine - 0.5), cy = (float)((y - LivingWorld.Sim.Land.Corner) / Fine - 0.5); int ix = Mathf.FloorToInt(cx), iy = Mathf.FloorToInt(cy);
        float At(int i, int j) => i >= 0 && j >= 0 && _tiles.TryGetValue((i / Tile, j / Tile), out var tile) ? tile.Cells[j % Tile * Tile + i % Tile] : 0;
        return Mathf.Lerp(Mathf.Lerp(At(ix, iy), At(ix + 1, iy), cx - ix), Mathf.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), cx - ix), cy - iy) > Bare;
    }

    /// <summary>Where whoever is on foot stands, so that no trunk hides them. Null while nobody is.</summary>
    public void Sees(Vector3? feet, float dist = 20)
    {
        _wooden.SetShaderParameter("sight", feet is { } f ? new Vector4(f.X, f.Y + 1.1f + Rise.At(f), f.Z, Mathf.Clamp(dist * 0.2f, 3.4f, 9f)) : default);
        // Nobody in a troll's hut is hidden from whoever is near enough to be told of them.
        _hides.Visible = feet is not { } at || !Array.Exists(_campsShown, c => !c.Folk && Array.Exists(c.Huts, h => new Vector2((float)h.At.X - at.X, (float)-h.At.Y - at.Z).Length() < LivingWorld.Net.Protocol.SeesIndoors + 5));
    }
    /// <summary>Call every frame with where the camera looks and from how far.</summary>
    Vector4 _clearing;
    /// <summary>For the pictures only: the season shown, whatever the day is.</summary>
    public int? Shown;
    public void Look(Vector3 goal, float dist, int season, bool afoot = false)
    {
                // Crowns keep their leaves on foot: only the round of sight between the camera and the walker is opened in them (see Sees).
        season = Shown ?? season; var clearing = new Vector4(0, 0, 0, 0);
        if (clearing != _clearing) { _clearing = clearing; _solid.SetShaderParameter("clearing", clearing); _wooden.SetShaderParameter("clearing", clearing); }
        _ground.SetShaderParameter("season", (float)season); _wooden.SetShaderParameter("season", (float)season); foreach (var look in _growthLooks) look.SetShaderParameter("season", (float)season);
        // The fine picture of worn ground follows the camera, a tile at a time.
        const float Tile = 128, Corner = LivingWorld.Sim.Land.Corner;
        int tiles = NearSide / 64, tx = Mathf.FloorToInt((goal.X - Corner) / Tile) - tiles / 2, ty = Mathf.FloorToInt((-goal.Z - Corner) / Tile) - tiles / 2;
        if ((tx, ty) != _nearAt || _nearStale)
        {
            _nearAt = (tx, ty); _nearStale = false;
            Array.Clear(_near);
            for (int y = 0; y < tiles; y++)
                for (int x = 0; x < tiles; x++)
                    if (_tiles.TryGetValue((tx + x, ty + y), out var tile))
                        for (int row = 0; row < 64; row++) Array.Copy(tile.Cells, row * 64, _near, (y * 64 + row) * NearSide + x * 64, 64);
            var image = Image.CreateFromData(NearSide, NearSide, false, Image.Format.R8, _near);
            if (_nearTex == null) _ground.SetShaderParameter("worn_near", _nearTex = ImageTexture.CreateFromImage(image)); else _nearTex.Update(image);
            var box = new Vector4(Corner + tx * Tile, Corner + ty * Tile, NearSide * NearCell, NearSide * NearCell); _ground.SetShaderParameter("near_box", box); Treads.Paint.SetShaderParameter("near_box", box); Treads.Paint.SetShaderParameter("worn_near", _nearTex);
        }
        // The net keeps to its own dots as it goes along, so that the hills do not swim.
        _step = 2 * Mathf.Pow(2, Mathf.Max(0, Mathf.Ceil(Mathf.Log(Mathf.Max(1, dist) / 170f) / Mathf.Log(2)))); _hills.Scale = new Vector3(_step, 1, _step);
        _hills.Position = new Vector3(Mathf.Floor(goal.X / _step) * _step + 1, 0, Mathf.Floor(goal.Z / _step) * _step + 1); _ground.SetShaderParameter("dots", _step);
        if (_risen != Rise.Version) { _risen = Rise.Version; _treesStale = _propsStale = true; }
        if (_frame.Commons.Length > 0 && goal.DistanceTo(_tilledAt) > 250) { _tilledAt = goal; _commonsShown.Clear(); Commons(); }
        if (_treesStale || goal.DistanceTo(_plantedAt) > Mathf.Clamp(dist * 0.3f, 60, 180) || dist > _plantedFrom * 1.3f || dist < _plantedFrom * 0.7f) Plant(goal, dist);
        if (_propsStale) { _propsStale = false; Props(); }
    }

    /// <summary>Stands trees round the camera wherever the simulation has wood standing. Fell a wood and it is gone from here too.</summary>
    /// <summary>Whether the camera is tilted so low that it sees far over the land.</summary>
    public bool Low { get => _low; set { if (_low != value) { _low = value; _treesStale = true; } } }
    bool _low;
    void Plant(Vector3 goal, float dist)
    {
        _plantedAt = goal; _plantedFrom = dist; _treesStale = false;
        // Whole trees stand only as far as they can be told from simple ones; simple ones as far as the view reaches.
        float whole = Mathf.Clamp(dist * 1.1f, 120, 380), within = Low ? Math.Max(1500, Mathf.Min(dist * 3.5f, TreesWithin)) : Mathf.Clamp(dist * 3.5f, 500, TreesWithin);
        if (_trees.Length == 0) return;
        int side = LivingWorld.Sim.Land.Side, cell = LivingWorld.Sim.Land.Cell;
        float corner = LivingWorld.Sim.Land.Corner;
        int cx = (int)((goal.X - corner) / cell), cy = (int)((-goal.Z - corner) / cell), reach = (int)(within / cell);
        var stand = _wood.Select(_ => new List<float>()).ToArray();
        for (int y = Math.Max(0, cy - reach); y <= Math.Min(side - 1, cy + reach); y++)
            for (int x = Math.Max(0, cx - reach); x <= Math.Min(side - 1, cx + reach); x++)
            {
                int c = y * side + x, wood = WoodOf(c);
                if (LivingWorld.Sim.Land.LogsIn(wood) == 0 || (x - cx) * (x - cx) + (y - cy) * (y - cy) > reach * reach) continue;
                uint h = Mix(x, y);
                // Close by, a wood is as thick as it stands: a closed roof of crowns. Further off fewer, larger trees keep the same roof.
                int away = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                bool thick = away < (TreesThick / cell) * (TreesThick / cell), near = away < (whole / cell) * (whole / cell), close = away <= (WoodsClose / cell) * (WoodsClose / cell);
                if (thick) { foreach (var tree in Standing(x, y)) Add(tree.At.X, -tree.At.Z, tree.Size, tree.Turn, tree.Pine, tree.Size < Sapling); continue; }
                int count = 1 + wood * 8 / 255; var felled = _felled.GetValueOrDefault(c);
                for (int k = 0; k < count; k++)
                {
                    var (px, py, size, turn, pine, small) = OneTree(x, y, c, k, false, 1.6f, ref h);
                    if (felled?.Exists(t => t.K == k) == true || _map.Island && Rise.Steepness(px, -py) > 0.8f) continue;
                    Add(px, py, size, turn, pine, small);
                }
                void Add(float px, float py, float size, float turn, bool pine, bool small)
                {
                    var into = stand[Woods.Which(pine, turn, close && !small ? 0 : near ? 1 : 2)];
                    float cs = Mathf.Cos(turn) * size, sn = Mathf.Sin(turn) * size;
                    into.AddRange(new[] { cs, 0, sn, px, 0, size, 0, Rise.At(px, -py), -sn, 0, cs, -py });
                }
            }
        void Fill(MultiMesh mm, List<float> items)
        {
            mm.InstanceCount = items.Count / 12;
            if (items.Count > 0) mm.Buffer = items.ToArray();
        }
        Scatter(goal);
        for (int i = 0; i < stand.Length; i++) Fill(_wood[i], stand[i]);
    }

    /// <summary>Draws the fields again when somebody has worked on them within the hour.</summary>
    public void Fields(Frame f) { _frame = f; Fields(); }
    public void Fields() { if (_frame.Commons.Length > 0) Commons(); }

    /// <summary>
    /// The shared fields: each is one piece of ploughland that several families hold in strips. Every furrow runs from
    /// one side of the field's outline to the other, so neighbouring strips and neighbouring fields meet with nothing between.
    /// </summary>
    void Commons()
    {
        var commons = _frame.Commons;
        bool same = commons.Length == _commonsShown.Count;
        for (int i = 0; same && i < commons.Length; i++) same = ReferenceEquals(commons[i].Edge, _commonsShown[i].Edge) && ReferenceEquals(commons[i].Strips, _commonsShown[i].Strips);
        if (same && !_pathsMoved) return;
        _pathsMoved = false; _commonsShown.Clear();
        foreach (var c in commons) _commonsShown.Add((c.Edge, c.Strips));
        _fieldsShown = Array.Empty<Field>();
        var b = new MeshBuilder();
        var cuts = new List<float>();
        var soil = new Color(0.25f, 0.2f, 0.14f);
        foreach (var field in commons)
        {
            // Only those near by are laid out: each furrow is cut short enough to go over the hills.
            if (field.Edge.Length < 3 || field.Edge.Min(p => Map.Distance(p, new Point(_tilledAt.X, -_tilledAt.Z))) > 700) continue;
            float cf = (float)Math.Cos(field.Facing), sf = (float)Math.Sin(field.Facing);
            // Along the furrows and across them, measured from the field's own point.
            var local = new Vector2[field.Edge.Length];
            for (int e = 0; e < local.Length; e++)
            {
                float dx = (float)(field.Edge[e].X - field.At.X), dy = (float)(field.Edge[e].Y - field.At.Y);
                local[e] = new Vector2(dx * cf + dy * sf, -dx * sf + dy * cf);
            }
            b.Xf = new Transform3D(new Basis(Vector3.Up, (float)field.Facing), Main.V(field.At, 0));
            foreach (var strip in field.Strips)
            {
                float wide = strip.To - strip.From;
                if (wide <= 0.05f) continue;
                uint h = Pal.Hash((uint)(strip.Family + 7) * 2654435761u);
                float tint = 0.86f + 0.28f * Pal.Unit(h);
                var (col, high) = strip.State switch
                {
                    1 => (soil, 0.1f),
                    2 => (new Color(0.27f, 0.36f, 0.14f), 0.4f),
                    3 => (new Color(0.62f, 0.5f, 0.2f), 0.85f),
                    4 => (new Color(0.21f, 0.29f, 0.13f), 0.12f),
                    _ => (new Color(0.25f, 0.27f, 0.14f), 0.07f),
                };
                col = new Color(col.R * tint * (0.97f + 0.08f * Pal.Unit(h >> 8)), col.G * tint, col.B * tint * (0.94f + 0.12f * Pal.Unit(h >> 16)));
                var under = strip.State is 0 or 4 ? col.Mul(0.9f) : soil.Mul(tint);
                int furrows = Math.Max(1, (int)Math.Ceiling(wide / 1.3f));
                float each = wide / furrows;
                for (int k = 0; k < furrows; k++)
                {
                    float across = strip.From + (k + 0.5f) * each;
                    cuts.Clear();
                    for (int e = 0; e < local.Length; e++)
                    {
                        Vector2 p0 = local[e], p1 = local[(e + 1) % local.Length];
                        if ((p0.Y > across) != (p1.Y > across)) cuts.Add(p0.X + (p1.X - p0.X) * (across - p0.Y) / (p1.Y - p0.Y));
                    }
                    cuts.Sort();
                    for (int pair = 0; pair + 1 < cuts.Count; pair += 2)
                    {
                        float from = cuts[pair], to = cuts[pair + 1], length = to - from;
                        if (length < 0.3f) continue;
                        float shade = 0.95f + 0.1f * (k % 2);
                        // Nothing stands where people walk: the furrow stops at the path and goes on beyond it.
                        int steps = Mathf.CeilToInt(length); float begun = from;
                        for (int n = 0; n <= steps; n++)
                        {
                            float at = from + length * (n + 0.5f) / steps, here = from + length * n / steps;
                            if (n < steps && !Trodden(field.At.X + at * cf - across * sf, field.At.Y + at * sf + across * cf)) continue;
                            if (here - begun > 0.3f)
                            {
                                b.Ridge(begun, here, -across, 0.12f, 0, each + 0.02f, under.Mul(shade));
                                b.Ridge(begun, here, -across, 0.12f, high, each * 0.66f, col.Mul(shade));
                            }
                            begun = from + length * (n + 1) / steps;
                        }
                    }
                }
            }
        }
        _fields.Mesh = b.Build();
    }

    /// <summary>
    /// The kitchen gardens: a dug patch as big as the family keeps, in ridges, bare, with young shoots, green, or
    /// lying under winter. No two are quite the same shape.
    /// </summary>
    void Beds()
    {
        _bedsShown = _frame.Beds;
        var b = new MeshBuilder();
        foreach (var bed in _bedsShown)
        {
            uint h = Pal.Hash((uint)(bed.Family * 31337 + 11));
            float longer = 1.15f + 0.7f * Pal.Unit(h), wide = Mathf.Sqrt(bed.Size * longer), deep = bed.Size / wide;
            b.Xf = new Transform3D(new Basis(Vector3.Up, (float)bed.Facing), Main.V(bed.At));
            var soil = bed.State == 3 ? new Color(0.2f, 0.17f, 0.13f) : new Color(0.16f, 0.12f, 0.08f);
            var leaf = bed.State == 1 ? new Color(0.3f, 0.42f, 0.16f) : new Color(0.16f, 0.33f, 0.12f);
            int rows = Math.Max(2, (int)(deep / 0.7f));
            float step = deep / rows;
            for (int r = 0; r < rows; r++)
            {
                float z = -deep / 2 + (r + 0.5f) * step, shade = 0.85f + 0.3f * Pal.Unit(Pal.Hash(h + (uint)r));
                b.Box(new Vector3(0, 0, z), new Vector3(wide, 0.14f, step * 0.72f), soil * shade);
                if (bed.State is 1 or 2)
                {
                    // Plants along the ridge, with gaps where something did not come up.
                    float each = bed.State == 1 ? 0.5f : 0.42f, high = bed.State == 1 ? 0.12f : 0.3f;
                    for (float x = -wide / 2 + each / 2; x < wide / 2; x += each)
                    {
                        uint g = Pal.Hash(h + (uint)(r * 977) + (uint)((x + 100) * 13));
                        if (Pal.Unit(g) < 0.14f) continue;
                        float size = each * (0.5f + 0.4f * Pal.Unit(g >> 9));
                        b.Box(new Vector3(x, 0.14f, z), new Vector3(size, high * (0.7f + 0.6f * Pal.Unit(g >> 17)), size), leaf * (0.8f + 0.4f * Pal.Unit(g >> 5)), 0.6f);
                    }
                }
            }
        }
        b.Xf = Transform3D.Identity;
        _beds.Mesh = _bedsShown.Length > 0 ? b.Build() : null;
    }

    /// <summary>
    /// The herds: as many beasts as each has, spread over the ground it grazes, each keeping to its own spot and
    /// turning and shifting a little through the day. At night they draw in close to the herd's middle.
    /// </summary>
    void Herds()
    {
        _herdsShown = _frame.Herds; _herdsHour = _frame.Hour / 2; _huddled = Huddles;
        foreach (var list in _herd) list.Clear();
        bool night = _frame.Hour < 5 || _frame.Hour >= 21;
        foreach (var herd in _herdsShown)
        {
            int kind = Math.Min((int)herd.Kind, _beasts.Length - 1);
            // Each keeps a body's width from the next, and a herd too big for its ground spreads as far as it must.
            float gap = kind == 1 || kind >= 4 ? 2.3f : 1.3f;
            float reach = Math.Max(Math.Max(2, herd.Reach) * (night || _huddled ? 0.4f : 1), gap * 0.75f * Mathf.Sqrt(herd.Beasts));
            var placed = new List<Point>();
            for (int k = 0; k < herd.Beasts; k++)
            {
                uint h = Pal.Hash((uint)(herd.Family * 7919 + herd.Herder * 104729 + k * 31 + (int)herd.Kind + 5));
                Point at = default; bool found = false;
                for (int attempt = 0; attempt < 10 && !found; attempt++)
                {
                    uint g = Pal.Hash(h + (uint)attempt * 97u), drift = Pal.Hash(h + (uint)_herdsHour * 13u);
                    float far = reach * Mathf.Sqrt(Pal.Unit(g)), round = Pal.Unit(g >> 11) * Mathf.Tau;
                    at = new Point(herd.At.X + Mathf.Cos(round) * far + (Pal.Unit(drift) - 0.5f) * 3, herd.At.Y + Mathf.Sin(round) * far + (Pal.Unit(drift >> 9) - 0.5f) * 3);
                    found = Blocked == null || !Blocked(at);
                    for (int o = 0; found && o < placed.Count; o++) found = (placed[o].X - at.X) * (placed[o].X - at.X) + (placed[o].Y - at.Y) * (placed[o].Y - at.Y) >= gap * gap;
                }
                if (!found) continue;
                placed.Add(at);
                uint now = Pal.Hash(h + (uint)_herdsHour * 29u);
                // By day most have their heads down, some stand and look about, a few lie down. By night nearly all lie.
                float mood = Pal.Unit(now >> 7);
                var clip = herd.Ploughs ? Figures.Work : night || _huddled ? (mood < 0.85f ? Figures.Rest : Clip.Idle) : mood < 0.62f ? Figures.Graze : mood < 0.88f ? Clip.Idle : Figures.Rest;
                // A family's own are each that animal: its coat, and small if it is this year's. At grass they are anybody's.
                float shade = 0.82f + 0.18f * Pal.Unit(h >> 13); var tint = Vector3.One; bool small = k >= herd.Beasts - herd.Young;
                if (herd.Coats is { } coats && k < coats.Length) { var (cr, cg, cb, young) = Realm.CoatDrawn(herd.Kind, coats[k]); tint = new Vector3(cr, cg, cb); small = young; }
                _herd[kind].Add((kind, Main.V(at), Pal.Unit(now) * Mathf.Tau, (0.88f + 0.26f * Pal.Unit(h >> 20)) * (small ? 0.6f : 1), clip, Pal.Unit(h >> 5) * 4, tint * shade));
            }
        }
        for (int i = 0; i < _beasts.Length; i++)
        {
            _beasts[i].InstanceCount = _herd[i].Count;
            _herdBuffer[i] = new float[_herd[i].Count * 20];
        }
        Graze(0);
    }

    /// <summary>Lets the ground be made out about somebody on foot at night.</summary>
    public void Eyes(Vector3 at, float dark) { var to = new Vector4(at.X, 0, at.Z, dark); _ground.SetShaderParameter("eyes", to); _water.SetShaderParameter("eyes", to); }
    /// <summary>Moves the beasts on by a moment: each goes on with what it is doing, out of step with the others.</summary>
    public void Graze(double seconds)
    {
        _beastClock += seconds;
        if (_beastMoves == null) return;
        for (int i = 0; i < _beasts.Length; i++)
        {
            var list = _herd[i];
            if (list.Count == 0) continue;
            var b = _herdBuffer[i];
            for (int n = 0; n < list.Count; n++)
            {
                var one = list[n];
                var m = new Basis(Vector3.Up, one.Turn).Scaled(Vector3.One * one.Size);
                float length = _beastMoves.Length(one.Clip);
                float phase = (float)((_beastClock / length + one.Start) % 1.0);
                int k = n * 20;
                b[k] = m.X.X; b[k + 1] = m.Y.X; b[k + 2] = m.Z.X; b[k + 3] = one.At.X;
                b[k + 4] = m.X.Y; b[k + 5] = m.Y.Y; b[k + 6] = m.Z.Y; b[k + 7] = one.At.Y;
                b[k + 8] = m.X.Z; b[k + 9] = m.Y.Z; b[k + 10] = m.Z.Z; b[k + 11] = one.At.Z;
                b[k + 12] = one.Shade.X; b[k + 13] = one.Shade.Y; b[k + 14] = one.Shade.Z; b[k + 15] = 1;
                b[k + 16] = (int)one.Clip; b[k + 17] = phase; b[k + 18] = 0; b[k + 19] = 0;
            }
            _beasts[i].Buffer = b;
        }
    }

    KitBatch Prop(string name)
    {
        if (_props.TryGetValue(name, out var batch)) return batch;
        return _props[name] = new KitBatch(this, _kit.Pieces[_kit.PieceId(name)].Mesh, 8);
    }

    static Transform3D At(Point p, double facing, float y = 0) => new(new Basis(Vector3.Up, (float)facing + Mathf.Pi / 2), Main.V(p, y));

    /// <summary>Tents, wells and market counters from the art kit, and fields and bridges made here, all where the frame says they are.</summary>
    void Props()
    {
        foreach (var batch in _props.Values) batch.Clear();
        const float Size = 2 + 32;
        if (_kit.Has("camp_tent"))
            for (int i = 0; i < _frame.Tents.Length; i++)
                Prop("camp_tent").Put(At(_frame.Tents[i].At, _frame.Tents[i].Facing), Mix(i, 3) % Wonk.Seeds, Size, Kit.AllBuilt, 2);
        // Robbers live under canvas or cut branches back among the trees, with what they took hidden close by and a tree to watch from.
        foreach (var camp in _frame.Camps)
        {
            if (!camp.Folk) continue; uint seed = Mix(camp.Id * 53, 3) % Wonk.Seeds;
            for (int k = 0; k < camp.Huts.Length; k++) { string roof = k % 2 == 1 && _kit.Has("shelter_branches") ? "shelter_branches" : "camp_tent"; if (_kit.Has(roof)) Prop(roof).Put(At(camp.Huts[k].At, camp.Huts[k].Facing), Mix(camp.Id * 53 + k, 3) % Wonk.Seeds, Size, Kit.AllBuilt, 2); }
            double way = camp.Id * 2.4; Point Off(double turn, double far) => new(camp.Centre.X + Math.Cos(way + turn) * far, camp.Centre.Y + Math.Sin(way + turn) * far);
            if (_kit.Has("stash_hidden")) Prop("stash_hidden").Put(At(Off(0, 4.5), way), seed, Size, Kit.AllBuilt, 2);
            if (_kit.Has("lookout_tree")) Prop("lookout_tree").Put(At(Off(2.2, 15), way), seed, Size, Kit.AllBuilt, 2);
        }
        if (_kit.Has("well"))
            foreach (var work in _frame.Works)
                if (work.Plan == "well" && work.Standing > 0) Prop("well").Put(At(work.Place.At, work.Place.Facing), 1, Size, Kit.AllBuilt, 2);
        // shortcut: the board always shows the sheets its model has, whatever is pinned to it; draw one for each paper when boards are much used.
        if (_kit.Has("notice_board"))
            foreach (var work in _frame.Works)
                if (work.Plan == "notice_board" && work.Standing > 0) Prop("notice_board").Put(At(work.Place.At, work.Place.Facing), 1, Size, Kit.AllBuilt, 2);
        string[] stalls = { "market_stall_red", "market_stall_green", "market_stall_plain" };
        foreach (var counter in _frame.Counters)
        {
            string stall = stalls[(uint)counter.Family % 3];
            if (_kit.Has(stall)) Prop(stall).Put(At(counter.At, counter.Facing), (uint)counter.Family % Wonk.Seeds, Size, Kit.AllBuilt, 2);
        }
        foreach (var batch in _props.Values) batch.Upload();

        if (!ReferenceEquals(_frame.Beds, _bedsShown)) Beds();
        if (!ReferenceEquals(_frame.Herds, _herdsShown) || _frame.Hour / 2 != _herdsHour || Huddles != _huddled) Herds();
        if (_frame.Commons.Length > 0) Commons();
        else if (!_frame.Fields.AsSpan().SequenceEqual(_fieldsShown))
        {
            _fieldsShown = _frame.Fields;
            var b = new MeshBuilder();
            int side = LivingWorld.Sim.Land.Side;
            foreach (var field in _fieldsShown)
            {
                // A field is the strips somebody ploughed, not a drawn rectangle: each strip bends a little as the
                // plough wandered, starts and ends where that ploughman turned, and stops short of water and wood.
                var whole = new Transform3D(new Basis(Vector3.Up, (float)field.Facing), Main.V(field.At, 0));
                uint seed = Mix((int)(field.At.X * 3), (int)(field.At.Y * 3));
                var soil = new Color(0.25f, 0.2f, 0.14f);
                var (col, high) = field.State switch
                {
                    1 => (soil, 0.1f),
                    2 => (new Color(0.27f, 0.36f, 0.14f), 0.4f),
                    3 => (new Color(0.62f, 0.5f, 0.2f), 0.85f),
                    _ => (new Color(0.24f, 0.27f, 0.14f), 0.07f),
                };
                float bend = 0.8f + 1.8f * Pal.Unit(seed), wave = (0.07f + 0.08f * Pal.Unit(seed >> 7)), phase = Pal.Unit(seed >> 11) * 6.28f, lean = (Pal.Unit(seed >> 3) - 0.5f) * 0.25f;
                // With an outline from the rules, the strips are cut where they meet it; without, the rough size is used.
                var edge = field.Edge ?? Array.Empty<Point>();
                float cf = (float)Math.Cos(field.Facing), sf = (float)Math.Sin(field.Facing), near = -field.Deep / 2, far = field.Deep / 2;
                var local = new Vector2[edge.Length];
                for (int e = 0; e < edge.Length; e++)
                {
                    float dx = (float)(edge[e].X - field.At.X), dy = (float)(edge[e].Y - field.At.Y);
                    local[e] = new Vector2(dx * cf + dy * sf, dx * sf - dy * cf);
                    near = e == 0 ? local[e].Y : Math.Min(near, local[e].Y); far = e == 0 ? local[e].Y : Math.Max(far, local[e].Y);
                }
                int strips = Math.Max(1, (int)((far - near) / 2.6f));
                float across = (far - near) / strips;
                if (edge.Length >= 3) { bend = 0; lean = 0; }
                var cuts = new List<float>();
                for (int k = 0; k < strips; k++)
                {
                    uint h = Pal.Hash(seed + 31u * (uint)k);
                    float zk = near + (k + 0.5f) * across, from, to;
                    if (edge.Length >= 3)
                    {
                        cuts.Clear();
                        for (int e = 0; e < local.Length; e++)
                        {
                            Vector2 p0 = local[e], p1 = local[(e + 1) % local.Length];
                            if ((p0.Y > zk) != (p1.Y > zk)) cuts.Add(p0.X + (p1.X - p0.X) * (zk - p0.Y) / (p1.Y - p0.Y));
                        }
                        if (cuts.Count < 2) continue;
                        from = cuts.Min(); to = cuts.Max();
                        if (to - from < 2) continue;
                    }
                    else
                    {
                        float corner = Math.Min(k, strips - 1 - k) == 0 ? 4f : 0;       // the outer strips are shorter, so corners are not square
                        from = -field.Wide / 2 + corner + 5f * Pal.Unit(h) * Pal.Unit(h >> 6); to = field.Wide / 2 - corner - 5f * Pal.Unit(h >> 12) * Pal.Unit(h >> 18);
                    }
                    float z0 = zk, shade = 0.86f + 0.26f * Pal.Unit(h >> 9);
                    Vector3 At(float x) => new(x, 0, z0 + bend * Mathf.Sin(x * wave + phase) + lean * x);
                    int parts = Math.Clamp((int)((to - from) / 6), 2, 12);
                    for (int part = 0; part < parts; part++)
                    {
                        float xa = Mathf.Lerp(from, to, part / (float)parts), xb = Mathf.Lerp(from, to, (part + 1) / (float)parts);
                        Vector3 a = At(xa), c = At(xb), mid = (a + c) / 2, world = whole * mid;
                        int cx = (int)((world.X - LivingWorld.Sim.Land.Corner) / LivingWorld.Sim.Land.Cell), cy = (int)((-world.Z - LivingWorld.Sim.Land.Corner) / LivingWorld.Sim.Land.Cell);
                        if (cx < 0 || cy < 0 || cx >= side || cy >= side) continue;
                        int cell = cy * side + cx;
                        if (_map.Kind[cell] is Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Rock || (_trees.Length > cell && _trees[cell] > 90)) continue;
                        b.Xf = whole * new Transform3D(new Basis(Vector3.Up, -Mathf.Atan2(c.Z - a.Z, c.X - a.X)), mid);
                        float longer = a.DistanceTo(c) + 0.12f;
                        b.Box(new Vector3(0, 0.03f, 0), new Vector3(longer, 0.06f, across * 0.97f), field.State == 0 ? col.Mul(shade * 0.92f) : soil.Mul(shade));
                        b.Box(new Vector3(0, 0.06f, 0), new Vector3(longer, high, across * 0.62f), col.Mul(shade));
                    }
                }
            }
            _fields.Mesh = b.Build();
        }
        if (!_frame.Crossings.AsSpan().SequenceEqual(_crossingsShown))
        {
            _crossingsShown = _frame.Crossings;
            var b = new MeshBuilder();
            foreach (var over in _crossingsShown)
            {
                float length = (float)Map.Distance(over.A, over.B) + 4;
                double way = Math.Atan2(over.B.Y - over.A.Y, over.B.X - over.A.X);
                b.Xf = new Transform3D(new Basis(Vector3.Up, (float)way), Main.V(Map.Between(over.A, over.B, 0.5), 0));
                b.Box(new Vector3(0, 0.45f, 0), new Vector3(length, 0.25f, 3.4f), Pal.Timber);
                foreach (float side in new[] { -1.6f, 1.6f }) b.Box(new Vector3(0, 0.7f, side), new Vector3(length, 0.9f, 0.14f), Pal.Timber.Mul(0.85f));
                for (float x = -length / 2 + 1; x < length / 2; x += 3.5f) foreach (float side in new[] { -1.5f, 1.5f }) b.Box(new Vector3(x, -1.2f, side), new Vector3(0.35f, 1.7f, 0.35f), Pal.Bark);
            }
            _bridges.Mesh = b.Build();
        }
        if (!ReferenceEquals(_frame.Wall, _wallShown) || !ReferenceEquals(_frame.Gates, _gatesShown))
        {
            _wallShown = _frame.Wall; _gatesShown = _frame.Gates;
            var b = new MeshBuilder();
            for (int r = 0; r < _wallShown.Length; r++)
            {
                var run = _wallShown[r];
                float length = (float)Map.Distance(run.A, run.B);
                double way = Math.Atan2(run.B.Y - run.A.Y, run.B.X - run.A.X);
                b.Xf = new Transform3D(new Basis(Vector3.Up, (float)way), Main.V(run.A, 0));
                // A box stands on the point it is given, so every foot here is on the ground.
                // Staked out, it is a peg at each end; raised, a row of stakes of uneven height, each a little out of true.
                if (run.Raised < 0.08f) { b.Box(new Vector3(0, 0, 0), new Vector3(0.14f, 0.6f, 0.14f), Pal.Timber); continue; }
                int stakes = Math.Max(2, (int)(length / 0.55f));
                for (int k = 0; k < stakes; k++)
                {
                    uint h = Mix(r * 31 + k, 7);
                    float high = (3.0f + 0.7f * Pal.Unit(h)) * run.Raised, thick = 0.42f + 0.12f * Pal.Unit(h >> 8);
                    b.Box(new Vector3((k + 0.5f) * length / stakes, 0, (Pal.Unit(h >> 16) - 0.5f) * 0.16f), new Vector3(thick, high, thick), Pal.Bark.Lerp(Pal.Timber, Pal.Unit(h >> 5) * 0.7f));
                }
                if (run.Raised > 0.9f) b.Box(new Vector3(length / 2, 2.1f, -0.28f), new Vector3(length, 0.16f, 0.12f), Pal.Timber.Mul(0.8f));
            }
            foreach (var gate in _gatesShown)
            {
                // The way through is left open: two tall posts and a beam over the road.
                b.Xf = new Transform3D(new Basis(Vector3.Up, (float)gate.Facing), Main.V(gate.At, 0));
                foreach (float side in new[] { -2.75f, 2.75f }) b.Box(new Vector3(0, 0, side), new Vector3(0.6f, 4.6f, 0.6f), Pal.Timber.Mul(0.8f));
                b.Box(new Vector3(0, 4.3f, 0), new Vector3(0.5f, 0.45f, 6.4f), Pal.Timber.Mul(0.7f));
            }
            _wall.Mesh = _wallShown.Length + _gatesShown.Length > 0 ? b.Build() : null;
        }
        if (!ReferenceEquals(_frame.Camps, _campsShown))
        {
            _campsShown = _frame.Camps;
            var b = new MeshBuilder(); var over = new MeshBuilder();
            var hide = new Color(0.27f, 0.21f, 0.15f);
            foreach (var camp in _campsShown)
            {
                for (int k = 0; k < camp.Huts.Length && !camp.Folk; k++)
                {
                    // Hides on poles round two thirds of a ring, open towards the fire. What covers the top is a shape of its own, taken off for whoever is near (see Sees).
                    uint h = Mix(camp.Id * 53 + k, 11); const int Sides = 9; const float Wide = 3.9f, Wall = 2.3f; float high = 4.8f + 1.2f * Pal.Unit(h >> 8), top = 0.45f; var skin = hide.Mul(0.8f + 0.4f * Pal.Unit(h >> 12));
                    b.Xf = over.Xf = new Transform3D(new Basis(Vector3.Up, (float)camp.Huts[k].Facing), Main.V(camp.Huts[k].At, 0));
                    static Vector3 On(int s, float r, float y) { float a = Mathf.Tau * (s + 0.5f) / Sides; return new(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); }
                    for (int s = 0; s < Sides; s++)
                    {
                        var from = On(s, Wide, 0); var to = On(s, top, high + 0.5f); var side = On(s, 1, 0).Normalized().Cross(Vector3.Up) * 0.08f;
                        b.Quad(from - side, from + side, to + side, to - side, Pal.Bark); b.Quad(from * 0.97f - Vector3.Up * 0.05f, from * 1.03f, to + On(s, 0.1f, 0), to - On(s, 0.1f, 0), Pal.Bark);
                        if (s == Sides - 1) continue;       // the way in
                        b.Quad(On(s, Wide, 0), On(s + 1, Wide, 0), On(s + 1, Wide * 0.8f, Wall), On(s, Wide * 0.8f, Wall), skin);
                        over.Quad(On(s, Wide * 0.8f, Wall), On(s + 1, Wide * 0.8f, Wall), On(s + 1, top, high), On(s, top, high), skin.Mul(0.93f));
                    }
                }
                // The fire they sit round, in the middle of the camp.
                b.Xf = new Transform3D(Basis.Identity, Main.V(camp.Centre, 0));
                b.Lathe(Vector3.Zero, 7, new Color(0.2f, 0.2f, 0.2f), (1.8f, 0), (1.5f, 0.35f), (0, 0.35f));
                b.Lathe(new Vector3(0, 0.3f, 0), 5, new Color(0.95f, 0.42f, 0.1f), (0.8f, 0), (0, 1.3f));
            }
            _camps.Mesh = _campsShown.Length > 0 ? b.Build() : null;
            _hides.Mesh = over.Triangles > 0 ? over.Build() : null;
        }
        LifeProps(Size);
    }
}
