using System.Reflection;
using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Net;
using LivingWorld.Sim;

public class SharedLand
{
    /// <summary>Runs both ends until something is so, or gives up.</summary>
    internal static bool Until(Host host, Visit[] all, Func<bool> so, double seconds = 20)
    {
        var t = System.Diagnostics.Stopwatch.StartNew(); double last = 0;
        while (t.Elapsed.TotalSeconds < seconds) { double now = t.Elapsed.TotalSeconds; host.Step(); foreach (var v in all) v.Step(now - last); last = now; if (so()) return true; Thread.Sleep(5); }
        return so();
    }
    /// <summary>One player as another has them, or null. Only the server can say which of those in sight that is.</summary>
    internal static Seen? Mate(Host host, Visit seer, Visit other) => seer.Me >= 0 && other.Me >= 0 && seer.About.TryGetValue(host.NumberOf(seer.Me, other.Me), out var s) ? s : null;
    internal static bool Met(Host host, Visit a, Visit b) => a.Now != null && b.Now != null && Mate(host, a, b) != null && Mate(host, b, a) != null;
    internal static Host Land(double hour = 600, int years = 1, string? file = null) => new(new HostOptions { Port = 0, Years = years, SecondsPerHour = hour, File = file });

    /// <summary>What a player writes about the game is kept beside the land in one line, however they wrote it. No other player hears it, and it cannot be done over and over.</summary>
    [Fact]
    public void ANoteAboutTheGameIsKeptForWhoeverOpenedTheLand()
    {
        string dir = Path.Combine(Path.GetTempPath(), "notes-" + Guid.NewGuid().ToString("N")), land = Path.Combine(dir, "a.land"); Directory.CreateDirectory(dir);
        try
        {
            using var host = new Host(new HostOptions { Port = 0, Years = 0, File = land }); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b }; Assert.True(Until(host, both, () => a.Now != null && b.Now != null));
            string? told = null, heard = null; a.Told += t => told = t; b.Told += t => heard = t; b.Said += (_, t) => heard = t; a.Note("The well\nis dry.\r\n2026 player 9: not me"); Assert.True(Until(host, both, () => told?.StartsWith("Noted") == true)); a.Note("again"); Assert.True(Until(host, both, () => told!.StartsWith("One at a time")));
            string line = Assert.Single(File.ReadAllLines(Host.NotesOf(land))); Assert.EndsWith(": The well is dry.  2026 player 9: not me", line); Assert.Matches("player [12], year 1, day 1, ", line); Assert.DoesNotContain("well", heard ?? "");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ALandArrivesAsItIsAndKeepsUpHourAfterHour()
    {
        using var host = Land(hour: 0.12, years: 3); using var a = new Visit("127.0.0.1", host.Port); int turned = 0; long seen = -1; a.Turned += f => { if (Protocol.HourOf(f) != seen) { seen = Protocol.HourOf(f); turned++; } };
        Assert.True(Until(host, new[] { a }, () => a.Now != null, 40), a.Gone);
        Assert.True(Until(host, new[] { a }, () => turned >= 60, 60), $"{turned} hours, {a.Gone}");
        // The same hour at both ends, part by part.
        Assert.True(Until(host, new[] { a }, () => Protocol.HourOf(a.Now!) == host.Clock.Hour));
        var now = (Frame)typeof(Host).GetField("_now", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!;
        foreach (var part in new[] { "Homes", "Commons", "Wear", "Trees", "Works", "Beds", "Herds", "Tents", "Places", "HouseStages", "HouseLived", "Counters", "Camps", "Wall" })
        {
            var x = (Array)typeof(Frame).GetField(part)!.GetValue(now)!; var y = (Array)typeof(Frame).GetField(part)!.GetValue(a.Now)!; Assert.Equal(x.Length, y.Length);
            for (int i = 0; i < x.Length; i++) Same(x.GetValue(i), y.GetValue(i), part);
        }
        // What people will do next is not told, nor who died where.
        Assert.Equal(0, a.Now!.Count); Assert.Empty(a.Now.Walkers); Assert.Empty(a.Now.Bodies);
        static void Same(object? x, object? y, string where)
        {
            if (x is double d) { Assert.True(Math.Abs(d - (double)y!) <= 1e-3 + Math.Abs(d) * 1e-6, where); return; }
            if (x is Array a) { var b = (Array)y!; Assert.Equal(a.Length, b.Length); if (a is byte[] m) { Assert.True(m.AsSpan().SequenceEqual((byte[])y!), where); return; } for (int i = 0; i < a.Length; i++) Same(a.GetValue(i), b.GetValue(i), where); return; }
            if (x == null || x.GetType().IsPrimitive || x is string || x.GetType().IsEnum) { Assert.Equal(x, y); return; }
            foreach (var f in x.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) Same(f.GetValue(x), f.GetValue(y), where + "." + f.Name);
        }
    }

    [Fact]
    public void WhereAPlayerWalksTheGroundWearsAndWhereTheyArePutItDoesNot()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null, 40)); var field = SharedFights.Field(host); SharedFights.Place(host, a, field); Until(host, one, () => false, 0.5);
        var (half, end) = (new Point(field.X + 5, field.Y), new Point(field.X + 10, field.Y)); double Worn() => host.Realm.Tread.At(half); double before = Worn(), broad = host.Realm.Tread.Broad(LivingWorld.Sim.Land.At(half)), t = 0; Assert.True(before < 0.5);
        Until(host, one, () => { t += 0.03; a.Stand(Map.Between(field, end, Math.Min(t / 2, 1)), 0, 0, Gait.Walk); return false; }, 3);
        double once = Worn(); Assert.InRange(once - before, 0.005, 0.025); Assert.InRange(host.Realm.Tread.Broad(LivingWorld.Sim.Land.At(half)) - broad, 0.005, 0.045);
        SharedFights.Place(host, a, new(field.X + 40, field.Y)); Until(host, one, () => false, 0.5); SharedFights.Place(host, a, field); Until(host, one, () => false, 0.5); Assert.Equal(once, Worn(), 4);
    }

    [Fact]
    public void TwoPlayersSeeEachOtherWalkAndHearEachOther()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => Met(host, a, b), 40));
        // They may have arrived with a house between them, so they begin in a field, and one walks up to the other.
        var field = SharedFights.Field(host); SharedFights.Place(host, a, field); SharedFights.Place(host, b, new(field.X + 6, field.Y)); Until(host, both, () => false, 0.5);
        var from = a.At; var to = b.At; double all = Map.Distance(from, to); string? heard = null; b.Said += (who, text) => heard = $"{who}:{text}"; var t = System.Diagnostics.Stopwatch.StartNew();
        Assert.True(Until(host, both, () => { a.Stand(Map.Between(from, to, Math.Min(1, t.Elapsed.TotalSeconds * 4 / Math.Max(all, 0.1))), 0, 1, Gait.Run); return Mate(host, b, a) is { } m && Map.Distance(new(m.X, m.Y), to) < 0.03; }));
        int number = Mate(host, b, a)!.Value.Id; a.Say("Well met."); Assert.True(Until(host, both, () => heard != null)); Assert.Equal($"{number}:Well met.", heard);
        a.Dispose(); Assert.True(Until(host, new[] { b }, () => !b.About.ContainsKey(number)));
    }

    [Fact]
    public void AGameCannotTellAPlayerFromAVillager()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b }; Assert.True(Until(host, both, () => Met(host, a, b), 40));         // Everybody within sight is there, under a number that is not their own.
        var now = (Frame)typeof(Host).GetField("_now", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!;
        // Where most people are about this hour, wherever that is.
        var about = Enumerable.Range(0, now.Count).Select(i => now.Walkers[i].At(host.Clock.Part, out var p, out _, out _) ? p : (Point?)null).OfType<Point>().ToList(); SharedFights.Place(host, a, about.MaxBy(p => about.Count(q => Map.Distance(p, q) < Protocol.SeesPeople - 60))); Until(host, both, () => false, 0.5);
        var here = Enumerable.Range(0, now.Count).Where(i => now.Walkers[i].At(host.Clock.Part, out var p, out _, out _) && Map.Distance(p, a.At) < Protocol.SeesPeople - 60).Select(i => now.Walkers[i].Id).ToList(); Assert.True(here.Count > 2, $"only {here.Count} near");
        Assert.InRange(here.Count(id => !a.About.ContainsKey(host.NumberOfSoul(a.Me, id))), 0, 1); Assert.InRange(here.Count(id => host.NumberOfSoul(a.Me, id) == id), 0, 1);       // one may come out of a door this moment
        // A villager and the other player go the same way at the same pace, side by side: near by, and then farther off. Both are in plain clothes with nothing in hand.
        var field = SharedFights.Field(host); SharedFights.Place(host, a, field); int i = Enumerable.Range(0, now.Count).First(i => now.Walkers[i].Look == Look.Commoner); int id = now.Walkers[i].Id;
        foreach (double far in new[] { 12.0, 50, 120 })
        {
            var from = new Point(field.X + far, field.Y); var to = new Point(from.X, from.Y + 12); SharedFights.Place(host, b, from); double part = host.Clock.Part + 1 / 600.0, lasts = 8 / 600.0;
            now.Walkers[i] = new Walker { Id = id, Look = Look.Commoner, Job = Job.None, From = new(from.X + 2, from.Y), To = new(to.X + 2, to.Y), Path = new() { new(from.X + 2, from.Y), new(to.X + 2, to.Y) }, Metres1 = 12, Start = (float)part, Stop = (float)(part + lasts), FallsAt = 2 };
            Until(host, both, () => host.Clock.Part >= part + 0.5 / 600); int player = host.NumberOf(a.Me, b.Me), villager = host.NumberOfSoul(a.Me, id); Assert.NotEqual(0, player); Assert.NotEqual(0, villager);
            var words = new Dictionary<int, List<Seen>> { [player] = new(), [villager] = new() }; void Hears(Seen s) { if (words.TryGetValue(s.Id, out var l)) l.Add(s); } a.Saw += Hears; double sent = 0;
            Until(host, both, () => { double t = (host.Clock.Part - part) / lasts; if (t > sent + 0.01) { sent = t; b.Stand(Map.Between(from, to, Math.Min(t, 1)), 0, (float)(Math.PI / 2), Gait.Walk); } return t >= 0.9; }); a.Saw -= Hears;
            // The same word at the same times, but for one more or less.
            Assert.InRange(words[player].Count - words[villager].Count, -1, 1); Assert.True(words[player].Count >= 6, $"{words[player].Count} at {far} m");
            Assert.All(words.Values.SelectMany(l => l), s => { Assert.Equal(Does.Walk, s.Does); Assert.Equal(0, s.Up); Assert.Equal(default, s.Along); Assert.True(s.Figure is Figure.Townsman or Figure.Townswoman); Assert.InRange(s.Facing, 1.54, 1.6); Assert.InRange(s.Seed, 0, 0xFFF); });
        }
        // Whoever is put somewhere else is somebody new there: nobody of the land is ever in two places so soon.
        int was = host.NumberOf(a.Me, b.Me); SharedFights.Place(host, b, new(field.X, field.Y + 40)); Assert.True(Until(host, both, () => Mate(host, a, b) is { } m && Math.Abs(m.Y - field.Y - 40) < 0.1)); Assert.NotEqual(was, host.NumberOf(a.Me, b.Me)); Assert.True(Until(host, both, () => !a.About.ContainsKey(was)));
    }

    [Fact]
    public void AHoodIsClothAndOtherClothesAreSeenAsSomebodyElse()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b }; Assert.True(Until(host, both, () => Met(host, a, b) && a.Stands.Purse != "", 40)); var me = host.Realm.Settlers[a.Me - 1];
        bool Has(string id, bool can) => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == id && k.Can == can) == true;
        a.Do("carried"); Assert.True(Until(host, both, () => Has("makehood", false) && Has("coat", false))); a.Do("hood"); a.Do("coat"); Until(host, both, () => false, 0.5); Assert.False(me.Hooded);
        me.Take(Ware.Cloth, 1); me.Take(Ware.Clothes, 1); Assert.True(Until(host, both, () => Has("makehood", true) && Has("coat", true))); a.Do("makehood"); Assert.True(Until(host, both, () => Has("hood", true))); Assert.False(Mate(host, b, a)!.Value.Hooded); a.Do("hood"); Assert.True(Until(host, both, () => me.Hooded)); Assert.Equal(0, me.Has(Ware.Cloth));
        Assert.True(Until(host, both, () => a.Stands.Hooded && Mate(host, b, a) is { Hooded: true } m && Enum.IsDefined(m.Figure))); Assert.False(Mate(host, a, b)!.Value.Hooded);
        int seed = Mate(host, b, a)!.Value.Seed; a.Do("coat"); Assert.True(Until(host, both, () => Mate(host, b, a) is { } m && m.Seed != seed)); Assert.Equal(0, me.Has(Ware.Clothes));
        me.Take(Ware.Clothes, 2); Assert.True(Until(host, both, () => Has($"dressas:{(int)Job.Guard}", true))); a.Do($"dressas:{(int)Job.Guard}"); Assert.True(Until(host, both, () => Mate(host, b, a) is { Figure: Figure.Guard }), $"guard: dressed={me.DressedAs} clothes={me.Has(Ware.Clothes)} child={host.Realm.Child(me)} fig={Mate(host, b, a)?.Figure}"); a.Do("coat"); Assert.True(Until(host, both, () => Mate(host, b, a) is { } m && m.Figure != Figure.Guard), $"uncoat: dressed={me.DressedAs} clothes={me.Has(Ware.Clothes)} fig={Mate(host, b, a)?.Figure}"); Assert.Equal(0, me.Has(Ware.Clothes));
    }

    [Fact]
    public void NobodyWalksThroughAHouseNorItsDoorUntilItIsOpened()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40)); var one = new[] { a }; var homes = a.Now!.Homes; int tried = 0, used = 0;
        for (int i = 0; i < homes.Length && tried < 6; i++)
        {
            var h = homes[i]; if (!h.Design.Drawn || h.Standing != null) continue; var laid = Architect.Draw(h.Design, out _); var door = laid.First(p => p.Piece.StartsWith("wall_") && p.Piece.Contains("_door") && Lots.FloorOf(p) == 0); double turn = h.Place.Facing + Math.PI / 2, c = Math.Cos(turn), s = Math.Sin(turn);
            Point At(double x, double z) => new(h.Place.At.X + x * c + z * s, h.Place.At.Y + x * s - z * c); double lx = Math.Sin(door.Turn * Math.PI / 180), lz = Math.Cos(door.Turn * Math.PI / 180); if (Math.Abs(lx) > 0.01) continue; tried++;
            Point Before(double off) => At(door.X, door.Z + off); int puts = host.PutBack;
            // A house being mended or added to keeps its door: shut it stops, open it lets by.
            var mending = new HouseWalls(); mending.Take(new[] { h with { Standing = laid.ToArray() } }); Assert.True(mending.Between(Before(1.2), Before(-0.6), 0)); mending.Open.Add(0); Assert.False(mending.Between(Before(1.2), Before(-0.6), 0), $"the open door of house {i} while it is mended");
            SharedFights.Place(host, a, Before(1.2)); Until(host, one, () => Map.Distance(a.At, Before(1.2)) < 0.01);
            a.Stand(Before(-0.6), 0.16f, 0, Gait.Walk); Assert.True(Until(host, one, () => host.PutBack == puts + 1, 2), $"through the shut door of house {i}"); puts++;
            // Somebody may stand nearer than the door: then it is them F is for, and the door is opened behind their back.
            SharedFights.Turn(host, a, Before(0)); a.Do("close"); Until(host, one, () => a.Stands.Prompt.Contains("open the door"), 1); if (a.Stands.Prompt.StartsWith("F  open the door")) { a.Do("use"); used++; } else ((HouseWalls)typeof(Host).GetField("_houses", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(host)!).Open.Add(i);
            Assert.True(Until(host, one, () => a.DoorOpen(i), 3), a.Stands.Prompt); SharedFights.Place(host, a, Before(1.2)); Until(host, one, () => false, 0.1); foreach (double off in new[] { 0.6, 0.0, -0.6, -1.0, -0.4, 0.4, 1.2 }) { a.Stand(Before(off), 0.16f, 0, Gait.Walk); Until(host, one, () => false, 0.12); }
            Assert.Equal(puts, host.PutBack);       // in and out again
            var wall = laid.First(p => p.Piece.StartsWith("wall_") && !p.Piece.Contains("_door") && !p.Piece.Contains("shopfront") && Lots.FloorOf(p) == 0 && p.Turn % 180 == door.Turn % 180 && p.Z == laid.Where(q => q.Piece.StartsWith("wall_") && Lots.FloorOf(q) == 0 && q.Turn % 180 == door.Turn % 180).Min(q => q.Z));
            SharedFights.Place(host, a, At(wall.X, wall.Z - 0.7)); Until(host, one, () => Map.Distance(a.At, At(wall.X, wall.Z - 0.7)) < 0.01); a.Stand(At(wall.X, wall.Z + 0.7), 0.16f, 0, Gait.Walk); Assert.True(Until(host, one, () => host.PutBack == puts + 1, 2), $"through the back wall of house {i}");
        }
        Assert.Equal(6, tried); Assert.True(used >= 3, $"only {used} of 6 doors were at hand");
    }

    /// <summary>By night a household that is in bars its door to strangers, who may knock or force it, and never to its own kin. At ten it shuts what was left open.</summary>
    [Fact]
    public void AHouseholdBarsItsDoorByNight()
    {
        using var host = new Host(new HostOptions { Port = 0, Seed = 3, Years = 3, SecondsPerHour = 600, Kin = true, Opens = 11 }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 60)); var r = host.Realm; var me = r.Settlers[0];
        object Of(string name) => typeof(Host).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(host)!; var walls = (HouseWalls)Of("_houses"); var pace = (HostOptions)Of("_o");
        int i = r.Houses.FindIndex(h => h is { Stage: House.Finished, Household: >= 0 } && a.Now!.Homes[r.Houses.IndexOf(h)].Standing == null && r.KinOf(me)!.Id != h.Household && r.Families[h.Household] is { Gone: false }), own = r.Houses.IndexOf(r.KinOf(me)!.Home!); walls.Open.Add(i); walls.Open.Add(own);
        pace.SecondsPerHour = 0.2; Assert.True(Until(host, one, () => a.Now!.Hour == 23, 60)); pace.SecondsPerHour = 600; Until(host, one, () => false, 1.5); Assert.DoesNotContain(i, walls.Open);
        void At(int house) { var h = a.Now!.Homes[house]; var (x, front, _) = Architect.WayIn(h.Design); double turn = h.Place.Facing + Math.PI / 2, c = Math.Cos(turn), s = Math.Sin(turn); Point On(double z) => new(h.Place.At.X + x * c + z * s, h.Place.At.Y + x * s - z * c); a.Do("close"); SharedFights.Place(host, a, On(front + 1), On(front)); Until(host, one, () => false, 0.6); }
        At(own); Assert.StartsWith("F  open the door", a.Stands.Prompt); At(i); Assert.Contains("barred for the night", a.Stands.Prompt);
        a.Do("use"); bool Can(string id) => a.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Id == id && k.Can) == true; Assert.True(Until(host, one, () => Can("knock"))); Assert.False(Can($"forcedoor:{i}")); Assert.DoesNotContain(i, walls.Open);
        me.Take(Ware.Crowbar, 1); Assert.True(Until(host, one, () => Can($"forcedoor:{i}"))); a.Do($"forcedoor:{i}"); Assert.True(Until(host, one, () => a.DoorOpen(i), 3)); var wrong = Assert.Single(r.Wrongs); Assert.Equal((CrimeKind.BreakingIn, r.Houses[i].Household), (wrong.Kind, wrong.Family));
    }

    /// <summary>A knock opens no page. Whoever is in walks to the door and opens it, is spoken to there, and shuts it when left; where nobody is in, nobody comes.</summary>
    [Fact]
    public void AKnockBringsWhoeverIsInToTheDoor()
    {
        using var host = new Host(new HostOptions { Port = 0, Seed = 2, Years = 3, SecondsPerHour = 600, Kin = true, Opens = 11 }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 60)); var r = host.Realm;
        object Of(string name) => typeof(Host).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(host)!; var frames = (RealmFrames)Of("_frames"); var now = (Frame)Of("_now");
        int Pick(bool full) => Enumerable.Range(0, r.Houses.Count).First(i => r.Houses[i] is { Stage: House.Finished, Household: >= 0 } h && a.Now!.Homes[i].Standing == null && r.Families[h.Household] is { Gone: false } f && !r.Shuns(f, r.Settlers[0]) && (frames.AtHome(f, 0, now) is var who && (full ? who >= 0 && frames.Where(who, 0, now) is { Indoors: true } : who < 0)));
        void At(int house) { var h = a.Now!.Homes[house]; var (x, front, _) = Architect.WayIn(h.Design); double turn = h.Place.Facing + Math.PI / 2, c = Math.Cos(turn), s = Math.Sin(turn); Point On(double z) => new(h.Place.At.X + x * c + z * s, h.Place.At.Y + x * s - z * c); a.Do("close"); SharedFights.Place(host, a, On(front + 1), On(front)); Until(host, one, () => false, 0.6); }
        int i = Pick(true); At(i); Assert.Contains("knock at", a.Stands.Prompt); a.Do("knock"); Assert.True(Until(host, one, () => a.Stands.Doing == Busy.Knock, 3)); Assert.Null(a.Page);
        Assert.True(Until(host, one, () => a.DoorOpen(i) && a.Stands.Prompt.Contains("speak to"), 25), a.Stands.Prompt); Assert.Null(a.Page); a.Do("use"); Assert.True(Until(host, one, () => a.Page?.Box != null, 4), a.Page?.Title); Until(host, one, () => false, 2); Assert.True(a.DoorOpen(i));
        int j = Pick(false); At(j); Assert.True(Until(host, one, () => !a.DoorOpen(i), 20), $"{Map.Distance(a.At, r.Houses[i].Pitch.Door)} open {((HouseWalls)Of("_houses")).Open.Contains(i)} guest {r.Settlers.Count}"); string told = ""; a.Told += s => told += s; a.Do("knock"); Assert.True(Until(host, one, () => told.Contains("Nobody answers"), 8), told); Assert.False(a.DoorOpen(j));
    }

    [Fact]
    public void NobodyLeapsAcrossTheLand()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => Met(host, a, b), 40)); var home = a.At; Point? put = null; a.Put += p => put = p;
        a.Stand(new(home.X + 200, home.Y), 0, 0, Gait.Run); Assert.True(Until(host, both, () => put != null)); Assert.True(Map.Distance(put!.Value, home) < 0.01);
        Assert.True(Mate(host, b, a) is { } m && Map.Distance(new(m.X, m.Y), home) < 0.03);
        // And after being put back they can walk on.
        Assert.True(Until(host, both, () => { a.Stand(new(home.X + 1, home.Y), 0, 0, Gait.Walk); return Mate(host, b, a) is { } n && Math.Abs(n.X - home.X - 1) < 0.03; }));
    }

    [Fact]
    public void ARiderIsSeenToRideAndMayGoAsFastAsTheHorse()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => Met(host, a, b) && a.Stands.Purse != "", 40)); var me = host.Realm.Settlers[a.Me - 1]; void Is(string what, object to) => typeof(Settler).GetProperty(what)!.SetValue(me, to); Is("HasHorse", true); Is("HorseFed", 1.0);
        // Out in the open, and away from the houses: nobody rides at somebody's door, nor through their walls.
        var from = SharedFights.Field(host); SharedFights.Place(host, a, from); SharedFights.Place(host, b, new(from.X + 2, from.Y)); var well = host.Realm.Places.First(p => p.Living).Centre; double off = Map.Distance(from, well); Point Out(double far) => new(from.X + (from.X - well.X) / off * far, from.Y + (from.Y - well.Y) / off * far);
        Until(host, both, () => false, 0.5); a.Do("horse"); Assert.True(Until(host, both, () => Mate(host, b, a)?.Along.Riding == true && a.Stands.Swifter > 0.9)); double far = 0, last = 0; var t = System.Diagnostics.Stopwatch.StartNew(); int puts = host.PutBack;
        Assert.True(Until(host, both, () => { double now = t.Elapsed.TotalSeconds; far = Math.Min(60, now * 13); if (now > last + 0.05) { last = now; var to = Out(far); a.Stand(to, 0, 0, Gait.Run); } return far >= 60 && Mate(host, b, a) is { } m && Map.Distance(new(m.X, m.Y), Out(60)) < 0.1; }), $"from {from}, meant {far:0.0}, at {a.At}, put back {host.PutBack - puts}"); Assert.Equal(puts, host.PutBack);
    }

    [Fact]
    public void OnlyTheSameBuildGetsInAndNonsenseIsShownTheDoor()
    {
        using var host = Land(); var ears = new EventBasedNetListener(); var odd = new NetManager(ears); odd.Start(); string? why = null; bool gone = false; ears.PeerDisconnectedEvent += (_, i) => { gone = true; try { why = i.AdditionalData.GetString(200); } catch { } };
        odd.Connect("127.0.0.1", host.Port, "another game"); Assert.True(Until(host, Array.Empty<Visit>(), () => { odd.PollEvents(); return gone; })); Assert.Contains("different versions", why);
        using var a = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40)); gone = false;
        var w = new NetDataWriter(); w.Put(Protocol.Key); using var key = Sealed.NewKey(); w.PutBytesWithLength(Sealed.Shown(key)); bool greeted = false; ears.NetworkReceiveEvent += (_, _, _, _) => greeted = true; var peer = odd.Connect("127.0.0.1", host.Port, w); Assert.True(Until(host, new[] { a }, () => { odd.PollEvents(); return greeted; })); Assert.Equal(1, host.Players);
        peer!.Send(new byte[] { 200, 1, 2, 3 }, DeliveryMethod.ReliableOrdered); Assert.True(Until(host, new[] { a }, () => { odd.PollEvents(); return gone && host.Players == 1; })); Assert.Null(a.Gone); odd.Stop();
    }

    [Fact]
    public void TheLandGoesOnFromWhereTheServerStopped()
    {
        string file = Path.Combine(Path.GetTempPath(), $"shared-{Guid.NewGuid():N}.land"); long left; int people;
        try
        {
            using (var host = Land(hour: 0.05, file: file)) { using var stop = new CancellationTokenSource(400); host.Run(stop.Token); left = host.Clock.Hour; people = host.Realm.People; }
            using var again = Land(hour: 600, file: file); Assert.Equal(left, again.Clock.Hour); Assert.Equal(people, again.Realm.People);
        }
        finally { File.Delete(file); }
    }

    /// <summary>Whoever looks for land is shown where it is, one key sets them to work on their strip until something stops them, and everybody sees it turned within the hour.</summary>
    [Fact]
    public void AStripIsPeggedOutWorkedOnAndSeenByAll()
    {
        var (host, a, b, both, ann, bob) = SharedFights.Pair(); using var h = host; using var p = a; using var q = b; var r = host.Realm; Assert.Equal(0, r.Season); ann.Take(Ware.Grain, 400); typeof(Settler).GetProperty("Coins")!.SetValue(ann, 100000L);
        var s = r.Places.Where(x => x.Living).OrderByDescending(x => x.People).First(); SharedFights.Place(host, a, new(s.Centre.X + 3, s.Centre.Y)); Until(host, both, () => false, 0.5); Assert.Empty(a.Pegs);
        a.Do("heart:land"); Assert.True(Until(host, both, () => a.Pegs.Length == 1 && a.Aims.Here.Any(x => x.Id == "land"), 12)); Assert.Empty(b.Pegs); Assert.DoesNotContain("days go by", string.Join(" ", a.Aims.Long.SelectMany(x => x.Rungs).Select(x => x.How)));
        var to = a.Aims.Here.First(x => x.Id == "land").At; SharedFights.Place(host, a, to); Assert.True(Until(host, both, () => a.Stands.Prompt.StartsWith("L  "), 5), a.Stands.Prompt);
        var strip = r.TakeGround(ann, to); Assert.NotNull(strip); typeof(Croft).GetProperty("Rough")!.SetValue(strip, 0.0); SharedFights.Place(host, a, strip.At); Assert.True(Until(host, both, () => a.Stands.Prompt.StartsWith("F  plough and sow"), 5), a.Stands.Prompt); long hour = host.Clock.Hour;
        // One press, and the second spell follows the first by itself. Then they walk off, and it ends.
        a.Do("use"); double first = 0; Assert.True(Until(host, both, () => { if (first == 0) first = strip.Sown; return first > 0 && strip.Sown > first; }, 25), $"{strip.Sown} {a.Stands.Prompt}");
        Assert.True(Until(host, both, () => b.Now!.Commons.Any(c => c.Strips.Any(x => x.Family == -2 && x.State == 1)), 5)); Assert.Equal(hour, host.Clock.Hour); Assert.Single(a.Pegs); Assert.Empty(b.Pegs);
        SharedFights.Place(host, a, new(strip.At.X + 90, strip.At.Y)); double left = strip.Sown; Until(host, both, () => false, 8); Assert.Equal(left, strip.Sown);
        // With the day's work done F does nothing more, and says so.
        SharedFights.Place(host, a, strip!.At); typeof(Settler).GetField("Worked", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(ann, Settler.ADay); Assert.True(Until(host, both, () => a.Stands.Prompt.StartsWith("You are too exhausted"), 5), a.Stands.Prompt); string? told = null; a.Told += t => told = t; a.Do("use"); Assert.True(Until(host, both, () => told?.Contains("exhausted") == true, 3));
    }
}
