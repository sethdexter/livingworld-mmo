namespace LivingWorld.Sim;

/// <summary>What the land gives without being sown.</summary>
public enum Wild : byte { Fish, Game, Greens, Grass, Clay }

/// <summary>
/// How much fish, game, wild food, grass and clay there is in each part of the land. What is taken is gone. What lives comes
/// back out of what was left, quickly where some is left and hardly at all where it was stripped, and wanders in from beside.
/// </summary>
public sealed class WildStock
{
    /// <summary>A stretch is this many cells across, and there are so many each way.</summary>
    public const int Cells = 20, Side = Land.Side / Cells, Kinds = 5;
    /// <summary>What a whole cell carries: fish in a river cell, meat on the hoof, wild food, days of grazing for a head, and pots' worth of clay.</summary>
    const float FishACell = 80, GameACell = 0.7f, GreensACell = 8, GrassACell = 120, ClayACell = 150;
    /// <summary>How many times over what is left would grow in a year with room to spare, and how that is spread over the seasons.</summary>
    static readonly double[] Grows = { 1.2, 0.6, 2.4, 4, 0 };
    static readonly double[][] When = { new[] { 1.6, 1.2, 0.8, 0.4 }, new[] { 2, 1, 0.7, 0.3 }, new[] { 1.6, 1.6, 0.8, 0 }, new[] { 1.7, 1.5, 0.8, 0 }, new double[4] };

    readonly Land _land;
    readonly float[][] _left = Enumerable.Range(0, Kinds).Select(_ => new float[Side * Side]).ToArray(), _full = Enumerable.Range(0, Kinds).Select(_ => new float[Side * Side]).ToArray();
    internal WildStock(Land land) { _land = land; Carry(Array.Empty<Croft>()); for (int k = 0; k < Kinds; k++) _full[k].CopyTo(_left[k], 0); }

    public static int Of(int cell) => cell / Land.Side / Cells * Side + cell % Land.Side / Cells;
    public static int Of(Point p) => Land.At(p) is >= 0 and var c ? Of(c) : -1;
    public double Left(Wild w, int stretch) => _left[(int)w][stretch];
    public double Full(Wild w, int stretch) => _full[(int)w][stretch];
    /// <summary>What share is left of all there could be.</summary>
    public double Share(Wild w, int stretch) => _full[(int)w][stretch] is > 0 and var full ? _left[(int)w][stretch] / full : 0;
    /// <summary>How a day's search goes there, 1 where nothing was ever taken. Half as many fish are not twice as hard to catch, but the last of them are.</summary>
    public double Finds(Wild w, int stretch) { double x = Share(w, stretch); return 1.35 * x / (x + 0.35); }
    /// <summary>Takes so much of it. Returns how much there was to take.</summary>
    public double Take(Wild w, int stretch, double much) { ref float left = ref _left[(int)w][stretch]; double got = Math.Clamp(much, 0, left); left = (float)Math.Max(0, left - got); return got; }

    /// <summary>What each stretch could carry as it is now. Felling takes the game's cover away, and ploughing the grass.</summary>
    internal void Carry(IReadOnlyList<Croft> fields)
    {
        foreach (var full in _full) Array.Clear(full);
        for (int c = 0; c < _land.Kind.Length; c++)
        {
            int at = Of(c); var kind = _land.Kind[c];
            if (kind <= Terrain.Brook) { _full[0][at] += kind == Terrain.Brook ? FishACell / 3 : FishACell; if (!_land.Rich && kind != Terrain.Sea) _full[4][at] += ClayACell; continue; }
            float woods = _land.Trees[c] / 255f, open = kind == Terrain.Rock ? 0.15f : kind == Terrain.Marsh ? 0.6f : 0.3f;
            float game = GameACell * Math.Min(1, open * 0.5f + woods), greens = GreensACell * Math.Min(1, open + woods);
            if (_land.Rich)
                switch (_land.BiomeOf(c))
                {
                    case Biome.Greenwood or Biome.Pinewood: game *= 1.5f; break;
                    case Biome.Fen: greens *= 1.5f; break;
                    case Biome.Fells: game *= 0.5f; greens *= 0.5f; break;
                }
            _full[1][at] += game; _full[2][at] += greens;
            if (_land.Trees[c] <= 40 && _land.Soil[c] > 45 && kind is Terrain.Meadow or Terrain.Heath) _full[3][at] += GrassACell;
        }
        if (_land.Rich && _land.Pits != null)
            foreach (var pit in _land.Pits) _full[(int)Wild.Clay][Of(pit)] += ClayACell * 8;
        foreach (var x in fields) if (Of(x.At) is >= 0 and var at) _full[3][at] = (float)Math.Max(0, _full[3][at] - x.Size * Croft.Acre / (Land.Cell * Land.Cell) * GrassACell);
        for (int k = 0; k < Kinds; k++) for (int i = 0; i < Side * Side; i++) _left[k][i] = Math.Min(_left[k][i], _full[k][i]);
    }

