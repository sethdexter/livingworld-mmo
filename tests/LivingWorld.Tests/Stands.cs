using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>
/// Somebody played who says they will stand with a place against the trolls coming for it is counted, and brings out those who would stand
/// by them. A place that would have kept out of the way then stands, if with them it would not be the first to give way.
/// </summary>
public class Stands
{
    [Fact]
    public void AVillageThatWouldHaveKeptOutOfTheWayStandsWithSomebodyPlayedAndRemembersWhetherTheyCame()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(4 * World.DaysPerYear);
        // Somebody who is looked after while nobody plays them, so that they are sound on the day.
        var who = r.Settle(0); who.Lodges = true; int kept = 0, back = 0, broken = 0, refused = 0;
        Term? Word(Settlement s, string id) => r.Terms(who, s.Id, Talk.March, s.Centre).FirstOrDefault(t => t.Id == $"{id}.{s.Id}");
        string? Agree(Settlement s, string id) { var swap = new Swap(); swap.Terms.Add($"{id}.{s.Id}"); return r.Trade(who, r.Terms(who, s.Id, Talk.March, s.Centre), swap); }
        Fight Fought(Settlement s, int day) => r.Fights.Last(x => x.Place == s.Id && x.Day == day && Map.Distance(x.At, s.Centre) < 1500);
        string Told(Settlement s, int from) => string.Join(" ", r.Events.Skip(from).Where(e => e.Kind == "raid" && e.Text.Contains($"fall on {s.Name}")).Select(e => e.Text));
        for (int d = r.Day; d < 12 * World.DaysPerYear && (kept == 0 || back == 0 || broken == 0 || refused == 0); d++)
        {
            Assert.False(r.RaidsAfoot && r.Places.All(s => r.RaidOn(s.Id) == null)); r.StepDay(); int day = r.Day, told = r.Events.Count;
            foreach (var s in r.Places)
            {
                if (r.RaidOn(s.Id) is not { Stand: 0 } on) continue; Assert.True(r.RaidsAfoot); Assert.False(r.StandsWith(who, s.Id)); int would = r.WouldStandWith(who, s.Id);
                var word = Word(s, "stand"); Assert.NotNull(word); Assert.Contains($"{on.Trolls} trolls", word!.Name); Assert.Null(Word(s, "standback")); int was = r.WordKept(s, who), not = r.WordBroken(s, who);
                if (would == 0)
                {
                    // Where even with them the place would be the first to give way, nobody takes their word for it and nothing changes.
                    if (refused++ > 0) continue; Assert.NotNull(word.No); Assert.NotNull(Agree(s, "stand")); Assert.False(r.StandsWith(who, s.Id)); Assert.Equal(0, r.RaidOn(s.Id)!.Stand); continue;
                }
                Assert.Null(word.No); Assert.True(would > on.TurnedOut || on.TurnedOut > 0, $"{s.Name}: {would} would stand where {on.TurnedOut} turned out");
                Assert.Null(Agree(s, "stand")); Assert.True(r.StandsWith(who, s.Id)); Assert.Equal(would, r.RaidOn(s.Id)!.Stand); Assert.Null(Word(s, "stand")); Assert.NotNull(Word(s, "standback"));
                if (kept == 0)
                {
                    // They are there at the hour: the place stands, and remembers that they came.
                    kept++; r.Drink(who, s.Centre); r.StepDay(); d++; var x = Fought(s, day - 1);
                    Assert.True(x.Defenders.Count >= on.TurnedOut && x.Defenders.Count > 0, $"{s.Name}: {x.Defenders.Count} stood"); Assert.Contains("a stranger with them", Told(s, told));
                    Assert.Equal(was + 1, r.WordKept(s, who)); Assert.Equal(not, r.WordBroken(s, who)); break;
                }
                if (back == 0)
                {
                    // They take their word back in time: people count again without them, and nothing is held against anybody.
                    back++; Assert.Null(Agree(s, "standback")); Assert.False(r.StandsWith(who, s.Id)); Assert.Equal(0, r.RaidOn(s.Id)!.Stand); r.StepDay(); d++;
                    Assert.Empty(Fought(s, day - 1).Defenders); Assert.Equal(was, r.WordKept(s, who)); Assert.Equal(not, r.WordBroken(s, who)); Assert.DoesNotContain("said they would", Told(s, told)); break;
                }
                // They are not there at the hour: those who came out for them see it, nobody stands, and it is remembered.
                broken++; double counted = r.WordCounts(s, who); r.StepDay(); d++; Assert.Empty(Fought(s, day - 1).Defenders); Assert.Contains("said they would stand with them is not there", Told(s, told));
                Assert.Equal(was, r.WordKept(s, who)); Assert.Equal(not + 1, r.WordBroken(s, who)); Assert.True(r.WordCounts(s, who) < counted); break;
            }
        }
        Assert.True(kept == 1 && back == 1 && broken == 1 && refused > 0, $"by year twelve: stood with them {kept}, word taken back {back}, word broken {broken}, refused {refused}");
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
