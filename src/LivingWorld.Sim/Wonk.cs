using System.Numerics;
namespace LivingWorld.Sim;

/// <summary>
/// The crookedness of a building. Pieces are straight and sit on a grid; a building bends all of them together
/// by a smooth rule of position, so walls still meet. The view's kit shader does the same sums on the graphics
/// card, and this copy is for anything that has to know where a bent wall or floor really is.
/// </summary>
public readonly struct Wonk
{
    /// <summary>How many different crooked shapes there are. A building's seed is below this.</summary>
    public const int Seeds = 1024;

    readonly float _leanX, _leanZ, _twist, _sag, _flare, _phase0, _phase1, _phase2, _halfX, _roofY, _slim;

    /// <param name="seed">Which crooked shape, from 0 up to <see cref="Seeds"/>.</param>
    /// <param name="halfX">Half the building's width in metres, along its ridge.</param>
    /// <param name="roofY">The height of the eaves in metres.</param>
    public Wonk(int seed, float halfX, float roofY)
    {
        uint s = (uint)seed;
        _leanX = (Chance(s, 0) < 0.5f ? -1 : 1) * Mix(0.03f, 0.065f, Chance(s, 1));
        _leanZ = (Chance(s, 2) < 0.5f ? -1 : 1) * Mix(0.02f, 0.05f, Chance(s, 3));
        _twist = Mix(-0.02f, 0.02f, Chance(s, 4));
        _sag = Mix(0.35f, 0.6f, Chance(s, 5));
        _flare = Mix(0.13f, 0.2f, Chance(s, 6));
        _phase0 = 6.28f * Chance(s, 7); _phase1 = 6.28f * Chance(s, 8); _phase2 = 6.28f * Chance(s, 9);
        _halfX = halfX; _roofY = roofY;
        _slim = 2 / MathF.Max(halfX, 2);        // big buildings overhang no more than small ones
    }

    /// <summary>Where a point of the straight building ends up. The origin is the middle of the footprint, on the ground.</summary>
    public Vector3 Bend(Vector3 p)
    {
        float h = MathF.Min(p.Y, 6);        // above two storeys nothing gets any more crooked: a tower is tall enough already
        float swell = _flare * Smooth(p.Y - 2.5f) * _slim + 0.012f * h;
        float x = p.X * (1 + swell), z = p.Z * (1 + swell);
        float a = _twist * p.Y * _slim, c = MathF.Cos(a), s = MathF.Sin(a);
        float qx = x * c + z * s, qz = -x * s + z * c;
        float k = p.Y * (1 + 0.08f * h);        // the lean grows faster higher up
        qx += _leanX * k + 0.09f * MathF.Sin(0.9f * p.Y + _phase0) * MathF.Min(p.Y, 1);
        qz += _leanZ * k + 0.09f * MathF.Sin(1.1f * p.Y + _phase1) * MathF.Min(p.Y, 1);
        float y = p.Y + 0.035f * h * MathF.Sin(0.8f * p.X + 0.6f * p.Z + _phase2);         // floors are not level
        y -= _sag * Smooth((p.Y - _roofY) / 1.2f) * MathF.Cos(MathF.PI * p.X / (2 * _halfX + 1.6f));   // the ridge sags in the middle
        return new Vector3(qx, y, qz);
    }

    /// <summary>A number from 0 up to 1 that depends only on the seed and on which number is asked for.</summary>
    public static float Chance(uint seed, uint n) => (MixBits(unchecked(seed * 16u + n)) >> 8) / 16777216f;

    static uint MixBits(uint x) { unchecked { x ^= x >> 16; x *= 2146121005u; x ^= x >> 15; x *= 2221713035u; x ^= x >> 16; } return x; }
    static float Mix(float a, float b, float t) => a * (1 - t) + b * t;     // written as the shader's mix() works it out
    static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
}
