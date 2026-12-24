using System.Collections.Concurrent;
namespace LivingWorld.Sim;

/// <summary>
/// Places that grew without a plan. Each new one looks at a handful of spots near what is there already and takes the
/// one with most room, so there is neither a grid nor a ring nor a spiral in it, only crowding here and gaps there.
/// </summary>
static class Grown
{
    static readonly ConcurrentDictionary<(Point, double), Lay> Known = new();

    public static Point At(int n, Point centre, double spacing) => Known.GetOrAdd((centre, spacing), k => new Lay(k.Item1, k.Item2)).At(Math.Max(0, n));

    sealed class Lay
    {
        readonly Point _centre; readonly double _spacing;
        Point[] _at = Array.Empty<Point>();
        readonly List<Point> _grown = new();
        readonly Dictionary<(int, int), List<Point>> _cells = new();
        Rng _rng;
        readonly double[] _lean = new double[6];

        public Lay(Point centre, double spacing)
        {
            _centre = centre; _spacing = spacing;
            _rng = new Rng((ulong)BitConverter.DoubleToInt64Bits(centre.X * 31 + centre.Y * 7 + spacing));
            for (int i = 0; i < 6; i++) _lean[i] = _rng.Unit();
        }

        public Point At(int n)
        {
            var at = Volatile.Read(ref _at);
            if (n < at.Length) return at[n];
            lock (_grown)
            {
                while (_grown.Count <= n || _grown.Count % 64 != 0) Grow();
                Volatile.Write(ref _at, _grown.ToArray());
                return _grown[n];
            }
        }

        /// <summary>How far it reaches on one side against another: three slow swells, so its edge is a coast and not a circle.</summary>
        double Reach(double a) => 1 + 0.2 * Math.Sin(a + _lean[0] * 6.283) + 0.14 * Math.Sin(2 * a + _lean[1] * 6.283) + 0.1 * Math.Sin(3 * a + _lean[2] * 6.283) + 0.05 * Math.Sin(7 * a + _lean[3] * 6.283);

        void Grow()
        {
            double edge = _spacing * Math.Sqrt(_grown.Count * 1.05 + 1.5);
            Point best = _centre; double room = -1;
            for (int i = 0; i < 7 || room < 0 && i < 60; i++)
            {
                double a = 2 * Math.PI * _rng.Unit(), r = edge * Reach(a) * Math.Sqrt(_rng.Unit());
                var p = new Point(_centre.X + r * Math.Cos(a), _centre.Y + r * Math.Sin(a));
                if (!Free(p)) continue;
                // Uneven ground: some of it is worth more than the rest, whatever room it has.
                double has = Room(p) * (0.75 + 0.5 * _rng.Unit());
                if (has > room) { room = has; best = p; }
            }
            _grown.Add(best);
            var cell = Cell(best);
            if (!_cells.TryGetValue(cell, out var there)) _cells[cell] = there = new();
            there.Add(best);
        }

        (int, int) Cell(Point p) => ((int)Math.Floor(p.X / _spacing / 1.5), (int)Math.Floor(p.Y / _spacing / 1.5));

        double Room(Point p)
        {
            double near = _spacing * 1.5; var (cx, cy) = Cell(p);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    if (_cells.TryGetValue((x, y), out var there)) foreach (var q in there) near = Math.Min(near, Map.Distance(p, q));
            return near;
        }

        static bool Free(Point p) => TownPlan.LandmarkAt(p, 1.5) == null && Map.Distance(p, Map.Market) > 5.5;
    }
}
