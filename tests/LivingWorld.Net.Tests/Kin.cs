using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;
using static SharedFights;

public class Kin
{
    /// <summary>Somebody new is a son or daughter of thirteen in a household that was there before them: at its door, with what it spares them, told who they are, and walked by nobody but themselves.</summary>
    [Fact]
    public void ANewcomerIsBornIntoAHouseholdOfTheLand()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 3, SecondsPerHour = 600, Kin = true }); int people = host.Realm.Souls.Count;
        using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 60), a.Gone);
        var r = host.Realm; var who = Assert.Single(r.Settlers); var p = r.PersonOf(who); Assert.NotNull(p); var kin = r.KinOf(who); Assert.NotNull(kin);
        Assert.Equal(Realm.BeginsAt, p!.Years(r.Day)); Assert.Contains(p.Id, kin!.Members); Assert.True(r.Child(who)); Assert.Equal(people + 1, r.Souls.Count); Assert.True(p.Played);
        var parent = r.Souls[p.Mother >= 0 ? p.Mother : p.Father]; Assert.EndsWith(parent.Name[parent.Name.LastIndexOf(' ')..], p.Name); Assert.True(parent.Years(r.Day) >= Realm.BeginsAt + World.OfAge); Assert.Contains(parent.Id, kin.Members);
        // Nothing from nowhere: a few coins out of the household's purse at most, and no stranger's five hundred.
        Assert.InRange(who.Coins, 0, 20); Assert.InRange(who.Has(Ware.Bread), 0, 3);
        Assert.True(Map.Distance(a.At, r.HomeOf(kin)) < Realm.HomeWithin, $"{Map.Distance(a.At, r.HomeOf(kin)):0} m from home");
        a.Do("mine"); Assert.True(Until(host, one, () => a.Page?.Lines.Any(l => l.Text.Contains(p.Name) && l.Text.Contains("13 years old") && l.Text.Contains(p.Woman ? "daughter of" : "son of")) == true), string.Join(" / ", a.Page?.Lines.Select(l => l.Text) ?? Array.Empty<string>()));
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
        Assert.True(Until(host, both, () => b.Now != null && a.Stands.Purse != "" && b.Stands.Purse != "", 40)); var r = host.Realm; var (ann, bob) = (r.Settlers[0], r.Settlers[1]); Assert.True(r.Child(ann) && r.Child(bob));
        var field = Field(host); Place(host, a, field); Place(host, b, new(field.X + 1.5, field.Y)); a.Do("arm"); b.Do("arm"); Assert.True(Until(host, both, () => a.Stands.Arm != Arm.None && b.Stands.Arm != Arm.None, 5));
        for (int i = 0; i < 3; i++) { a.Strike(0); b.Strike((float)Math.PI); Until(host, both, () => false, 1.2); } Assert.Equal(100, bob.Health); Assert.Equal(100, ann.Health); Assert.Empty(r.Wrongs);
        // Bob is fourteen: Ann, still thirteen, cannot touch him, and he cannot touch her.
        r.PersonOf(bob)!.BornDay -= World.DaysPerYear; Assert.False(r.Child(bob)); for (int i = 0; i < 2; i++) { a.Strike(0); b.Strike((float)Math.PI); Until(host, both, () => false, 1.2); } Assert.Equal(100, bob.Health); Assert.Equal(100, ann.Health);
        // Both fourteen: a blow lands as on anybody.
        r.PersonOf(ann)!.BornDay -= World.DaysPerYear; Assert.True(Until(host, both, () => { a.Strike(0); return bob.Health < 100; }, 6));
    }
}
