using System.Reflection;

namespace LivingWorld.Sim;

static class TestStalls
{
    // Buys a clear market plot and builds the stall on it, standing in for the removed Realm.OpenBooth.
    public static Booth? OpenBooth(this Realm r, Settler who, int place)
    {
        if (place < 0 || place >= r.Places.Count || who.Has(Ware.Plank) < Realm.StallPlanks || r.Places[place] is not { Living: true } s || s.Market.Seat != s.Id || r.WhyNoStall(who, place) != null) return null;
        for (int i = 0; i < 400; i++)
        {
            double a = i * 2.399963, sq = s.Streets.SquareAt(a), rad = i == 0 ? 0 : Math.Max(1.5, (sq - 0.5) * Math.Sqrt(i / 400.0));
            var at = new Point(s.Centre.X + rad * Math.Cos(a), s.Centre.Y + rad * Math.Sin(a));
            if (!r.CanPlot(who, s, at) || s.Streets.OnPlot(at, 1.6) || r.Land.Wet(at) || r.Booths.Any(b => (b.Stands || b.Reserved) && b.Plot is { } p && Map.Distance(p, at) < RealmFrames.StallApart)) continue;
            if (r.LacksLeave(who, at) is { } v && !who.Papers.Any(p => p.BuildsIn == v.Id + 1))
                typeof(Settler).GetMethod("TakePaper", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(who, new object[] { new Paper { BuildsIn = v.Id + 1 } });
            long price = Realm.PlotPrice(s);
            if (who.Coins < price + 500) r.Bring(who, price);
            if (r.BuyPlot(who, s, at, 0) != null) continue;
            var b = r.Booths[^1];
            return r.BuildStall(who, b, at) ? b : null;
        }
        return null;
    }

    public static void GiveArm(this Settler who, Arm arm = Arm.Axe) =>
        typeof(Settler).GetMethod("Gain", BindingFlags.NonPublic | BindingFlags.Instance, new[] { typeof(Arm) })!.Invoke(who, new object[] { arm });
}
