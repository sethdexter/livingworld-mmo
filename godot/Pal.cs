using Godot;
namespace LivingWorld.View;

/// <summary>The palette: charcoal, peat, moss and slate, with small warm lights. Values are sRGB.</summary>
static class Pal
{
    public static readonly Color
        Plaster = new(0.62f, 0.58f, 0.5f), PlasterDark = new(0.46f, 0.43f, 0.38f), Timber = new(0.17f, 0.13f, 0.1f),
        Slate = new(0.23f, 0.25f, 0.3f), Brick = new(0.42f, 0.22f, 0.17f), Stone = new(0.4f, 0.4f, 0.42f), StoneDark = new(0.28f, 0.28f, 0.31f),
        Wood = new(0.33f, 0.24f, 0.16f), Canvas = new(0.6f, 0.55f, 0.42f), Hide = new(0.36f, 0.28f, 0.2f), Thatch = new(0.36f, 0.31f, 0.2f),
        Leaf = new(0.11f, 0.17f, 0.11f), LeafDark = new(0.07f, 0.12f, 0.09f), Pine = new(0.06f, 0.11f, 0.11f), Bark = new(0.15f, 0.12f, 0.1f),
        Pale = new(0.85f, 0.8f, 0.7f), Iron = new(0.12f, 0.12f, 0.13f), Void = new(0.03f, 0.03f, 0.035f),
        Warm = new(1f, 0.62f, 0.25f), Teal = new(0.25f, 0.95f, 0.8f), White = new(1, 1, 1);

    public static Color Mul(this Color c, float k) => new(c.R * k, c.G * k, c.B * k);
    public static uint Hash(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16; return x; }
    public static float Unit(uint x) => (x & 0xffff) / 65535f;
    public static float Smooth(float a, float b, float x) { float t = Mathf.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
}
