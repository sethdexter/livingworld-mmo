using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;
namespace LivingWorld.View;

/// <summary>
/// The movements the art files give a body, in the order the figure shader numbers them. Hit is being struck and
/// reeling from it, Limp is walking wounded, and Knockdown is being laid on the back and getting up again.
/// </summary>
public enum Clip { Idle, Walk, Run, Carry, Chop, Mine, Hammer, Saw, Attack, Fall, Hit, Thrust, Guard, Limp, Fork, Knead, Serve, Knockdown, Throw, Climb, Sit, Sleep, SitGround, EatGround, TalkGround, WarmHands, Talk, Stir, Play, Eat, Drink, TalkSeated, Creep, Bound, Stocks, Draw, Drive, Push, Sneak, Ride, RideTrot, BoundWalk }

/// <summary>What the player can take in hand. Everyone else holds what their trade gave them. The sword comes with its shield.</summary>
public enum Tool { None, Axe, Pick, Hammer, Saw, Spear, Sword, Maul }

/// <summary>One kind of person or troll, ready to be drawn many times.</summary>
public sealed record Figure(ArrayMesh Mesh, ShaderMaterial Material, int Triangles, Moves Moves);

/// <summary>
/// Every movement of one family of bodies, people or trolls, as the art thread drew them in animations.json:
/// eight poses to a movement, each a turn of the body, the head, the arms and the legs about their joints, and
/// of the forearms and shins about elbows and knees. A body without elbows simply has nothing that follows those. They
/// are laid out here in a small texture the figure shader reads: a column for each joint, a block of rows for
/// each movement and a row for each moment in it, so that the graphics card can move a whole crowd.
/// </summary>
public sealed class Moves
{
    /// <summary>Moments stored for each movement: the eight poses, and three more worked out between each pair. The figure shader has the same number.</summary>
    public const int Rows = 33;
    static readonly int Clips = Enum.GetValues<Clip>().Length;
    /// <summary>The whole figure's turn and its shift, then the parts in the shader's order.</summary>
    static readonly int Columns = 2 + Figures.Parts.Length;
    /// <summary>What each movement is called in the art's file. People are "hit" and trolls "stagger", which is the same thing.</summary>
    static readonly string[][] Called =
    {
        new[] { "idle" }, new[] { "walk" }, new[] { "run", "trot" }, new[] { "carry" }, new[] { "chop" }, new[] { "mine" }, new[] { "hammer" }, new[] { "saw", "work" },
        new[] { "attack" }, new[] { "fall" }, new[] { "hit", "stagger" }, new[] { "thrust" }, new[] { "guard" }, new[] { "walk_wounded" }, new[] { "fork", "graze" },
        new[] { "knead", "rest" }, new[] { "serve" }, new[] { "knockdown" }, new[] { "throw" }, new[] { "climb_ladder" }, new[] { "sit", "rest" }, new[] { "sleep", "rest" },
        new[] { "sit_ground", "rest" }, new[] { "eat_ground", "rest" }, new[] { "talk_ground", "rest" }, new[] { "warm_hands", "rest" }, new[] { "talk" }, new[] { "stir" }, new[] { "play" },
        new[] { "eat" }, new[] { "drink" }, new[] { "talk_seated" }, new[] { "creep" }, new[] { "bound" }, new[] { "locked" }, new[] { "draw_bow" }, new[] { "drive", "rest" }, new[] { "push_cart" }, new[] { "sneak" }, new[] { "ride" }, new[] { "ride_trot" }, new[] { "bound_walk" },
    };
    /// <summary>What to play for a movement the family has not been given: a troll has no run, so it walks.</summary>
    static readonly Clip[] Else =
    {
        Clip.Idle, Clip.Idle, Clip.Walk, Clip.Walk, Clip.Attack, Clip.Attack, Clip.Attack, Clip.Attack, Clip.Idle, Clip.Idle,
        Clip.Idle, Clip.Attack, Clip.Idle, Clip.Walk, Clip.Saw, Clip.Hammer, Clip.Idle, Clip.Fall, Clip.Attack, Clip.Walk, Clip.Idle, Clip.Idle,
        Clip.Sit, Clip.Sit, Clip.Sit, Clip.Sit, Clip.Idle, Clip.Knead, Clip.Idle, Clip.Sit, Clip.Sit, Clip.Sit, Clip.Walk, Clip.Idle, Clip.Idle, Clip.Thrust, Clip.Sit, Clip.Walk, Clip.Walk, Clip.Sit, Clip.Ride, Clip.Walk,
    };
    /// <summary>
    /// How far through a movement the blow lands, from the art thread's notes: the axe and the pick at the sixth
    /// of nine poses, a weapon at four tenths, a spear's thrust at the fifth pose. The hammer strikes twice a turn,
    /// and its first is at the fourth pose. The hay leaves the fork, and the hand is held out to serve, at the
    /// fourth pose; a troll knocked down is on its back by then; a thrown rock leaves the hand at the sixth.
    /// </summary>
    static readonly float[] Lands = { 1, 1, 1, 1, 5 / 8f, 5 / 8f, 3 / 8f, 1, 0.4f, 1, 1, 4 / 8f, 1, 1, 3 / 8f, 1, 3 / 8f, 3 / 8f, 5 / 8f, 1 };

