using Godot;
using LivingWorld.Sim;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>
/// Draws every visible person each frame as one batch per kind of body. Nobody has a name over their head:
/// you tell people apart by size, shape, clothes and what they are doing.
/// </summary>
public partial class Crowd : Node3D
{
    const int Stride = 20;      // 12 floats of transform, 4 of colour and 4 of movement for each body

    sealed class Kind
    {
        readonly MultiMesh _mm;
        float[] _buffer;
        int _room;
        bool _shown;
        public int Count; public readonly ShaderMaterial? Paint;

        public Kind(Node parent, Mesh mesh, Material material, int room)
        {
            _room = room; Paint = material as ShaderMaterial;
            _buffer = new float[room * Stride];
            // People are everywhere, so the batch is told its bounds rather than left to work them out from ten thousand bodies a frame.
            var everywhere = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000));
            _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = room, VisibleInstanceCount = 0, CustomAabb = everywhere };
            parent.AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = material, CustomAabb = everywhere });
        }

        /// <param name="hooded">With the hood up. The figure shader reads it where the colour has no other use for a fourth number.</param>
        /// <param name="move">What they are doing, as <see cref="Moving"/> writes it for the figure shader.</param>
        public void Put(in Basis m, Vector3 at, Color tint, Vector4 move = default, bool hooded = false)
        {
            if (Count >= _room) System.Array.Resize(ref _buffer, (_room *= 2) * Stride);     // a bigger crowd than this batch has held before
            int k = Count++ * Stride;
            var b = _buffer;
            b[k] = m.X.X; b[k + 1] = m.Y.X; b[k + 2] = m.Z.X; b[k + 3] = at.X;
            b[k + 4] = m.X.Y; b[k + 5] = m.Y.Y; b[k + 6] = m.Z.Y; b[k + 7] = at.Y;
            b[k + 8] = m.X.Z; b[k + 9] = m.Y.Z; b[k + 10] = m.Z.Z; b[k + 11] = at.Z;
            b[k + 12] = tint.R; b[k + 13] = tint.G; b[k + 14] = tint.B; b[k + 15] = hooded ? 0 : 1;
            b[k + 16] = move.X; b[k + 17] = move.Y; b[k + 18] = move.Z; b[k + 19] = move.W;
        }

        /// <summary>Sends this frame's bodies to the graphics card. A batch with nobody in it sends nothing.</summary>
        public void Upload()
        {
            if (Count == 0)
            {
                if (_shown) { _mm.VisibleInstanceCount = 0; _shown = false; }
                return;
            }
            if (_mm.InstanceCount != _room) _mm.InstanceCount = _room;
            _mm.Buffer = _buffer;
            _mm.VisibleInstanceCount = Count;
            _shown = true;
        }
    }

    /// <summary>
    /// What someone wears. Nobody has a name over their head, so the clothes and the tool in the hand have to say
    /// what a person does. The order is the order of <see cref="Wears"/>.
    /// </summary>
    enum Dress { Townsman, Townswoman, Boy, Girl, Militia, MilitiaSword, MilitiaMaul, Guard, Builder, Smith, Baker, Innkeeper, Healer, Merchant, Farmer, Farmwife, Woodcutter, Miner, Troll, TrollWarrior }

    /// <summary>
    /// For each dress: the painted people drawn near the camera, several of them where no two should look alike, and the plainer one of the first
    /// set drawn far off. Whoever takes up arms or is called out keeps their own clothes and face: see <see cref="Armed"/>.
    /// </summary>
    static readonly (string[] Near, string Far)[] Wears =
    {
        (new[] { "townsman", "townsman_2", "townsman_3", "courier" }, "townsman"), (new[] { "townswoman", "townswoman_2", "townswoman_3" }, "townswoman"), (new[] { "child_boy" }, "townsman"), (new[] { "child_girl" }, "townswoman"),
        (new[] { "guard" }, "guard"), (new[] { "militia_sword" }, "guard"), (new[] { "militia_maul" }, "guard"), (new[] { "guard_livery" }, "guard"), (new[] { "builder" }, "builder"), (new[] { "smith" }, "builder"),
        (new[] { "baker" }, "townsman"), (new[] { "innkeeper" }, "townswoman"), (new[] { "healer" }, "townsman"), (new[] { "merchant" }, "townsman"), (new[] { "farmer" }, "townsman"), (new[] { "farmwife" }, "townswoman"),
        (new[] { "woodcutter" }, "builder"), (new[] { "miner" }, "builder"), (new[] { "troll" }, "troll"), (new[] { "troll_warrior" }, "troll_warrior"),
    };
    /// <summary>What anybody in their own clothes can take in hand, from the figures that were modelled with it.</summary>
    static readonly (string From, string Node, Tool Tool)[] InHand =
    {
        ("woodcutter", "tool_r", Tool.Axe), ("miner", "tool_r", Tool.Pick), ("builder", "tool_r", Tool.Hammer), ("carpenter", "tool_r", Tool.Saw), ("guard", "tool_r", Tool.Spear),
        ("militia_sword", "tool_r", Tool.Sword), ("militia_sword", "tool_l", Tool.Sword), ("militia_maul", "tool_r", Tool.Maul),
    };
    /// <summary>The number of a man's or a woman's everyday clothes, by the seed of their looks.</summary>
    public static int PlainlyWorn(int seed) => (int)Plainly(Pal.Hash((uint)System.Math.Max(seed, 0)));
    static Dress Plainly(uint h) => (h >> 9 & 1) != 0 ? Dress.Townswoman : Dress.Townsman;
    /// <summary>Somebody with a weapon is themselves with a weapon: the same face and clothes as before they took it up.</summary>
    static (Dress Dress, int Held) Armed(Dress dress, uint h) => dress switch { Dress.Militia => (Plainly(h), (int)Tool.Spear), Dress.MilitiaSword => (Plainly(h), (int)Tool.Sword), Dress.MilitiaMaul => (Plainly(h), (int)Tool.Maul), _ => (dress, HeldBy(dress, h)) };
    /// <summary>
    /// Somebody in armour is themselves in armour: the art has a quilted jack, a mail shirt and a coat of plates for everybody in everyday clothes, so whoever
    /// has a trade's clothes on is drawn in those with their tool in hand. A guard's mail is part of the guard.
    /// </summary>
    static (Dress Dress, int Held, int Armour) Clothed(Dress dress, int held, int armour, uint h) => armour <= 0 || dress == Dress.Guard || IsTroll(dress) ? (dress, held, 0)
        : dress is Dress.Townsman or Dress.Townswoman or Dress.Boy or Dress.Girl ? (dress, held, armour & 3)
        : (Plainly(h), dress switch { Dress.Woodcutter => (int)Tool.Axe, Dress.Miner => (int)Tool.Pick, Dress.Builder or Dress.Smith => (int)Tool.Hammer, _ => held }, armour & 3);
    static readonly Dictionary<(string Set, string Name), Figure> Made = new();
    static Figure Painted(string set, string name) => Made.TryGetValue((set, name), out var f) ? f : Made[(set, name)] = Figures.Load(set, name, ClothGain, false, name.StartsWith("towns", System.StringComparison.Ordinal) || name.StartsWith("courier", System.StringComparison.Ordinal) ? InHand : System.Array.Empty<(string, string, Tool)>());
    /// <summary>The very figure, colour and size that everybody else sees somebody in, for whoever is played to see themselves in it too.</summary>
    public static (Figure Figure, Color Tint, float Scale) Self(int worn, int seed, bool holds, int armour)
    {
        uint h = Pal.Hash((uint)System.Math.Max(seed, 0)); var dress = (Dress)worn; if (holds && dress is not (Dress.Boy or Dress.Girl or Dress.Townsman or Dress.Townswoman)) dress = Plainly(h); (dress, _, armour) = Clothed(dress, 0, armour, h);
        var near = Wears[(int)dress].Near; return (Painted(Figures.Folk, near[(h >> 13) % near.Length] + (armour > 0 ? $"_a{armour}" : "")), TintOf(dress, h, true), Drawn(dress, SizeOf(dress, h), true));
    }

    /// <summary>For each dress and each of its figures: in full, and thinned out.</summary>
    Kind[][] _near = System.Array.Empty<Kind[]>(), _mid = System.Array.Empty<Kind[]>(); Kind[] _far = System.Array.Empty<Kind>(); int _full;
    /// <summary>The painted people in full have some eight thousand triangles each, so only so many of those close by are drawn so.</summary>
    const float FullWithin = 30; const int FullAtMost = 110;
    readonly Dictionary<(string, string), Kind> _armoured = new(); readonly Dictionary<(Has, int), Kind> _borne = new();
    /// <summary>How far off the things in hands and on backs are drawn, in metres.</summary>
    const float ThingsWithin = 70;
    Kind Pick(Dress dress, uint h, bool near, float squared, int armour = 0)
    {
        if (!near) return _far[(int)dress];
        bool full = squared < FullWithin * FullWithin && _full < FullAtMost; if (full) _full++;
        if (armour > 0)
        {
            var names = Wears[(int)dress].Near; var key = (full ? Figures.Folk : Figures.FolkFar, $"{names[(h >> 13) % names.Length]}_a{armour}");
            if (!_armoured.TryGetValue(key, out var clad)) { var f = Painted(key.Item1, key.Item2); _kinds.Add(_armoured[key] = clad = new Kind(this, f.Mesh, f.Material, 16)); }
            return clad;
        }
        var kinds = (full ? _near : _mid)[(int)dress]; return kinds[(h >> 13) % kinds.Length];
    }
    Kind _oxen = null!, _horses = null!, _carters = null!; Yard _yard = null!; Moves _beastMoves = null!; readonly Dictionary<long, (Hauled Wagon, Drawing Beast)> _hauled = new();
    readonly List<Kind> _kinds = new();
    Moves _people = null!, _trolls = null!;
    MeshInstance3D _ring = null!;

    /// <summary>
    /// How far from the camera people are drawn as the round figures, in metres, and how many of them at most.
    /// Further off, or beyond that number, they are the plain figures, which have a quarter of the triangles.
    /// </summary>
    const float RoundWithin = 130;
    const int RoundAtMost = 1400;
    float _roundWithin = RoundWithin;
    /// <summary>How many people were drawn as round figures last frame.</summary>
    public int RoundCount { get; private set; }

    /// <summary>How long a movement takes to give way to the next, in seconds: someone stopping, or taking up their work.</summary>
    const float Ease = 0.25f;

    /// <summary>
    /// How far one turn of a stride carries a grown body, in metres, and the most turns a second the legs will make.
    /// The player's own stride uses the same lengths, so the player and the townsfolk walk alike.
    /// </summary>
    public const float WalkStride = 1.9f, RunStride = 2.9f;
    public const double PorterStride = 1.2; const double TrollStride = 1.7, WalkTurns = 2.2, RunTurns = 2.8;

    /// <summary>Someone drawn from outside the hour's frame: a troll that has left its ranks to go for the player, or one the player brought down.</summary>
    public readonly record struct Extra(int Id, Look Look, Job Job, Vector3 At, float Facing, Clip Clip, float Phase, Clip Other = Clip.Idle, float OtherPhase = 0, float Mixed = 0, Arm? Arms = null, int Worn = -1, float Size = 1, bool Hooded = false, int Armour = 0, int Limbs = 0, bool Lit = false, Has[]? Has = null, bool Bare = false, int Bench = -1, int Load = 0);       // Bench: the bench of a passenger wagon they ride on
    /// <summary>What armour makes of the colours of the plain figures far off: quilted linen, grey rings, bright plates. Index 0 is nobody's.</summary>
    public static readonly Color[] Clad = { new(1, 1, 1), new(0.42f, 0.35f, 0.22f), new(0.2f, 0.22f, 0.25f), new(0.46f, 0.48f, 0.53f) };
    /// <summary>The number of a dress by its name, for <see cref="Extra.Worn"/>, and those of somebody's whole cart.</summary>
    public static int WornOf(string dress) => (int)System.Enum.Parse<Dress>(dress);
    public const int Wagon = 100, HorseWagon = 101, Coach = 102;
    /// <summary>Whether somebody dressed so has a load on the back, and so walks as one who carries.</summary>
    public static bool Carries(int worn, int id) => worn < Wagon && HeldBy((Dress)worn, Pal.Hash((uint)System.Math.Max(id, 0))) != 0;

    /// <summary>A troll warrior near the spot being watched, as the hour's frame has it: where it stands in its band, and whether it has fallen there.</summary>
    public readonly record struct Warrior(int Id, Point At, float Facing, bool Falls);
    /// <summary>The troll warriors near the watched spot last frame.</summary>
    public readonly List<Warrior> Warriors = new();
    const float WatchWithin = 45;

    /// <summary>How far one turn of its stride carries this troll warrior, in metres.</summary>
    public static float StrideOf(int troll) => (float)TrollStride * SizeOf(Dress.TrollWarrior, Pal.Hash((uint)System.Math.Max(troll, 0)));

    /// <summary>Who was drawn last frame and where, for picking someone with the mouse.</summary>
    public readonly List<int> SeenIds = new();
    /// <summary>Whoever is awake under a roof near the player, and where: they can be spoken to and nothing else.</summary>
    public readonly List<(int Id, Vector3 At)> Indoors = new();
    public readonly List<Vector3> SeenAt = new();
    public Vector3? FollowAt;
    public bool FollowIndoors;

    static readonly Color[] Cloth =
    {
        new(0.46f, 0.37f, 0.28f), new(0.37f, 0.34f, 0.31f), new(0.32f, 0.38f, 0.28f), new(0.48f, 0.28f, 0.24f), new(0.28f, 0.32f, 0.42f),
        new(0.53f, 0.47f, 0.36f), new(0.4f, 0.29f, 0.36f), new(0.27f, 0.25f, 0.24f), new(0.46f, 0.41f, 0.26f), new(0.35f, 0.3f, 0.25f),
    };
    static readonly Color[] TrollSkins = { new(1, 1, 1), new(0.9f, 0.93f, 1f), new(1.08f, 1.03f, 0.96f), new(0.92f, 0.98f, 0.93f) };
    static readonly Color[] Plain = { new(1, 1, 1), new(0.9f, 0.88f, 0.85f), new(0.82f, 0.82f, 0.86f) };
    static readonly Color[] Livery = { new(0.52f, 0.17f, 0.15f), new(0.47f, 0.16f, 0.17f), new(0.55f, 0.21f, 0.15f) };

    public override void _Ready()
    {
        _people = Moves.Of("human"); _trolls = Moves.Of("troll");
        // One batch for each kind of body. Several dresses share a plain figure far off, and so share its batch.
        var plain = new Dictionary<string, Kind>();
        _near = new Kind[Wears.Length][]; _mid = new Kind[Wears.Length][]; _far = new Kind[Wears.Length];
        for (int i = 0; i < Wears.Length; i++)
        {
            bool troll = IsTroll((Dress)i);
            var (near, far) = Wears[i];
            Kind[] Of(string set, int room) => System.Array.ConvertAll(near, name => { var f = troll ? Figures.Load(Figures.Near, name, ClothGain) : Painted(set, name); var kind = new Kind(this, f.Mesh, f.Material, room); _kinds.Add(kind); return kind; });
            _near[i] = Of(Figures.Folk, 32); _mid[i] = troll ? _near[i] : Of(Figures.FolkFar, 256);
            if (!plain.TryGetValue(far, out var batch))
            {
                var figure = Figures.Load(Figures.Far, far, troll ? 1 : ClothGain);
                _kinds.Add(plain[far] = batch = new Kind(this, figure.Mesh, figure.Material, troll || far == "guard" ? 512 : 4096));
            }
            _far[i] = batch;
        }
        Kind Beast(string name) { var f = name == "coachman" ? Painted(Figures.Folk, name) : Figures.Load(Figures.Jointed, name, 1); if (name != "coachman") _beastMoves = f.Moves; var k = new Kind(this, f.Mesh, f.Material, 32); _kinds.Add(k); return k; }
        _oxen = Beast("ox"); _horses = Beast("horse"); _carters = Beast("coachman"); _yard = new Yard(this);

        _ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.78f, OuterRadius = 0.95f, Rings = 24, RingSegments = 6 },
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.78f, 0.4f) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
        };
        AddChild(_ring);
    }

    /// <summary>Clothes are painted grey in the art and take each person's colour, which this brightens.</summary>
    public const float ClothGain = 2.1f;

    // ---- bodies ----

    /// <summary>A covered wagon on the road: the ox or the horse where the wagon is said to be, the wagon behind it, and the carter on the bench.</summary>
    void Haul(long id, bool horse, Vector3 at, float facing, float grow, float delta, bool benches = false, bool carter = true, int load = 0)
    {
        if (!_hauled.TryGetValue(id, out var h)) { _hauled[id] = h = (new Hauled(), new Drawing()); h.Beast.Way.Set(at, facing, 0); } var wagon = Vehicle.Named(benches ? "coach_open" : "wagon"); if (benches) _benched.Add(id); var was = h.Beast.Way.At; bool leaps = was.DistanceTo(at) > 12;
        h.Beast.Way.Facing = leaps ? facing : Mathf.LerpAngle(h.Beast.Way.Facing, facing, 1 - Mathf.Exp(-7 * delta)); h.Beast.Way.At = at; facing = h.Beast.Way.Facing; float went = leaps ? 0 : (at - was).Dot(Trailing.Way(facing));
        h.Wagon.Seen = Engine.GetProcessFrames(); h.Wagon.Go(wagon, at, facing, wagon.Pull); var kind = horse ? _horses : _oxen; uint coat = Pal.Hash((uint)id);
        kind.Put(Stand(facing, grow), at, Colors.White * (0.82f + 0.18f * Pal.Unit(coat)), h.Beast.Step(delta, went, _beastMoves, horse ? 1.7f : 1.35f, true));
        h.Wagon.Draw(wagon, (mesh, xf) => _yard.Put(mesh, h.Wagon.OnGround * new Transform3D(xf.Basis.Scaled(Vector3.One * grow), at + (xf.Origin - at) * grow)));
        if (load > 0) Train.Loaded(load, h.Wagon.Body, (mesh, xf) => _yard.Put(mesh, h.Wagon.OnGround * new Transform3D(xf.Basis.Scaled(Vector3.One * grow), at + (xf.Origin - at) * grow)));
        if (!carter) return;       // somebody who is seen for themselves has the reins
        var seat = h.Wagon.Body * (wagon.Driver - new Vector3(0, 0.45f, 0)); _carters.Put(Stand(h.Wagon.Facing, grow), at + (seat - at) * grow, TintOf(Dress.Merchant, coat, true), Moving(Clip.Drive, (float)((Time.GetTicksMsec() / 3000.0 + Pal.Unit(coat)) % 1)));
    }
    /// <summary>Forgets the wagons that have gone out of sight.</summary>
    void Unhaul() { ulong now = Engine.GetProcessFrames(); foreach (var (id, h) in _hauled) if (h.Wagon.Seen + 2 < now) { _hauled.Remove(id); _benched.Remove(id); } _yard.Upload(); }
    readonly HashSet<long> _benched = new();
    /// <summary>Passenger wagons that stand unhitched, as the view has laid them out.</summary>
    public readonly List<Hauled> Stood = new();
    /// <summary>A bench of the nearest passenger wagon, driven or standing, where whoever sits there has their feet, down on the drawn hills, and the way the wagon points. Null when none is near.</summary>
    public (Vector3 At, float Facing)? BenchBy(Vector3 near, int bench, float within = 60)
    {
        // One that has just been hitched is for a moment there twice: then it is the one that goes.
        Hauled? on = null; float least = within; void Try(Hauled h, float less) { var to = h.Body.Origin - near; to.Y = 0; float far = to.Length() + less; if (far < least) { least = far; on = h; } }
        foreach (long id in _benched) if (_hauled.TryGetValue(id, out var h)) Try(h.Wagon, 0); foreach (var h in Stood) Try(h, 3);
        var seats = Vehicle.Named("coach_open").Benches; return on == null || seats.Length == 0 ? null : (on.OnGround * on.Body * ((bench >= seats.Length ? Vehicle.Named("coach_open").Driver : seats[Mathf.Max(bench, 0)]) - new Vector3(0, 0.45f, 0)), on.Facing);
    }

    static Basis Stand(float facing, float scale)
    {
        var b = new Basis(Vector3.Up, facing);
        return new Basis(b.X * scale, b.Y * scale, b.Z * scale);
    }

    static bool IsTroll(Dress dress) => dress is Dress.Troll or Dress.TrollWarrior;

    /// <summary>
    /// What a person wears, from what they do. Those called out to fight who have no tool of their trade to
    /// swing take a spear and a kettle hat; a woodcutter comes with the axe.
    /// </summary>
    static Dress DressOf(Look look, Job job, uint h, bool fights)
    {
        bool woman = (h >> 9 & 1) != 0;
        switch (look)
        {
            case Look.Guard: return Dress.Guard;
            case Look.Troll: return Dress.Troll;
            case Look.TrollWarrior: return Dress.TrollWarrior;
            case Look.Child: return woman ? Dress.Girl : Dress.Boy;
        }
        switch (job)
        {
            case Job.Woodcutter: return Dress.Woodcutter;
            case Job.Miner: return Dress.Miner;
            case Job.Smith: return Dress.Smith;
            case Job.Builder: return Dress.Builder;
            case Job.Healer: return Dress.Healer;
            case Job.Farmer when !woman: return Dress.Farmer;
        }
        // The town arms whoever turns out with what it has: a spear, a sword and shield, or a maul.
        if (fights) return ((h >> 11) % 3) switch { 0 => Dress.Militia, 1 => Dress.MilitiaSword, _ => Dress.MilitiaMaul };
        return job switch
        {
            Job.Farmer => Dress.Farmwife,
            Job.Baker => Dress.Baker,
            Job.Innkeeper => Dress.Innkeeper,
            Job.Carter => Dress.Merchant,       // at home between journeys, the carter is the town's merchant
            _ => woman ? Dress.Townswoman : Dress.Townsman,
        };
    }

    /// <summary>What somebody wears who has a certain thing in hand, or nothing: each figure is modelled with its own tool.</summary>
    static Dress DressWith(Arm arm, uint h) => arm switch
    {
        Arm.Spear => Dress.Militia, Arm.SwordAndShield => Dress.MilitiaSword, Arm.Maul => Dress.MilitiaMaul, Arm.Axe => Dress.Woodcutter, Arm.Pick => Dress.Miner, Arm.Hammer => Dress.Builder,
        _ => (h >> 9 & 1) != 0 ? Dress.Townswoman : Dress.Townsman,
    };

    /// <summary>What someone at their work is seen to do, if their trade has a movement for it: by the tool they are dressed with, else by the trade, as the art kit's list of trades has it.</summary>
    static Clip? WorkOf(Dress dress, Job job) => dress switch
    {
        Dress.Woodcutter => Clip.Chop,
        Dress.Miner => Clip.Mine,
        Dress.Smith or Dress.Builder => Clip.Hammer,
        Dress.Farmer or Dress.Farmwife => Clip.Fork,
        Dress.Baker => Clip.Knead,
        Dress.Innkeeper => Clip.Serve,
        _ => job switch
        {
            Job.Butcher => Clip.Chop, Job.Sawyer => Clip.Saw, Job.Joiner or Job.Shoemaker => Clip.Hammer, Job.Weaver or Job.Tailor or Job.Chandler => Clip.Knead,
            Job.Brewer or Job.Tanner or Job.Miller => Clip.Fork, Job.Grocer or Job.Merchant => Clip.Serve, _ => null,
        },
    };

    /// <summary>The movement for what somebody is at where they stay. The same for everybody who draws people, so that they are seen alike alone and with others.</summary>
    public static Clip ClipOf(Pose pose, int id) => pose switch
    {
        Pose.Sits => (id & 1) == 0 ? Clip.SitGround : Clip.TalkGround, Pose.Eats => Clip.EatGround, Pose.Warms => Clip.WarmHands, Pose.Sleeps => Clip.Sleep, Pose.Cooks => Clip.Stir, Pose.Tends => Clip.Fork,
        Pose.Talks => Clip.Talk, Pose.Plays => Clip.Play, Pose.Seated => Clip.Sit, Pose.Dines => Clip.Eat, Pose.Chats => Clip.TalkSeated, Pose.Drinks => Clip.Drink, _ => Clip.Idle,
    };
    /// <summary>How fast somebody crosses a room, in metres a second.</summary>
    const double IndoorPace = 1.3;
    /// <summary>With an hour this long people cover the ground at about the pace of whoever is played, and are drawn where the hour has them.</summary>
    const double SlowHour = 600;
    /// <summary>With an hour shorter than this the day is flying by to be watched whole, and people are where the hour has them.</summary>
    const double FlyingHour = 30;

    /// <summary>How big someone is beside a grown body. No two are quite the same height.</summary>
    static float SizeOf(Dress dress, uint h) => dress switch
    {
        Dress.Guard => 1.03f,
        Dress.Troll => 0.9f + (h >> 4 & 15) / 60f,
        Dress.TrollWarrior => 1f + (h >> 4 & 15) / 50f,
        Dress.Boy or Dress.Girl => ChildSize + (h >> 4 & 15) / 200f,
        _ => 0.94f + (h >> 4 & 15) / 120f,
    };
    /// <summary>How big a child is beside a grown body. The round children are modelled at that size; far off, a grown figure is drawn small.</summary>
    const float ChildSize = 0.6f;
    /// <summary>How much to scale the figure that is drawn so that the body comes out at its size.</summary>
    static float Drawn(Dress dress, float size, bool near) => near && dress is Dress.Boy or Dress.Girl ? size / ChildSize : size;

    /// <summary>
    /// The colour of someone's clothes or hide. The round guard wears the town's colour over clothes of their own; the
    /// plain one is the town's colour all over. A round troll wears its clan's colour at the waist; a plain one is
    /// tinted a little all over, so that no two hides are quite alike.
    /// </summary>
    static Color TintOf(Dress dress, uint h, bool near) =>
        IsTroll(dress) ? near ? Clan : TrollSkins[h % 4] : dress == Dress.Guard && !near ? Livery[h % 3] : Cloth[h % Cloth.Length];
    /// <summary>The colour of the one troll clan there is so far: dried blood.</summary>
    static readonly Color Clan = new(0.42f, 0.16f, 0.13f);

    /// <summary>What is carried: half the trolls who are not warriors are porters, with a load on the back.</summary>
    static int HeldBy(Dress dress, uint h) => dress == Dress.Troll && (h >> 6 & 1) != 0 ? 1 : 0;

    /// <summary>People are drawn larger from far off so they can still be seen. Trolls are big already, so they grow half as much.</summary>
    static float Grown(Dress dress, float grow) => IsTroll(dress) ? 1 + (grow - 1) * 0.5f : grow;

    /// <summary>The numbers the figure shader wants: a movement and how far through it, what is held, and a second movement mixed in.</summary>
    /// <param name="mixed">How much of the second movement shows, from 0 to 1.</param>
    /// <param name="limbs">Limbs lost for good, as LivingWorld.Net.Lost.Bits gives them: 1 a leg, 2 an arm.</param>
    public static Vector4 Moving(Clip clip, float phase, int held = 0, Clip other = Clip.Idle, float otherPhase = 0, float mixed = 0, int limbs = 0, bool lit = false) =>
        new((int)clip + 64 * held + 1024 * limbs, phase, (int)other + 64 * Mathf.RoundToInt(31 * Mathf.Clamp(mixed, 0, 1)), Mathf.Clamp(otherPhase, 0, 1) + (lit ? 2 : 0));       // 64 as in figure.gdshader: room for that many movements

    /// <summary>Draws one moment: <paramref name="part"/> of the way through the frame's hour.</summary>
    /// <param name="eye">Where the camera is: those near it are drawn as the round figures.</param>
    /// <param name="hourSeconds">How long an hour of the world takes to play, in seconds.</param>
    /// <param name="watch">A spot to keep an eye on: the troll warriors near it are listed in <see cref="Warriors"/>.</param>
    /// <param name="hidden">People who are in the frame but are not to be drawn from it.</param>
    /// <param name="extras">People to draw who are not in the frame, or not as it has them.</param>
    // On foot nobody outruns whoever is played. When the hours go by faster than legs can, people are drawn walking after
    // where the hour has them at the walker's own pace, and are late; out of the walker's sight they are simply there.
    readonly Dictionary<int, (Vector3 At, Vector3 Goal, long Tick)> _paced = new(); long _tick; double _drawnAt;
    /// <summary>The way feet are sent from one spot to another: by the lanes and round what stands, as a click sends whoever is played.</summary>
    public System.Func<Point, Point, List<Point>>? Way;
    readonly Dictionary<int, (List<Vector3> Turns, int Next, Vector3 To, double At)> _ways = new(); int _waysFound;
    const float ByTheLanes = 9;
    /// <summary>How many ways are worked out in one drawing. Whoever waits for theirs stands a moment.</summary>
    const int WaysADraw = 3;
    /// <returns>False for somebody who is out of sight under a roof and has got there.</returns>
    bool Pace(int id, bool seen, ref Vector3 at, ref double facing, float dt, double time, Vector3 feet, float sight, out bool late)
    {
        late = false; bool had = _paced.TryGetValue(id, out var was) && was.Tick == _tick - 1;
        // Gone in at a door they had not reached yet: they walk the rest of the way to it before they are gone.
        if (!seen) { if (!had || was.At.DistanceTo(was.Goal) < 0.3f || was.At.DistanceSquaredTo(feet) > sight * sight) return false; at = was.Goal; }
        var goal = at;
        if (had && was.At.DistanceTo(at) is > 0.05f and var far && (was.At.DistanceSquaredTo(feet) < sight * sight || at.DistanceSquaredTo(feet) < sight * sight))
        {
            var toward = at;
            if (far > ByTheLanes && Way != null)
            {
                bool has = _ways.TryGetValue(id, out var way);
                if ((!has || way.To.DistanceTo(at) > 3 && time - way.At > 1) && _waysFound < WaysADraw)
                {
                    _waysFound++; var turns = new List<Vector3>(); List<Point> found; try { found = Way(new Point(was.At.X, -was.At.Z), new Point(at.X, -at.Z)); } catch (System.Exception) { found = new(); }
                    for (int i = 1; i + 1 < found.Count; i++) turns.Add(Main.V(found[i], at.Y));
                    _ways[id] = way = (turns, 0, at, time); has = true;
                }
                if (has)
                {
                    while (way.Next < way.Turns.Count && was.At.DistanceTo(way.Turns[way.Next]) < 1.2f) way.Next++;
                    _ways[id] = way; if (way.Next < way.Turns.Count) toward = way.Turns[way.Next];
                }
                else toward = was.At;       // no way worked out yet: they stand a moment and do not cut through what is between
            }
            else _ways.Remove(id);
            float step = Player.WalkSpeed * dt; late = far > step;
            if (toward != was.At) facing = System.Math.Atan2(-(toward.Z - was.At.Z), toward.X - was.At.X);
            at = was.At.MoveToward(toward, step);
        }
        else _ways.Remove(id);
        _paced[id] = (at, goal, _tick); return true;
    }

    public void Draw(Frame frame, double part, double time, float grow, int follow, Vector3 eye, double hourSeconds,
        Vector3? watch = null, HashSet<int>? hidden = null, List<Extra>? extras = null)
    {
        float dt = Mathf.Clamp((float)(time - _drawnAt), 0, 0.25f); _drawnAt = time; _tick++; _waysFound = 0; bool hurried = hourSeconds < SlowHour && hourSeconds >= FlyingHour;
        // What is in sight: round whoever is on foot, or the ground under the eye of whoever looks on from above.
        var centre = watch ?? new Vector3(eye.X, 0, eye.Z); float sight = watch != null ? 150 : 150 + eye.Y * 2;
        if (_tick % 600 == 0) { var stale = new List<int>(); foreach (var p in _paced) if (p.Value.Tick < _tick - 1) stale.Add(p.Key); foreach (int gone in stale) _paced.Remove(gone); }
        foreach (var batch in _kinds) batch.Count = 0;
        SeenIds.Clear(); SeenAt.Clear(); Warriors.Clear(); Indoors.Clear();
        FollowAt = null; FollowIndoors = false;
        float tm = (float)time, within = _roundWithin * _roundWithin;
        int round = 0; _full = 0;
        var walkers = frame.Walkers;
        for (int i = 0; i < frame.Count; i++)
        {
            ref readonly Walker w = ref walkers[i];
            bool seen = w.At(part, out var where, out double facing, out bool moving);
            var at = Main.V(where, 0.02f);
            // Out of sight under a roof they are still somewhere, at whatever they are doing, and drawn there for whoever walks near enough to look in:
            // up to the storey they stand on, since the house they are in is opened above that.
            Nook nook = default; bool indoors = !seen && watch is { } feet && w.Inside(part, 1 / (IndoorPace * hourSeconds), out nook, out moving) && nook.Up < feet.Y + 2 && Main.V(nook.At, feet.Y).DistanceSquaredTo(feet) < 60 * 60;
            if (indoors) { at = Main.V(nook.At, 0.02f + nook.Up); facing = nook.Facing; }
            bool late = false;
            if (hurried && part < w.FallsAt && w.Look != Look.Carter && Pace(w.Id, seen, ref at, ref facing, dt, time, centre, sight, out late) && !seen) { seen = true; indoors = false; }
            if (w.Id == follow) { FollowAt = at; FollowIndoors = !seen; }
            if (!seen && !indoors) continue;
            if (watch is { } spot && w.Look == Look.TrollWarrior && at.DistanceSquaredTo(spot) < WatchWithin * WatchWithin)
                Warriors.Add(new(w.Id, where, (float)facing, part >= w.FallsAt));
            if (hidden != null && hidden.Contains(w.Id)) continue;
            if (!indoors) { SeenIds.Add(w.Id); SeenAt.Add(at); } else if (nook.Pose != Pose.Sleeps) Indoors.Add((w.Id, at));
            uint h = Pal.Hash((uint)w.Id);
            if (w.Look == Look.Carter)
            {
                Haul(w.Id, w.ByHorse, at, (float)facing, grow, dt);
                continue;
            }

            var (dress, held) = Armed(DressOf(w.Look, w.Job, h, w.Fights), h);
            bool troll = IsTroll(dress), near = at.DistanceSquaredTo(eye) < within && round < RoundAtMost * 2;
            if (near) round++;
            var kind = Pick(dress, h, near, at.DistanceSquaredTo(eye));
            var moves = troll ? _trolls : _people;
            float size = SizeOf(dress, h) * (IsTroll(dress) && w.Size > 0 ? w.Size : 1), scale = Drawn(dress, size, near) * Grown(dress, grow);
            var tint = TintOf(dress, h, near);

            // Everyone is at their own point in whatever they do. Kept within one turn, so it stays exact however long the game runs.
            double own = w.Id * 0.618034 % 1;
            float Loop(Clip clip, float rest = 0) => (float)((time / (moves.Length(clip) + rest) + own) % 1);
            // A movement done once, then a breath, then again.
            float Again(Clip clip, float rest) => Mathf.Min(1, Loop(clip, rest) * (moves.Length(clip) + rest) / moves.Length(clip));

            Vector4 move;
            if (part >= w.FallsAt) move = Moving(Clip.Fall, (float)System.Math.Min(1, (part - w.FallsAt) * hourSeconds / moves.Length(Clip.Fall)), held);
            else if (late) move = Moving(Clip.Walk, (float)((time * Player.WalkSpeed / (WalkStride * size) + own) % 1), held);       // after where the hour has them, at a walk
            else if (moving && indoors) move = Moving(Clip.Walk, (float)((time * IndoorPace / (WalkStride * size) + own) % 1), held);       // across the room, at a walk
            else if (moving)
            {
                // The feet keep step with the ground: so many metres to a turn of the stride, for legs of this length.
                // Those in a hurry run, as do those called to a fight. When the hours fly by and people cover the
                // ground faster than legs can go, the legs go as fast as they can and the rest is the hurry of time.
                // People stop on the way when they please, so how far they have got and how fast they go is theirs to say.
                double metres = w.Gone(part, out _), speed = w.Speed / hourSeconds;
                var (gait, stride, most) = held != 0 ? (Clip.Carry, PorterStride, 0.9) : troll ? (Clip.Walk, TrollStride, 1.0) : (Clip.Walk, WalkStride, WalkTurns);
                if (!troll && (w.Fights || speed > stride * size * most)) (gait, stride, most) = (Clip.Run, RunStride, RunTurns);
                stride *= size;
                float phase = (float)(((speed > stride * most ? time * most : metres / stride) + own) % 1);
                // Setting off and coming to a stop, the stride fades in and out. Someone on the move from one hour into the next keeps their stride.
                double since = w.Start > 0 ? part - w.Start : 1, left = w.Stop < 1 ? w.Stop - part : 1;
                float eased = (float)(System.Math.Min(since, left) * hourSeconds / Ease);
                move = Moving(gait, phase, held, Clip.Idle, Loop(Clip.Idle), 1 - eased);
            }
            else
            {
                Clip does = Clip.Idle;
                float phase;
                var pose = indoors ? nook.Pose : w.PoseAt(part);
                if (!indoors && w.Fights && part >= w.Stop) { does = Clip.Attack; phase = Again(does, troll ? 0.9f : 0.55f); }
                else if ((indoors ? nook.Works : w.Works) && WorkOf(dress, w.Job) is { } work) { does = work; phase = moves.Loops(work) ? Loop(work) : Again(work, 0.5f); }
                else if (!troll && (indoors || part >= w.Stop || w.Path == null) && pose != Pose.None)
                {
                    // People sit on the ground by a fire, on a doorstep or at a meal, and on the bench at their own table; whoever cooks stirs the pot.
                    does = ClipOf(pose, w.Id);
                    phase = Loop(does); held = 0;
                }
                else phase = Loop(Clip.Idle);
                // Someone who has just arrived settles into it.
                float settled = w.Path != null && does != Clip.Idle ? (float)((part - w.Stop) * hourSeconds / Ease) : 1;
                move = Moving(does, phase, held, Clip.Idle, Loop(Clip.Idle), 1 - settled);
            }
            kind.Put(Stand((float)facing, scale), at, tint, move, w.Hooded && part < w.FallsAt);
        }
        // The fallen lie as they fell, in what they wore: nothing about them changes when the hour turns.
        foreach (var body in frame.Bodies)
        {
            if (hidden != null && hidden.Contains(body.Id)) continue;
            uint h = Pal.Hash((uint)System.Math.Max(body.Id, 0));
            var (dress, held) = Armed(DressOf(body.Look, body.Job, h, true), h);
            var at = Main.V(body.At, 0.02f);
            bool near = at.DistanceSquaredTo(eye) < within && round < RoundAtMost * 2;
            if (near) round++;
            float scale = Drawn(dress, SizeOf(dress, h), near) * Grown(dress, grow);
            Pick(dress, h, near, at.DistanceSquaredTo(eye)).Put(Stand(body.Facing, scale), at, TintOf(dress, h, near), Moving(Clip.Fall, 1, held));
        }
        if (extras != null)
        {
            // The wagons first, so that whoever rides sits where theirs is drawn now and not where it was.
            foreach (var x in extras) if (x.Worn >= Wagon) Haul(-1L - x.Id, x.Worn != Wagon, x.At, x.Facing, grow, dt, x.Worn == Coach, !x.Bare, x.Load);
            foreach (var one in extras)
            {
                if (one.Worn >= Wagon) continue; var x = one.Bench >= 0 && BenchBy(one.At, one.Bench) is { } on ? one with { At = on.At - Vector3.Up * Rise.At(on.At), Facing = on.Facing } : one;
                uint h = Pal.Hash((uint)System.Math.Max(x.Id, 0));
                var (dress, held) = Armed(x.Worn >= 0 ? (Dress)x.Worn : x.Arms is { } arm ? DressWith(arm, h) : DressOf(x.Look, x.Job, h, true), h); (dress, held, int armour) = Clothed(dress, held, x.Armour, h);
                bool near = x.At.DistanceSquaredTo(eye) < within;
                if (near) round++;
                float scale = Drawn(dress, SizeOf(dress, h), near) * Grown(dress, grow) * x.Size;
                if (x.Bare) held = Figures.OwnTool; var body = Pick(dress, h, near, x.At.DistanceSquaredTo(eye), armour); var stands = Stand(x.Facing, scale); var moves = Moving(x.Clip, x.Phase, held, x.Other, x.OtherPhase, x.Mixed, x.Limbs, x.Lit);
                body.Put(stands, x.At, armour > 0 && !near ? Clad[armour] : TintOf(dress, h, near), moves, x.Hooded); if (x.Has == null || !near || x.At.DistanceSquaredTo(eye) > ThingsWithin * ThingsWithin) continue;
                foreach (var has in x.Has)
                {
                    var key = (has, Things.BuildOf(body.Paint!)); if (!_borne.TryGetValue(key, out var kind)) { var (mesh, paint) = Things.On(has, body.Paint!); _kinds.Add(_borne[key] = kind = new Kind(this, mesh, paint, 16)); }
                    kind.Put(stands, x.At, TintOf(dress, h, near), moves, x.Hooded);
                }
            }
        }
        Unhaul(); foreach (var batch in _kinds) batch.Upload();

        // A crowd too big to draw round is drawn round only nearer by, and the reach comes back as it thins. The gap
        // between the two is wide, so that a crowd standing right at the edge is not drawn now one way and now the other.
        RoundCount = round;
        if (round > RoundAtMost) _roundWithin *= 0.94f;
        else if (round < RoundAtMost * 0.6f) _roundWithin = Mathf.Min(RoundWithin, _roundWithin * 1.03f);

        _ring.Visible = FollowAt != null;
        if (FollowAt is { } ringAt)
        {
            float pulse = 1 + 0.06f * Mathf.Sin(tm * 3);
            _ring.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * (FollowIndoors ? 6f : 1.1f * grow) * pulse), new Vector3(ringAt.X, 0.15f, ringAt.Z));
        }
    }
}
