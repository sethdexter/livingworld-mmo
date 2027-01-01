using LivingWorld.Sim;
using Xunit;

public class Wave6SocialAndDeathTests
{
    [Fact]
    public void OralGossipDriftsAfterTwoHopsWhilePaperStaysVerbatim()
    {
        var r = new Realm(new RealmOptions { Seed = 3 });
        var s = r.Places.First(p => p.Living && p.Families.Count(i => !r.Families[i].Gone) >= 4);
        var fams = s.Families.Select(i => r.Families[i]).Where(f => !f.Gone).Take(4).ToList();
        string famName = r.NameOf(fams[0]);
        string original = $"4 trolls broke the gate of {famName} at {s.Name}";
        var paper = new Paper { Id = 1, Day = r.Day, Text = original };
        // Deliver a real world event naming fams[0] and s.Name so NewsBreaks delivers it ONLY to fams[0].
        typeof(Realm).GetMethod("NewsBreaks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(r, new object[] { new WorldEvent(r.Day, 10, "raid", original) });
        Assert.Equal(original, fams[0].Heard[^1].Text);
        r.Gossip(fams[0], fams[1]); // hop 1: still exact
        Assert.Equal(original, fams[1].Heard[^1].Text);
        r.Gossip(fams[1], fams[2]); // hop 2: drifts numbers and adds hearsay marker
        string hop2 = fams[2].Heard[^1].Text;
        Assert.Equal(2, fams[2].Heard[^1].Hops);
        Assert.NotEqual(original, hop2);
        Assert.True(hop2.StartsWith("They say ") || hop2.StartsWith("Rumour makes it that "), hop2);
        Assert.DoesNotContain("4 trolls", hop2); // 4 inflated by 25-50% -> 5 or 6
        Assert.Equal(original, paper.Text);
    }

    [Fact]
    public void DisguiseFramingSetsClearableStateOnWrong()
    {
        var r = new Realm(new RealmOptions { Seed = 5 });
        r.RunDays(World.DaysPerYear * 2);
        var who = r.Settle(2000);
        var victim = r.Settle(500);
        var s = r.Places.First(p => p.Living && p.Families.Count(i => !r.Families[i].Gone) >= 3);
        var fams = s.Families.Select(i => r.Families[i]).Where(f => !f.Gone && f.Members.Any(id => r.Souls[id].Alive && r.Souls[id].Years(r.Day) >= 16)).Take(2).ToList();
        int target = fams[0].Members.First(id => r.Souls[id].Alive && r.Souls[id].Years(r.Day) >= 16);
        int witness = fams[1].Members.First(id => r.Souls[id].Alive && r.Souls[id].Years(r.Day) >= 16);
        who.Take(Ware.Clothes, 1);
        Assert.True(r.DressLike(who, target).Done);
        Assert.NotNull(r.TakenFor(who));

        double before = r.FeelingAbout(r.Souls[witness], target);
        r.Wronged(CrimeKind.Robbery, who, victim, s.Centre, 120, new List<int> { witness });
        var wrong = Assert.Single(r.Wrongs);
        Assert.Equal(target + 1, wrong.FramedSoulPlusOne);
        Assert.False(wrong.FrameCleared);
        Assert.True(r.FeelingAbout(r.Souls[witness], target) < before);

        var cleared = r.ClearFramedAtTrial(victim, s.Id, target);
        Assert.True(cleared.Done, cleared.Say);
        Assert.True(wrong.FrameCleared);
        Assert.Contains(s.Id, wrong.Told);
        Assert.Equal(before, r.FeelingAbout(r.Souls[witness], target), 2);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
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
        Assert.True(r.MoveUnderhandChest(a, 300).Done);
        Assert.Equal(300, g.Chest);
        Assert.True(r.MoveUnderhandChest(b, -100).Done);
        Assert.Equal(200, g.Chest);
        r.RunDays(35); // GuildsDay monthly tick must NOT crash or disband underhand fellowships!
        Assert.Contains(g, r.Guilds);
        var prosecutor = r.Settle(2000);
        Assert.True(r.HandPaper(a, prosecutor, pact.Id));
        var verdict = r.HoldTrial(prosecutor, b, r.Places.First(p => p.Living).Id, pact);
        Assert.True(verdict.Done, verdict.Say);
        Assert.True(verdict.Convicted, verdict.Say);
        Assert.Contains("secret pact", verdict.Say);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void NoHeirDeathEnablesRebirthChoices()
    {
        var r = new Realm(new RealmOptions { Seed = 11, Trolls = false });
        r.RunDays(World.DaysPerYear * 3);
        r.DeathIsFinal = true;
        var who = r.Settle(5000);
        var friend = r.SettleAsChild()!;
        var s = r.Places.First(p => p.Living);
        // Acquire a Croft strip and a workshop before dying with no will and no child.
        Croft? strip = null;
        for (int i = 0; i < 600 && strip == null; i++)
        {
            var pt = new Point(s.Centre.X + (40 + i * 0.6) * Math.Cos(i * 1.9), s.Centre.Y + (40 + i * 0.6) * Math.Sin(i * 1.9));
            strip = r.TakeGround(who, pt);
        }
        Assert.NotNull(strip);
        Bench? shop = null;
        for (int i = 0; i < 400 && shop == null; i++)
            shop = r.BeginShop(who, new Point(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), Job.Joiner);
        Assert.NotNull(shop);

        r.Dies(who, "a fall");
        // Croft strip reverted to free village ground; workshop stands empty under forsaken placeholder.
        Assert.Null(strip!.Holder);
        Assert.Equal(-1, strip.Family);
        Assert.Null(r.HoldingOf(who));
        Assert.NotSame(who, shop!.Keeper);

        Assert.True(who.CanChooseRebirth);
        var child = r.RebornAsVillageChild(who);
        Assert.True(child.Done, child.Say);
        Assert.False(who.CanChooseRebirth);
        Assert.InRange(r.PersonOf(who)!.Years(r.Day), 8, 13);

        // Second death without child: choose to join friend's household.
        r.Dies(who, "winter chill");
        Assert.True(who.CanChooseRebirth);
        var joined = r.RebornIntoFriendsKin(who, friend);
        Assert.True(joined.Done, joined.Say);
        Assert.False(who.CanChooseRebirth);
        Assert.Equal(r.KinOf(friend)!.Id, r.KinOf(who)!.Id);
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
