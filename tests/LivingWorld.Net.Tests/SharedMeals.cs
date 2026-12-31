using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;
using static SharedLand;

/// <summary>Whoever eats is seen to, food in hand, and a meal shared round a fire feeds whoever sits by it.</summary>
public class SharedMeals
{
    /// <summary>A fire does not burn in a downpour: takes both to the nearest dry ground where it does not rain.</summary>
    static void Dry(Host host, Visit a, Visit b)
    {
        var from = a.At; var r = host.Realm; double hour = host.Clock.Hour % 24;
        var at = Enumerable.Range(0, 4000).Select(i => new Point(from.X + i * 1.5 * Math.Cos(i), from.Y + i * 1.5 * Math.Sin(i))).First(p => !r.Pours(p, r.Day, hour) && !r.Pours(p, r.Day, hour + 1) && !r.Land.Wet(p) && !r.Land.Wet(new(p.X + 1.5, p.Y)));
        SharedFights.Place(host, a, at); SharedFights.Place(host, b, new(at.X + 1.5, at.Y)); Assert.True(Until(host, new[] { a, b }, () => Map.Distance(a.At, at) < 0.5 && Map.Distance(b.At, at) < 2.5, 10));
    }

    [Fact]
    public void AMealIsEatenAndSharedRoundAFireForAllToSee()
    {
        var (host, a, b, both, ann, bob) = SharedFights.Pair(); using var _h = host; Dry(host, a, b); ann.Take(Ware.Fish, 5); ann.Take(Ware.Log, 1); int fish = ann.Has(Ware.Fish);
        bool Seen(Visit by, Visit whom, Hold what) => by.About.Values.Any(s => s.Does == Does.Eat && s.Hold == what && Map.Distance(new(s.X, s.Y), whom.At) < 0.5);
        a.Do($"bag:eat:{(int)Ware.Fish}"); Assert.True(Until(host, both, () => a.Stands.Doing == Busy.Sit && a.Stands.Hands == Does.Eat && a.Stands.Holds == Hold.Fish && Seen(b, a, Hold.Fish), 5)); Assert.Equal(fish - 1, ann.Has(Ware.Fish));
        a.Do($"bag:share:{(int)Ware.Fish}"); Assert.False(Until(host, both, () => bob.Mouthfuls > 0, 1)); Assert.Equal(fish - 1, ann.Has(Ware.Fish));       // no fire
        a.Do("here"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == "firelight" && k.Can)) == true, 10), "no fire offered"); a.Do("firelight"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == $"bag:share:{(int)Ware.Fish}")) == true, 10), $"{a.Page?.Title}: {string.Join(" / ", a.Page?.Lines.Select(l => l.Text) ?? [])}");
        SharedFights.Turn(host, b, a.At); Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("fire"), 5), b.Stands.Prompt); b.Do("use"); Assert.True(Until(host, both, () => b.Page?.Title == "A fire", 5)); b.Do("firesit"); Assert.True(Until(host, both, () => b.Stands.Doing == Busy.Sit, 5));
        a.Do($"bag:share:{(int)Ware.Fish}"); Assert.True(Until(host, both, () => bob.Mouthfuls == 1 && Seen(a, b, Hold.Fish) && Seen(b, a, Hold.Fish), 5)); Assert.Equal(fish - 3, ann.Has(Ware.Fish));
    }
}