    public ImageTexture Texture { get; }
    readonly float[] _length = new float[Clips];
    readonly bool[] _loops = new bool[Clips];

    /// <summary>How long the movement takes at its natural speed, in seconds.</summary>
    public float Length(Clip clip) => _length[(int)clip];
    /// <summary>True if the movement goes round and round, false if it is done once and its last pose held.</summary>
    public bool Loops(Clip clip) => _loops[(int)clip];
    /// <summary>How far through the movement the blow lands, from 0 to 1.</summary>
    public static float HitAt(Clip clip) => Lands[(int)clip];

    static readonly Dictionary<string, Moves> Families = new();

    /// <summary>The movements of "human" or "troll".</summary>
    public static Moves Of(string family)
    {
        if (Families.TryGetValue(family, out var known)) return known;
        // The newest file has the elbows and knees in it, and the same turns for everything above them as the one before.
        string file = $"res://{Figures.Jointed}/animations.json";
        if (!FileAccess.FileExists(file)) file = $"res://{Figures.Straight}/animations.json";
        if (!FileAccess.FileExists(file)) throw new InvalidOperationException($"The movements file {file} is missing.");
        using var all = JsonDocument.Parse(FileAccess.GetFileAsString(file));
        if (!all.RootElement.TryGetProperty("families", out var families) || !families.TryGetProperty(family, out var mine) || !mine.TryGetProperty("clips", out var clips))
            throw new InvalidOperationException($"{file} has no movements for the family \"{family}\".");
        return Families[family] = new Moves(family, clips);
    }

