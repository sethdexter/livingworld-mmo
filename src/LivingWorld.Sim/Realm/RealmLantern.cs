namespace LivingWorld.Sim;

// Lanterns: iron bars and panes of scraped horn, with a candle in them. The chandler makes them on days when there are candles enough, a
// household buys one as it buys a tool and keeps candles for it, and whoever goes out in the dark takes it along instead of a torch. The
// rain does not put it out. Torches are for those who have none (RealmTorch.cs).

public sealed partial class Settler
{
    /// <summary>What is alight is a lantern, not a torch; and the hours left in the candle in it.</summary>
    public bool ByLantern { get; internal set; } public double CandleLeft { get; internal set; }
}

public sealed partial class Realm
{
    /// <summary>How long one candle burns in a lantern, in hours.</summary>
    public const double CandleBurns = 4;
    /// <summary>The candles a household with a lantern keeps by, what it burns on an evening at home, and what a lantern loses in a day until it is done for.</summary>
    const double CandlesKept = 3, CandlesAnEvening = 0.06, LanternWears = 0.004;
    static bool HasLantern(Family f) => f.Stock[(int)Ware.Lantern] > 0.25;

    static bool LanternsWanted(Family f, Market m) => f.Stock[(int)Ware.Lantern] < 1.5 || f.Stock[(int)Ware.Lantern] < 5 && m.Sold[(int)Ware.Lantern] + m.Unmet[(int)Ware.Lantern] > 0.05;
    /// <summary>Whether the chandler is at lanterns today: some are wanted, the stuff is there, and there are candles for some days yet.</summary>
    static bool AtLanterns(Family f, Market m, Livelihood c) => c.Also.Length > 0 && f.Stock[(int)c.Makes[0].W] > c.Makes[0].N * 0.5 && LanternsWanted(f, m) && Array.TrueForAll(c.AlsoTakes, x => f.Stock[(int)x.W] >= x.N * 0.5);
    /// <summary>The iron and the hide for the next lanterns, if there is a living in it.</summary>
    void StuffForLanterns(Family f, Market m, Livelihood c)
    {
        if (!LanternsWanted(f, m)) return; foreach (var (w, n) in c.AlsoTakes) { double want = n - f.Stock[(int)w]; if (want <= 0.02) continue; double before = m.UnmetToday[(int)w]; Buy(f, null, m, w, want, m.Worth[(int)w] * 1.6); m.UnmetToday[(int)w] = Math.Min(m.UnmetToday[(int)w], before + n * 0.3); }
    }
    /// <summary>A household that can buys a lantern when it has none, and a few candles to burn in it.</summary>
    void ALantern(Family f, Market m, double rich)
    {
        if (!HasLantern(f)) { if (Day % 3 == f.Id % 3) { double before = m.UnmetToday[(int)Ware.Lantern]; Buy(f, null, m, Ware.Lantern, 1, m.Worth[(int)Ware.Lantern] * (0.9 + 0.5 * Math.Min(rich, 3))); m.UnmetToday[(int)Ware.Lantern] = Math.Min(m.UnmetToday[(int)Ware.Lantern], before + 0.1); } return; }
        double lacks = CandlesKept - f.Stock[(int)Ware.Candle]; if (lacks < 1) return; double was = m.UnmetToday[(int)Ware.Candle]; Buy(f, null, m, Ware.Candle, lacks, m.Worth[(int)Ware.Candle] * (0.9 + 0.3 * Math.Min(rich, 3))); m.UnmetToday[(int)Ware.Candle] = Math.Min(m.UnmetToday[(int)Ware.Candle], was + CandlesAnEvening * 2);
    }
    /// <summary>An evening's light at home, for those with a lantern to put it in.</summary>
    static void BurnsCandles(Family f)
    {
        if (!HasLantern(f)) return; ref float lantern = ref f.Stock[(int)Ware.Lantern], candles = ref f.Stock[(int)Ware.Candle];
        if (candles <= 1) return;       // the last one is for whoever has to go out in the dark
        candles -= (float)CandlesAnEvening; lantern = Math.Max(0, lantern - (float)LanternWears);
    }
    /// <summary>One of the land's people takes the household's lantern, with a candle in it. False if they have none, if it is out with <paramref name="out_"/> others already, or if there is no candle.</summary>
    public bool LanternFor(int soul, int out_)
    {
        if (soul < 0 || soul >= Souls.Count || Souls[soul] is not { Alive: true, Clan: < 0, Family: >= 0 } p || p.Years(Day) < 14) return false;
        var f = Families[p.Family]; if (Math.Ceiling(f.Stock[(int)Ware.Lantern] - 0.25) <= out_ || f.Stock[(int)Ware.Candle] < 0.5) return false; f.Stock[(int)Ware.Candle] -= 0.5f; return true;
    }
}
