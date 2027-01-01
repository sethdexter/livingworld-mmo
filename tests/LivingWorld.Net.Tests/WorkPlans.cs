using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedFights;
using static SharedLand;

public class WorkPlans
{
    /// <summary>Like SharedBuilding's site: open country, no village asking for leave.</summary>
    static (Host Host, Visit A, Visit[] Both, Settler Ann, int X, int Z) Site()
    {
        var (host, a, b, both, ann, _) = Pair(); int x = 0, z = 0; var c = a.At;
        foreach (var s in host.Realm.Places) typeof(Settlement).GetProperty("BuildAsk")!.SetValue(s, 0);
        for (int i = 0; ; i++) { x = (int)Math.Round((c.X + i % 40 * 6) / 2) * 2; z = (int)Math.Round((-c.Y + i / 40 * 6) / 2) * 2; bool free = true; for (int dx = -5; dx <= 5 && free; dx++) for (int dz = -5; dz <= 5 && free; dz++) free = host.Realm.WhyNotBuild(ann, new(x + dx, -(z + dz))) == null; if (free) break; Assert.True(i < 1600); }
        Place(host, a, new(x + 1, -(z + 5))); Place(host, b, new(x + 30, -(z + 5))); ann.Take(Stuff.Plank, 30); ann.Take(Ware.Hammer, 1); Assert.True(Until(host, both, () => a.Stands.Planks == ann.Has(Stuff.Plank))); return (host, a, both, ann, x, z);
    }

    [Fact]
    public void AWorkPieceWithoutAVillageIsMarkedOutAndStandsOnceAllThere()
    {
        var (host, a, both, ann, x, z) = Site(); using var h = host; using var p = a;
        a.PutUp(a.Who, "plank_stack", x + 1, z, 0, 0); Assert.True(Until(host, both, () => a.Built.Values.Sum(v => v.Lot.Pieces.Count) == 1 || a.Marks.Length > 0));
        Assert.True(Until(host, both, () => a.Built.Values.Sum(v => v.Lot.Pieces.Count) == 1 && a.Marks.Length == 0), string.Join("/", a.Marks.Select(m => $"{m.Planks}")));
    }

    [Fact]
    public void AWorkshopPieceStandsAsABenchOnlyWhereAWorkshopMay()
    {
        var (host, a, both, ann, x, z) = Site(); using var h = host; using var p = a; var told = new List<string>(); a.Told += told.Add;
        bool may = host.Realm.NoShop(ann, new(x + 1, -z)) == null;
        a.PutUp(a.Who, "sawhorse", x + 1, z, 0, 0);
        if (may) Assert.True(Until(host, both, () => host.Realm.Benches.Any(bn => bn.Keeper == ann)), string.Join("|", told)); else { Assert.True(Until(host, both, () => told.Count > 0), "no word"); Assert.Empty(a.Marks); }
        Assert.Equal(may, host.Realm.Benches.Any(bn => bn.Keeper == ann)); Assert.Empty(a.Marks);
    }
}