    /// <summary>A day's growth, and what swims and walks spreading out from where there are many to where there are few.</summary>
    public void Grow(int season)
    {
        for (int k = 0; k < Kinds; k++)
        {
            var (left, full) = (_left[k], _full[k]); double by = Grows[k] * When[k][season] / World.DaysPerYear;
            for (int i = 0; i < left.Length; i++)
            {
                if (full[i] <= 0) continue;
                // A river lays down a little new clay each year. Roots and seeds are never quite all taken.
                if (k == (int)Wild.Clay) { left[i] = Math.Min(full[i], left[i] + full[i] * 0.02f / World.DaysPerYear); continue; }
                double x = left[i] / full[i], seed = k >= (int)Wild.Greens ? Math.Max(x, 0.03) : x; left[i] = (float)Math.Min(full[i], left[i] + full[i] * by * seed * (1 - x));
                if (k > (int)Wild.Game) continue;
                if (i % Side < Side - 1) Mingle(i, i + 1); if (i + Side < left.Length) Mingle(i, i + Side);
            }
            void Mingle(int a, int b)
            {
                if (full[b] <= 0) return; double go = 0.006 * (left[a] / full[a] - left[b] / full[b]) * Math.Min(full[a], full[b]); left[a] -= (float)go; left[b] += (float)go;
            }
        }
    }
}

public sealed partial class Family
{
    /// <summary>The head of cattle and sheep that are theirs. They go out with everybody's, and the herders live by the milk and the wool.</summary>
    public double Herd;
}

public sealed partial class Settlement
{
    /// <summary>All the beasts of the place, the hay put by for them in days for one head, how well fed they are, and what share of those that go out to graze somebody looks after.</summary>
    public double Flock, Hay, Fat = 1, Minded = 1; internal double Loose, Unminded;
    /// <summary>Who had how many of them out today, and where. The last are those nobody was by, if there were any (-1).</summary>
    internal readonly List<(int Herder, double Head, Point At)> Out = new();
    /// <summary>What the walls, wells and bridges lately cost to keep up, in coins a day.</summary>
    internal double Keeps;
}

/// <summary>A place to fish, hunt, gather, graze or dig: the stretch of land, where people from here come to it, and how far that is.</summary>
internal readonly record struct Spot(int Stretch, Point At, double Far);

public sealed partial class Realm
{
    /// <summary>What there is to be had from water, wood and grass, and how much of it is left.</summary>
    public WildStock WildStock { get; }

    /// <summary>How many head one herder can mind, the wool and cheese of one in a day, and the young of a year.</summary>
    const double Minds = 90, CheeseAHead = 2.2 / Minds, YoungAYear = 0.65;
    /// <summary>The herder's part of the young, meat on a beast killed at home, and days of hay one person mows in a day.</summary>
    const double HerdersPart = 0.25, YardAHead = 1.2, MeatAHead = 4.5, Mows = 45, WinterGrass = 0.4;

    static Wild? WildOf(Livelihood c) => c.Site switch { Haunt.Water => Wild.Fish, Haunt.Pasture => Wild.Grass, Haunt.Clay => Wild.Clay, Haunt.Woods when c.Job == Job.Hunter => Wild.Game, Haunt.Woods when c.Job == Job.Forager => Wild.Greens, _ => null };
    /// <summary>How much of it a full day at this calling takes.</summary>
    static double Uses(Livelihood c) => c.Job == Job.Forager ? 8 : c.Makes[0].N;

