using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// The hills. Rules, walls and feet are worked out on flat ground, and everything is drawn lifted by the height of the land under it:
/// by the shaders (rise.gdshaderinc), and here with the same sums for whatever they do not draw. Where houses and bridges stand the ground is levelled.
/// </summary>
public static class Rise
{
    /// <summary>Ground levelled for something: its middle, which way it lies, how far it reaches each way, and how high its two ends are.</summary>
    public readonly record struct Pad(Vector2 At, float Turn, float Long, float Wide, float From, float To);

    /// <summary>More than the highest hill: how far from where it is reckoned to be something may be drawn.</summary>
    public const float Most = 750;
    const int Coarse = 10, Side = LivingWorld.Sim.Land.Side * LivingWorld.Sim.Land.Cell / Coarse, Fine = 2, Near = 512;
    const int WaterSide = LivingWorld.Sim.Land.Side; const float Span = Side * Coarse, Blend = 12;
    static float[] _land = Array.Empty<float>(); static float[] _level = Array.Empty<float>(); static bool[] _runs = Array.Empty<bool>();
    /// <summary>The rivers are frozen: whatever crosses one is drawn on the top of the water, not on its bed.</summary>
    public static bool Iced;
    static readonly float[] _near = new float[Near * Near];
    static ImageTexture? _landTex, _nearTex, _waterTex; static Vector2 _box; static Pad[] _pads = Array.Empty<Pad>(); static bool _stale;
    /// <summary>Goes up whenever the ground is levelled afresh somewhere, so that whatever was set down by these heights is set down again.</summary>
    public static int Version { get; private set; }