    Moves(string family, JsonElement clips)
    {
        // The art faces +Z and everyone in the view faces +X, so every turn is turned with it.
        var face = new Quaternion(Vector3.Up, Mathf.Pi / 2);
        var back = face.Inverse();
        var image = Image.CreateEmpty(Columns, Clips * Rows, false, Image.Format.Rgbaf);
        for (int c = 0; c < Clips; c++)
        {
            JsonElement clip = default;
            var from = (Clip)c;
            bool none = false;
            for (int tries = 0; !none && !Find(from, out clip); from = Else[(int)from]) none = ++tries > Clips;
            bool Find(Clip wanted, out JsonElement found)
            {
                foreach (string name in Called[(int)wanted]) if (clips.TryGetProperty(name, out found)) return true;
                found = default;
                return false;
            }
            if (none)
            {
                // Nothing to play in its place either: the body keeps the pose it was modelled in, and the log says why.
                GD.PushWarning($"The movements of the family \"{family}\" have no {(Clip)c} and nothing to play in its place.");
                _length[c] = 1; _loops[c] = true;
                for (int r = 0; r < Rows; r++)
                    for (int column = 0; column < Columns; column++) image.SetPixel(column, c * Rows + r, new Color(0, 0, 0, column == 1 ? 0 : 1));
                continue;
            }
            _length[c] = (float)clip.GetProperty("length").GetDouble();
            _loops[c] = clip.GetProperty("loop").GetBoolean();
            var poses = clip.GetProperty("poses");
            int count = poses.GetArrayLength();
            if (count < 2) throw new InvalidOperationException($"The movement {from} of the family \"{family}\" has fewer than two poses.");

            // Each pose as it is written: degrees about each joint, and metres for the whole figure's shift. A part not named has not turned.
            var keys = new Vector3[count, Columns];
            for (int k = 0; k < count; k++)
                foreach (var entry in poses[k].EnumerateObject())
                {
                    if (entry.Name == "root")
                    {
                        if (entry.Value.TryGetProperty("rot", out var rot)) keys[k, 0] = Three(rot);
                        if (entry.Value.TryGetProperty("pos", out var pos)) keys[k, 1] = Three(pos);
                        continue;
                    }
                    int part = Figures.PartOf(entry.Name);
                    if (part >= 0) keys[k, 2 + part] = Three(entry.Value);     // a part these bodies do not have is left alone
                }

            // A movement that goes round has its first pose again after its last. One that is done once ends on its last.
            int spans = _loops[c] ? count : count - 1;
            Vector3 Key(int k, int column) => keys[_loops[c] ? (k % count + count) % count : Math.Clamp(k, 0, count - 1), column];
            var before = new Quaternion[Columns];
            for (int r = 0; r < Rows; r++)
            {
                float at = r / (float)(Rows - 1) * spans;
                int k = Math.Min((int)at, spans - 1);
                float t = at - k;
                for (int column = 0; column < Columns; column++)
                {
                    // A smooth curve through the poses, so that an arm slows as it turns back and does not jerk. It runs through the
                    // angles as they are written, which go on smoothly from pose to pose and never jump from one end of the circle to the other.
                    var smooth = Curve(Key(k - 1, column), Key(k, column), Key(k + 1, column), Key(k + 2, column), t);
                    if (column == 1)
                    {
                        var shift = face * smooth;
                        image.SetPixel(column, c * Rows + r, new Color(shift.X, shift.Y, shift.Z, 0));
                        continue;
                    }
                    var radians = new Vector3(Mathf.DegToRad(smooth.X), Mathf.DegToRad(smooth.Y), Mathf.DegToRad(smooth.Z));
                    var turn = (face * new Quaternion(Basis.FromEuler(radians, EulerOrder.Yxz)) * back).Normalized();
                    // The same turn can be written two ways round. Keeping to the one nearer the moment before lets the graphics card blend between rows.
                    if (r > 0 && turn.Dot(before[column]) < 0) turn = -turn;
                    before[column] = turn;
                    image.SetPixel(column, c * Rows + r, new Color(turn.X, turn.Y, turn.Z, turn.W));
                }
            }
        }
        image.Convert(Image.Format.Rgbah);
        Texture = ImageTexture.CreateFromImage(image);
    }

    static Vector3 Three(JsonElement list) => new((float)list[0].GetDouble(), (float)list[1].GetDouble(), (float)list[2].GetDouble());

    /// <summary>A point on the smooth curve from b to c that also heeds the poses either side of them.</summary>
    static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3);
    }
}

/// <summary>
/// The people and trolls from the art files. Each has a body, a head, two arms and two legs and no skeleton; the
/// newest set also has forearms and shins, which hang from the arms and legs. A figure is baked into one mesh
/// facing +X in which every corner remembers which part it belongs to, and the figure shader turns the parts
/// about their joints. There are three sets: res://figures_v3, round, dressed by trade and with elbows and
/// knees, for those near the camera; res://figures_v2, the same with straight limbs, kept to switch back to; and
/// the first, plainer set in res://figures for the crowd far off.
/// </summary>
public static class Figures
{
    /// <summary>The order the figure shader numbers the parts in. A forearm or a shin is four places after the limb it hangs from.</summary>
    public static readonly string[] Parts = { "body", "head", "arm_l", "arm_r", "leg_l", "leg_r", "forearm_l", "forearm_r", "shin_l", "shin_r" };

