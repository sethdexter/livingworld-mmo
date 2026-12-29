using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;
using static SharedFights;

public class Kin
{
    /// <summary>Somebody new is a grown son in a household that was there before them: at its door, with what it spares them, told who they are, and walked by nobody but themselves.</summary>
    [Fact]
    public void ANewcomerIsBornIntoAHouseholdOfTheLand()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 3, SecondsPerHour = 600, Kin = true }); int people = host.Realm.Souls.Count;
        using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 60), a.Gone);
        var r = host.Realm; var who = Assert.Single(r.Settlers); var p = r.PersonOf(who); Assert.NotNull(p); var kin = r.KinOf(who); Assert.NotNull(kin);
        Assert.Equal(Realm.BeginsAt, p!.Years(r.Day)); Assert.Contains(p.Id, kin!.Members); Assert.Equal(18, Realm.BeginsAt); Assert.False(p.Woman); Assert.False(r.Child(who)); Assert.Equal(people + 1, r.Souls.Count); Assert.True(p.Played);
        var parent = r.Souls[p.Mother >= 0 ? p.Mother : p.Father]; Assert.EndsWith(parent.Name[parent.Name.LastIndexOf(' ')..], p.Name); Assert.True(parent.Years(r.Day) >= Realm.BeginsAt + World.OfAge); Assert.Contains(parent.Id, kin.Members);
        // Nothing from nowhere: a few coins out of the household's purse at most, and no stranger's five hundred.
        Assert.InRange(who.Coins, 0, 20); Assert.InRange(who.Has(Ware.Bread), 0, 3);
        Assert.True(Map.Distance(a.At, r.HomeOf(kin)) < Realm.HomeWithin, $"{Map.Distance(a.At, r.HomeOf(kin)):0} m from home");
        a.Do("mine"); Assert.True(Until(host, one, () => a.Page?.Lines.Any(l => l.Text.Contains(p.Name) && l.Text.Contains("18 years old") && l.Text.Contains("son of")) == true), string.Join(" / ", a.Page?.Lines.Select(l => l.Text) ?? Array.Empty<string>()));
        // The land walks nobody who is played, and a night near home is a night at home, fed at the family's table.
        who.Spend(Ware.Bread, who.Has(Ware.Bread)); int day = r.Day; var pace = (HostOptions)typeof(Host).GetField("_o", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; pace.SecondsPerHour = 0.3;
        Assert.True(Until(host, one, () => r.Day >= day + 2, 60)); pace.SecondsPerHour = 600; Assert.Equal(Night.Home, who.Slept); Assert.Contains("family", who.NightWord); Assert.Equal(0, who.DaysHungry);
        var now = (Frame)typeof(Host).GetField("_now", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; Assert.True(now.Count > 50); Assert.DoesNotContain(now.Walkers, w => w.Id == p.Id); Assert.True(p.Alive);
    }

    /// <summary>Nobody strikes somebody under fourteen, and they strike nobody. The day they are fourteen that is over.</summary>
    [Fact]
    public void NobodyUnderFourteenIsStruckOrStrikes()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 3, Kin = true }); using var a = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a }, () => a.Now != null, 60)); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => b.Now != null && a.Stands.Purse != "" && b.Stands.Purse != "", 40)); var r = host.Realm; var (ann, bob) = (r.Settlers[0], r.Settlers[1]); foreach (var c in new[] { ann, bob }) { r.PersonOf(c)!.BornDay += 5 * World.DaysPerYear; } Assert.True(r.Child(ann) && r.Child(bob));
        var field = Field(host); Place(host, a, field); Place(host, b, new(field.X + 1.5, field.Y)); a.Do("arm"); b.Do("arm"); Assert.True(Until(host, both, () => a.Stands.Arm != Arm.None && b.Stands.Arm != Arm.None, 5));
        // To each other they look what they are: a boy or a girl, like the land's own children.
        Assert.True(Until(host, both, () => a.About.Values.Any(s => s.Figure is Figure.Boy or Figure.Girl && Map.Distance(new Point(s.X, s.Y), b.At) < 0.5), 5));
        for (int i = 0; i < 3; i++) { a.Strike(0); b.Strike((float)Math.PI); Until(host, both, () => false, 1.2); } Assert.Equal(100, bob.Health); Assert.Equal(100, ann.Health); Assert.Empty(r.Wrongs);
        // Bob is fourteen: Ann, still thirteen, cannot touch him, and he cannot touch her.
        r.PersonOf(bob)!.BornDay -= World.DaysPerYear; Assert.False(r.Child(bob)); for (int i = 0; i < 2; i++) { a.Strike(0); b.Strike((float)Math.PI); Until(host, both, () => false, 1.2); } Assert.Equal(100, bob.Health); Assert.Equal(100, ann.Health);
        // Both fourteen: a blow lands as on anybody.
        r.PersonOf(ann)!.BornDay -= World.DaysPerYear; Assert.True(Until(host, both, () => { a.Strike(0); return bob.Health < 100; }, 6));
    }

    /// <summary>Somebody begun as a girl of thirteen, before everybody began grown, comes back a grown man, looks it, and has parents old enough for it.</summary>
    [Fact]
    public void SomebodyBegunAsAChildComesBackAGrownMan()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 3, SecondsPerHour = 600, Kin = true }); string me = Visit.NewSecret(); var r = host.Realm;
        using (var a = new Visit("127.0.0.1", host.Port, who: _ => me)) Assert.True(Until(host, new[] { a }, () => a.Now != null, 60), a.Gone); Assert.True(Until(host, Array.Empty<Visit>(), () => r.Settlers[0].LiesAt != null, 10));
        var p = r.PersonOf(r.Settlers[0])!; p.BornDay = r.Day - 13 * World.DaysPerYear; p.Woman = true;
        using var back = new Visit("127.0.0.1", host.Port, who: _ => me); Assert.True(Until(host, new[] { back }, () => back.Now != null && back.Stands.Purse != "", 40), back.Gone);
        Assert.Equal(18, p.Years(r.Day)); Assert.False(p.Woman); Assert.DoesNotContain(back.Stands.Looks, new[] { Figure.Boy, Figure.Girl }); foreach (int k in new[] { p.Mother, p.Father }) Assert.True(k < 0 || r.Souls[k].Years(r.Day) >= 36);
    }

    /// <summary>Whoever is away lies asleep for three days, then gets up and lives on with their household, walked by the land. Back again, they take themselves up where the day has them.</summary>
    [Fact]
    public void WhoeverStaysAwayLivesOnAtHomeAndIsTakenUpAgain()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 3, SecondsPerHour = 600, Kin = true }); string me = Visit.NewSecret(); var r = host.Realm; var none = Array.Empty<Visit>();
        var pace = (HostOptions)typeof(Host).GetField("_o", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; Frame Now() => (Frame)typeof(Host).GetField("_now", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!;
        using (var a = new Visit("127.0.0.1", host.Port, who: _ => me)) Assert.True(Until(host, new[] { a }, () => a.Now != null && a.Stands.Purse != "", 60), a.Gone);
        Assert.True(Until(host, none, () => r.Settlers.Count == 1 && r.Settlers[0].LiesAt != null, 10)); var who = r.Settlers[0]; var p = r.PersonOf(who)!; long coins = who.Coins; int left = r.Day; Assert.True(p.Played); Assert.True(who.LiesAtHome);
        // A day on they still lie asleep, and the land does not walk them.
        pace.SecondsPerHour = 0.25; Assert.True(Until(host, none, () => r.Day >= left + 1, 60)); Assert.NotNull(who.LiesAt); Assert.DoesNotContain(Now().Walkers, w => w.Id == p.Id);
        // After three they are up and about with their household, like anybody there.
        Assert.True(Until(host, none, () => r.Day >= left + Realm.LivesOnAfter + 1 && Now().Walkers.Any(w => w.Id == p.Id), 120), $"day {r.Day - left}, lies {who.LiesAt != null}, played {p.Played}"); Assert.Null(who.LiesAt); Assert.False(p.Played); Assert.True(p.Alive); Assert.Equal(coins, who.Coins);
        pace.SecondsPerHour = 600; var told = new List<string>();
        using var back = new Visit("127.0.0.1", host.Port, who: _ => me); back.Told += told.Add; Assert.True(Until(host, new[] { back }, () => back.Now != null && told.Any(t => t.Contains("lived on at home")), 40), string.Join(" / ", told));
        Assert.Single(r.Settlers); Assert.True(p.Played); Assert.True(Map.Distance(back.At, r.HomeOf(r.KinOf(who)!)) < 400); Assert.True(Until(host, new[] { back }, () => !back.About.ContainsKey(p.Id), 5), "still shown as the land walked them");
    }
}