    /// <summary>Takes the hills of a land, or none: then all is flat.</summary>
    public static void Begin(LivingWorld.Sim.Land? land)
    {
        _pads = Array.Empty<Pad>(); Array.Clear(_near); _box = new(1e7f, 1e7f); _stale = true; _taken = Array.Empty<float>(); Version++;
        if (land == null) { _land = Array.Empty<float>(); RenderingServer.GlobalShaderParameterSet("rise_box", Vector4.Zero); return; }
        const int cells = LivingWorld.Sim.Land.Side; var low = new float[cells * cells];
        // Water that cannot be waded lies below its banks.
        for (int c = 0; c < low.Length; c++) low[c] = land.Height[c] - (land.Kind[c] == Terrain.River ? 3f : land.Kind[c] == Terrain.Brook ? 0.9f : 0);
        // Every spot is a blend of the sixteen cells about it, so no cell shows as a flat of its own.
        _land = new float[Side * Side]; const float step = (float)Coarse / LivingWorld.Sim.Land.Cell;
        static (float, float, float, float) Weights(float f) => ((1 - f) * (1 - f) * (1 - f) / 6, (3 * f * f * f - 6 * f * f + 4) / 6, (-3 * f * f * f + 3 * f * f + 3 * f + 1) / 6, f * f * f / 6);
        Parallel.For(0, Side, y =>
        {
            float v = (y + 0.5f) * step - 0.5f; int iy = (int)MathF.Floor(v); var (a, b, c, d) = Weights(v - iy);
            for (int x = 0; x < Side; x++)
            {
                float u = (x + 0.5f) * step - 0.5f; int ix = (int)MathF.Floor(u); var (e, f, g, h) = Weights(u - ix);
                float Row(int r) { r = Math.Clamp(r, 0, cells - 1) * cells; return e * low[r + Math.Clamp(ix - 1, 0, cells - 1)] + f * low[r + Math.Clamp(ix, 0, cells - 1)] + g * low[r + Math.Clamp(ix + 1, 0, cells - 1)] + h * low[r + Math.Clamp(ix + 2, 0, cells - 1)]; }
                _land[y * Side + x] = a * Row(iy - 1) + b * Row(iy) + c * Row(iy + 1) + d * Row(iy + 2);
            }
        });
        Crags(); Water(land, cells);
        Send(ref _landTex, _land, Side, "rise_land"); Send(ref _nearTex, _near, Near, "rise_near"); RenderingServer.GlobalShaderParameterSet("rise_box", new Vector4(1e7f, 1e7f, Near * Fine, Span));
    }
    /// <summary>How high the top of the water stands: about the same from bank to bank, and falling along the river as its valley does.</summary>
    static void Water(LivingWorld.Sim.Land land, int cells)
    {
        var level = new float[cells * cells]; bool Runs(int c) => land.Kind[c] is Terrain.River or Terrain.Brook; float Bed(int c) => Wild((c % cells + 0.5f) * Span / cells - Span / 2, (c / cells + 0.5f) * Span / cells - Span / 2);
        Parallel.For(2, cells - 2, y =>
        {
            for (int x = 2; x < cells - 2; x++)
            {
                int c = y * cells + x; float sum = 0, all = 0; if (land.Kind[c] == Terrain.Sea) continue;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { int o = c + dy * cells + dx; if (!Runs(o)) continue; float w = MathF.Exp(-(dx * dx + dy * dy) * 0.45f); all += w; sum += w * (Bed(o) + 0.5f); }
                if (all > 0) level[c] = Math.Max(sum / all, 0);
            }
        });
        // The bed is cut to fit under it, and the bank built up where the ground falls away to one side.
        var cut = (float[])_land.Clone();
        Parallel.For(0, Side, y =>
        {
            for (int x = 0; x < Side; x++)
            {
                float u = (x + 0.5f) * cells / Side - 0.5f, v = (y + 0.5f) * cells / Side - 0.5f; int ix = (int)MathF.Floor(u), iy = (int)MathF.Floor(v); u -= ix; v -= iy; float wet = 0, deep = 0; if (ix < 2 || iy < 2 || ix > cells - 4 || iy > cells - 4) continue;
                static float Part(float d) { d = Math.Abs(d); return d < 1 ? (4 - 6 * d * d + 3 * d * d * d) / 6 : d < 2 ? (2 - d) * (2 - d) * (2 - d) / 6 : 0; }
                for (int dy = -1; dy <= 2; dy++) for (int dx = -1; dx <= 2; dx++) { int o = (iy + dy) * cells + ix + dx; if (!Runs(o)) continue; float w = Part(dx - u) * Part(dy - v); wet += w; deep += w * (land.Kind[o] == Terrain.River ? 1.8f : 0.45f); }
                if (wet < 0.1f) continue; float top = Mixed(level, cells, ix + u, iy + v), part = Math.Clamp((wet - 0.1f) / 0.22f, 0, 1), far = (wet - 0.38f) / 0.16f; if (top <= 0.3f) continue;
                int c = y * Side + x; cut[c] = Mathf.Lerp(_land[c], top - (far > 0 ? Math.Min(far, 1) * deep / wet : Math.Max(far, -1) * 0.8f), part * part * (3 - 2 * part));
            }
        });
        _land = cut;
        _level = level; Send(ref _waterTex, level, cells, "water_lies");
        _runs = new bool[cells * cells]; for (int c = cells + 1; c < cells * cells - cells - 1; c++) if (Runs(c)) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) _runs[c + dy * cells + dx] = true;
    }
    /// <summary>Breaks steep sides up into buttresses and ledges, which the map's own cells are too wide to hold.</summary>
    static void Crags()
    {
        var smooth = (float[])_land.Clone();
        static float Bump(float x, float y, uint of)
        {
            int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y); float u = x - ix, v = y - iy; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            float One(int a, int b) => Pal.Unit(Pal.Hash((uint)(a * 73856093 ^ b * 19349663) + of)); return Mathf.Lerp(Mathf.Lerp(One(ix, iy), One(ix + 1, iy), u), Mathf.Lerp(One(ix, iy + 1), One(ix + 1, iy + 1), u), v);
        }
        Parallel.For(1, Side - 1, y =>
        {
            for (int x = 1; x < Side - 1; x++)
            {
                int c = y * Side + x; float steep = Steep(smooth, c).Length(); if (steep < 0.4f || smooth[c] < 6) continue;
                float broken = 1 - Math.Abs(2 * Bump(x / 4.3f, y / 4.3f, 5) - 1), split = Bump(x / 1.9f, y / 1.9f, 9); _land[c] += Math.Min(1, (steep - 0.4f) * 2.5f) * (9 * (broken - 0.5f) + 4 * (split - 0.5f));
            }
        });
    }
    /// <summary>How steep the ground is at a spot: 1 is a rise of a metre in a metre.</summary>
    public static float Steepness(float x, float z) => new Vector2(At(x + 5, z) - At(x - 5, z), At(x, z + 5) - At(x, z - 5)).Length() / 10;
    static Vector2 Steep(float[] of, int c) => new Vector2(of[c + 1] - of[c - 1], of[c + Side] - of[c - Side]) / (2 * Coarse);

    /// <summary>Which way the ground leans every ten metres, and whether it stands out or lies in a hollow, for the shader of the ground.</summary>
    public static ImageTexture Lie()
    {
        // How high the ground is on the whole within some ninety metres, along the rows and then across them.
        const int about = 9; var row = new float[_land.Length]; var mean = new float[_land.Length];
        Parallel.For(0, Side, y => { float sum = 0; for (int x = -about; x < Side; x++) { if (x + about < Side) sum += _land[y * Side + x + about]; if (x - about - 1 >= 0) sum -= _land[y * Side + x - about - 1]; if (x >= 0) row[y * Side + x] = sum / (Math.Min(Side - 1, x + about) - Math.Max(0, x - about) + 1); } });
        Parallel.For(0, Side, x => { float sum = 0; for (int y = -about; y < Side; y++) { if (y + about < Side) sum += row[(y + about) * Side + x]; if (y - about - 1 >= 0) sum -= row[(y - about - 1) * Side + x]; if (y >= 0) mean[y * Side + x] = sum / (Math.Min(Side - 1, y + about) - Math.Max(0, y - about) + 1); } });
        var bytes = new byte[_land.Length * 4]; static byte Of(float v) => (byte)Math.Clamp(v * 255 + 0.5f, 0, 255);
        Parallel.For(0, Side, y =>
        {
            for (int x = 0; x < Side; x++)
            {
                int c = y * Side + x; var lean = x == 0 || y == 0 || x == Side - 1 || y == Side - 1 || _land[c] < 0 ? Vector2.Zero : Steep(_land, c); float out_ = _land[c] < 0 ? 0 : (_land[c] - mean[c]) / 34;
                bytes[c * 4] = Of(0.5f + lean.X / 4); bytes[c * 4 + 1] = Of(0.5f + lean.Y / 4); bytes[c * 4 + 2] = Of(0.5f + 0.5f * out_ / (0.35f + Math.Abs(out_))); bytes[c * 4 + 3] = 255;
            }
        });
        var image = Image.CreateFromData(Side, Side, false, Image.Format.Rgba8, bytes); image.GenerateMipmaps(); return ImageTexture.CreateFromImage(image);
    }
    static void Send(ref ImageTexture? to, float[] from, int side, string name)
    {
        var bytes = new byte[from.Length * 4]; Buffer.BlockCopy(from, 0, bytes, 0, bytes.Length); var image = Image.CreateFromData(side, side, false, Image.Format.Rf, bytes);
        if (to == null) to = ImageTexture.CreateFromImage(image); else to.Update(image); RenderingServer.GlobalShaderParameterSet(name, to.GetRid());
    }

    static float[] _taken = Array.Empty<float>();
    /// <summary>Whether a house or a bridge has the ground at a spot near the view, or stands within a step or two of it.</summary>
    public static bool Taken(float x, float z) { int ix = (int)MathF.Floor((x - _box.X) / Fine), iy = (int)MathF.Floor((-z - _box.Y) / Fine); return ix >= 0 && iy >= 0 && ix < Near && iy < Near && _taken.Length > 0 && _taken[iy * Near + ix] < 1; }

    static float Mixed(float[] from, int side, float u, float v)
    {
        float x = MathF.Floor(u), y = MathF.Floor(v); u -= x; v -= y; int ix = (int)x, iy = (int)y;
        float One(int a, int b) => from[Math.Clamp(b, 0, side - 1) * side + Math.Clamp(a, 0, side - 1)];
        return Mathf.Lerp(Mathf.Lerp(One(ix, iy), One(ix + 1, iy), u), Mathf.Lerp(One(ix, iy + 1), One(ix + 1, iy + 1), u), v);
    }
    static float Wild(float x, float north) => Mixed(_land, Side, (x + Span / 2) / Coarse - 0.5f, (north + Span / 2) / Coarse - 0.5f);

    /// <summary>How high the ground stands at a spot, in the world's own x and z.</summary>
    public static float At(float x, float z)
    {
        if (_land.Length == 0) return 0; float up = Wild(x, -z), qx = x - _box.X, qy = -z - _box.Y;
        if (qx > 2 && qy > 2 && qx < Near * Fine - 2 && qy < Near * Fine - 2) up += Mixed(_near, Near, qx / Fine - 0.5f, qy / Fine - 0.5f);
        if (Iced && _runs.Length > 0)
        {
            float u = (x / Span + 0.5f) * WaterSide, v = (-z / Span + 0.5f) * WaterSide;
            if (_runs[Math.Clamp((int)v, 0, WaterSide - 1) * WaterSide + Math.Clamp((int)u, 0, WaterSide - 1)]) up = Math.Max(up, Mixed(_level, WaterSide, u - 0.5f, v - 0.5f));
        }
        return Math.Max(up, 0);
    }
    public static float At(Vector3 p) => At(p.X, p.Z);
    /// <summary>A spot on the flat, where it is drawn.</summary>
    public static Vector3 Up(Vector3 p) => p + new Vector3(0, At(p.X, p.Z), 0);

    /// <summary>Where a line from the eye comes down on the drawn land, so high above the ground: the spot as the rules have it, on the flat.</summary>
    public static Vector3? Hit(Vector3 from, Vector3 way, float height)
    {
        if (way.Y > -0.001f) return null;
        float Over(float t) { var p = from + way * t; return p.Y - height - At(p.X, p.Z); }
        float near = 0, far = 0, step = Math.Max(1, Over(0) * 0.05f);
        if (Over(0) > 0) { for (int i = 0; ; i++) { far = near + step; if (Over(far) <= 0) break; near = far; if (i > 4000) return null; } for (int i = 0; i < 18; i++) { float mid = (near + far) / 2; if (Over(mid) > 0) near = mid; else far = mid; } }
        var hit = from + way * far; return new Vector3(hit.X, height, hit.Z);
    }

    /// <summary>What the ground is to be levelled for. A bridge runs level from one bank to the other; a house stands at the usual height of the ground about it.</summary>
    public static void Level(IEnumerable<(Vector2 At, float Turn, float Long, float Wide)> houses, IEnumerable<Crossing> bridges)
    {
        if (_land.Length == 0) return; var all = new List<Pad>();
        foreach (var h in houses)
        {
            float sum = 2 * Wild(h.At.X, -h.At.Y); for (int k = 0; k < 8; k++) sum += Wild(h.At.X + 22 * MathF.Cos(k * MathF.PI / 4), -h.At.Y + 22 * MathF.Sin(k * MathF.PI / 4)); sum = Math.Max(0.4f, sum / 10);
            all.Add(new Pad(h.At, h.Turn, h.Long, h.Wide, sum, sum));
        }
        foreach (var b in bridges)
        {
            float dx = (float)(b.B.X - b.A.X), dy = (float)(b.B.Y - b.A.Y);
            all.Add(new Pad(new((float)(b.A.X + b.B.X) / 2, -(float)(b.A.Y + b.B.Y) / 2), MathF.Atan2(dy, dx), MathF.Sqrt(dx * dx + dy * dy) / 2 + 1, 2.4f, Banks(b).From, Banks(b).To));
        }
        if (_pads.AsSpan().SequenceEqual(all.ToArray())) return; _pads = all.ToArray(); _stale = true;
    }

    /// <summary>How high the two ends of a bridge lie: on the banks, but clear of the water it crosses. It runs straight from the one to the other.</summary>
    public static (float From, float To) Banks(Crossing b)
    {
        if (_land.Length == 0) return (0, 0); float ax = (float)b.A.X, ay = (float)b.A.Y, bx = (float)b.B.X, by = (float)b.B.Y, clear = 0.4f; const int steps = 24;
        for (int k = 0; k <= steps; k++) clear = Math.Max(clear, 0.65f + Mixed(_level, WaterSide, (Mathf.Lerp(ax, bx, k / (float)steps) / Span + 0.5f) * WaterSide - 0.5f, (Mathf.Lerp(ay, by, k / (float)steps) / Span + 0.5f) * WaterSide - 0.5f));
        return (Math.Max(clear, Wild(ax, ay)), Math.Max(clear, Wild(bx, by)));
    }

    /// <summary>Call every frame with where the view is: the levelled ground is kept for about half a kilometre round it.</summary>
    public static void Look(Vector3 goal)
    {
        if (_land.Length == 0) return; float half = Near * Fine / 2f; var middle = new Vector2(_box.X + half, _box.Y + half);
        if (!_stale && Math.Abs(goal.X - middle.X) < 200 && Math.Abs(-goal.Z - middle.Y) < 200) return; _stale = false;
        _box = new Vector2(MathF.Round((goal.X - half) / 32) * 32, MathF.Round((-goal.Z - half) / 32) * 32);
        var weight = new float[_near.Length]; var sum = new float[_near.Length]; var least = new float[_near.Length]; Array.Fill(least, Blend);
        foreach (var p in _pads)
        {
            float reach = p.Long + p.Wide + Blend, mx = p.At.X - _box.X, my = -p.At.Y - _box.Y; if (mx < -reach || my < -reach || mx > Near * Fine + reach || my > Near * Fine + reach) continue;
            float cos = MathF.Cos(p.Turn), sin = MathF.Sin(p.Turn);
            for (int y = Math.Max(0, (int)((my - reach) / Fine)); y < Math.Min(Near, (my + reach) / Fine); y++) for (int x = Math.Max(0, (int)((mx - reach) / Fine)); x < Math.Min(Near, (mx + reach) / Fine); x++)
            {
                float dx = (x + 0.5f) * Fine - mx, dy = (y + 0.5f) * Fine - my, along = dx * cos + dy * sin, across = -dx * sin + dy * cos;
                float ox = Math.Max(0, Math.Abs(along) - p.Long), oy = Math.Max(0, Math.Abs(across) - p.Wide), off = MathF.Sqrt(ox * ox + oy * oy); if (off >= Blend) continue;
                // Whose ground it is decides there; between two of them the nearer has the more say. Where two overlap, the one whose middle is nearer.
                float w = off <= 0 ? 1e4f / (1 + dx * dx + dy * dy) : 1 / (off * off * off + 0.05f); int c = y * Near + x;
                weight[c] += w; sum[c] += w * Mathf.Lerp(p.From, p.To, Math.Clamp((along + p.Long) / (2 * p.Long), 0, 1)); least[c] = Math.Min(least[c], off);
            }
        }
        _taken = least;
        Parallel.For(0, Near, y =>
        {
            for (int x = 0; x < Near; x++)
            {
                int c = y * Near + x; if (weight[c] <= 0) { _near[c] = 0; continue; }
                float t = 1 - least[c] / Blend; t = t * t * (3 - 2 * t); _near[c] = t * (sum[c] / weight[c] - Wild(_box.X + (x + 0.5f) * Fine, _box.Y + (y + 0.5f) * Fine));
            }
        });
        Send(ref _nearTex, _near, Near, "rise_near"); RenderingServer.GlobalShaderParameterSet("rise_box", new Vector4(_box.X, _box.Y, Near * Fine, Span)); Version++;
    }
}