    /// <summary>The round figures with elbows and knees, the same with straight limbs, and the plain ones drawn far off.</summary>
    /// <summary>A beast on four legs moves by the same means as a person: its forelegs where the arms are, its hind legs where the legs are. Its tail keeps still with its body.</summary>
    static readonly Dictionary<string, string> FourLegs = new()
    {
        ["leg_fl"] = "arm_l", ["leg_fr"] = "arm_r", ["leg_bl"] = "leg_l", ["leg_br"] = "leg_r",
        ["shin_fl"] = "forearm_l", ["shin_fr"] = "forearm_r", ["shin_bl"] = "shin_l", ["shin_br"] = "shin_r",
    };
    static readonly string[] Beasts = { "ox", "horse", "sheep", "cow", "pig", "boar", "goat", "dog", "wolf", "bear" };
    /// <summary>What a grazing beast and one lying down play: they stand where a person's forking and kneading are.</summary>
    public const Clip Graze = Clip.Fork, Rest = Clip.Knead, Work = Clip.Saw;
    /// <summary>Which of <see cref="Parts"/> a part of the art is, or -1.</summary>
    public static int PartOf(string name) => Array.IndexOf(Parts, FourLegs.TryGetValue(name, out var same) ? same : name);

    public const string Jointed = "figures_v3", Straight = "figures_v2", Far = "figures";
    /// <summary>The people of the land in the manner of the townsperson painting: in full for those close by, and thinned out for those a street away.</summary>
    public const string Folk = "folk", FolkFar = "folk_far";
    /// <summary>Goblins, werewolves, vampires and bears, made as the people are (assets/v1/folk/dark.py). Nothing in the rules puts one in the world yet.</summary>
    public const string Dark = "folk_dark", DarkFar = "folk_dark_far";
    static readonly string[] Skirted = { "townswoman", "townswoman_2", "townswoman_3", "innkeeper", "farmwife", "child_girl", "healer" };
    static bool Painted(string set) => set.StartsWith("folk", StringComparison.Ordinal);

    /// <summary>The set drawn near the camera. Starting the game with "-- --straight-limbs" switches back to the figures without elbows and knees.</summary>
    public static string Near { get; set; } = Array.IndexOf(OS.GetCmdlineUserArgs(), "--straight-limbs") >= 0 ? Straight : Jointed;

    /// <summary>What the corners of a hood are marked with, where a tool has its number. The figure shader has the same.</summary>
    const int HoodUp = 15;
    /// <summary>The same for the torch in the left hand, there only while it is lit.</summary>
    const int TorchUp = 14;
    /// <summary>The same for the tool somebody was modelled with, which is there until something else is in hand: then this is what they hold.</summary>
    public const int OwnTool = 13;
    static Shader? _shader;
    static readonly Dictionary<string, Texture2D> Atlases = new();