    /// <summary>Where people of a place would go for something today. They know which grounds are worth the walk, and do not all pick the same one.</summary>
    Spot? GroundFor(Settlement s, Wild w, int seed)
    {
        var lie = s.Lie; var all = lie.Grounds[(int)w]; if (all.Count == 0) return null;
        if (lie.Ranked[(int)w] != Day)
        {
            lie.Ranked[(int)w] = Day; var worth = all.ToDictionary(g => g.Stretch, g => WildStock.Finds(w, g.Stretch) * Tired(g.Far, 1));
            all.Sort((a, b) => worth[a.Stretch] != worth[b.Stretch] ? worth[b.Stretch].CompareTo(worth[a.Stretch]) : a.Stretch.CompareTo(b.Stretch));
            lie.Good[(int)w] = Math.Max(1, all.TakeWhile(g => worth[g.Stretch] > worth[all[0].Stretch] * 0.88).Take(4).Count());
            int h = w switch { Wild.Fish => (int)Haunt.Water, Wild.Grass => (int)Haunt.Pasture, Wild.Clay => (int)Haunt.Clay, _ => -1 }; if (h >= 0) { lie.At[h] = all[0].At; lie.Far[h] = all[0].Far; }
        }
        return all[(int)(Own(seed, Day / 5, 96) * lie.Good[(int)w])];
    }

    // ---- beasts ----

    /// <summary>How many of their beasts stay about the house.</summary>
    internal static double Yard(Family f) => Math.Min(f.Herd, Math.Max(YardAHead * f.Members.Count, f.HousedHerd));
    void Drive(Settlement s) { s.Out.Clear(); s.Loose = 0; foreach (int i in s.Families) s.Loose += Families[i].Herd - Yard(Families[i]); foreach (var h in _holdings) if (h.Place == s.Id) s.Loose += Math.Max(0, h.Books.Herd - h.Minded); s.Unminded = s.Loose; }

    /// <summary>What a herder does with a day: minds as many as one can, for the milk, the wool and a part of the young, and mows for the winter.</summary>
    bool Minding(Soul p, Family f, Settlement s)
    {
        if (s.Unminded < 1 || GroundFor(s, Wild.Grass, s.Id) is not { } g) return false;
        var m = s.Market; double hand = Hand(p, f, Job.Herder) * Tired(g.Far, 1), can = Minds * hand * (f.Horses > 0 && f.Trip == null ? 1 + (FromTheSaddle - 1) * f.Fed : 1), minds = Math.Min(can, s.Unminded); s.Unminded -= minds;
        Gives(Ware.Wool, minds * Fleece(s) / Minds); Gives(Ware.Cheese, minds * Milk(s) / Minds * s.Fat * (Season == 3 ? 0.4 : 1.2));
        if (Season is 1 or 2) Mow(s, hand * (0.4 + 0.6 * (1 - minds / can)));
        m.WorkedToday++; WearTool(f, Job.Herder); Learn(p, Job.Herder); p.Doing = Doing.Work; p.Acting = Job.Herder; p.AtHome = false; p.At = Near(g.At, 120, p.Seed + Day / 3); s.Out.Add((p.Id, minds, p.At)); return true;
        void Gives(Ware w, double n) { f.Stock[(int)w] += (float)n; m.MadeToday[(int)w] += n; }
    }

    /// <summary>Hay, if they have not enough to bring the beasts through the winter. Returns whether there was any to make.</summary>
    bool Mow(Settlement s, double hand)
    {
        double lacks = s.Flock * (1 - WinterGrass) * 30 * 1.15 - s.Hay; if (lacks <= 0 || GroundFor(s, Wild.Grass, s.Id + 1) is not { } g) return false;
        double got = WildStock.Take(Wild.Grass, g.Stretch, Math.Min(lacks, Mows * hand)); s.Hay += got; return got > 1;
    }

