using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;
using static SharedFights;

public class Outcry
{
    static T Of<T>(object from, string name) => (T)from.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(from)!;

    /// <summary>Somebody goes through a household's chest before four grown people. They cry out, somebody stands and stares or comes for the thief, and it is held against them.</summary>
    [Fact]
    public void WhoeverSeesATheftCriesOutAndDoesSomethingAboutIt()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 3, SecondsPerHour = 600 }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 60), a.Gone);
        var r = host.Realm; var me = r.Settlers[0]; var frames = Of<RealmFrames>(host, "_frames"); var pace = Of<HostOptions>(host, "_o"); (Family F, Point At, int Saw) best = default;
        // On to an hour of the day when somebody's chest is in plain view.
        pace.SecondsPerHour = 0.5; Assert.True(Until(host, one, () =>
        {
            var now = Of<Frame>(host, "_now"); if (now.Hour is < 9 or > 17) return false; best = default;
            foreach (var f in r.Families) if (!f.Gone && f.Stock[(int)Ware.Bread] + f.Stock[(int)Ware.Grain] >= 2 && frames.StoreOf(f.Id) is { } at && frames.Onlookers(at, 0.1, now).Count(i => r.Souls[i].Years(r.Day) >= 16) is var n && n > best.Saw) best = (f, at, n);
            return best.Saw >= 4;
        }, 60)); pace.SecondsPerHour = 600;
        var heard = new List<string>(); a.Spoke += (_, _, text) => heard.Add(text); Place(host, a, best.At); Until(host, one, () => false, 0.5); a.Do("use"); Assert.True(Until(host, one, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == $"steal:{best.F.Id}")) == true, 5), a.Page?.Title); a.Do($"steal:{best.F.Id}");
        Assert.True(Until(host, one, () => r.Wrongs.Any(w => w.By == me && w.Kind == CrimeKind.Theft), 5)); int saw = r.Wrongs.First(w => w.By == me).Witnesses.Count; Assert.True(saw >= 3, $"{saw} saw it");
        Assert.True(Until(host, one, () => heard.Count >= 3, 8), string.Join(" / ", heard)); Assert.Contains(heard, t => t.Contains("hief") || t.Contains("not yours") || t.Contains("ours") || t.Contains("walk off with that") || t.Contains("Put it back"));
        Assert.Null(r.Caughts);
    }

    /// <summary>Somebody on their way with the household's cart is seen with it, and with what is on it.</summary>
    [Fact]
    public void WhoeverHasACartIsSeenWithIt()
    {
        using var host = new Host(new HostOptions { Port = 0, Seed = 3, Years = 8, SecondsPerHour = 20, Robbers = "cart" }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a };
        Assert.True(Until(host, one, () => a.About.Values.Any(s => s.Along.Cart), 60), $"{a.About.Count} about, {host.Realm.Day} {a.At}"); Assert.True(Until(host, one, () => a.About.Values.Any(s => s.Along is { Cart: true, Load: > 0 }), 30));
    }

    /// <summary>A cart is in one place at a time: by the house, or with whoever has taken it, and what they have on it is told to whoever sees them.</summary>
    [Fact]
    public void AHouseholdsCartIsInOnePlaceAndIsUsed()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 4 })); var r = frames.Realm; int hauls = 0, stand = 0; frames.Skip(5 * World.DaysPerYear * 24 + 5);
        for (int h = 0; h < 48; h++)
        {
            var f = frames.Next(); foreach (double t in new[] { 0.05, 0.5, 0.95 })
            {
                var with = new Dictionary<int, int>(); for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Id >= 0 && f.Walkers[i].HaulAt(t) is not null) { hauls++; int fam = r.Souls[f.Walkers[i].Id].Family; with[fam] = with.GetValueOrDefault(fam) + 1; }
                Assert.All(with, w => Assert.True(w.Value == 1, $"family {w.Key} has its cart {w.Value} times at {f.Hour}")); stand += f.Carts.Count(c => t >= c.From && t < c.Until);
                foreach (var g in f.Carts.Where(c => t >= c.From && t < c.Until).GroupBy(c => c.Family)) { Assert.Single(g); Assert.False(with.ContainsKey(g.Key), $"family {g.Key} has its cart in two places at {f.Hour}"); }
            }
        }
        Assert.True(hauls > 0 && stand > 0, $"{hauls} with a cart, {stand} stand");
    }
}
