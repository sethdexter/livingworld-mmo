using LivingWorld.Sim;
using Xunit;

public class TradesSeen
{
    /// <summary>Whoever saws for a living is out in the yard at it for most of the day, where anybody who goes by can see them.</summary>
    [Fact]
    public void Sawyers_work_where_they_can_be_seen()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })) { HourSeconds = 600 }; frames.Skip(24 * World.DaysPerYear * 4); var r = frames.Realm; int seen = 0, hidden = 0;
        for (int d = 0; d < 12; d++)
        {
            for (int h = 0; h < 24; h++)
            {
                var f = frames.Next(); if (f.Hour is < 9 or > 15) continue;
                for (int i = 0; i < f.Count; i++)
                {
                    var w = f.Walkers[i]; var p = r.Souls[w.Id]; if (w.Job != Job.Sawyer || p.Clan >= 0 || !p.AtHome || r.Works.Any(x => x.Owner == p.Family && x.Plan == "sawmill")) continue;
                    if (w.At(0.5, out _, out _, out _)) { if (w.WorksAt(0.5)) seen++; } else if (w.Inside(0.5, 1 / 780.0, out var nook, out _) && nook.Works) hidden++;
                }
            }
            frames.Skip(24 * 3);
        }
        Assert.True(seen > 20 && seen > 4 * hidden, $"{seen} hours in the yard, {hidden} within doors");
    }
}
