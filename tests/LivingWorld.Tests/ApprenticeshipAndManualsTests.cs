using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class ApprenticeshipAndManualsTests
{
    [Fact]
    public void PenningTransferringAndStudyingTradeManualCapsBelowAuthorAndBlocksSameDayRepeat()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false });
        var author = r.Settle(500);
        var novice = r.Settle(500);

        // Below level 4 cannot pen a manual.
        author.Take(Ware.Hide, 1);
        Assert.False(r.PenManual(author, Job.Smith).Done);

        // Practice up to level >= 6 (~1.05 skill), prefer Ware.Hide over Ware.Cloth when writing.
        while (author.CraftSkill(Job.Smith) < 1.05) author.Practise(Job.Smith, 0.12);
        double authorSkill = author.CraftSkill(Job.Smith);
        Assert.True(Mastery.Level(authorSkill) >= 4);

        author.Take(Ware.Cloth, 1);
        int hidesBefore = author.Has(Ware.Hide), clothBefore = author.Has(Ware.Cloth), pennedBefore = author.Penned;
        var penned = r.PenManual(author, Job.Smith);
        Assert.True(penned.Done, penned.Say);
        Assert.Equal(hidesBefore - 1, author.Has(Ware.Hide));
        Assert.Equal(clothBefore, author.Has(Ware.Cloth));
        Assert.Equal(pennedBefore + 1, author.Penned);

        var manual = Assert.Single(author.Papers);
        Assert.Equal(Job.Smith, manual.ManualCraft);
        Assert.Equal((float)authorSkill, manual.ManualSkill, 4);
        Assert.Contains("smith", r.Reads(author, manual));
        Assert.Contains("level", r.Reads(author, manual));

        // Transfer / steal manual to a novice (dropped on fall and picked up, or handed over).
        var spill = r.Fall(author, new Point(0, 0), Falls.Everything, true)!;
        Assert.Empty(author.Papers);
        r.PickUp(novice, spill);
        var stolen = Assert.Single(novice.Papers);
        Assert.Same(manual, stolen);

        // Studying raises skill, blocks a second study on the same day, and caps at ManualSkill - 0.08 across days.
        double startSkill = novice.CraftSkill(Job.Smith);
        var firstStudy = r.StudyManual(novice, stolen.Id);
        Assert.True(firstStudy.Done, firstStudy.Say);
        Assert.True(novice.CraftSkill(Job.Smith) > startSkill);

        var sameDay = r.StudyManual(novice, stolen.Id);
        Assert.False(sameDay.Done);

        double expectedCap = stolen.ManualSkill - Realm.ManualMargin;
        for (int d = 0; d < 12; d++)
        {
            r.StepDay();
            novice.Take(Ware.Bread, 2);
            r.StudyManual(novice, stolen.Id);
        }

        Assert.Equal(expectedCap, novice.CraftSkill(Job.Smith), 3);
        Assert.True(novice.CraftSkill(Job.Smith) < authorSkill - 0.07);
        Assert.False(r.StudyManual(novice, stolen.Id).Done);
    }

    [Fact]
    public void ApprenticeshipBuildsSkillAndTrustAcrossThreeDaysAndEarnsMastersManualAndSurvivesKeeping()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false }));
        var r = frames.Realm;
        r.RunDays(60);

        var master = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0, Played: false } && p.Grown(r.Day) && p.Calling is not (Job.None or Job.Guard or Job.Warrior));
        var skillsField = typeof(Soul).GetField("Skills", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var skills = (Dictionary<Job, float>)skillsField.GetValue(master)!;
        skills[master.Calling] = 1.18f;

        Assert.True(r.IsMasterCraftsperson(master.Id));

        var pupil = r.Settle(1_000);
        int famId = master.Family;
        int dealingsBefore = pupil.DealingsWith(famId);
        double skillBefore = pupil.CraftSkill(master.Calling);

        var asked = r.AskApprentice(pupil, master.Id);
        Assert.True(asked.Done, asked.Say);
        Assert.Equal(famId + 1, pupil.ApprenticedToPlusOne);
        Assert.Equal(master.Calling, pupil.ApprenticeCraft);
        Assert.Equal(0, pupil.ApprenticeDays);
        Assert.True(pupil.DealingsWith(famId) > dealingsBefore);

        // Day 1 & Day 2 of service: raises skill & trust, blocks twice in one day, no manual yet.
        for (int day = 1; day <= 2; day++)
        {
            int trustWas = pupil.DealingsWith(famId);
            double craftWas = pupil.CraftSkill(master.Calling);
            var served = r.ServeApprentice(pupil, master.Id);
            Assert.True(served.Done, served.Say);
            Assert.Equal(day, pupil.ApprenticeDays);
            Assert.True(pupil.DealingsWith(famId) > trustWas);
            Assert.True(pupil.CraftSkill(master.Calling) > craftWas);
            Assert.Empty(pupil.Papers);
            Assert.False(r.ServeApprentice(pupil, master.Id).Done);

            pupil.Take(Ware.Bread, 2);
            r.StepDay();
            skills[master.Calling] = Math.Max(skills[master.Calling], 1.18f);
        }

        // Day 3 (trusted apprentice): bigger skill jump + master hands over a manual in the master's hand.
        double beforeDay3 = pupil.CraftSkill(master.Calling);
        var day3 = r.ServeApprentice(pupil, master.Id);
        Assert.True(day3.Done, day3.Say);
        Assert.Equal(3, pupil.ApprenticeDays);
        Assert.True(pupil.CraftSkill(master.Calling) > beforeDay3 + 0.05);
        var gift = Assert.Single(pupil.Papers);
        Assert.Equal(master.Calling, gift.ManualCraft);
        Assert.Equal(-2 - master.Id, gift.Hand);
        Assert.InRange(gift.ManualSkill, 1.15f, 1.4f);
        Assert.True(pupil.CraftSkill(master.Calling) > skillBefore + 0.12);

        // Ensure Keeping.Write / Keeping.Read round-trip preserves manual fields and apprenticeship state.
        int servedDay = pupil.ApprenticeServedDay;
        var frame = frames.Next();
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = frames, Shown = frame, You = pupil }));
        var backPupil = kept.You!;
        Assert.Equal(famId + 1, backPupil.ApprenticedToPlusOne);
        Assert.Equal(master.Calling, backPupil.ApprenticeCraft);
        Assert.Equal(3, backPupil.ApprenticeDays);
        Assert.Equal(servedDay, backPupil.ApprenticeServedDay);
        var backPaper = Assert.Single(backPupil.Papers);
        Assert.Equal(gift.ManualCraft, backPaper.ManualCraft);
        Assert.Equal(gift.ManualSkill, backPaper.ManualSkill, 4);

        // Verify the master's gifted manual can also be studied by another novice after handover.
        var other = kept.Land.Realm.Settle(100);
        Assert.True(kept.Land.Realm.HandPaper(backPupil, other, backPaper.Id));
        Assert.True(kept.Land.Realm.StudyManual(other, backPaper.Id).Done);
        Assert.True(other.CraftSkill(master.Calling) > Mastery.Least);
    }
}