    /// <summary>A day in the life of a place's beasts: they graze, or eat hay in the winter, and thrive or not by that.</summary>
    void Beasts(Settlement s)
    {
        var owners = s.Families.Select(i => Families[i]).Where(f => !f.Gone && (f.Herd > 0 || f.Oxen > 0 || f.Horses + f.Foals.Count > 0)).Concat(_holdings.Where(h => h.Place == s.Id).Select(h => h.Books)).ToList(); s.Flock = owners.Sum(Mouths); if (s.Flock < 0.01) return;
        double seen = s.Loose > 1 ? 1 - s.Unminded / s.Loose : 1; s.Minded = Math.Clamp(s.Minded + 0.1 * (seen - s.Minded), 0, 1);
        double needs = s.Flock * (Season == 3 ? WinterGrass : 1), got = 0; var graze = GroundFor(s, Wild.Grass, s.Id); if (s.Unminded >= 1 && graze is { } stray) s.Out.Add((-1, s.Unminded, Near(stray.At, 200, s.Id + Day / 2)));
        Breeds(s, s.Market);
        foreach (var g in s.Lie.Grounds[(int)Wild.Grass]) { if (got >= needs) break; got += WildStock.Take(Wild.Grass, g.Stretch, Math.Min(needs - got, WildStock.Left(Wild.Grass, g.Stretch) - 0.12 * WildStock.Full(Wild.Grass, g.Stretch))); }
        if (Season == 3) { double hay = Math.Min(s.Hay, s.Flock - got); s.Hay -= hay; got += hay; } else if (Season == 0) s.Hay *= 0.98;
        s.Fat += 0.08 * (Math.Min(1, got / s.Flock) - s.Fat);
        // Young come in spring and summer, to beasts that are fed and that somebody sees to.
        double young = Season <= 1 ? YoungAYear / 60 * Math.Clamp(s.Fat * 1.5 - 0.5, 0, 1) : 0, dies = 0.04 / World.DaysPerYear + (s.Fat < 0.5 ? 0.03 * (0.5 - s.Fat) * 2 : 0);
        // How many can stay. Before winter they reckon up the hay, and kill what it will not feed.
        double winters = Season == 2 && DayOfYear >= 80 ? Math.Min(1, (s.Hay / 30 + s.Flock * WinterGrass * Math.Min(1, got / needs)) / s.Flock) : 1, parts = winters < 0.97 ? (1 - winters) / Math.Max(1, 90 - DayOfYear) : 0;
        if (got < needs * 0.9 && Season != 3) parts = Math.Max(parts, 0.02); if (s.Fat < 0.7) parts = Math.Max(parts, 0.03);
        var herders = young > 0 ? s.Families.Select(i => Families[i]).Where(f => f.Members.Exists(i => Souls[i].Acting == Job.Herder)).ToList() : new(); double out_ = Math.Max(0, s.Loose - s.Unminded) * young, theirs = herders.Count > 0 ? out_ * HerdersPart : 0;
        foreach (var h in herders) h.Herd += theirs / herders.Count;
        var m = s.Market; double worth = 1.7 * World.DaysPerYear * (Fleece(s) * m.Price[(int)Ware.Wool] + Milk(s) * m.Price[(int)Ware.Cheese]) / Minds * (1 - s.Minded * 0.8) + 1.7 * YoungAYear * m.Price[(int)Ware.Beast], price = m.Price[(int)Ware.Beast];
        // (What it would bring them alive, looking not quite two years ahead: nobody who thinks sells the cow that calves.)
        foreach (var f in owners)
        {
            if (f.Id < 0) { Kept(_holdings.Find(h => h.Books == f)!, s, young, dies, seen, herders.Count > 0, parts); continue; }
            // A few can stay about the house, where the children see to them. Those that go out with nobody by them stray, and thieves have them, and wolves (see Lives) or, in a land that has none, what stands for them here.
            double yard = Yard(f), loose = f.Herd - yard, roofed = f.Herd > 0 ? f.HousedHerd / f.Herd : 0, kept = (yard - f.HousedHerd * (Season == 3 ? 1 - StallMilk / YardMilk : 0)) * Milk(s) / Minds * 0.5 * s.Fat * (Season == 3 ? YardMilk : 1.2); f.Stock[(int)Ware.Cheese] += (float)kept; f.Stock[(int)Ware.Wool] += (float)(yard * Fleece(s) / Minds * 0.5); m.MadeToday[(int)Ware.Cheese] += kept; m.MadeToday[(int)Ware.Wool] += yard * Fleece(s) / Minds * 0.5;
            f.Herd = Math.Max(0, f.Herd - f.Herd * dies * (1 - StallSaves * roofed) - loose * (Options.Wolves ? 0.0015 : 0.004) * (1 - s.Minded) + yard * young + loose * seen * young * (herders.Count > 0 ? 1 - HerdersPart : 1));
            // They part with one when they are hungry or out of coin, when it fetches more than it would bring them, or when nobody has time for so many.
            double eats = Eats(f), larder = Larder(f);
            Ages(f, m, dies * (f.Stalls >= f.Oxen && f.Oxen > 0 ? 1 - StallSaves : 1), larder < eats * 0.5 && f.Hunger > 0.15);
            if (f.Herd <= 0) continue;
            if (larder < eats && f.Short + f.Hunger > 0.15 && f.Herd >= 1) { f.Herd--; f.Stock[(int)Ware.Meat] += (float)MeatAHead; f.Stock[(int)Ware.Hide] += 1; m.MadeToday[(int)Ware.Meat] += MeatAHead; }
            double sells = Math.Max(parts, f.Coins < 2.5 * m.DaysPay ? 0.02 : 0); if (s.Minded < 0.75 && loose > 1) sells = Math.Max(sells, 0.02 * (1 - s.Minded) * loose / f.Herd); sells = Math.Max(sells, 0.012 * Math.Clamp(price / Math.Max(1, worth) - 0.75, 0, 1));
            if (Season >= 1 && f.Herd > 6 * eats) sells = Math.Max(sells, YoungAYear / 90);          // as many as they need, and the young of the year are what they live by
            double go = Math.Min(f.Herd, f.Herd * sells); if (go <= 0 || f.Stock[(int)Ware.Beast] > 6 && parts <= 0) continue; f.Herd -= go; f.Stock[(int)Ware.Beast] += (float)go; m.MadeToday[(int)Ware.Beast] += go;
        }
    }