    /// <param name="set">The folder the figure is in: <see cref="Near"/> or <see cref="Far"/>.</param>
    /// <param name="clothGain">Clothes are painted grey and take each person's colour; this brightens them.</param>
    /// <param name="dyeAll">True for a body that takes its colour all over, as a troll's hide does.</param>
    /// <param name="borrowed">Things from other figures' hands, each the part called Node in the figure From, and each shown only while it is the one held.</param>
    public static Figure Load(string set, string name, float clothGain, bool dyeAll = false, params (string From, string Node, Tool Tool)[] borrowed)
    {
        _shader ??= GD.Load<Shader>("res://figure.gdshader");
        if (!Atlases.TryGetValue(set, out var atlas))
            Atlases[set] = atlas = GD.Load<Texture2D>($"res://{set}/figures_atlas.{(Painted(set) ? "webp" : "png")}") ?? throw new InvalidOperationException($"The texture of the figures in {set} is missing.");
        var moves = Moves.Of(name.StartsWith("troll", StringComparison.Ordinal) ? "troll" : Array.IndexOf(Beasts, name) >= 0 ? "quadruped" : "human");
        var face = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), Vector3.Zero);      // the art faces +Z, everyone in the view faces +X
        var pivots = new Vector3[Parts.Length];
        List<Vector3> corners = new(), normals = new();
        List<Vector2> uv = new(), tags = new();
        var index = new List<int>();
        Vector3 hoodAt = Vector3.Zero, hoodWide = Vector3.Zero;

        var own = Take(name, null, 0, null);
        bool person = moves == Moves.Of("human") && name != "raven";
        if (set is Dark or DarkFar) { } else if (Painted(set)) SculptedHood(); else if (person) Hood();      // the dark things wear no hoods
        if (person) Torch();
        foreach (var (from, node, tool) in borrowed) Take(from, node, (int)tool, own);

        var built = new Godot.Collections.Array();
        built.Resize((int)Mesh.ArrayType.Max);
        built[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
        built[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        built[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        built[(int)Mesh.ArrayType.TexUV2] = tags.ToArray();
        built[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, built);
        // Arms swing, tools reach and the whole figure can fall flat, all further than the mesh as it was modelled: the
        // bounds allow for that, so that nobody is taken to be out of sight while a hand or a head still shows.
        var box = mesh.GetAabb();
        mesh.CustomAabb = box.Grow(Mathf.Max(box.Size.Y, Mathf.Max(box.Size.X, box.Size.Z)));
        var material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter("atlas", atlas);
        material.SetShaderParameter("clips", moves.Texture);
        material.SetShaderParameter("pivot", pivots);
        if (name.StartsWith("child", StringComparison.Ordinal)) material.SetShaderParameter("short_legs", pivots[4].Y / 0.85f);      // 4 is a leg: the hip
        material.SetShaderParameter("cloth_gain", clothGain);
        material.SetShaderParameter("hood_at", hoodAt); material.SetShaderParameter("hood_wide", person ? hoodWide : Vector3.Zero);
        // Painted people have their dyed cloth marked spot by spot, in a picture beside the atlas: red their own colour, green the town's.
        if (Painted(set)) { material.SetShaderParameter("masked", 1f); if (Array.IndexOf(Skirted, name) >= 0) material.SetShaderParameter("skirted", pivots[1].Y > 1 ? 1f : 0.6f); material.SetShaderParameter("mask", GD.Load<Texture2D>($"res://{set}/figures_mask.png")); }
        material.SetShaderParameter("dye_all", dyeAll ? 1f : 0f);
        return new Figure(mesh, material, index.Count / 3, moves);

        // Puts a torch in the left hand: a stick, a head wound with pitched cloth in an iron band, and a flame. The shader lifts the arm when it
        // is lit. It is laid here so that it stands upright once the arm is up. The plain figures far off have no elbow, and lift the whole arm.
        void Torch()
        {
            bool bends = pivots[6].Y > 0; int part = bends ? 6 : 2; float grown = pivots[1].Y > 1 ? 1 : 0.65f, raised = bends ? 1.95f : 0.6f;
            var hand = pivots[part] + Vector3.Down * (Painted(set) ? 0.32f : bends ? 0.27f : 0.6f) * grown; var up = new Vector3(Mathf.Sin(raised), Mathf.Cos(raised), 0); var side = up.Cross(Vector3.Back).Normalized();
            // How far up the stick, how wide, and what it is made of: 3 wood, 4 pitched cloth, 5 iron, 6 the flame, 7 its heart.
            Turned(new[] { (-0.34f, 0.024f), (-0.1f, 0.03f), (0.36f, 0.038f) }, 3); Turned(new[] { (0.32f, 0.04f), (0.35f, 0.075f), (0.47f, 0.085f), (0.53f, 0.05f), (0.54f, 0f) }, 4); Turned(new[] { (0.385f, 0.083f), (0.42f, 0.09f), (0.44f, 0.083f) }, 5);
            Turned(new[] { (0.42f, 0.06f), (0.50f, 0.105f), (0.62f, 0.095f), (0.80f, 0.05f), (1.02f, 0f) }, 6); Turned(new[] { (0.47f, 0.0f), (0.52f, 0.108f), (0.58f, 0.1f), (0.68f, 0.05f), (0.76f, 0f) }, 7);
            void Turned((float Along, float Wide)[] rings, int of)
            {
                const int Round = 7; int first = corners.Count;
                foreach (var (along, wide) in rings)
                    for (int i = 0; i < Round; i++)
                    {
                        var (sin, cos) = Mathf.SinCos(Mathf.Tau * i / Round); var outward = side * cos + Vector3.Back * sin;
                        corners.Add(hand + (up * along + outward * wide) * grown); normals.Add(outward); uv.Add(new Vector2(0, Mathf.Max(0, along - 0.5f))); tags.Add(new Vector2(part + 16 * TorchUp, of));
                    }
                for (int r = 0; r + 1 < rings.Length; r++)
                    for (int i = 0; i < Round; i++) { int a = first + r * Round + i, b = first + r * Round + (i + 1) % Round, c = a + Round, d = b + Round; index.AddRange(new[] { a, c, b, b, c, d }); }
            }
        }

        // The hood of the painted people is a model of its own, set on the head and there only while it is up.
        void SculptedHood()
        {
            float grown = pivots[1].Y > 1 ? 1 : 0.81f; hoodAt = pivots[1] + new Vector3(0.061f, 0.384f, 0) * grown; hoodWide = new Vector3(0.42f, 0.27f, 0.245f) * grown;
            int from = corners.Count; Take("hood", "hood", HoodUp, own); for (int i = from; i < corners.Count; i++) corners[i] = pivots[1] + (corners[i] - pivots[1]) * grown;
        }

        // Sews a hood to the clothes, which is there whenever the shader is told that it is up: a cowl that turns with the head, and a
        // cape about the shoulders. What stands out of the cowl, as a hat does, is pressed in by the shader.
        void Hood()
        {
            float grown = pivots[1].Y > 1 ? 1 : 0.8f;       // a child's head is less by a fifth
            Vector2 cloth = Vector2.Zero; for (int i = 0; i < tags.Count; i++) if (tags[i] == new Vector2(0, 1)) { cloth = uv[i]; break; }
            var neck = pivots[1]; hoodAt = neck + new Vector3(0.02f, 0.29f, 0) * grown; hoodWide = new Vector3(0.38f, 0.30f, 0.265f) * grown;
            // Rings from the edge before the face to the tip behind: how far forward, how high its middle is, how tall and how wide.
            Rings(1, hoodAt, new[] { (0.29f, 0.02f, 0.30f, 0.22f), (0.32f, 0.02f, 0.35f, 0.26f), (0.16f, 0.02f, 0.37f, 0.305f), (-0.04f, 0.01f, 0.37f, 0.31f), (-0.21f, -0.03f, 0.32f, 0.27f), (-0.35f, -0.09f, 0.20f, 0.16f), (-0.46f, -0.19f, 0.03f, 0.03f) }, false);
            // The cape, from the neck down: how high, how far forward its middle is, how deep and how wide.
            Rings(0, new Vector3(neck.X * 0.5f, neck.Y, 0), new[] { (0.15f, 0.07f, 0.24f, 0.22f), (0.10f, 0.05f, 0.33f, 0.42f), (0.0f, 0.03f, 0.42f, 0.54f), (-0.16f, 0.01f, 0.46f, 0.58f) }, true);

            void Rings(int part, Vector3 middle, (float Along, float Off, float Tall, float Wide)[] rings, bool down)
            {
                const int Round = 14; int first = corners.Count;
                for (int r = 0; r < rings.Length; r++)
                    for (int i = 0; i < Round; i++)
                    {
                        var (along, off, tall, wide) = rings[r]; var (sin, cos) = Mathf.SinCos(Mathf.Tau * i / Round);
                        var before = rings[Math.Max(r - 1, 0)]; var after = rings[Math.Min(r + 1, rings.Length - 1)];
                        float slope = (before.Wide - after.Wide) / Mathf.Max(0.02f, Mathf.Abs(before.Along - after.Along)) * (down ? 1 : -1);      // how far the cloth faces along the row of rings
                        corners.Add(middle + (down ? new Vector3(off + cos * tall, along, sin * wide) : new Vector3(along, off + cos * tall, sin * wide)) * grown);
                        normals.Add((down ? new Vector3(cos, -slope, sin) : new Vector3(-slope, cos, sin)).Normalized());
                        uv.Add(cloth); tags.Add(new Vector2(part + 16 * HoodUp, 1));
                    }
                for (int r = 0; r + 1 < rings.Length; r++)
                    for (int i = 0; i < Round; i++)
                    {
                        int a = first + r * Round + i, b = first + r * Round + (i + 1) % Round, c = a + Round, d = b + Round;
                        index.AddRange(down ? new[] { a, c, b, b, c, d } : new[] { a, b, c, b, d, c });
                    }
            }
        }

        // Adds a figure file's parts to the mesh: all of them, or only the one called <paramref name="only"/>, hung on
        // this figure's own arm as it hung on the arm it came from. Returns where each of the file's own parts is, in
        // the art's own space.
        Transform3D?[] Take(string figure, string? only, int shownWhen, Transform3D?[]? mine)
        {
            string file = $"res://{set}/figure_{figure}.gltf";
            var scene = GD.Load<PackedScene>(file) ?? throw new InvalidOperationException($"The figure file {file} is missing.");
            var root = scene.Instantiate();
            try
            {
                var found = new List<(MeshInstance3D Node, Transform3D Xf)>();
                Kit.Shape.Meshes(root, Transform3D.Identity, found);
                if (found.Count == 0) throw new InvalidOperationException($"The figure file {file} has no mesh in it.");
                var theirs = new Transform3D?[Parts.Length];
                foreach (var (node, xf) in found)
                {
                    int limb = PartOf(node.Name.ToString());
                    if (limb >= 0) theirs[limb] = xf;
                }
                bool any = false;
                foreach (var (node, xf) in found)
                {
                    string called = node.Name.ToString();
                    if (only != null && called != only) continue;
                    any = true;
                    // A tool or a club belongs to the hand that holds it, and a load to the back that bears it.
                    int part = -1;
                    for (Node? n = node; n != null && part < 0; n = n.GetParent()) part = PartOf(n.Name.ToString());
                    if (part < 0) throw new InvalidOperationException($"{file} has a part called {called}, which hangs from no part of a body that is known here.");
                    var place = xf;
                    if (only != null)
                    {
                        if (mine![part] is not { } here || theirs[part] is not { } there)
                        {
                            GD.PushWarning($"The {only} of {file} cannot be given to {name}: one of the two has no {Parts[part]} for it.");
                            continue;
                        }
                        place = here * there.AffineInverse() * xf;
                    }
                    if (only == null && PartOf(called) == part) pivots[part] = face * place.Origin;
                    // A load on the back is put down when there is nothing to carry.
                    int when = only == null && called == "load" ? 1 : only == null && called is "tool_r" or "tool_l" && only == null ? OwnTool : shownWhen;
                    var to = face * place;
                    var square = to.Basis.Inverse().Transposed();       // keeps normals square to their faces if a part is stretched
                    bool mirrored = to.Basis.Determinant() < 0;
                    for (int s = 0; s < node.Mesh.GetSurfaceCount(); s++)
                    {
                        var arrays = node.Mesh.SurfaceGetArrays(s);
                        var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                        var n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                        var t = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                        var c = arrays[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.Nil ? Array.Empty<Color>() : arrays[(int)Mesh.ArrayType.Color].AsColorArray();
                        if (n.Length != v.Length || t.Length != v.Length) throw new InvalidOperationException($"{file} lacks normals or texture coordinates.");
                        int first = corners.Count;
                        for (int i = 0; i < v.Length; i++)
                        {
                            corners.Add(to * v[i]);
                            normals.Add((square * n[i]).Normalized());
                            uv.Add(t[i]);
                            // The art marks cloth that takes the wearer's own colour in red (in white in the first set), and the town's livery in green.
                            bool marked = i < c.Length, livery = marked && c[i].G > 0.5f && c[i].B < 0.5f, cloth = marked && c[i].R > 0.5f && !livery;
                            tags.Add(new Vector2(part + 16 * when, (cloth ? 1 : 0) + (livery ? 2 : 0)));
                        }
                        var order = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil ? Array.Empty<int>() : arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                        if (order.Length == 0)
                        {
                            // No list of corners: the corners are already in the order they are drawn in, three to a triangle.
                            order = new int[v.Length];
                            for (int i = 0; i < order.Length; i++) order[i] = i;
                        }
                        for (int i = 0; i + 2 < order.Length; i += 3)
                        {
                            index.Add(first + order[i]);
                            index.Add(first + order[mirrored ? i + 2 : i + 1]);
                            index.Add(first + order[mirrored ? i + 1 : i + 2]);
                        }
                    }
                }
                if (!any) GD.PushWarning($"{file} has no part called {only}, so it is left out.");
                return theirs;
            }
            finally { root.Free(); }
        }
    }
}
