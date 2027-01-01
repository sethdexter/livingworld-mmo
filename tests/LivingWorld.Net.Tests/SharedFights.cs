using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;

public class SharedFights
{
    static T Of<T>(object from, string name) => (T)from.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(from)!;
    /// <summary>Two players in open country, a step and a half apart, the first with an axe in hand.</summary>
    internal static (Host Host, Visit A, Visit B, Visit[] Both, Settler Ann, Settler Bob) Pair(double apart = 1.5, Falls falls = Falls.Everything)
    {
        var host = new Host(new HostOptions { Port = 0, Years = 1, Falls = falls }); var a = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40)); var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => Met(host, a, b) && a.Stands.Purse != "", 40));
        var field = Field(host); Place(host, a, field); Place(host, b, new(field.X + apart, field.Y));
        host.Realm.Settlers[0].GiveArm(); host.Realm.Settlers[1].GiveArm();
        a.Do("arm"); Assert.True(Until(host, both, () => a.Stands.Arm == Arm.Axe && Mate(host, a, b) is { } m && Math.Abs(m.X - field.X - apart) < 0.03)); return (host, a, b, both, host.Realm.Settlers[0], host.Realm.Settlers[1]);
    }
    [Fact]
    public void ATreeOnePlayerFellsIsSeenToFallByAnother()
    {
        var (host, a, b, both, ann, _) = Pair(); using var _h = host; var at = a.At; var tree = new Point(at.X + 1, at.Y + 1); lock (Of<object>(host, "_gate")) host.Realm.Land.Trees[LivingWorld.Sim.Land.At(tree)] = 255;
        Point? seen = null; int own = 0; b.TreeFell += (t, _) => seen = t; a.TreeFell += (_, _) => own++; a.Do(FormattableString.Invariant($"tree:0.35:{tree.X}:{tree.Y}")); Assert.True(Until(host, both, () => a.Stands.Doing == Busy.Fell, 5));
        var beat = System.Diagnostics.Stopwatch.StartNew(); int n = 0; Assert.True(Until(host, both, () => { if (beat.Elapsed.TotalSeconds > n * 1.2) { n++; a.Do("cut:1"); } return seen != null; }, 20));
        Assert.True(Map.Distance(seen!.Value, tree) < 0.05); Assert.Equal(0, own); Assert.Equal(1, ann.Has(Ware.Log));
    }
    /// <summary>Open ground with nobody about but near enough to a village.</summary>
    internal static Point Field(Host host)
    {
        var now = Of<Frame>(host, "_now"); var c = host.Realm.Places.First(p => p.Living); bool Good(Point p) => !host.Realm.Land.Wet(p) && !Enumerable.Range(0, now.Count).Any(i => { now.Walkers[i].At(host.Clock.Part, out var q, out _, out _); return Map.Distance(p, q) < 60; });
        for (int i = 0; ; i++) { double r = 90 + i, t = i * 2.4; var p = new Point(c.Centre.X + r * Math.Cos(t), c.Centre.Y + r * Math.Sin(t)); if (Good(p)) return p; }
    }
    /// <summary>One of the land's own as a player has them.</summary>
    static Seen? Soul(Host host, Visit v, int id) => v.About.TryGetValue(host.NumberOfSoul(v.Me, id), out var s) ? s : null;
    internal static object Guest(Host host, Visit v) { foreach (var g in (System.Collections.IEnumerable)Of<object>(host, "_guests").GetType().GetProperty("Values")!.GetValue(Of<object>(host, "_guests"))!) if ((int)g.GetType().GetField("Id")!.GetValue(g)! == v.Me) return g; throw new Exception("not here"); }
    /// <summary>Puts somebody somewhere, turned to a spot if one is given: things are used by whoever faces them.</summary>
    internal static void Place(Host host, Visit v, Point at, Point look) { Place(host, v, at); Turn(host, v, look); }
    internal static void Turn(Host host, Visit v, Point look) { var g = Guest(host, v); var f = g.GetType(); var at = (Point)f.GetField("At")!.GetValue(g)!; f.GetField("Facing")!.SetValue(g, (float)Math.Atan2(look.Y - at.Y, look.X - at.X)); }
    internal static void Place(Host host, Visit v, Point at) => typeof(Host).GetMethod("Move", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(host, new[] { Guest(host, v), at });
    /// <summary>A door in a village. Whoever stands at one has somebody to speak to, as they have wherever anybody is about: a well tells nobody anything.</summary>
    internal static Point DoorIn(Realm r, int place) => r.Houses.First(h => h is { Household: >= 0, Stage: House.Finished } && r.Families[h.Household] is { Gone: false } f && f.Place == place).Pitch.Door;

    /// <summary>Whoever stands over somebody they struck down gives the finishing blow.</summary>
    static void Finish(Host host, Visit[] both, Visit a, Settler down) { Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("struck down"), 4)); a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Title == "Somebody struck down", 4)); a.Do($"finish:{host.Realm.Settlers.ToList().IndexOf(down)}"); Assert.True(Until(host, both, () => down.Finished > 0, Host.FinishTakes + 5)); a.Do("close"); }
    /// <summary>The minute or two somebody lies struck down, gone by at once.</summary>
    static void Rouse(Host host, Visit b) { lock (Of<object>(host, "_gate")) typeof(Host).GetMethod("Rise", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(host, new[] { Guest(host, b) }); }

    static Fray FrayOf(Host host, Visit v) { var g = Guest(host, v); var brawl = g.GetType().GetProperty("Brawl")?.GetValue(g) ?? g.GetType().GetField("Brawl")!.GetValue(g)!; return (Fray)(brawl.GetType().GetProperty("Fray")?.GetValue(brawl) ?? brawl.GetType().GetField("Fray")!.GetValue(brawl)!); }
    /// <summary>What somebody who has never fought does to another player with the axe.</summary>
    static readonly int Unskilled = (int)Math.Round((int)Math.Round(27 * Mastery.Harm(Mastery.Least)) * Duel.PersonTakes);

    /// <summary>Whoever springs from under a blow is not touched by it, and their own next blow is a heavy one. Nobody springs or strikes without breath.</summary>
    [Fact]
    public void ABlowCanBeSprungFromAndLeavesAnOpening()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var felt = new List<Blow>(); b.Felt += felt.Add; b.Do("arm"); Assert.True(Until(host, both, () => b.Stands.Arm == Arm.Axe));
        var spot = b.At; bool slipped = false;
        for (int i = 0; i < 12 && !slipped; i++)
        {
            // The server sees the spring a moment before the axe comes down.
            Place(host, b, new(a.At.X + 1.3, a.At.Y)); Until(host, both, () => b.Body.Breath > 0.95 && a.Body.Breath > 0.95, 4); var fray = FrayOf(host, a); int had = bob.Health;
            a.Strike(0); Assert.True(Until(host, both, () => fray.Swinging && fray.SwingPart > Combat.Of(Arm.Axe).LandsAt - 0.15, 3)); b.Spring(0); Until(host, both, () => !fray.Swinging, 2); slipped = felt.Contains(Blow.Slipped); if (slipped) Assert.Equal(had, bob.Health);
        }
        Assert.True(slipped); int was = ann.Health; b.Strike((float)Math.PI); Assert.True(Until(host, both, () => ann.Health < was, 3)); Assert.InRange(was - ann.Health, Math.Min(was, (int)(Unskilled * Combat.OpeningHarm) - 1), (int)(Unskilled * Combat.OpeningHarm) + 2);
        // One after another they are out of breath, and it comes back.
        for (int i = 0; i < 8; i++) { b.Spring((float)(i % 2 * Math.PI)); Until(host, both, () => false, 0.4); } Assert.True(b.Body.Breath < 0.6, $"{b.Body.Breath}"); Assert.True(Until(host, both, () => b.Body.Breath == 1, 6));
        Assert.True(bob.ArmSkill(Arm.Axe) > Mastery.Least);
    }

    [Fact]
    public void ABlowLandsWithinReachAndNowhereElse()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var felt = new List<Blow>(); b.Felt += felt.Add;
        b.Stand(b.At, 0, (float)Math.PI, Gait.Stand); a.Strike((float)Math.PI); Until(host, both, () => false, 1.2); Assert.Equal(100, bob.Health);       // the other way
        a.Strike(0); Assert.True(Until(host, both, () => bob.Health < 100, 3)); Assert.Equal(100 - Unskilled, bob.Health); Assert.True(Until(host, both, () => felt.Contains(Blow.Struck), 2));
        Wear(bob, 1); Until(host, both, () => false, 1); int had = bob.Health; for (int i = 0; i < 20; i++) a.Strike(0); Until(host, both, () => false, 0.8); Assert.Equal(had - Duel.Bruise, bob.Health);       // twenty clicks are one blow
        Place(host, b, new(b.At.X + 4, b.At.Y)); Until(host, both, () => false, 0.5); had = bob.Health; a.Strike(0); Until(host, both, () => false, 1.2); Assert.Equal(had, bob.Health); Assert.Equal(100, ann.Health);
    }

    /// <summary>Whoever strikes first has done a wrong, once for the whole fight. Whoever strikes back has not. A killing takes its place.</summary>
    [Fact]
    public void WhoeverStrikesFirstIsInTheWrongEvenIfNobodyDies()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var r = host.Realm; b.Do("arm"); Assert.True(Until(host, both, () => b.Stands.Arm == Arm.Axe)); Wear(bob, 3); Wear(ann, 3);
        a.Strike(0); Assert.True(Until(host, both, () => bob.Health < 100, 3)); var wrong = Assert.Single(r.Wrongs); Assert.Equal((CrimeKind.Blows, ann, bob), (wrong.Kind, wrong.By, wrong.Harmed)); Assert.True(wrong.HarmedSawFace); Assert.Equal(Justice.Fine[(int)CrimeKind.Blows], wrong.Fine);
        b.Strike((float)Math.PI); Assert.True(Until(host, both, () => ann.Health < 100, 3)); int had = bob.Health; Until(host, both, () => false, 1); a.Strike(0); Assert.True(Until(host, both, () => bob.Health < had, 3)); Assert.Same(wrong, Assert.Single(r.Wrongs));
        b.Do("mine"); Assert.True(Until(host, both, () => b.Page?.Lines.Any(l => l.Text.Contains("Somebody set about you") && l.Text.Contains("saw their face")) == true)); b.Do("close");
        // Beaten to death after all, it is one killing and no more, unless a village has heard of the blows already.
        Until(host, both, () => { a.Strike(0); return bob.Health <= 0; }, 30); Assert.Equal(CrimeKind.Blows, Assert.Single(r.Wrongs).Kind); Finish(host, both, a, bob); Assert.Equal(CrimeKind.Killing, Assert.Single(r.Wrongs).Kind);
        r.Wronged(CrimeKind.Blows, bob, ann, a.At, 0, new List<int>()); r.Wrongs[1].Complained.Add(0); r.Wronged(CrimeKind.Killing, bob, ann, a.At, 0, new List<int>()); Assert.Equal(3, r.Wrongs.Count);
    }

    /// <summary>A weapon meets the land's own people as it meets a player: it wounds, they run home, and it can be their death. There is no button that kills, and a child is not struck.</summary>
    [Fact]
    public void ATownspersonIsWoundedRunsHomeAndMayDieOfIt()
    {
        var (host, a, b, both, ann, _) = Pair(); using var _1 = host; using var x = a; using var y = b; var r = host.Realm; var now = Of<Frame>(host, "_now"); var told = new List<string>(); a.Told += told.Add; long all = r.CountCoins();
        var field = a.At; Place(host, b, new(field.X + 40, field.Y)); int Of1(Func<Soul, bool> so) => Enumerable.Range(0, now.Count).First(i => now.Walkers[i].Look is Look.Commoner or Look.Child && r.Souls[now.Walkers[i].Id] is { Alive: true, Clan: < 0, Family: >= 0 } p && so(p));
        void Stands(int i, Point at) => now.Walkers[i] = new Walker { Id = now.Walkers[i].Id, Look = now.Walkers[i].Look, Job = now.Walkers[i].Job, From = at, To = at, FallsAt = 2 };
        int c = Of1(p => p.Years(r.Day) is > 5 and < 10); var child = r.Souls[now.Walkers[c].Id]; double well = child.Health; Stands(c, new(field.X + 1.2, field.Y)); Of<Dictionary<Arm, double>>(ann, "Arms")[Arm.Axe] = 0.8; a.Strike(0); Until(host, both, () => false, 1.5); Assert.Equal(well, child.Health); Assert.Empty(r.Wrongs); Stands(c, new(field.X + 90, field.Y));
        // Not one of those who turn and fight: that is another test.
        int i = Of1(p => p.Years(r.Day) is > 20 and < 50 && p.Calling != Job.Guard && r.AnswerTo(ann, p.Id, 0, Arm.Axe, 0, field) != Answer.Fights && Map.Distance(r.HomeOf(r.Families[p.Family]), field) is > 40 and < 400); var one = r.Souls[now.Walkers[i].Id]; typeof(Soul).GetProperty("Health")?.SetValue(one, 1.0); typeof(Soul).GetField("Health")?.SetValue(one, 1.0); Stands(i, new(field.X + 1.2, field.Y));
        a.Do("use"); Assert.True(Until(host, both, () => a.Page != null, 5)); Assert.DoesNotContain(a.Page!.Lines, l => l.Knobs.Any(k => k.Id.StartsWith("kill"))); a.Do("close"); a.Strike(0); Assert.True(Until(host, both, () => one.Health < 1, 3)); Assert.Equal(1 - Math.Round(27 * Duel.PersonTakes) / 100, one.Health, 6);
        var wrong = Assert.Single(r.Wrongs); Assert.Equal((CrimeKind.Blows, one.Id, ann), (wrong.Kind, wrong.Victim, wrong.By)); Assert.True(Until(host, both, () => told.Any(t => t.Contains($"You have struck {one.Name}")), 3));
        Point Where() { now.Walkers[i].At(host.Clock.Part, out var p, out double _, out bool _); return p; } var home = r.HomeOf(r.Families[one.Family]); double far = Map.Distance(Where(), home); Until(host, both, () => false, 5); Assert.True(Map.Distance(Where(), home) < far - 8, $"{far:0} m from home, now {Map.Distance(Where(), home):0}: {string.Join(" / ", told)}"); Assert.True(Until(host, both, () => !now.Walkers[i].At(host.Clock.Part, out _, out _, out _), 60), "never went in");
        // Caught again and again, they die of it. It is one killing, and they lie where they fell.
        for (int n = 0; n < 12 && one.Alive; n++) { double had = one.Health; Stands(i, new(a.At.X + 1.2, a.At.Y)); a.Strike(0); Until(host, both, () => one.Health < had || !one.Alive, 3); Until(host, both, () => false, 1); }
        Assert.False(one.Alive); Assert.Equal(CrimeKind.Killing, Assert.Single(r.Wrongs).Kind); Assert.True(Until(host, both, () => told.Any(t => t.Contains($"{one.Name} is dead")), 3)); Assert.Equal(all, r.CountCoins()); Assert.True(now.Walkers[i].FallsAt <= 1);
    }

    /// <summary>A purse demanded is a purse given, or somebody running home, or a fight, as they are and as things stand. It is one robbery each time, and nobody is robbed with empty hands.</summary>
    [Fact]
    public void WhoeverIsRobbedAnswersAsTheyAre()
    {
        var (host, a, b, both, ann, _) = Pair(); using var _1 = host; using var x = a; using var y = b; var r = host.Realm; var now = Of<Frame>(host, "_now"); long all = r.CountCoins(); var told = new List<string>(); a.Told += told.Add; var field = a.At; Place(host, b, new(field.X + 200, field.Y)); var spot = new Point(field.X + 1.2, field.Y);
        var folk = Enumerable.Range(0, now.Count).Where(i => now.Walkers[i].Look == Look.Commoner && now.Walkers[i].Job != Job.Guard && r.Souls[now.Walkers[i].Id] is { Alive: true, Clan: < 0, Family: >= 0, Sick: false } p && p.Years(r.Day) is > 18 and < 55 && r.Families[p.Family].Coins > 200).ToArray(); foreach (int i in folk) r.Souls[now.Walkers[i].Id].Health = 1;
        void Stands(int i, Point at) => now.Walkers[i] = new Walker { Id = now.Walkers[i].Id, Look = Look.Commoner, Job = now.Walkers[i].Job, From = at, To = at, FallsAt = 2 }; bool Lives(int i) => Map.Distance(r.HomeOf(r.Families[r.Souls[now.Walkers[i].Id].Family]), field) is > 40 and < 550;      // whoever runs has to have somewhere to run to
        int Who(Answer so) => folk.First(i => (so != Answer.Runs || Lives(i)) && r.AnswerTo(ann, now.Walkers[i].Id, 0, Arm.Axe, 0, field) == so); var rivals = Of2<System.Collections.IDictionary>(Of2<object>(Guest(host, a), "Brawl"), "Rivals");
        void Asks(int i) { Stands(i, spot); int id = now.Walkers[i].Id; told.Clear(); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("speak to"), 5)); a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == $"rob:{id}" && k.Can)) == true, 5)); a.Do($"rob:{id}"); Assert.True(Until(host, both, () => told.Any(t => t.Contains(r.Souls[id].Name)), 4), string.Join(" / ", told)); }
        int pays = Who(Answer.Yields), runs = Who(Answer.Runs); long had = ann.Coins; Asks(pays); Assert.True(ann.Coins > had, told[0]); Assert.Contains("hands you", told[0]); var one = Assert.Single(r.Wrongs); Assert.Equal((CrimeKind.Robbery, now.Walkers[pays].Id, ann.Coins - had), (one.Kind, one.Victim, one.Value)); Assert.Empty(rivals); Assert.Null(a.Page);
        Stands(pays, new(field.X + 90, field.Y)); had = ann.Coins; Asks(runs); Assert.Equal(had, ann.Coins); Assert.Contains("runs for it", told[0]); Assert.Equal(2, r.Wrongs.Count); Assert.Equal(0, r.Wrongs[1].Value); Until(host, both, () => false, 3); now.Walkers[runs].At(host.Clock.Part, out var got, out _, out _); Assert.True(Map.Distance(got, spot) > 6);
        // With neighbours by, somebody who would not have fought alone does.
        int last = folk.First(i => i != pays && i != runs && r.AnswerTo(ann, now.Walkers[i].Id, 0, Arm.Axe, 0, field) != Answer.Fights && r.AnswerTo(ann, now.Walkers[i].Id, 5, Arm.Axe, 0, field) == Answer.Fights); Stands(runs, new(field.X + 90, field.Y)); int k = 0; foreach (int i in Enumerable.Range(0, now.Count).Where(i => i != last && i != pays && i != runs && now.Walkers[i].Look == Look.Commoner && now.Walkers[i].Job != Job.Guard && r.Souls[now.Walkers[i].Id] is { Alive: true, Clan: < 0, Family: >= 0 } p && p.Years(r.Day) > 18).Take(6)) { Stands(i, new(field.X + 8 * Math.Cos(k), field.Y + 8 * Math.Sin(k))); k++; } Assert.Equal(6, k);
        Asks(last); Assert.Contains("comes at you", told[0]); Assert.True(rivals.Count > 0); Assert.Equal(had, ann.Coins); Assert.True(Until(host, both, () => ann.Health < 100, 8)); Assert.Equal(all, r.CountCoins());
    }

    /// <summary>A guard who is struck needs no name to go by: they reel, come on, and take whoever did it. One who is after somebody can be struck too, and killed.</summary>
    [Fact]
    public void AGuardWhoIsStruckComesForWhoeverDidIt()
    {
        var (host, a, b, both, ann, _) = Pair(); using var _1 = host; using var x = a; using var y = b; var r = host.Realm; var now = Of<Frame>(host, "_now"); long all = r.CountCoins(); var felt = new List<Blow>(); a.Felt += felt.Add; var told = new List<string>(); a.Told += told.Add; var field = a.At; Place(host, b, new(field.X + 200, field.Y));
        int[] some = Enumerable.Range(0, now.Count).Where(i => now.Walkers[i].Look == Look.Commoner && r.Souls[now.Walkers[i].Id] is { Alive: true, Clan: < 0, Family: >= 0, Sick: false } p && p.Years(r.Day) is > 20 and < 50).Take(2).ToArray();
        void Guards(int i, Point at) { int id = now.Walkers[i].Id; r.Souls[id].Health = 1; typeof(Soul).GetField("Calling")?.SetValue(r.Souls[id], Job.Guard); typeof(Soul).GetProperty("Calling")?.SetValue(r.Souls[id], Job.Guard); now.Walkers[i] = new Walker { Id = id, Look = Look.Guard, Job = Job.Guard, From = at, To = at, FallsAt = 2 }; }
        var chasers = Of2<System.Collections.IDictionary>(Of2<object>(Guest(host, a), "Brawl"), "Chasers"); Guards(some[0], new(field.X + 2.1, field.Y)); var one = r.Souls[now.Walkers[some[0]].Id]; Until(host, both, () => false, 1.2); Assert.Empty(chasers);
        long had = ann.Coins; a.Strike(0); Assert.True(Until(host, both, () => one.Health < 1, 3), "missed");
        Assert.True(chasers.Contains(one.Id), "does not come"); Assert.True(Until(host, both, () => Soul(host, a, one.Id)?.Does == Does.Reel, 1), "does not reel"); Assert.True(Until(host, both, () => told.Any(t => t.Contains("have you")), 5), string.Join(" / ", told)); Assert.True(ann.Coins < had, string.Join(" / ", told)); Assert.Empty(r.Wrongs); Assert.Empty(chasers);
        // The next is killed while he is after them.
        Until(host, both, () => Of2<double>(Of2<object>(Guest(host, a), "Brawl"), "HeldUntil") <= 0, 40); Place(host, a, field); Until(host, both, () => false, 0.6); ann.Rest(100);
        // A fine is no leave to go on: the next blow is another wrong.
        Guards(some[0], new(field.X + 2.1, field.Y)); a.Strike(0); Assert.True(Until(host, both, () => one.Health < 1, 3)); Assert.Equal((CrimeKind.Blows, one.Id), (r.Wrongs.Single().Kind, r.Wrongs.Single().Victim)); Until(host, both, () => chasers.Count == 0, 5); Until(host, both, () => Of2<double>(Of2<object>(Guest(host, a), "Brawl"), "HeldUntil") <= 0, 60); Place(host, a, field); Until(host, both, () => false, 0.6); Guards(some[0], new(field.X + 90, field.Y)); Guards(some[1], new(field.X + 2.1, field.Y)); var two = r.Souls[now.Walkers[some[1]].Id]; a.Strike(0); Assert.True(Until(host, both, () => chasers.Contains(two.Id), 3));
        for (int n = 0; n < 14 && two.Alive; n++) { double was = two.Health; if (chasers.Contains(two.Id)) { var c = chasers[two.Id]!; c.GetType().GetField("At")!.SetValue(c, new Point(a.At.X + 2.1, a.At.Y)); c.GetType().GetField("ReelsUntil")!.SetValue(c, 1e9); } a.Strike(0); Until(host, both, () => two.Health < was || !two.Alive, 2); Until(host, both, () => false, 0.4); }
        Assert.False(two.Alive); Assert.False(chasers.Contains(two.Id)); Assert.Contains(r.Wrongs, w => w.Kind == CrimeKind.Killing && w.Victim == two.Id); Assert.True(Until(host, both, () => Soul(host, a, two.Id)?.Does == Does.Fall, 2)); Assert.Equal(all, r.CountCoins());
    }

    /// <summary>Among neighbours people do not take it: some of them turn on whoever does this, beat them down and hold them to answer for it. Nobody is robbed by it, and whoever gets away is let go.</summary>
    [Fact]
    public void ACrowdTurnsOnWhoeverStrikesOneOfThem()
    {
        var (host, a, b, both, ann, _) = Pair(); using var _1 = host; using var x = a; using var y = b; var r = host.Realm; var now = Of<Frame>(host, "_now"); var told = new List<string>(); a.Told += told.Add; long all = r.CountCoins(); var felt = new List<Blow>(); a.Felt += felt.Add; var field = a.At; Place(host, b, new(field.X + 200, field.Y));
        var folk = Enumerable.Range(0, now.Count).Where(i => now.Walkers[i].Look == Look.Commoner && now.Walkers[i].Job != Job.Guard && r.Souls[now.Walkers[i].Id] is { Alive: true, Clan: < 0, Family: >= 0, Sick: false } p && p.Years(r.Day) is > 18 and < 55 && Map.Distance(r.HomeOf(r.Families[p.Family]), field) < 500).Take(9).ToArray(); Assert.Equal(9, folk.Length);
        for (int k = 0; k < folk.Length; k++) { ref var w = ref now.Walkers[folk[k]]; r.Souls[w.Id].Health = 1; var at = k == 0 ? new Point(field.X + 1.2, field.Y) : new Point(field.X + 7 * Math.Cos(k), field.Y + 7 * Math.Sin(k)); w = new Walker { Id = w.Id, Look = w.Look, Job = w.Job, From = at, To = at, FallsAt = 2 }; }
        // The same person who would strike back here would not have done so alone, and whoever stands well with them has more leave.
        int one = now.Walkers[folk[0]].Id; int[] none = { }, hit = { one }; Assert.True(r.Spite(one, hit, none, 8, ann, Arm.Axe, 0, field) > r.Spite(one, hit, none, 0, ann, Arm.Axe, 0, field)); Assert.True(r.Spite(one, hit, none, 8, ann, Arm.Axe, 2, field) < r.Spite(one, hit, none, 8, ann, Arm.Axe, 0, field)); Assert.True(r.Spite(one, none, none, 8, ann, Arm.Axe, 0, field) < r.Spite(one, hit, none, 8, ann, Arm.Axe, 0, field));
        System.Collections.IDictionary Rivals() => Of2<System.Collections.IDictionary>(Of2<object>(Guest(host, a), "Brawl"), "Rivals");
        a.Strike(0); Assert.True(Until(host, both, () => Rivals().Count > 0, 4), string.Join(" / ", told)); Assert.InRange(Rivals().Count, 1, 3); int angry = Rivals().Keys.Cast<int>().First(); Assert.True(Until(host, both, () => ann.Health < 100 && felt.Contains(Blow.Struck), 8)); Assert.True(Until(host, both, () => told.Any(t => t.Contains("turns on you") || t.Contains("takes their side")), 3)); Assert.True(Until(host, both, () => Soul(host, a, angry) is { Figure: Figure.Woodcutter }, 3));
        // Out of their reach, they give it up.
        Place(host, a, new(field.X + 60, field.Y)); Assert.True(Until(host, both, () => Rivals().Count == 0, 3)); Assert.False(Rivals().Contains(angry)); Until(host, both, () => false, 0.5);
        // Back among them, and at it again, they are beaten down. It is no robbery: they keep what they carry but for the fine, and it is settled.
        ann.Take(Ware.Bread, 3); int bread = ann.Has(Ware.Bread); long had = ann.Coins; bool was = false; for (int n = 0; n < 40 && !was; n++)
        {
            for (int k = 0; k < folk.Length; k++) if (r.Souls[now.Walkers[folk[k]].Id].Alive && !Rivals().Contains(now.Walkers[folk[k]].Id)) { ref var w = ref now.Walkers[folk[k]]; var at = k == 0 ? new Point(a.At.X + 1.2, a.At.Y) : new Point(a.At.X + 6 * Math.Cos(k), a.At.Y + 6 * Math.Sin(k)); w = new Walker { Id = w.Id, Look = w.Look, Job = w.Job, From = at, To = at, FallsAt = 2 }; }
            if (Rivals().Count == 0) a.Strike(0); was = Until(host, both, () => felt.Contains(Blow.Down), 1.5);
        }
        Assert.True(was, $"still at {ann.Health}"); Assert.True(Until(host, both, () => told.Any(t => t.Contains("beaten you down")), 6)); Assert.True(ann.Coins < had); Assert.Equal(bread, ann.Has(Ware.Bread)); Assert.True(ann.Owns(Arm.Axe)); Assert.Empty(r.Spills); Assert.Empty(r.Wrongs); Assert.Equal(Combat.WakesWith, ann.Health); Assert.Empty(Rivals()); Assert.Equal(all, r.CountCoins());
    }
    static T Of2<T>(object from, string name) => (T)from.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(from)!;

    [Fact]
    public void AShieldTurnedToTheBlowTakesMostOfIt()
    {
        var (host, a, b, both, _, bob) = Pair(); using var h = host; using var x = a; using var y = b; typeof(Settler).GetMethod("Gain", BindingFlags.NonPublic | BindingFlags.Instance, new[] { typeof(Arm) })!.Invoke(bob, new object[] { Arm.SwordAndShield });
        b.Do("arm"); Assert.True(Until(host, both, () => b.Stands.Arm == Arm.SwordAndShield)); b.Guard(true); b.Stand(b.At, 0, (float)Math.PI, Gait.Stand);
        Assert.True(Until(host, both, () => Mate(host, a, b)?.Does == Does.Guard)); a.Strike(0); Assert.True(Until(host, both, () => bob.Health < 100, 3)); Assert.Equal(100 - (int)Math.Round(27 * Duel.PersonTakes * Combat.ShieldLets), bob.Health); Until(host, both, () => false, 1); Assert.True(Until(host, both, () => Mate(host, a, b)?.Does == Does.Stand, 14)); b.Guard(false); Assert.True(Until(host, both, () => b.Body.Breath > 0.5, 6));       // held up, it wears its holder out
    }

    [Theory, InlineData(Falls.Everything), InlineData(Falls.Goods), InlineData(Falls.Nothing)]
    public void TheDeadDropWhatTheRuleSaysAndItIsTakenOnce(Falls falls)
    {
        var (host, a, b, both, ann, bob) = Pair(falls: falls); using var _ = host; using var x = a; using var y = b; bob.Take(Ware.Bread, 7); long all = host.Realm.CountCoins(), hers = ann.Coins, his = bob.Coins; var spot = b.At; var told = new List<string>(); a.Told += told.Add; Point? put = null;
        Until(host, both, () => { a.Strike(0); return bob.Health <= 0; }, 15); Assert.Equal(0, bob.Health); b.Put += p => put = p;
        // Down is not dead: nothing lies there until whoever stands over them finishes it.
        Assert.Empty(host.Realm.Spills); Finish(host, both, a, bob);
        if (falls == Falls.Nothing) { Assert.Empty(host.Realm.Spills); Assert.Equal(his, bob.Coins); }
        else { var s = Assert.Single(host.Realm.Spills); Assert.Equal(his, s.Coins); Assert.Equal(7, s.Has(Ware.Bread)); Assert.Equal(0, bob.Coins); Assert.Equal(falls == Falls.Goods, bob.Owns(Arm.Axe)); Assert.Equal(falls == Falls.Everything, bob.InRags); }
        Assert.Equal(all, host.Realm.CountCoins()); Assert.Contains(host.Realm.Wrongs, w => w.Kind == CrimeKind.Killing && w.By == ann && w.Harmed == bob);
        Assert.True(Until(host, both, () => put != null, 8)); Assert.Equal(Combat.WakesWith, bob.Health); Assert.True(Map.Distance(put!.Value, spot) > 20);
        if (falls == Falls.Nothing) return;
        Place(host, a, spot); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("not yours") && a.Things.Length > 0)); a.Do("use"); a.Do("use"); Assert.True(Until(host, both, () => ann.Coins == hers + his)); Assert.Equal(7, ann.Has(Ware.Bread)); Assert.Contains(host.Realm.Wrongs, w => w.Kind == CrimeKind.Theft && w.Harmed == bob);
        a.Do("use"); Until(host, both, () => false, 0.6); Assert.Equal(hers + his, ann.Coins); Assert.Equal(all, host.Realm.CountCoins());
        // Whoever is taken for it pays it back to the one it was taken from.
        var guard = host.Realm.Wrongs[0].Place; foreach (var w in host.Realm.Wrongs) w.Named.Add(guard); host.Realm.Arrest(ann, guard); Assert.Equal(all, host.Realm.CountCoins()); Assert.True(bob.Coins > 0);
    }

    /// <summary>Struck down by another player, they lie there with all they have. The winner takes what they choose, or leaves them, and they come round where they fell with a wound.</summary>
    [Fact]
    public void StruckDownIsNotDeadAndTheWinnerTakesWhatTheyChoose()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; bob.Take(Ware.Bread, 7); long hers = ann.Coins, his = bob.Coins; var spot = b.At; Point? put = null; var told = new List<string>(); b.Told += told.Add;
        Until(host, both, () => { a.Strike(0); return bob.Health <= 0; }, 15); Assert.Equal(0, bob.Health); b.Put += p => put = p; Assert.Empty(host.Realm.Spills); Assert.Equal(his, bob.Coins); Assert.Equal(Realm.WoundDays, host.Realm.WoundLeft(bob));
        Assert.DoesNotContain(host.Realm.Wrongs, w => w.Kind == CrimeKind.Killing); Assert.True(Until(host, both, () => told.Any(t => t.Contains("crawl")), 3));
        Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("struck down"), 4)); a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Title == "Somebody struck down", 4));
        a.Do($"fleece:{host.Realm.Settlers.ToList().IndexOf(bob)}:purse"); Assert.True(Until(host, both, () => ann.Coins == hers + his, 4)); Assert.Equal(0, bob.Coins); Assert.Equal(7, bob.Has(Ware.Bread)); Assert.True(bob.Owns(Arm.Axe));
        Assert.Contains(host.Realm.Wrongs, w => w.Kind == CrimeKind.Theft && w.By == ann && w.Harmed == bob); Assert.True(Until(host, both, () => told.Any(t => t.Contains("purse")), 3));
        // Still lying there well after the dead used to wake, then up again on the same spot.
        Until(host, both, () => false, Duel.Dark + 2); Assert.Null(put); Assert.Equal(0, bob.Health);
        Rouse(host, b);
        Assert.True(Until(host, both, () => put != null, 4)); Assert.True(Map.Distance(put!.Value, spot) < 3); Assert.True(bob.Health > 0); Assert.Equal(0, bob.Finished); Assert.Equal(0, host.Realm.NearDeaths); Assert.Empty(host.Realm.WouldHaveDied);
    }

    [Fact]
    public void AWeaponBroughtUpJustInTimeTurnsABlowAsideAndHeldUpItDoesNot()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; b.Do("arm"); Assert.True(Until(host, both, () => b.Stands.Arm == Arm.Axe)); var fray = FrayOf(host, a); var felt = new List<Blow>(); b.Felt += felt.Add;
        b.Stand(b.At, 0, (float)Math.PI, Gait.Stand); Until(host, both, () => false, 0.3); a.Strike(0); Assert.True(Until(host, both, () => fray.Swinging && fray.SwingPart > Combat.Of(Arm.Axe).LandsAt - 0.2, 3)); b.Guard(true); Assert.True(Until(host, both, () => felt.Contains(Blow.Caught), 2)); Assert.Equal(100, bob.Health);
        // Still held up a second later, it stops nothing.
        Until(host, both, () => false, 1.5); a.Strike(0); Assert.True(Until(host, both, () => bob.Health < 100, 3));
    }

    [Fact]
    public void TwoArrowsFromALongBowPutDownSomebodyFarOff()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; typeof(Settler).GetMethod("Gain", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public, new[] { typeof(Arm) })!.Invoke(ann, new object[] { Arm.Longbow });
        for (int i = 0; i < 8 && a.Stands.Arm != Arm.Longbow; i++) { var had = a.Stands.Arm; a.Do("arm"); Until(host, both, () => a.Stands.Arm != had, 2); } Until(host, both, () => false, 0.5); Assert.Equal(Arm.Longbow, a.Stands.Arm); Place(host, b, new(a.At.X + 6, a.At.Y)); Until(host, both, () => false, 0.5);
        // With an empty quiver nothing flies. With one arrow, one does.
        a.Strike(0); Until(host, both, () => false, 2.5); Assert.Equal(100, bob.Health); typeof(Settler).GetProperty("Arrows")!.SetValue(ann, 2);
        int arrows = 0, was = bob.Health; Assert.True(Until(host, both, () => { a.Strike(0); if (bob.Health < was) { arrows++; was = bob.Health; } return bob.Health <= 0; }, 20)); Assert.Equal(2, arrows); Assert.Equal(0, ann.Arrows);
    }

    [Fact]
    public void AnArrowLodgesSlowsAndLeftUnboundCostsTheLimb()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var realm = host.Realm; var gain = typeof(Settler).GetMethod("Gain", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public, new[] { typeof(Arm) })!;
        gain.Invoke(ann, new object[] { Arm.Bow }); typeof(Settler).GetProperty("Arrows")!.SetValue(ann, 20); for (int i = 0; i < 8 && a.Stands.Arm != Arm.Bow; i++) { var had = a.Stands.Arm; a.Do("arm"); Until(host, both, () => a.Stands.Arm != had, 2); } Until(host, both, () => false, 0.5); Assert.Equal(Arm.Bow, a.Stands.Arm);
        Place(host, b, new(a.At.X + 6, a.At.Y)); Until(host, both, () => false, 0.5); float pace = b.Stands.Swifter;
        // One arrow from the short bow hurts little and slows for a few seconds.
        Assert.True(Until(host, both, () => { a.Strike(0); return bob.Health < 100; }, 6)); Assert.True(bob.Health > 60); Assert.True(Until(host, both, () => b.Stands.Swifter < pace - 0.2f, 2)); Assert.True(Until(host, both, () => b.Stands.Swifter > pace - 0.05f, Duel.SlowedFor + 3));
        // Enough of them put somebody down with an arrow in them, which bleeds, and after three nights unbound takes the limb.
        Assert.True(Until(host, both, () => { a.Strike(0); return bob.Health <= 0; }, 30)); Assert.Equal(Wound.Arrow, bob.Sore); Assert.True(bob.Bleeds); Assert.Contains("arrow", realm.BodyInWords(bob));
        var bleed = typeof(Realm).GetMethod("Bleed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!; lock (Of<object>(host, "_gate")) for (int i = 0; i < Realm.RotsIn; i++) bleed.Invoke(realm, new object[] { bob });
        Assert.Equal(1, bob.LostLimbs); Assert.False(bob.Bleeds); Assert.True(realm.Hampered(bob) >= Realm.LimbSlows);
        // The lost limb is told to them and to whoever sees them, and the archer's quiver to the archer.
        Assert.True(Until(host, both, () => b.Stands.Limbs == 1 && a.About.Values.Any(q => q.Limbs == 1), 3)); Assert.Equal(ann.Arrows, a.Stands.Arrows);
    }

    [Fact]
    public void AGuardsMailTakesTwoBlowsAndAVillagerIsBeatenBeforeTheyAreKilled()
    {
        var realm = new Realm(new RealmOptions { Seed = 3, Trolls = false }); realm.RunDays(200); var who = realm.Settle(50_000); int guard = realm.Souls.FindIndex(s => s.Alive && s.Calling == Job.Guard), other = realm.Souls.FindIndex(s => s.Alive && s.Family >= 0 && s.Clan < 0 && s.Calling != Job.Guard && s.Health >= 1);
        if (guard >= 0) { Assert.True(realm.GuardArmourTakes(guard)); Assert.True(realm.GuardArmourTakes(guard)); Assert.False(realm.GuardArmourTakes(guard)); } Assert.False(realm.GuardArmourTakes(other));
        var beats = typeof(Realm).GetMethod("Beats", BindingFlags.NonPublic | BindingFlags.Instance)!; var none = new List<int>();
        var first = ((bool Died, Deed? Deed))beats.Invoke(realm, new object[] { who, other, 92, true, none })!; var second = ((bool Died, Deed? Deed))beats.Invoke(realm, new object[] { who, other, 92, false, none })!;
        Assert.False(first.Died); Assert.False(second.Died); Assert.Equal(Realm.BeatenDown, realm.Souls[other].Health); Assert.True((((bool Died, Deed? Deed))beats.Invoke(realm, new object[] { who, other, 92, false, none })!).Died);
    }

    [Fact]
    public void ABlowFromBehindPutsThemDownAtOnceAndAPurseIsLiftedFromBehindOnly()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; long his = bob.Coins, hers = ann.Coins; int id = b.Me; var said = new List<string>(); a.Told += said.Add;
        // Facing her, his purse is safe. With his back to her it can be tried for: a few coins or a fumble, never all of it.
        b.Stand(b.At, 0, (float)Math.PI, Gait.Stand); Until(host, both, () => false, 0.5); a.Do("use"); Until(host, both, () => a.Page != null, 3); a.Do($"pick:{id}"); Until(host, both, () => false, 0.5); a.Do("close"); Assert.Equal(his, bob.Coins); Assert.Equal(0, ann.Liftings);
        b.Stand(b.At, 0, 0, Gait.Stand); Until(host, both, () => false, 0.5); a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Text.Contains("purse hangs")) == true, 3), a.Page?.Title); a.Do($"pick:{id}"); Assert.True(Until(host, both, () => ann.Liftings == 1, 3), string.Join(" / ", said));
        Assert.InRange(bob.Coins, his - Realm.LiftsAtMost, his);
        // The spear's one blow would not put him down from the front. From behind, unseen, it does.
        a.Do("close"); Until(host, both, () => false, 0.5); a.Strike(0); Assert.True(Until(host, both, () => bob.Health <= 0, 4));
    }

    [Fact]
    public void SneakingAndCrouchingAreTwoThingsAndEachIsSeen()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var guest = Guest(host, a); var deals = (Dealings)(guest.GetType().GetField("Deals")?.GetValue(guest) ?? guest.GetType().GetProperty("Deals")!.GetValue(guest))!;
        foreach (var (gait, does, tread, low) in new[] { (Gait.Sneak, Does.Sneak, Stir.Soft, false), (Gait.Crouch, Does.Creep, Stir.Plain, true), (Gait.Creep, Does.Creep, Stir.Soft, true), (Gait.Stand, Does.Stand, Stir.Plain, false) })
            Assert.True(Until(host, both, () => { a.Stand(a.At, 0, 0, gait); return Mate(host, b, a)?.Does == does && deals.Tread == tread && deals.Low == low; }, 4), $"{gait}: seen {Mate(host, b, a)?.Does}, {deals.Tread}, low {deals.Low}");
    }

    [Fact]
    public void WhoeverSeesSomebodyCreepingAsksThenCallsOutAndIsOnTheirGuard()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var r = host.Realm; var now = Of<Frame>(host, "_now"); var heard = new List<(int Loud, string Text)>(); a.Spoke += (who, loud, text) => heard.Add((loud, text));
        int i = Enumerable.Range(0, now.Count).First(n => now.Walkers[n].Look == Look.Commoner && r.Souls[now.Walkers[n].Id] is { Alive: true, Clan: < 0, Family: >= 0 } p && p.Years(r.Day) > 20); var field = a.At;
        lock (Of<object>(host, "_gate")) now.Walkers[i] = new Walker { Id = now.Walkers[i].Id, Look = now.Walkers[i].Look, Job = now.Walkers[i].Job, From = new(field.X - 5, field.Y), To = new(field.X - 5, field.Y), FallsAt = 2 };      // stands looking along +X, at them
        int j = Enumerable.Range(0, now.Count).First(n => n != i && now.Walkers[n].Look == Look.Commoner && r.Souls[now.Walkers[n].Id] is { Alive: true, Clan: < 0, Family: >= 0 }); lock (Of<object>(host, "_gate")) now.Walkers[j] = new Walker { Id = now.Walkers[j].Id, Look = Look.Guard, Job = Job.Guard, From = new(field.X - 25, field.Y + 10), To = new(field.X - 25, field.Y + 10), FallsAt = 2 };
        var guest = Guest(host, a); var deals = (Dealings)(guest.GetType().GetField("Deals")?.GetValue(guest) ?? guest.GetType().GetProperty("Deals")!.GetValue(guest))!; bool day = host.Clock.Hour is >= 7 and < 19;
        Until(host, both, () => { a.Stand(a.At, 0, 0, Gait.Creep); return heard.Count >= 2 || !day && heard.Count >= 1; }, 14);
        Assert.Contains(a.About.Values, q => q.Figure == LivingWorld.Net.Figure.Guard && q.Armour == (byte)Armour.Mail);      // a guard of the land is seen in mail
        if (!day) return;      // by night somebody low is not seen from five metres
        Assert.Equal(1, heard[0].Loud); Assert.Contains("Who's there", heard[0].Text); Assert.Equal(2, heard[1].Loud); Assert.Contains(now.Walkers[i].Id, deals.Watched); Assert.Contains(now.Walkers[i].Id, deals.Saw());
        var brawl = guest.GetType().GetField("Brawl")!.GetValue(guest)!; Assert.True(((System.Collections.IDictionary)brawl.GetType().GetField("Chasers")!.GetValue(brawl)!).Contains(now.Walkers[j].Id));      // the guard in earshot comes to look
    }

    [Fact]
    public void WhatIsTypedAfterWriteIsAPaperAndCanBeHandedOver()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; a.Say("/write Nothing to write on."); Until(host, both, () => false, 1); Assert.Empty(ann.Papers); Assert.Equal(Palm.Nothing, a.Stands.Shows);       // with no cloth nothing is written, and nothing is seen in the hand
        ann.Take(Ware.Cloth, 1); a.Say("/write Bearer may pass the gate."); Assert.True(Until(host, both, () => ann.Papers.Count == 1, 4)); Assert.Equal(0, ann.Has(Ware.Cloth));
        // The sheet is seen in the writer's hand for a moment, by them and by whoever stands by.
        Assert.True(Until(host, both, () => a.Stands.Shows == Palm.Paper && b.About.Values.Any(q => q.Shows == Palm.Paper), 2)); Assert.True(Until(host, both, () => a.Stands.Shows == Palm.Nothing && b.About.Values.All(q => q.Shows == Palm.Nothing), 8));
        Assert.True(Until(host, both, () => a.Stands.Prompt != "", 4)); a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id.StartsWith("givepaper:")) == true, 4), a.Page?.Title);
        a.Do($"givepaper:{b.Me}:{ann.Papers[0].Id}"); Assert.True(Until(host, both, () => bob.Papers.Count == 1 && ann.Papers.Count == 0, 4)); Assert.Contains("pass the gate", host.Realm.Reads(bob, bob.Papers[0]));
    }

    [Fact]
    public void ANoticeBoardIsReadAndPinnedToWhereItStands()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var r = host.Realm; var place = r.Places.First(s => s.Living);
        // A frightened place with a guard and something in its chest puts one up. Here it is moved to where she stands.
        var g = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0 } && r.Families[p.Family].Place == place.Id && p.Years(r.Day) > 20); var calling = typeof(Soul).GetMember("Calling")[0]; if (calling is System.Reflection.PropertyInfo prop) prop.SetValue(g, Job.Guard); else ((System.Reflection.FieldInfo)calling).SetValue(g, Job.Guard);
        place.Dread = 0.9; place.Treasury += 100000; typeof(Realm).GetMethod("PutsUpABoard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(r, new object[] { place });
        var board = r.Works.First(w => w.Plan == Realm.NoticeBoard && w.Settlement == place.Id); board.Place = new Plot(new Point(a.At.X - 1.5, a.At.Y), 0, 0); a.Stand(a.At, 0, (float)Math.PI, Gait.Stand); ann.Take(Ware.Cloth, 1); a.Say("/write Lost: one grey mare.");
        Assert.True(Until(host, both, () => ann.Papers.Count == 1 && a.Stands.Prompt.Contains("notice board"), 4), a.Stands.Prompt); a.Do("use");
        Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Text.Contains("toll")) == true && a.Page.Lines.SelectMany(l => l.Knobs).Any(k => k.Id.StartsWith("pin:")), 4), a.Page?.Title);
        // Pinned up, it is off her and on the board, and she is seen with the sheet in her hand as she does it.
        int paper = ann.Papers[0].Id; a.Do($"pin:{board.Id}:{paper}"); Assert.True(Until(host, both, () => ann.Papers.Count == 0 && board.Pinned.Count == 1 && b.About.Values.Any(q => q.Shows == Palm.Paper), 4));
        Assert.True(Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == $"unpin:{board.Id}:{paper}") == true, 4)); a.Do($"unpin:{board.Id}:{paper}"); Assert.True(Until(host, both, () => ann.Papers.Count == 1 && board.Pinned.Count == 0, 4));
    }

    [Fact]
    public void SomebodyBoundComesRoundHeldAndWorksFree()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; ann.Take(Ware.Cloth, 1); var told = new List<string>(); b.Told += told.Add; b.Stand(b.At, 0, (float)Math.PI, Gait.Stand);
        Until(host, both, () => { a.Strike(0); return bob.Health <= 0; }, 15); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("struck down"), 4)); a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Title == "Somebody struck down", 4));
        a.Do($"tie:{host.Realm.Settlers.ToList().IndexOf(bob)}"); Assert.True(Until(host, both, () => told.Any(t => t.Contains("binds your hands")), 3)); Assert.Equal(0, ann.Has(Ware.Cloth)); Rouse(host, b);
        Assert.True(Until(host, both, () => told.Any(t => t.Contains("bound hand and foot")), 4)); var brawl = Guest(host, b).GetType().GetField("Brawl")!.GetValue(Guest(host, b))!; var until = brawl.GetType().GetField("HeldUntil")!;
        Assert.True((double)until.GetValue(brawl)! > 0); Assert.True(Until(host, both, () => a.Stands.Prompt != "", 4)); a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == $"loose:{b.Me}") == true, 4), a.Page?.Title);
        a.Do($"loose:{b.Me}"); Assert.True(Until(host, both, () => told.Any(t => t.Contains("cuts you loose")), 4)); Assert.Equal(0.0, (double)until.GetValue(brawl)!);
    }

    static void Wear(Settler who, int blows) { typeof(Settler).GetProperty("Armour")!.SetValue(who, (Armour)blows); typeof(Settler).GetProperty("ArmourLeft")!.SetValue(who, blows); }

    [Fact]
    public void ArmourBuysABlowAndWhatPutsSomebodyDownLeavesItsOwnWound()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var realm = host.Realm;
        Wear(bob, 1);
        // The jack takes the first blow, and is the worse for it.
        Assert.True(Until(host, both, () => { a.Strike(0); return bob.Health < 100; }, 15)); Assert.Equal(100 - Duel.Bruise, bob.Health); Assert.Equal(0, bob.ArmourLeft); Assert.NotNull(realm.WhyNoMending(bob, b.At));
        // After that an axe has them down in two, with a cut that bleeds until it is bound.
        int blows = 0, was = bob.Health; Assert.True(Until(host, both, () => { a.Strike(0); if (bob.Health < was) { blows++; was = bob.Health; } return bob.Health <= 0; }, 20)); Assert.Equal(2, blows);
        Assert.True(bob.Bleeds); Assert.Equal(Wound.Cut, bob.Sore); Assert.Contains("bleeding", realm.BodyInWords(bob)); bob.Take(Ware.Herb, 1); Rouse(host, b); Until(host, both, () => bob.Health > 0, 4); Assert.True(realm.Bind(bob)); Assert.False(bob.Bleeds);
    }

    [Fact]
    public void WhoeverBeganItHasNoClaimAndNobodyGetsAwayByLeaving()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; b.Do("arm"); Assert.True(Until(host, both, () => b.Stands.Arm == Arm.Axe));
        b.Strike((float)Math.PI); Assert.True(Until(host, both, () => ann.Health < 100, 3)); a.Strike(0); Assert.True(Until(host, both, () => bob.Health < 100, 3));
        int number = Mate(host, a, b)!.Value.Id; b.Dispose(); Assert.True(Until(host, new[] { a }, () => !a.About.ContainsKey(number))); var s = Assert.Single(host.Realm.Spills); Assert.True(s.Free); var first = Assert.Single(host.Realm.Wrongs); Assert.Equal((CrimeKind.Blows, bob), (first.Kind, first.By));       // their own first blow, and nothing against whoever killed them
        Assert.Equal(0, bob.Coins);
    }

    [Fact]
    public void ATrollComesForAPlayerAndCanBeKilledByTwo()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; b.Do("arm"); Assert.True(Until(host, both, () => b.Stands.Arm == Arm.Axe)); var now = Of<Frame>(host, "_now"); var troll = host.Realm.Souls.First(p => p.Alive && p.Clan >= 0);
        var at = new Point(a.At.X, a.At.Y + 3); int i = Enumerable.Range(0, now.Count).FirstOrDefault(i => now.Walkers[i].Id == troll.Id, 0); now.Walkers[i] = new Walker { Id = troll.Id, Look = Look.TrollWarrior, Job = Job.Warrior, From = at, To = at, FallsAt = 2 };
        Assert.True(Until(host, both, () => Soul(host, a, troll.Id)?.Figure == Figure.TrollWarrior && Soul(host, b, troll.Id) != null, 5));
        // Both strike at wherever it is. They are kept on their feet, since this is about the troll.
        Until(host, both, () => { ann.Restore(100); bob.Restore(100); foreach (var v in both) if (Soul(host, v, troll.Id) is { } m) v.Strike((float)Math.Atan2(m.Y - v.At.Y, m.X - v.At.X)); return !troll.Alive; }, 25);
        Assert.False(troll.Alive); Assert.Equal(1, ann.Trophies + bob.Trophies); Assert.True(Until(host, both, () => Soul(host, a, troll.Id)?.Does == Does.Fall, 5));
    }

    [Fact]
    public void TwoPlayersHandThingsOverAndBuyAtEachOthersStalls()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; ann.Take(Ware.Bread, 9); long all = host.Realm.CountCoins(), hers = ann.Coins; Turn(host, b, a.At);
        Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("speak to whoever"))); a.Do("use"); Assert.True(Until(host, both, () => a.Page != null)); Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("speak to whoever"))); b.Do("use"); Assert.True(Until(host, both, () => b.Page?.Box != null));
        bob.Take(Ware.Log, 2); a.Do($"put:{(int)Ware.Bread}:5"); a.Do("coins:100"); b.Do($"put:{(int)Ware.Log}:2"); Assert.True(Until(host, both, () => a.Page?.Box is { Can: true } x && x.Theirs.Any(g => g.What == Ware.Log && g.Put == 2) && b.Page?.Box is { TheirCoins: 100 } y && y.Theirs.Any(g => g.Put == 5)));
        // One alone settles nothing, and a change undoes it: nobody is held to what they did not see.
        a.Do($"shake:{a.Page!.Box!.Stamp}"); Assert.True(Until(host, both, () => b.Page!.Box!.TheyShook)); int seen = b.Page!.Box!.Stamp; Assert.Equal(hers, ann.Coins); a.Do("coins:40"); Assert.True(Until(host, both, () => b.Page!.Box is { TheirCoins: 40, TheyShook: false })); b.Do($"shake:{seen}"); Until(host, both, () => false, 0.5); Assert.Equal(hers, ann.Coins); Assert.False(b.Page!.Box!.Shook);
        a.Do("coins:100"); Assert.True(Until(host, both, () => b.Page!.Box!.TheirCoins == 100)); b.Do($"shake:{b.Page!.Box!.Stamp}"); Assert.True(Until(host, both, () => a.Page!.Box!.TheyShook)); a.Do($"shake:{a.Page!.Box!.Stamp}");
        Assert.True(Until(host, both, () => bob.Has(Ware.Bread) == 5 && ann.Coins == hers - 100)); Assert.Equal(2, ann.Has(Ware.Log)); Assert.Equal(0, bob.Has(Ware.Log)); Assert.Equal(4, ann.Has(Ware.Bread)); Assert.Equal(all, host.Realm.CountCoins());
        // The other walks off, and the page with them.
        Place(host, b, new(b.At.X + 30, b.At.Y)); Assert.True(Until(host, both, () => a.Page == null)); a.Do("coins:100"); a.Do("shake:0"); Until(host, both, () => false, 0.6); Assert.Equal(hers - 100, ann.Coins);
        // A stall of the first one's, with somebody to mind it.
        var realm = host.Realm; var town = realm.Places.First(p => p.Living && p.Market.Seat == p.Id && p.Families.Count > 3); town.Dread = 0; ann.Take(Ware.Plank, Realm.StallPlanks); var stall = realm.OpenBooth(ann, town.Id); Assert.NotNull(stall); Assert.True(realm.HireClerk(stall!)); realm.Shelve(stall!, Ware.Bread, 4); realm.SetAsk(stall!, Ware.Bread, 7);
        var now = Of<Frame>(host, "_now"); now.Counters = now.Counters.Append(new Counter(town.Centre, 0, Ware.Bread, -1 - stall!.Id)).ToArray(); Place(host, b, new(town.Centre.X + 1, town.Centre.Y)); long his = bob.Coins; all = realm.CountCoins();
        // With nobody standing at it the stall cannot be used; then its clerk is stood behind it.
        void Page() { var d = Guest(host, b).GetType().GetField("Deals")!.GetValue(Guest(host, b))!; d.GetType().GetField("_page", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(d, $"booth:{stall.Id}"); }
        now.Count = 0; Until(host, both, () => false, 0.4); Page(); Assert.True(Until(host, both, () => b.Page is { Box: null } p && p.Note == "Nobody is standing at it."));
        now.Walkers = new[] { new Walker { Id = stall.Clerk, From = town.Centre, To = town.Centre } }; now.Count = 1; b.Do("close");
        // Whatever else is nearer by the well, the stall's own page is what is wanted here.
        Until(host, both, () => false, 0.4); var deals = Guest(host, b).GetType().GetField("Deals")!.GetValue(Guest(host, b))!; deals.GetType().GetField("_page", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(deals, $"booth:{stall.Id}");
        Assert.True(Until(host, both, () => b.Page?.Box?.Theirs.Any(g => g.What == Ware.Bread) == true)); b.Do($"lift:{(int)Ware.Bread}:1"); b.Do("even"); Assert.True(Until(host, both, () => b.Page?.Box is { Can: true, Coins: 7 })); b.Do($"shake:{b.Page!.Box!.Stamp}"); Assert.True(Until(host, both, () => bob.Coins == his - 7)); Assert.Equal(6, bob.Has(Ware.Bread)); Assert.Equal(3, stall.Has(Ware.Bread)); Assert.Equal(all, realm.CountCoins());
    }

    /// <summary>News that comes in the same moment as the answer to something they did themselves is not lost for it.</summary>
    [Fact]
    public void NewsIsNotLostToAnAnswer()
    {
        var (host, a, b, both, _, _) = Pair(); using var h = host; using var x = a; using var y = b; var told = new List<string>(); a.Told += told.Add; var deals = (Dealings)Guest(host, a).GetType().GetField("Deals")!.GetValue(Guest(host, a))!;
        deals.Say("Your house is on fire."); deals.Do("nonsense", 0); deals.Say("So is the barn."); Assert.True(Until(host, both, () => told.Any(t => t.Contains("on fire") && t.Contains("barn") && t.Contains("That has changed."))), string.Join(" / ", told));
    }

    /// <summary>The one who was wronged calls it settled, face to face. Who was under a hood they learn only if that one owns up.</summary>
    [Fact]
    public void WhoeverWasWrongedCallsItSettledFaceToFace()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var realm = host.Realm; var told = new List<string>(); a.Told += told.Add; bool Says(Visit v, string what) => v.Page?.Lines.Any(l => l.Text.Contains(what)) == true; string? On(Visit v, string id) => v.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Id.StartsWith(id) && k.Can).Id;
        void Opens(Visit v) { v.Do("close"); Turn(host, v, v == a ? b.At : a.At); Until(host, both, () => false, 0.4); v.Do("use"); Assert.True(Until(host, both, () => v.Page?.Title == "Somebody stands before you"), v.Stands.Prompt); }
        void Hood(bool up) => typeof(Settler).GetProperty("Hooded")!.SetValue(ann, up);
        // Robbed by somebody in a hood: speaking to them does not tell who it was, with the hood up or down, and there is nothing to forgive.
        realm.Drink(ann, a.At); realm.Drink(bob, b.At); Hood(true); realm.Wronged(CrimeKind.Robbery, ann, bob, a.At, 60, new List<int>()); Hood(false); var wrong = Assert.Single(realm.Wrongs); Assert.False(wrong.HarmedSawFace);
        Opens(b); Assert.False(Says(b, "done you wrong")); b.Do("forgive:" + On(b, "help:")!.Split(':')[1]); Until(host, both, () => false, 0.4); Assert.False(wrong.Forgiven);
        // They own up, hand over what was taken, and it is over. Only the one it was done to can say so.
        Opens(a); Assert.True(Says(a, "You have done them wrong")); Assert.Null(On(a, "forgive:")); a.Do(On(a, "ownup:")!); Assert.True(Until(host, both, () => Says(b, "They have done you wrong") && Says(b, "60"))); Assert.True(Until(host, both, () => Says(a, "They know that it was you"))); Assert.Null(On(a, "ownup:"));
        b.Do(On(b, "forgive:")!); Assert.True(Until(host, both, () => realm.Wrongs.Count == 0 && told.Any(t => t.Contains("settled between you")))); Assert.True(Until(host, both, () => !Says(b, "done you wrong") && !Says(a, "done them wrong")));
        // Somebody whose face they saw they know again, though not under a hood.
        realm.Wronged(CrimeKind.Theft, ann, bob, a.At, 20, new List<int>()); Assert.True(Until(host, both, () => On(b, "forgive:") != null)); Hood(true); Assert.True(Until(host, both, () => On(b, "forgive:") == null)); Hood(false); Assert.True(Until(host, both, () => On(b, "forgive:") != null)); b.Do(On(b, "forgive:")!); Assert.True(Until(host, both, () => realm.Wrongs.Count == 0));
    }

    /// <summary>Struck down with nobody of the land about, they tell a village themselves, and its guards then know who did it.</summary>
    [Fact]
    public void WhoeverWasStruckDownTellsAVillageWhoDidIt()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var realm = host.Realm; bool Can(Visit v) => v.Page?.Lines.Any(l => l.Knobs.Any(k => k is { Id: "tellof", Can: true })) == true;
        Until(host, both, () => { a.Strike(0); return bob.Health <= 0; }, 15); Finish(host, both, a, bob); var wrong = Assert.Single(realm.Wrongs); Assert.True(wrong.HarmedSawFace); Assert.True(Until(host, both, () => bob.Health > 0, 40));
        // Out in the country there is nobody to tell, whatever their game asks.
        Place(host, b, Field(host)); b.Do("mine"); Assert.True(Until(host, both, () => b.Page?.Lines.Any(l => l.Text.Contains("You were struck down") && l.Text.Contains("saw their face")) == true)); Assert.False(Can(b)); b.Do("tellof"); Until(host, both, () => false, 0.4); Assert.Empty(wrong.Named); b.Do("close");
        // At a village they are heard, once. The one who did it is wanted there and is not heard, and has nothing to tell.
        int heard = realm.Places.First(p => p.Living && realm.Houses.Exists(h => h is { Household: >= 0, Stage: House.Finished } && realm.Families[h.Household] is { Gone: false } f && f.Place == p.Id)).Id; Place(host, b, DoorIn(realm, heard)); b.Do("mine"); Assert.True(Until(host, both, () => Can(b))); b.Do("tellof"); Assert.True(Until(host, both, () => wrong.Named.Contains(heard) && !Can(b)));
        Assert.True(realm.FineOn(ann, heard) > 0); a.Do("mine"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Text.Contains("Guards have your name in one place")) == true)); Assert.DoesNotContain(a.Page!.Lines, l => l.Knobs.Any(k => k.Id == "tellof"));
    }

    [Fact]
    public void AGuardWhoKnowsAKillerRunsThemDownAndTheyStandInTheStocks()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var realm = host.Realm; var now = Of<Frame>(host, "_now"); long all = realm.CountCoins();
        Until(host, both, () => { a.Strike(0); return bob.Health <= 0; }, 15); Finish(host, both, a, bob); var wrong = Assert.Single(realm.Wrongs); var guard = realm.Souls.First(p => p.Alive && p.Clan < 0 && p.Family >= 0 && realm.Families[p.Family].Place == wrong.Place && p.Years(realm.Day) > 20); wrong.Named.Add(wrong.Place);
        int i = Enumerable.Range(0, now.Count).FirstOrDefault(i => now.Walkers[i].Id == guard.Id, 0); var at = new Point(a.At.X, a.At.Y + 9); now.Walkers[i] = new Walker { Id = guard.Id, Look = Look.Guard, Job = Job.Guard, From = at, To = at, FallsAt = 2 }; var felt = new List<Blow>(); a.Felt += felt.Add; Point? put = null; var way = new List<Point>(); a.Put += p => { put = p; way.Add(p); };
        Assert.True(Until(host, both, () => Soul(host, a, guard.Id)?.Does == Does.Run, 5)); Assert.True(Until(host, both, () => felt.Contains(Blow.Held) && put != null, 10)); Assert.Equal(0, ann.Coins); Assert.Empty(realm.Wrongs); Assert.Equal(all, realm.CountCoins());
        // They go where the guard walks them, whatever their game says: a step at a time, tied, with the guard behind them, and to the end of it.
        Assert.True(Until(host, both, () => { a.Stand(new(put!.Value.X + 2, put.Value.Y), 0, 0, Gait.Walk); return way.Count > 6; }, 5)); for (int k = 1; k < way.Count; k++) Assert.True(Map.Distance(way[k - 1], way[k]) < 1.5, $"put {Map.Distance(way[k - 1], way[k]):0.0} m on");
        var by = Assert.IsType<Seen>(Soul(host, a, guard.Id)); Assert.Equal(Does.Walk, by.Does); Assert.InRange(Map.Distance(new(by.X, by.Y), put!.Value), 0.5, 2.5); object me = Guest(host, a), brawl = Of2<object>(me, "Brawl"); Assert.True((bool)brawl.GetType().GetField("Roped")!.GetValue(brawl)!);
        Assert.True(Until(host, both, () => brawl.GetType().GetField("Led")!.GetValue(brawl) == null, 300)); Assert.True((double)brawl.GetType().GetField("HeldUntil")!.GetValue(brawl)! > Of<double>(host, "_time") + 20);
    }

    static void Purse(Settler who, long coins) => typeof(Settler).GetMethod("Pay", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(who, new object[] { coins - who.Coins });
    /// <summary>A spot at the edge of a village, open and with nobody near, where the village still takes somebody in.</summary>
    static Point Edge(Host host)
    {
        var now = Of<Frame>(host, "_now"); var c = host.Realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); bool Solid(Point p) => (bool)typeof(Host).GetMethod("Solid", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(host, new object[] { p })!;
        for (int i = 0; i < 4000; i++) { double r = 10 + i * 0.05, t = i * 2.4; var p = new Point(c.Centre.X + r * Math.Cos(t), c.Centre.Y + r * Math.Sin(t)); if (host.Realm.PlaceAt(p, 40) == c && !host.Realm.Land.Wet(p) && !Solid(p) && !Solid(new(p.X + 1.5, p.Y)) && !now.Homes.Any(h => Map.Distance(h.Place.At, p) < 12) && !Enumerable.Range(0, now.Count).Any(j => { now.Walkers[j].At(host.Clock.Part, out var q, out _, out _); return Map.Distance(p, q) < 25; })) return p; }
        throw new Exception("no such spot");
    }

    /// <summary>
    /// Whoever strikes down somebody the village is looking for, in that village, is given its part of the fine and has done no wrong. The one brought in pays out of
    /// their purse, works off the rest in the stocks, and what else they carried lies there by the rule for whoever is killed.
    /// </summary>
    [Theory, InlineData(1000), InlineData(150)]
    public void WhoeverStrikesDownSomebodyWantedHasThePriceOnTheirHead(int purse)
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; using var y = b; var r = host.Realm; var spot = Edge(host); var place = r.PlaceAt(spot, 40)!; Place(host, a, spot); Place(host, b, new(spot.X + 1.5, spot.Y)); Until(host, both, () => false, 0.5); b.Stand(b.At, 0, (float)Math.PI, Gait.Stand); Until(host, both, () => false, 0.3);
        var harmed = r.Settle(1000); r.Drink(harmed, spot); Purse(bob, purse); r.Wronged(CrimeKind.Robbery, bob, harmed, spot, 200, new List<int>()); r.TellOf(harmed, spot); Assert.Equal(700, r.FineOn(bob, place.Id)); long all = r.CountCoins(), had = ann.Coins;
        var told = new List<string>(); a.Told += told.Add; var heard = new List<string>(); b.Told += heard.Add; var felt = new List<Blow>(); b.Felt += felt.Add;
        // Whoever speaks to them sees that it is they, unless they have a hood up. They see nothing of the kind on the other's page.
        a.Do("use"); Assert.True(Until(host, both, () => a.Page?.Lines.Any(l => l.Text.Contains("is looking for them, for robbery") && l.Text.Contains("500")) == true), string.Join("|", a.Page?.Lines.Select(l => l.Text) ?? new[] { a.Stands.Prompt })); a.Do("close"); Assert.True(Until(host, both, () => a.Page == null));
        b.Do("use"); Assert.True(Until(host, both, () => b.Page != null)); Assert.DoesNotContain(b.Page!.Lines, l => l.Text.Contains("is looking for")); b.Do("close");
        a.Strike(0); Assert.True(Until(host, both, () => bob.Health < 100, 3)); Assert.True(Until(host, both, () => told.Any(t => t.Contains("nobody here holds it against you")), 2)); Assert.Empty(r.WrongsDoneTo(bob));
        Assert.True(Until(host, both, () => { a.Strike(0); return bob.Coins == 0; }, 15)); Assert.Equal(0, r.FineOn(bob, place.Id)); Assert.Empty(r.Wrongs); Assert.Equal(1, r.BroughtIn); Assert.Equal(all, r.CountCoins());
        Assert.Equal(purse == 1000 ? 500 : 0, ann.Coins - had); Assert.Equal(1000 + Math.Min(purse, 200), harmed.Coins); var lies = r.Spills.SingleOrDefault(s => s.Of == bob); Assert.Equal(purse == 1000 ? 300 : 0, lies?.Coins ?? 0); if (lies != null) Assert.False(lies.Free);
        Assert.True(Until(host, both, () => told.Any(t => t.Contains($"{place.Name} takes them")), 2)); Assert.True(Until(host, both, () => heard.Any(t => t.Contains("you have been brought in")), 6)); Assert.Equal(100 > bob.Health && bob.Health > 0, true);
        Assert.Equal(purse == 150, felt.Contains(Blow.Held)); Assert.Equal(purse == 150, heard.Any(t => t.Contains("you are held for 60 seconds"))); if (purse == 150) { var at = b.At; b.Stand(new(at.X + 2, at.Y), 0, 0, Gait.Walk); Until(host, both, () => false, 0.6); Assert.True(Mate(host, a, b) is not { } m || Map.Distance(new(m.X, m.Y), b.At) < 1); }
    }

    /// <summary>A hood hides who they are, from whoever would have the price as from anybody: striking them is a wrong like any other until they are down and seen.</summary>
    [Fact]
    public void WhoeverHidesTheirFaceIsNotPointedOutAndOneWhoLeavesPaysAllTheSame()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var _ = host; using var x = a; var r = host.Realm; var spot = Edge(host); var place = r.PlaceAt(spot, 40)!; Place(host, a, spot); Place(host, b, new(spot.X + 1.5, spot.Y)); Until(host, both, () => false, 0.5); b.Stand(b.At, 0, (float)Math.PI, Gait.Stand); Until(host, both, () => false, 0.3);
        var harmed = r.Settle(1000); r.Drink(harmed, spot); Purse(bob, 150); r.Wronged(CrimeKind.Robbery, bob, harmed, spot, 200, new List<int>()); r.TellOf(harmed, spot); bob.Take(Ware.Cloth, 1); r.MakeHood(bob); r.Hood(bob, true); Assert.True(bob.Hooded);
        a.Do("use"); Assert.True(Until(host, both, () => a.Page != null)); Assert.DoesNotContain(a.Page!.Lines, l => l.Text.Contains("is looking for")); a.Do("close"); Assert.True(Until(host, both, () => a.Page == null));
        a.Strike(0); Assert.True(Until(host, both, () => bob.Health < 100, 3)); Assert.Single(r.WrongsDoneTo(bob));
        // They pull the plug with the blow still fresh. They are brought in, and the stocks wait for them.
        b.Dispose(); Assert.True(Until(host, new[] { a }, () => host.Players == 1, 10)); Assert.Equal(1, r.BroughtIn); Assert.Empty(r.Wrongs); Assert.Equal(0, bob.Coins); Assert.Contains(Of<System.Collections.IDictionary>(host, "_known").Values.Cast<object>(), k => (double)k.GetType().GetProperty("Stocks")!.GetValue(k)! > 50);
    }

    /// <summary>Leaving the game does not get anybody out of the stocks, nor does a server started afresh: what was left is still left.</summary>
    [Fact]
    public void WhoeverLeavesTheStocksComesBackToThem()
    {
        string dir = Directory.CreateTempSubdirectory().FullName, file = Path.Combine(dir, "land"), secret = Visit.NewSecret(); HostOptions Same() => new() { Port = 0, Years = 1, File = file };
        try
        {
            object Guest(Host h) => ((System.Collections.IEnumerable)h.GetType().GetField("_guests", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(h)!.GetType().GetProperty("Values")!.GetValue(Of<object>(h, "_guests"))!).Cast<object>().Single(); FieldInfo until(object brawl) => brawl.GetType().GetField("HeldUntil")!;
            object Brawl(Host h) { var g = Guest(h); return g.GetType().GetField("Brawl") is { } f ? f.GetValue(g)! : g.GetType().GetProperty("Brawl")!.GetValue(g)!; } double Left(Host h) => (double)until(Brawl(h)).GetValue(Brawl(h))! - Of<double>(h, "_time");
            (Visit, List<Blow>, List<string>) Join(Host h) { var v = new Visit("127.0.0.1", h.Port, secret); var felt = new List<Blow>(); var told = new List<string>(); v.Felt += felt.Add; v.Told += told.Add; Assert.True(Until(h, new[] { v }, () => v.Now != null && felt.Count > 0, 40)); return (v, felt, told); }
            Point at;
            using (var host = new Host(Same()))
            {
                var (a, felt, _) = Join(host); Assert.Equal(Blow.Freed, felt[0]); until(Brawl(host)).SetValue(Brawl(host), Of<double>(host, "_time") + 30); Until(host, new[] { a }, () => false, 1); a.Dispose(); Until(host, Array.Empty<Visit>(), () => false, 2);
                var (b, felt2, told) = Join(host); Assert.Equal(Blow.Held, felt2[0]); Assert.True(Until(host, new[] { b }, () => told.Any(t => t.Contains("back in the stocks")), 5)); Assert.InRange(Left(host), 20, 29.5); at = b.At; b.Stand(new(at.X + 2, at.Y), 0, 0, Gait.Walk); Until(host, new[] { b }, () => false, 0.5); var g = Guest(host); Assert.True(Map.Distance((Point)g.GetType().GetField("At")!.GetValue(g)!, at) < 0.1); b.Dispose(); Until(host, Array.Empty<Visit>(), () => false, 1); var stop = new CancellationTokenSource(); stop.Cancel(); host.Run(stop.Token);
            }
            using (var host = new Host(Same()))
            {
                var (c, felt, told) = Join(host); using var _ = c; Assert.Equal(Blow.Held, felt[0]); Assert.InRange(Left(host), 10, 29); until(Brawl(host)).SetValue(Brawl(host), Of<double>(host, "_time") + 0.5); Assert.True(Until(host, new[] { c }, () => felt.Contains(Blow.Freed) && told.Any(t => t.Contains("let you out")), 5));
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>A camp sees whoever comes near, as it does somebody who plays alone: some make off, and those who stay fight once they are cornered.</summary>
    [Fact]
    public void ACampOfTrollsRunsFromAPlayerOrStandsAgainstThem()
    {
        using var host = new Host(new HostOptions { Port = 0, Seed = 4, Years = 8, SecondsPerHour = 12 }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null, 60)); var r = host.Realm; var ann = r.Settlers[a.Me - 1]; var clan = r.Clans.Where(c => c.Members.Count > 0).OrderByDescending(c => r.Stand(c.Id, r.Menace(ann), -1, ann).Count).First(); var frames = Of<RealmFrames>(host, "_frames");
        List<int> Alive() => clan.Members.Where(i => r.Souls[i].Alive).ToList(); int Ran() => Alive().Count(frames.HasRun); int Stay() => Alive().Count(frames.StaysBy); int Fighters() => a.About.Values.Count(q => q.Figure == Figure.TrollWarrior); void There(double off) { ann.Restore(100); if (Map.Distance(a.At, clan.Camp) is var d && Math.Abs(d - off) > 3) Place(host, a, new(clan.Camp.X + off, clan.Camp.Y)); }
        There(300); Until(host, one, () => false, 14); Assert.Equal(0, Ran()); Assert.Equal(0, Stay());
        Assert.True(Until(host, one, () => { There(85); return Ran() + Stay() > 0; }, 40), $"nobody of {Alive().Count} took notice"); int ran = Ran(), stay = Stay(); Assert.True(Until(host, one, () => { There(85); return a.About.Values.Any(q => q.Troll && q.Size is > 0.3f and < 1); }, 14), "no young ones, or none smaller"); Assert.DoesNotContain(a.About.Values, q => !q.Troll && q.Size != 1);
        Assert.True(stay > 0, $"all {ran} ran"); Assert.True(Until(host, one, () => { There(25); return Fighters() > 0; }, 40), $"{stay} stayed and none took up a club");
        Assert.True(ran > 0, $"nobody ran of {Alive().Count}, {stay} stayed");
    }

    /// <summary>A newcomer is told what is worth doing where they are and what to work towards, can set their heart on one, and hears of it when a step is done.</summary>
    [Fact]
    public void WhatThereIsToDoIsTold()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var h = host; using var p = a; using var q = b; var r = host.Realm; var s = r.Places.Where(x => x.Living).OrderByDescending(x => x.People).First(); Place(host, a, new(s.Centre.X + 3, s.Centre.Y));
        Assert.True(Until(host, both, () => a.Aims.Long.Length == 6 && a.Aims.Here.Length > 0 && a.Aims.Here.All(x => Map.Distance(x.At, s.Centre) < 3000), 12)); Assert.Equal("", a.Aims.Heart); Assert.False(a.Aims.Long.First(x => x.Id == "roof").Rungs[0].Done);
        a.Do("heart:land"); Assert.True(Until(host, both, () => a.Aims.Heart == "land", 3)); Assert.Equal("land", a.Aims.Foremost!.Id); Assert.Equal("", b.Aims.Heart); a.Do("heart:nonsense"); Until(host, both, () => false, 1); Assert.Equal("land", ann.HeartOn);
        a.Do("heart:land"); Assert.True(Until(host, both, () => a.Aims.Heart == "", 3)); ann.Take(Stuff.Plank, Realm.PlanksForAHut); Assert.True(Until(host, both, () => a.Aims.Long.First(x => x.Id == "roof").Rungs[0].Done, 8));
    }

    /// <summary>A hungry pack comes for one player, and both see it. The other can strike at it too. A skin, a dead wolf on the ground and pay from the village come of it.</summary>
    [Fact]
    public void APackComesForOneAndBothCanFightIt()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var h = host; using var x = a; using var y = b; var r = host.Realm; r.Wolves = true; typeof(Realm).GetMethod("WolvesDay", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(r, null);
        var said = new List<string>(); a.Told += said.Add; b.Told += said.Add; int hunted = 0; a.Felt += w => { if (w == Blow.Hunted) hunted++; }; b.Felt += w => { if (w == Blow.Hunted) hunted++; }; b.Do("arm"); Assert.True(Until(host, both, () => b.Stands.Arm == Arm.Axe));
        var village = r.Places.Where(p => p.Living).OrderByDescending(p => p.Treasury).First(); var pack = r.Packs.Where(p => p.Wolves.Count >= 3).OrderBy(p => Map.Distance(p.At, village.Centre)).First(); pack.Fed = 0; pack.Robbed = village.Id; village.Wolfed = 3; int many = pack.Wolves.Count;
        var stand = Near(host, pack); Place(host, a, stand); Place(host, b, new(stand.X + 1.5, stand.Y)); bool Sees(Visit v) => v.About.Values.Count(s => s.Figure == Figure.Wolf) == many; Assert.True(Until(host, both, () => Sees(a) && Sees(b), 5)); Assert.True(Until(host, both, () => hunted == 1, 10)); Assert.True(Until(host, both, () => said.Any(t => t.Contains("they have your scent")), 3));
        // Both strike at whichever is nearest. They are kept on their feet, since this is not about how well they fight.
        double[] next = { 0, 0 }; bool fell = false; void Hacks()
        {
            foreach (var (v, i, who) in new[] { (a, 0, ann), (b, 1, bob) })
            {
                who.Restore(100); if (v.About.Values.Any(s => s is { Figure: Figure.Wolf, Does: Does.Fall })) fell = true; if (v.Clock() < next[i] || v.About.Values.Where(s => s.Figure == Figure.Wolf && s.Does != Does.Fall && Map.Distance(new(s.X, s.Y), v.At) < 2.6).OrderBy(s => Map.Distance(new(s.X, s.Y), v.At)).Cast<Seen?>().FirstOrDefault() is not { } wolf) continue;
                next[i] = v.Clock() + 0.3; v.Strike((float)Math.Atan2(wolf.Y - v.At.Y, wolf.X - v.At.X));
            }
        }
        Assert.True(Until(host, both, () => { Hacks(); return ann.WolvesKilled + bob.WolvesKilled > 0 && fell; }, 60), $"{string.Join(" / ", said)}"); Assert.Equal(many - ann.WolvesKilled - bob.WolvesKilled, pack.Wolves.Count); Assert.Equal(ann.WolvesKilled + bob.WolvesKilled, ann.Has(Ware.Hide) + bob.Has(Ware.Hide));
        // What the village owes for it is had of whoever is asked there, once: at a door somebody always is.
        var (killer, hers) = ann.WolvesKilled > 0 ? (a, ann) : (b, bob); hers.Restore(100); village.Treasury += 2000; long had = hers.Coins; Assert.True(r.WolfReward(hers, village.Id) > 0);
        bool Asks() => killer.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == "wolfpay") == true; bool Offers(string id) => killer.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == id && k.Can) == true;
        killer.Do("close"); object Of(string name) => typeof(Host).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(host)!; var frames = (RealmFrames)Of("_frames"); var shown = (Frame)Of("_now");
        // A knock only knocks, and somebody has to be in to come to the door.
        var home = r.Houses.First(h => h is { Stage: House.Finished, Household: >= 0 } && r.Families[h.Household] is { Gone: false } f && f.Place == village.Id && !r.Shuns(f, hers) && frames.AtHome(f, 0, shown) is >= 0 and var who && frames.Where(who, 0, shown) is { Indoors: true });
        // A step outside the door, facing it.
        { var hm = killer.Now!.Homes[r.Houses.IndexOf(home)]; var (wx, front, _) = Architect.WayIn(hm.Design); double turn = hm.Place.Facing + Math.PI / 2, c = Math.Cos(turn), s = Math.Sin(turn); Point On(double z) => new(hm.Place.At.X + wx * c + z * s, hm.Place.At.Y + wx * s - z * c); Place(host, killer, On(front + 1), On(front)); Until(host, both, () => false, 0.3); killer.Stand(On(front + 1), 0, (float)Math.Atan2(On(front).Y - On(front + 1).Y, On(front).X - On(front + 1).X), Gait.Walk); }
        Until(host, both, () => false, 0.4); string heard = ""; killer.Told += s => heard += s + " | "; string before = killer.Stands.Prompt; Assert.True(Until(host, both, () => killer.Stands.Doing == Busy.None && killer.Stands.Prompt.Contains("knock at"), 6), killer.Stands.Prompt + " doing " + killer.Stands.Doing); killer.Do("knock"); Assert.True(Until(host, both, () => killer.Stands.Prompt.Contains("speak to"), 25), $"prompt before '{before}', after '{killer.Stands.Prompt}', doing {killer.Stands.Doing}, told {heard}, hour {killer.Now!.Hour}"); killer.Do("use"); Assert.True(Until(host, both, () => Offers("jobs"), 4), $"page {killer.Page?.Title}: {string.Join(" / ", killer.Page?.Lines.Select(l => l.Text + " [" + string.Join(",", l.Knobs.Select(k => k.Id)) + "]") ?? Array.Empty<string>())}; prompt {killer.Stands.Prompt}"); killer.Do("jobs"); Assert.True(Until(host, both, Asks, 3), $"page {killer.Page?.Title}: {string.Join(" / ", killer.Page?.Lines.Select(l => l.Text + " [" + string.Join(",", l.Knobs.Select(k => k.Id)) + "]") ?? Array.Empty<string>())}; reward {r.WolfReward(hers, village.Id)}");
        killer.Do("wolfpay"); Assert.True(Until(host, both, () => hers.Coins > had, 3), $"told {heard}; page {killer.Page?.Title}; coins {had} to {hers.Coins}; still owed {r.WolfReward(hers, village.Id)}"); Assert.Equal(0, r.WolfReward(hers, village.Id));
    }

    /// <summary>Dry ground a pack takes notice of.</summary>
    static Point Near(Host host, Pack pack)
    {
        var r = host.Realm; var den = r.Creatures(pack.At, 1600, Of<Frame>(host, "_now").Hour).First(c => c.Pack == pack.Id).At; bool Good(Point p) => !r.Land.Wet(p) && !r.Land.Wet(new(p.X + 2, p.Y)) && Enumerable.Range(1, 17).All(k => !r.Land.Wet(new(den.X + (p.X - den.X) * k / 17, den.Y + (p.Y - den.Y) * k / 17)));   // dry all the way: wolves stop at water
        return Enumerable.Range(0, 24).Select(i => new Point(den.X + 35 * Math.Cos(i * 0.26), den.Y + 35 * Math.Sin(i * 0.26))).First(Good);
    }

    /// <summary>Whoever is pulled down comes round among people, without the meat they had, and the pack leaves them be.</summary>
    [Fact]
    public void WhoeverThePackPullsDownIsCarriedHome()
    {
        var (host, a, b, both, ann, _) = Pair(); using var h = host; using var x = a; using var y = b; var r = host.Realm; r.Wolves = true; typeof(Realm).GetMethod("WolvesDay", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(r, null);
        var said = new List<string>(); a.Told += said.Add; bool down = false; a.Felt += w => { if (w == Blow.Down) down = true; }; ann.Take(Ware.Meat, 3); var pack = r.Packs.Where(p => p.Wolves.Count >= 3).OrderBy(p => Map.Distance(p.At, r.Places.First(p => p.Living).Centre)).First(); pack.Fed = 0;
        var stand = Near(host, pack); Place(host, a, stand); var health = typeof(Settler).GetProperty("Health")!; Assert.True(Until(host, both, () => { if (!down) health.SetValue(ann, 1); return down; }, 40), string.Join(" / ", said));
        Assert.True(Until(host, both, () => said.Any(t => t.Contains("The wolves had the meat out of your pack")), 10), string.Join(" / ", said)); Assert.Equal(0, ann.Has(Ware.Meat)); Assert.True(ann.Health > 0); Assert.True(Until(host, both, () => Map.Distance(a.At, stand) > 100, 5)); Assert.Empty(Of<System.Collections.IDictionary>(host, "_hunts"));
    }

    [Fact]
    public void ABoarIsFollowedByItsTracks()
    {
        var (host, a, b, both, ann, bob) = Pair(); using var h = host; using var x = a; using var y = b; var r = host.Realm; r.Wolves = true; string? told = null; a.Told += t => told = t;
        var village = r.Places.First(p => p.Living).Centre; var boar = r.Creatures(village, 2500, 12).Where(c => Realm.IsBoar(c.Id) && r.BoarStands(c.Id)).OrderBy(c => Map.Distance(c.At, village)).First(); var from = Enumerable.Range(0, 24).Select(i => new Point(boar.At.X + 60 * Math.Cos(i * 0.26), boar.At.Y + 60 * Math.Sin(i * 0.26))).First(p => !r.Land.Wet(p)); Place(host, a, from); Until(host, both, () => false, 0.5);
        a.Do("hunt"); Assert.True(Until(host, both, () => a.Stands.Way == "Boar tracks", 3), told); Assert.True(Map.Distance(a.Stands.To, boar.At) < 40); Assert.Contains("They lead", told); Assert.Equal(Busy.None, a.Stands.Doing);
        // With work in hand the arrow is the work's, not the boar's.
        var job = r.Places.Where(p => p.Living).SelectMany(p => r.Board(p.Id)).First(j => r.TakeJob(ann, j) != null); Assert.True(Until(host, both, () => a.Stands.Way != "Boar tracks" && Map.Distance(a.Stands.To, job.At) < 1, 3), a.Stands.Way);
        Place(host, a, new(boar.At.X + 5, boar.At.Y)); bool struck = false; a.Felt += w => { if (w == Blow.Struck) struck = true; }; Assert.True(Until(host, both, () => { ann.Restore(100); return struck; }, 15)); Assert.Contains(a.About.Values, s => s.Figure == Figure.Boar); Assert.NotEqual("Boar tracks", a.Stands.Way);
    }
}
file static class Clocks { static readonly System.Diagnostics.Stopwatch All = System.Diagnostics.Stopwatch.StartNew(); public static double Clock(this Visit _) => All.Elapsed.TotalSeconds; }