    /// <summary>Somebody with coin put by buys a beast to keep, where there is grass for it.</summary>
    void BuysABeast(Family f, Settlement s, Market m, double rich)
    {
        if (rich < 0.8 || Season is 2 or 3 || (Day + f.Id) % 6 != 0 || f.Herd > 4 * Eats(f) || s.Fat < 0.9 || s.Minded < 0.6 && s.Flock > 40) return;
        if (GroundFor(s, Wild.Grass, s.Id) is not { } g || WildStock.Share(Wild.Grass, g.Stretch) < 0.4) return;
        var got = new float[Callings.Wares]; double before = m.UnmetToday[(int)Ware.Beast]; Buy(f, null, m, Ware.Beast, 1, m.Worth[(int)Ware.Beast] * 1.1, into: got); m.UnmetToday[(int)Ware.Beast] = Math.Min(m.UnmetToday[(int)Ware.Beast], before + 0.1); f.Herd += got[(int)Ware.Beast];
    }

    // ---- what the trolls live on ----

    /// <summary>What so many trolls bring back from a day in the wild about their camp: game first, and roots and berries.</summary>
    double Gleans(Clan clan, int seek)
    {
        if (seek <= 0) return 0; double got = 0, wants = seek * 2.3 / 6;
        for (int i = 0; i < 6; i++)
        {
            // Each band tries a stretch or two and stays where there is more.
            int a = Somewhere(i), b = Somewhere(i + 6); if (a < 0) a = b; if (b < 0) b = a; if (a < 0) continue;
            int at = WildStock.Finds(Wild.Game, a) + WildStock.Finds(Wild.Greens, a) >= WildStock.Finds(Wild.Game, b) + WildStock.Finds(Wild.Greens, b) ? a : b;
            double game = WildStock.Finds(Wild.Game, at), roots = WildStock.Finds(Wild.Greens, at), all = game + roots; if (all <= 0) continue; double most = wants * Math.Min(1, 0.7 * all);
            got += WildStock.Take(Wild.Game, at, most * game / all / MeatFeeds) * MeatFeeds + WildStock.Take(Wild.Greens, at, most * roots / all / GreensFeed) * GreensFeed;
        }
        return got;
        int Somewhere(int i) { double r = Forages * Math.Sqrt(Own(clan.Id * 97 + i, Day, 97)), a = 2 * Math.PI * Own(clan.Id * 97 + i, Day, 98); var p = new Point(clan.Camp.X + r * Math.Cos(a), clan.Camp.Y + r * Math.Sin(a)); return Land.Wet(p) ? -1 : WildStock.Of(p); }
    }
    static readonly double MeatFeeds = Callings.Feeds[(int)Ware.Meat], GreensFeed = Callings.Feeds[(int)Ware.Greens];
}
