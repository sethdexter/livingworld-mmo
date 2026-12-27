using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;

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
        Assert.True(Map.Distance(a.At, r.HomeOf(kin)) < 15, $"{Map.Distance(a.At, r.HomeOf(kin)):0} m from home");
        a.Do("mine"); Assert.True(Until(host, one, () => a.Page?.Lines.Any(l => l.Text.Contains(p.Name) && l.Text.Contains("13 years old") && l.Text.Contains(p.Woman ? "daughter of" : "son of")) == true), string.Join(" / ", a.Page?.Lines.Select(l => l.Text) ?? Array.Empty<string>()));
        // The land walks nobody who is played, and a night near home is a night at home, fed at the family's table.
        who.Spend(Ware.Bread, who.Has(Ware.Bread)); int day = r.Day; var pace = (HostOptions)typeof(Host).GetField("_o", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; pace.SecondsPerHour = 0.3;
        Assert.True(Until(host, one, () => r.Day >= day + 2, 60)); pace.SecondsPerHour = 600; Assert.Equal(Night.Home, who.Slept); Assert.Contains("family", who.NightWord); Assert.Equal(0, who.DaysHungry);
        var now = (Frame)typeof(Host).GetField("_now", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; Assert.True(now.Count > 50); Assert.DoesNotContain(now.Walkers, w => w.Id == p.Id); Assert.True(p.Alive);
    }
}
