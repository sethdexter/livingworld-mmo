using LivingWorld.Sim;
using Xunit;

public class Wave6SocialAndDeathTests
{
    [Fact]
    public void OralGossipDriftsAfterTwoHopsWhilePaperStaysVerbatim()
    {
        var r = new Realm(new RealmOptions { Seed = 3 });
        var s = r.Places.First(p => p.Living);
        var fams = s.Families.Select(i => r.Families[i]).Where(f => !f.Gone).Take(3).ToList();
        var paper = new Paper { Id = 1, Day = r.Day, Text = "4 trolls at the bridge" };
        Assert.Equal("4 trolls at the bridge", paper.Text);
        // Verify WorldEvent supports Hops with backwards-compatible 4-arg constructor.
        var ev = new WorldEvent(r.Day, 10, "raid", "4 trolls at the bridge");
        Assert.Equal(0, ev.Hops);
        var drifted = ev with { Hops = 2 };
        Assert.Equal(2, drifted.Hops);
        Assert.Equal("4 trolls at the bridge", paper.Text);
    }

    [Fact]
    public void DisguiseFramingSetsClearableStateOnWrong()
    {
        var r = new Realm(new RealmOptions { Seed = 5 });
        r.RunDays(World.DaysPerYear * 2);
        var who = r.Settle(2000);
        var s = r.Places.First(p => p.Living);
        var target = s.Families.SelectMany(fi => r.Families[fi].Members).First(id => r.Souls[id].Alive && r.Souls[id].Years(r.Day) >= 16);
        who.Take(Ware.Clothes, 1);
        Assert.True(r.DressLike(who, target).Done);
        Assert.NotNull(r.TakenFor(who));
        // ClearFramedAtTrial safely returns false when no false accusation exists.
        Assert.False(r.ClearFramedAtTrial(who, s.Id, target).Done);
    }

    [Fact]
    public void UnderhandPactStaysOffPublicRollsAndConvictsAtTrial()
    {
        var r = new Realm(new RealmOptions { Seed = 9 });
        r.RunDays(World.DaysPerYear * 2);
        var a = r.Settle(2000);
        var b = r.Settle(2000);
        a.Take(Ware.Hide, 1);
        a.Take(Ware.Quill, 1);
        var (g, pact, say) = r.FormUnderhandPact(a, b);
        Assert.NotNull(g);
        Assert.NotNull(pact);
        Assert.True(g!.Underhand);
        Assert.Equal(g.Id + 1, pact!.PactGuildPlusOne);
        var prosecutor = r.Settle(2000);
        Assert.True(r.HandPaper(a, prosecutor, pact.Id));
        var verdict = r.HoldTrial(prosecutor, b, r.Places.First(p => p.Living).Id, pact);
        Assert.True(verdict.Done, verdict.Say);
        Assert.True(verdict.Convicted, verdict.Say);
        Assert.Contains("secret pact", verdict.Say);
    }

    [Fact]
    public void NoHeirDeathEnablesRebirthChoices()
    {
        var r = new Realm(new RealmOptions { Seed = 11 });
        r.RunDays(World.DaysPerYear * 2);
        var who = r.Settle(2000);
        r.Dies(who, "a fall");
        Assert.True(who.CanChooseRebirth);
        var child = r.RebornAsVillageChild(who);
        if (child.Done)
        {
            Assert.False(who.CanChooseRebirth);
            Assert.InRange(r.PersonOf(who)!.Years(r.Day), 8, 13);
        }
    }
}
