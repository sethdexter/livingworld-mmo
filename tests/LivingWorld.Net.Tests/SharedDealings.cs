using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;

public class SharedDealings
{
    sealed class Two
    {
        public readonly RealmFrames Frames; public Realm Realm => Frames.Realm; public readonly Dealings A, B; double _now;
        public Two(int years = 3, int seed = 1)
        {
            Frames = new(new Realm(new RealmOptions { Seed = seed })); Frames.Skip(years * World.DaysPerYear * 24 + 10); var f = Frames.Next();
            A = new(Frames, Realm.Settle(5000)); B = new(Frames, Realm.Settle(5000)); foreach (var d in new[] { A, B }) { d.Now = f; d.Part = 0.5; }
        }
        public void Turn() { var f = Frames.Next(); A.Now = B.Now = f; }
        public void Wait(Dealings d, double s) { _now += s; d.Goes(_now); }
        public Sheet? Do(Dealings d, string what) { d.Do(what, _now); return d.Write(); }
        /// <summary>Puts somebody at a family's door and opens the page there, past anybody who stands nearer.</summary>
        public static void AtDoor(Dealings d, House h) { d.At = h.Pitch.Door; d.Facing = Math.Atan2(h.Pitch.Middle.Y - d.At.Y, h.Pitch.Middle.X - d.At.X); }
        public Sheet? Call(Dealings d, Family f) { AtDoor(d, f.Home!); d.Do("close", _now); var p = Do(d, "use"); if (p != null && p.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Id == $"trade:{f.Id}") is { Can: true } k2) p = Do(d, k2.Id); return p != null && p.Title.Contains(Realm.NameOf(f) + " family") ? p : null; }
        public void Shake(Dealings d) => Do(d, $"shake:{d.Write()!.Box!.Stamp}");
        /// <summary>Picks one thing in the box that is open, and agrees to it.</summary>
        public Sheet? Agree(Dealings d, string id) { if (Do(d, $"want:{id}")?.Box is { } b) Do(d, $"shake:{b.Stamp}"); return d.Write(); }
        public long Coins => Realm.Families.Sum(f => f.Coins) + Realm.Places.Sum(p => p.Treasury) + Realm.Settlers.Sum(s => s.Coins) + Realm.Tasks.Sum(t => t.Held);
        public IEnumerable<Family> Housed => Realm.Families.Where(f => !f.Gone && Realm.Roofed(f) && f.Home!.Household == f.Id);
        /// <summary>Has somebody ask what is wanted in a place, at a door there: whoever knocks has somebody to speak to, as they have wherever anybody stands about.</summary>
        public Sheet? Ask(Dealings d, int place)
        {
            foreach (var f in Housed.Where(f => f.Place == place)) { AtDoor(d, f.Home!); d.Do("close", _now); if (Find(Do(d, "use"), k => k.Id == "jobs" && k.Can) != null) return Do(d, "jobs"); }
            return null;
        }
    }
    static void Put(object on, string name, object value) { const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance; if (on.GetType().GetProperty(name, any) is { } p) p.SetValue(on, value); else on.GetType().GetField(name, any)!.SetValue(on, value); }
    static Knob? Find(Sheet? s, Func<Knob, bool> so) => s?.Lines.SelectMany(l => l.Knobs).Where(so).Cast<Knob?>().FirstOrDefault();

    /// <summary>What F does is with what is right before them: not with a door behind their back, nor with one some steps off.</summary>
    [Fact]
    public void ADoorIsKnockedAtFromCloseByAndFacingItOnly()
    {
        var t = new Two(); var d = t.A; d.Now.Count = 0; int tried = 0; string Asks() { t.Do(d, "close"); return d.Stands().Prompt; }
        foreach (var f in t.Housed.Take(12))
        {
            string knock = $"knock at the {t.Realm.NameOf(f)} family's door"; Two.AtDoor(d, f.Home!); if (!Asks().Contains(knock)) continue; tried++;
            d.Facing += Math.PI; Assert.DoesNotContain(knock, Asks());
            Two.AtDoor(d, f.Home!); d.At = f.Home!.Pitch.On(0, Pitch.Front + 4.5); Assert.DoesNotContain(knock, Asks());
        }
        Assert.True(tried > 0);
    }

    /// <summary>A child is spoken to, and barters nothing: not for themselves, and not for the household whose door is out of reach.</summary>
    [Fact]
    public void NobodyBartersWithAChild()
    {
        var t = new Two(); var r = t.Realm; int children = 0, grown = 0;
        foreach (var w in t.A.Now.Walkers.Take(t.A.Now.Count).ToList())
        {
            if (!w.At(0.5, out var there, out _, out _)) continue; t.A.At = new(there.X - 1, there.Y); t.A.Facing = 0; t.Do(t.A, "close"); if (Find(t.Do(t.A, "use"), k => k.Id.StartsWith("rob:")) is not { } who) continue;
            var p = r.Souls[int.Parse(who.Id.Split(':')[1])]; var page = t.A.Write()!; if (p.Grown(r.Day)) { if (page.Box != null) grown++; continue; } children++; Assert.Null(page.Box); Assert.Contains("do not barter", page.Note);
        }
        Assert.True(children > 0 && grown > 0, $"{children} children and {grown} grown");
    }

    [Fact]
    public void AVillagerAndAPlayerAreSpokenToInTheSameWordsAndEitherCanBeGivenThings()
    {
        var t = new Two(); long all = t.Coins; int gifts = 0, players = 0; const string words = "F  speak to whoever stands here"; var walkers = t.A.Now.Walkers.Take(t.A.Now.Count).ToList();
        foreach (var w in walkers)
        {
            if (!w.At(0.5, out var there, out _, out _)) continue; t.A.At = new(there.X - 1, there.Y); t.A.Facing = 0; t.A.Near.Clear(); t.Do(t.A, "close"); if (t.A.Stands().Prompt != words) continue;
            if (t.Do(t.A, "use") is not { Box: not null } page || Find(page, k => k.Id.StartsWith("rob:")) is not { } who) continue;
            var f = t.Realm.Families[t.Realm.Souls[int.Parse(who.Id.Split(':')[1])].Family]; long theirs = f.Coins, hers = t.A.Me.Coins; t.Do(t.A, "coins:10"); t.Shake(t.A); Assert.Equal(theirs + 10, f.Coins); Assert.Equal(hers - 10, t.A.Me.Coins); gifts++;
            // Another player as near on the other side: whichever is faced is spoken to.
            t.B.At = new(there.X - 2, there.Y); t.A.Near = new() { (2, t.B) }; t.Do(t.A, "close"); Assert.Equal(words, t.A.Stands().Prompt); Assert.Null(Find(t.Do(t.A, "use"), k => k.Id == "help:2"));
            t.A.Facing = Math.PI; t.Do(t.A, "close"); Assert.Equal(words, t.A.Stands().Prompt); if (Find(t.Do(t.A, "use"), k => k.Id == "help:2") != null) players++; if (gifts == 3) break;
        }
        Assert.Equal(3, gifts); Assert.True(players > 0); Assert.Equal(all, t.Coins);
    }

    [Fact]
    public void ADaysPiecesAreAimedByHandFromAnySideOfTheHouse()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var t = new Two(2, seed); var r = t.Realm; var d = t.A;
            foreach (var s in r.Places.Where(p => p.Living))
            {
                if (r.Board(s.Id).FirstOrDefault(j => j.Kind == TaskKind.Build && j.Target < 0 && j.Client >= 0 && r.Families[j.Client].Home is { Complete: false } h && h.Quota().Count >= 2) is not { } job) continue;
                var house = r.Families[job.Client].Home!; int stood = house.Standing().Count;
                var first = house.Quota(1, true)[0]; d.At = house.Pitch.Door; Assert.Contains("Take a day's work", d.PutUpFor(first.Piece, house.Pitch.On(first.X, first.Z), 0, 0)); var task = r.TakeJob(d.Me, job)!; int marked = r.PiecesToday(task);
                // From behind the house and looking away from it, where no door can be meant.
                d.At = house.Pitch.On(first.X, house.Pitch.Of(house.Pitch.Middle).Z - 4); d.Facing = house.Pitch.Place.Facing + Math.PI; d.Me.Take(Ware.Plank, 60); Assert.Null(d.PutUpFor("wall_timber", new(d.At.X + 40, d.At.Y), 0, 0));
                for (int i = 1; i <= marked; i++)
                {
                    t.Do(d, "close"); var next = r.PiecesWanted(task)[0]; for (int turns = 0; turns < 8 && house.Standing().Count < stood + i; turns++) d.PutUpFor(Raising.InMenu(next.Piece), house.Pitch.On(next.X, next.Z), Lots.FloorOf(next), turns);
                    Assert.Equal(stood + i, house.Standing().Count); Assert.Equal(marked - i, r.PiecesToday(task));
                }
                return;
            }
        }
        Assert.Fail("no house going up that wanted a day's building, in six lands");
    }

    /// <summary>Standing them a drink and asking is for innkeepers alone: on their page by their own inn, on nobody else's there, and not on the page about oneself.</summary>
    [Fact]
    public void OnlyAnInnkeeperIsStoodADrinkAndAsked()
    {
        var t = new Two(); var r = t.Realm; int keepers = 0, others = 0; bool Hear(Sheet? s) => Find(s, k => k.Id == "hear") != null;
        for (int hour = 0; hour < 24 && (keepers == 0 || others == 0); hour++, t.Turn())
            foreach (var w in t.A.Now.Walkers.Take(t.A.Now.Count).ToList())
            {
                if (!w.At(0.5, out var there, out _, out _)) continue; t.A.At = new(there.X - 1, there.Y); t.A.Facing = 0; if (r.CheerAt(t.A.Me, t.A.At) is not { Bar: null } inn) continue;
                t.Do(t.A, "close"); if (Find(t.Do(t.A, "use"), k => k.Id.StartsWith("rob:")) is not { } who) continue; var p = r.Souls[int.Parse(who.Id.Split(':')[1])]; var page = t.A.Write();
                if (p.Calling != Job.Innkeeper || p.Family != inn.Family) { Assert.False(Hear(page)); Assert.True(Find(page, k => k.Id == "beds") == null || p.Calling == Job.Innkeeper || r.Beds(t.A.Me, r.Families[p.Family].Place).Any(b => b.Family == p.Family)); others++; continue; }
                Assert.True(Hear(page)); keepers++; Assert.False(Hear(t.Do(t.A, "mine"))); t.Do(t.A, "close"); t.Do(t.A, "use"); long had = t.A.Me.Coins; Assert.Equal("What the keeper tells", t.Do(t.A, "hear")?.Title); Assert.True(t.A.Me.Coins < had);
            }
        Assert.True(keepers > 0 && others > 0, $"{keepers} innkeepers and {others} others");
    }

    [Fact]
    public void WhoeverKeepsAStallCanBeSpokenToThereAndNobodyIsOnceTheyHaveGone()
    {
        var t = new Two(); int spoke = 0;
        for (int hour = 0; hour < 24 && spoke == 0; hour++, t.Turn())
            foreach (var c in t.A.Now.Counters.Where(c => c.Family >= 0))
            {
                // From the front of it, as anybody comes to a stall; the stalls stand close, so it may be the next one that is looked over.
                t.A.At = new(c.At.X + Math.Cos(c.Facing) * 2, c.At.Y + Math.Sin(c.Facing) * 2); t.A.Facing = c.Facing + Math.PI; t.Do(t.A, "close"); if (Find(t.Do(t.A, "use"), k => k.Id.StartsWith("person:")) is not { } knob) continue;
                int id = int.Parse(knob.Id.Split(':')[1]), family = t.Realm.Souls[id].Family; var page = t.Do(t.A, knob.Id); Assert.NotNull(page); Assert.Contains(t.Realm.Souls[id].Name, page!.Title);
                Assert.NotNull(page.Box); Assert.NotNull(Find(page, k => k.Id == $"rob:{id}")); spoke++;
                // With the stall still up but nobody behind it, there is nobody to speak to.
                t.Do(t.A, "close"); var there = t.Do(t.A, "use"); Assert.NotNull(Find(there, k => k.Id == knob.Id)); int count = t.A.Now.Count; t.A.Now.Count = 0; Assert.Null(Find(t.A.Write(), k => k.Id == knob.Id)); t.A.Now.Count = count; break;
            }
        Assert.True(spoke > 0, "no stall was kept all day");
    }

    [Fact]
    public void TwoAfterTheSameGoodsAreServedOneAfterTheOther()
    {
        var t = new Two(); long all = t.Coins; int tried = 0;
        foreach (var f in t.Housed.ToList())
        {
            if (t.Call(t.A, f) is not { } a || t.Call(t.B, f) is not { } b) continue;
            // Both put their hand on all there is, and agree one after the other.
            if (a.Box!.Theirs.FirstOrDefault(g => (long)g.Have * int.Parse(g.Worth.Split(' ')[0]) < Math.Min(t.A.Me.Coins, t.B.Me.Coins) && Math.Min(t.A.Me.RoomFor(g.What), t.B.Me.RoomFor(g.What)) >= g.Have) is not { Have: > 0 } g) continue; int ware = (int)g.What, had = g.Have; foreach (var d in new[] { t.A, t.B }) { t.Do(d, $"lift:{ware}:{had}"); t.Do(d, "even"); Assert.True(d.Write()!.Box!.Can, d.Write()!.Box!.Says); } string late = $"shake:{t.B.Write()!.Box!.Stamp}";
            double stock = f.Stock[ware]; int bHad = t.B.Me.Has((Ware)ware), aHad = t.A.Me.Has((Ware)ware); long purse = t.B.Me.Coins; t.Shake(t.A); t.Do(t.B, late);
            Assert.Equal(aHad + had, t.A.Me.Has((Ware)ware)); Assert.Equal(stock - had, f.Stock[ware], 3); Assert.Equal(bHad, t.B.Me.Has((Ware)ware)); Assert.Equal(purse, t.B.Me.Coins); Assert.False(t.B.Write()?.Box?.Can ?? false); Assert.Equal(all, t.Coins); if (++tried == 3) break;
        }
        Assert.True(tried > 0, "nobody had anything to sell");
    }

    [Fact]
    public void GoodsAreSwappedForGoodsAndOnlyWhenBothSidesAreContent()
    {
        var t = new Two(); long all = t.Coins; int swapped = 0, refused = 0;
        foreach (var f in t.Housed.ToList())
        {
            if (t.Call(t.A, f)?.Box is not { Theirs.Length: > 0 } box || t.Realm.Trading(t.A.Me, f.Id).Where(b => !b.Sells).Cast<Bargain?>().FirstOrDefault() is not { } want) continue; var me = t.A.Me; var get = box.Theirs[0];
            // Nothing is had for nothing.
            t.Do(t.A, $"lift:{(int)get.What}:1"); Assert.False(t.A.Write()!.Box!.Can); int had = me.Has(get.What); t.Shake(t.A); Assert.Equal(had, me.Has(get.What)); refused++;
            int n = Math.Min(want.Count, me.RoomFor(want.What) / 2); me.Take(want.What, n); if (!t.Do(t.A, $"put:{(int)want.What}:{n}")!.Box!.Can) { t.Do(t.A, "clear"); me.Spend(want.What, n); continue; }
            double theirs = f.Stock[(int)want.What]; long purse = me.Coins; t.Shake(t.A); Assert.Equal(had + 1, me.Has(get.What)); Assert.Equal(purse, me.Coins); Assert.Contains("You give", t.A.Word()); Assert.Empty(t.A.Write()!.Box!.Yours.Where(g => g.Put > 0)); if (++swapped == 3) break;
        }
        Assert.True(swapped > 0, "no swap was found"); Assert.True(refused > 0); Assert.Equal(all, t.Coins);
    }

    [Fact]
    public void WorkABedAnArmAndAnEveningGoIntoTheSameBox()
    {
        var t = new Two(6); long all = t.Coins; var done = new HashSet<string>(); var me = t.A.Me;
        foreach (var f in t.Housed.ToList())
        {
            if (t.Call(t.A, f)?.Box is not { } box) continue;
            foreach (var p in box.Pledges)
            {
                string kind = p.Id.Split('.')[0]; if (kind == "evening") { me.GetType().GetProperty("CheeredOn")!.SetValue(me, -1); } if (done.Contains(kind)) continue; var now = t.Do(t.A, $"want:{p.Id}")!.Box!; Assert.True(now.Pledges.First(q => q.Id == p.Id).Put); long purse = me.Coins; if (now.Yours.All(g => g.Put == 0) && kind is "arm" or "evening" or "horse" or "bench") { Assert.False(now.Can); now = t.Do(t.A, "even")!.Box!; } if (!now.Can) { t.Do(t.A, "clear"); continue; }
                t.Shake(t.A); done.Add(kind); Assert.Equal(all, t.Coins); if (kind == "job") { Assert.Single(t.Realm.Tasks, x => x.Who == me && x.State == JobState.Open); Assert.NotEqual("", t.A.Stands().Way); } else if (kind == "bed") Assert.Equal(f.Id, me.Bed); else if (kind == "horse") Assert.True(me.HasHorse); else if (kind == "bench") Assert.Contains(t.Realm.Benches, x => x.Keeper == me && x.Lent == f.Id); else if (kind == "evening") Assert.Equal(t.Realm.Day, me.CheeredOn); else if (kind == "arm") { Assert.True(me.Owns((Arm)int.Parse(p.Id.Split('.')[1]))); Assert.True(me.Coins < purse); }
            }
        }
        foreach (string kind in new[] { "job", "bed", "arm", "bench", "evening" }) Assert.True(done.Contains(kind), $"{kind} not among {string.Join(", ", done)}");
    }

    /// <summary>Every kind of thing there is to agree to, with one household and with the whole village, moves its coins and nobody else's.</summary>
    [Fact]
    public void WhateverIsAgreedToNoCoinIsLostOrMade()
    {
        var done = new HashSet<string>(); var odd = new List<string>(); foreach (int seed in new[] { 1, 2, 8 })
        {
            var r = new Realm(new RealmOptions { Seed = seed }); for (int d = 0; d < 9 * World.DaysPerYear; d++) r.StepDay();
            foreach (var s in r.Places.Where(p => p.Living))
            {
                var me = r.Settle(400_000); me.Take(Ware.Plank, Realm.StallPlanks); me.Take(Ware.Stone, 4); var at = s.Centre; var stall = r.OpenBooth(me, s.Id); if (stall != null) { r.MoveCoins(stall, 2000); }
                foreach (var x in r.Fields.Where(x => r.PlaceAt(x.At, 1600)?.Id == s.Id).OrderBy(x => x.Free ? 0 : 1).Take(3)) if (r.TakeGround(me, x.At) != null) break;
                if (seed == 2) typeof(Settler).GetProperty("HasHorse")!.SetValue(me, true);
                foreach (var about in Enum.GetValues<Talk>().Where(t => t != Talk.All)) for (int round = 0; round < 6; round++) foreach (int f in new[] { -1 }.Concat(round == 0 ? s.Families.ToArray() : Array.Empty<int>()))
                {
                    if (f >= 0 && about != Talk.Work) continue; var terms = f < 0 ? r.Terms(me, s.Id, about, at) : r.Terms(me, f, at);
                    foreach (var t in terms.Where(t => t.No == null && (round == 0 || t.About != Talk.Work)))
                    {
                        string kind = (f < 0 ? "village " : "household ") + t.Id.Split('.')[0]; if (done.Contains(kind)) continue; if (!(f < 0 ? r.Terms(me, s.Id, about, at) : r.Terms(me, f, at)).Exists(x => x.Id == t.Id && x.No == null)) continue;      // what was agreed to a moment ago may have changed it
                        var swap = new Swap(); swap.Terms.Add(t.Id); long all = r.CountCoins(), purse = me.Coins;
                        if (f >= 0) { var one = r.Weigh(me, f, swap, at); swap.Coins = one.Wanting; if (!r.Weigh(me, f, swap, at).Fair) continue; }
                        string? no = f < 0 ? r.Trade(me, r.Terms(me, s.Id, about, at), swap) : r.Trade(me, f, swap, at); if (no != null) { odd.Add($"{kind}: {no}"); continue; }
                        Assert.True(all == r.CountCoins(), $"{kind}: {r.CountCoins() - all} coins too many"); Assert.True(purse - t.Price == me.Coins, $"{kind}: {purse - me.Coins} paid, not {t.Price}"); done.Add(kind);
                    }
                }
            }
        }
        foreach (string kind in new[] { "village job", "household job", "village bed", "village horse", "village sellhorse", "village bench", "village oxen", "household oxen", "village clerk", "village call", "village purse", "village back", "village go", "village dress", "village fieldhand", "household horse", "household sellhorse", "household clerk", "household evening", "household arm" }) Assert.True(done.Contains(kind), $"no {kind}. Done: {string.Join(", ", done)}. Not: {string.Join("; ", odd.Distinct())}");
        Assert.Empty(odd);
    }

    /// <summary>A place in a guild, asked of one of its families and paid for in the box, and what its chest gives back when the gear is worn out.</summary>
    [Fact]
    public void AGuildIsJoinedAndHelpsThroughTheBox()
    {
        // Guilds are rare. These lands have had them.
        var lands = new[] { 3, 4, 8 }.AsParallel().AsOrdered().Select(seed => { var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); for (int d = 0; d < 4 * World.DaysPerYear; d++) r.StepDay(); for (int d = 0; d < 1000 && !r.Guilds.Any(g => Realm.OwnCrafts.Any(c => c.Job == g.Job)); d++) r.StepDay(); return r; }).ToList(); bool joined = false;
        foreach (var r in lands)
        {
            if (r.Guilds.FirstOrDefault(g => Realm.OwnCrafts.Any(c => c.Job == g.Job)) is not { } g || r.Places[r.Markets[g.Market].Seat] is not { Living: true } s) continue; var me = r.Settle(3000); var c = s.Centre; Bench? x = null;
            for (int i = 0; i < 600 && x == null; i++) x = r.BeginShop(me, new(c.X + (8 + i * 0.2) * Math.Cos(i * 2.4), c.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), g.Job); if (x == null || r.Places[x.Place].Market.Id != g.Market) continue; typeof(Workshop).GetField("Ready", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(x.Gear, true);
            var f = g.Fellows.Select(w => r.Families[w.Family]).First(f => !f.Gone); long all = r.CountCoins(), chest = g.Chest, theirs = f.Coins; var swap = new Swap(); swap.Terms.Add($"guild.{g.Id}"); Assert.False(r.Weigh(me, f.Id, swap, c).Fair); swap.Coins = g.Due; long due = g.Due;
            Assert.Null(r.Trade(me, f.Id, swap, c)); Assert.Same(g, r.GuildOf(me)); Assert.Equal((chest + due, theirs, 3000 - due, all), (g.Chest, f.Coins, me.Coins, r.CountCoins())); joined = true;
            typeof(Workshop).GetField("Worn", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(x.Gear, 1.0);
            // They joined a month ago: a young guild may not last that long if it is waited for. It has something in the chest, and whoever asks is not too well off to be helped.
            var fellow = g.Fellows.First(w => w.Who == me); Put(fellow, "Since", fellow.Since - 31);
            Put(g, "Chest", Math.Max(g.Chest, 2000L)); Put(me, "Coins", Math.Min(me.Coins, 50L));
            if (f.Gone || f.Guild != g || r.Terms(me, f.Id, c).FirstOrDefault(t => t.Id.StartsWith("guildhelp")) is not { } help) continue;
            swap.Clear(); swap.Terms.Add(help.Id); swap.Coins = help.Price; all = r.CountCoins(); long had = me.Coins; theirs = f.Coins; Assert.Null(r.Trade(me, f.Id, swap, c)); Assert.Equal((had - help.Price, theirs, all), (me.Coins, f.Coins, r.CountCoins())); return;
        }
        Assert.True(joined, "no guild of a craft a player can follow"); Assert.Fail("no guild had anything to give");
    }

    /// <summary>What a household wants done is agreed with it, at its own door and in its own box. Two stand there with that box open, and the first to agree has the work.</summary>
    [Fact]
    public void AJobTakenByOneIsGoneForTheOther()
    {
        var t = new Two(); int took = 0; long all = t.Coins;
        foreach (var f in t.Housed.ToList())
        {
            if (t.Realm.Terms(t.A.Me, f.Id, f.Home!.Pitch.Door).FirstOrDefault(x => x.Job != null && x.No == null)?.Id is not { } job) continue;
            if (t.Call(t.A, f)?.Box is not { } board || t.Call(t.B, f)?.Box == null || !board.Pledges.Any(p => p.Id == job)) continue;
            string late = $"shake:{t.Do(t.B, $"want:{job}")!.Box!.Stamp}"; var after = t.Agree(t.A, job); Assert.Contains("yours", t.A.Word()); Assert.DoesNotContain(after!.Box!.Pledges, p => p.Id == job); t.Do(t.B, late); Assert.False(t.B.Write()!.Box!.Can);
            var held = Assert.Single(t.Realm.Tasks, x => x.State == JobState.Open && x.Who == t.A.Me); Assert.DoesNotContain(t.Realm.Tasks, x => x.Who == t.B.Me); Assert.NotEqual("", t.A.Stands().Way); Assert.Equal(all, t.Coins);
            var mine = t.Do(t.A, "mine"); t.Do(t.A, Find(mine, k => k.Id.StartsWith("drop:"))!.Value.Id); Assert.Equal(JobState.Failed, held.State); Assert.Equal(all, t.Coins); took++; break;
        }
        Assert.True(took > 0, "no job was found");
    }

    [Fact]
    public void WhatOnePlayerAsksForAnotherCanBring()
    {
        var t = new Two(); var r = t.Realm; t.A.Me.Take(Ware.Log, 5); t.B.Me.Take(Ware.Grain, 1);
        foreach (var s in r.Places.Where(p => p.Living))
        {
            if (t.Ask(t.A, s.Id) == null) continue; var ask = t.Do(t.A, "asking"); Assert.StartsWith("Ask in ", ask!.Title); t.Do(t.A, "askpost");
            var p = Assert.Single(r.Postings); Assert.Equal((Ware.Grain, Ware.Log, 4), (p.Want, p.Wages, t.A.Me.Has(Ware.Log)));
            var page = t.Ask(t.B, s.Id); t.Do(t.B, Find(page, k => k.Id == $"supply:{p.Id}")!.Value.Id); Assert.True(p.Met); Assert.Equal(1, t.B.Me.Has(Ware.Log));
            t.Do(t.A, Find(t.Ask(t.A, s.Id), k => k.Id == $"collect:{p.Id}")!.Value.Id); Assert.Equal(1, t.A.Me.Has(Ware.Grain)); return;
        }
        Assert.Fail("nobody to ask anywhere");
    }

    /// <summary>
    /// A well tells nobody anything. Whoever is asked says what their neighbours want done and shows the way to where they live; it is agreed there,
    /// with whoever wants it and in their own box. Nothing a household wants can be had from what others say of it.
    /// </summary>
    [Fact]
    public void WorkIsHeardOfFromPeopleAndAgreedWithWhoeverWantsIt()
    {
        var t = new Two(3, 2); var r = t.Realm; var d = t.A; int wells = 0, doors = 0, others = 0; var why = new List<string>(); (Family F, string Id)? open = null;
        // Those with no door of their own yet want things too: every one of them is out of firewood here, and can pay for some.
        foreach (var f in r.Families.Where(f => !f.Gone && f.Members.Count > 0 && !Realm.Roofed(f))) { f.Stock[(int)Ware.Log] = 0; f.Coins = Math.Max(f.Coins, 2000); }
        foreach (var s in r.Places.Where(p => p.Living))
        {
            // By a well with nobody about and no door near, F opens nothing about work, and there is nobody to tell of any.
            if (d.Now.Works.Where(w => w.Plan == "well" && r.PlaceAt(w.Place.At)?.Id == s.Id).Select(w => w.Place.At).Where(w => !r.Houses.Exists(h => h.Household >= 0 && Map.Distance(h.Pitch.Door, w) < 7) && !r.Families.Any(f => !f.Gone && !Realm.Roofed(f) && Map.Distance(f.Tent.At, w) < 7)).Cast<Point?>().FirstOrDefault() is { } well)
            {
                int about = d.Now.Count; d.Now.Count = 0; d.At = new(well.X + 1, well.Y); t.Do(d, "close"); Assert.DoesNotContain("well", d.Stands().Prompt); var by = t.Do(d, "use"); Assert.True(by == null || Find(by, k => k.Id == "jobs") == null, by?.Title);
                t.Do(d, "close"); typeof(Dealings).GetMethod("Open", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(d, new object[] { "jobs" }); Assert.Null(d.Write()); d.Now.Count = about; wells++;
            }
            // At a door somebody is there to ask. What households want is told of, each with the way to them, and none of it lies in the village's own box.
            var page = t.Ask(d, s.Id); if (page == null) { why.Add($"{s.Name}: no door to ask at"); continue; } Assert.Equal($"What is wanted in {s.Name}", page.Title);
            var told = r.Hearsay(d.Me, s.Id); Assert.Equal(told.Count, page.Lines.SelectMany(l => l.Knobs).Count(k => k.Id.StartsWith("seek:")));
            Assert.Equal(r.Said(d.Me, s.Id, Talk.Work, d.At).Count, page.Box?.Pledges.Length ?? 0); Assert.DoesNotContain(page.Box?.Pledges ?? Array.Empty<Pledge>(), p => p.Id.StartsWith("job.") && int.Parse(p.Id.Split('.')[2]) >= 0);
            foreach (var (j, at, no) in told)
            {
                var f = r.Families[j.Client]; string id = $"job.{(int)j.Kind}.{j.Client}.{(int)j.What}.{j.Target}.{j.Count}.{j.Pay}", name = r.NameOf(f); bool roofed = Realm.Roofed(f);
                // Whoever lives at the very door where the asking is done is not sent anywhere.
                page = t.Ask(d, s.Id)!; if (Find(page, k => k.Id == $"seek:{j.Client}") is not { } knob || !knob.Label.StartsWith("Show me")) continue;
                Assert.Matches(roofed ? @"^Show me their door \(\d+ m\)$" : @"^Show me where they live \(\d+ m\)$", knob.Label);
                // It cannot be had from hearsay, whatever a game sends.
                t.Do(d, $"want:{id}"); if (d.Write()?.Box is { } own) Assert.DoesNotContain(own.Pledges, p => p.Put); Assert.DoesNotContain(r.Tasks, x => x.Who == d.Me);
                // Asking the way closes the page and points to where they live, until whoever asked is there.
                Assert.Null(t.Do(d, knob.Id)); Assert.StartsWith("The arrow leads to ", d.Word()); var way = d.Stands(); Assert.Contains($"{name} family", way.Way); Assert.Equal(at, way.To); Assert.Equal(r.CalledAt(f), at);
                d.At = at; Assert.DoesNotContain(name, d.Stands().Way);
                // There somebody answers, and the same line now leads to the household itself, whose own box has the work.
                if (r.Houses.Find(h => h.Household >= 0 && h.Pitch.Door == at) is { } house) Two.AtDoor(d, house); t.Do(d, "close"); var there = t.Do(d, "use"); Assert.True(Find(there, k => k.Id == "jobs" && k.Can) != null, $"{s.Name}, the {name} family, {(roofed ? "door" : r.InATent(f) ? "tent" : "lodging")}: '{there?.Title}'");
                var again = t.Do(d, "jobs"); Assert.Equal("Agree it with them", Find(again, k => k.Id == $"seek:{j.Client}")?.Label);
                var theirs = t.Do(d, $"seek:{j.Client}"); Assert.Contains($"{name} family", theirs!.Title); Assert.Contains(theirs.Box!.Pledges, p => p.Id == id); if (roofed) doors++; else others++;
                if (roofed && no == null) open ??= (f, id);
            }
        }
        Assert.True(wells > 0 && doors > 0 && others > 0 && open != null, $"{wells} wells, {doors} wanted behind a door, {others} by those without one. {string.Join("; ", why)}");
        // Agreed with them there, it is theirs to do, and the arrow turns to the work.
        var (wants, job) = open!.Value; d.At = r.CalledAt(wants); Two.AtDoor(d, wants.Home!); t.Do(d, "close"); t.Do(d, "use"); t.Do(d, "jobs"); t.Do(d, $"seek:{wants.Id}"); t.Agree(d, job); Assert.Contains("yours", d.Word());
        var held = Assert.Single(r.Tasks, x => x.Who == d.Me && x.State == JobState.Open); Assert.Equal(wants.Id, held.Job.Client); Assert.NotEqual("", d.Stands().Way); Assert.DoesNotContain("door", d.Stands().Way);
    }

    [Fact]
    public void NobodyDealsFromAfarOrWithAButtonTheyWereNotShown()
    {
        var t = new Two(); foreach (var f in t.Housed.ToList())
        {
            if (t.Call(t.A, f)?.Box?.Theirs is not { Length: > 0 } sold) continue; t.Do(t.A, $"lift:{(int)sold[0].What}:1"); t.Do(t.A, "even"); string buy = $"shake:{t.A.Write()!.Box!.Stamp}"; long coins = t.A.Me.Coins; var there = t.A.At;
            t.A.At = new Point(there.X + 400, there.Y); Assert.Null(t.Do(t.A, buy)); Assert.Equal(coins, t.A.Me.Coins); Assert.Contains("too far", t.A.Word());
            t.B.At = there; foreach (string odd in new[] { "buy", "buy:", "buy:-1:0:1:1", "buy:0:9999:99999999999:1", "take:0", "bed:x", "till:-1", "trade:" + f.Id, "::::", "\0", "head:" }) { t.Do(t.B, odd); Assert.Contains("changed", t.B.Word()); }
            foreach (string odd in new[] { buy, "put:0:5", "lift:0:5", "coins:-100", "want:bed", "even" }) { t.Do(t.B, odd); Assert.Contains("too far", t.B.Word()); }
            Assert.Equal(5000, t.B.Me.Coins); return;
        }
        Assert.Fail("nobody had anything to sell");
    }

    [Fact]
    public void ATreeTakesAWhileAndWalkingOffLeavesItStanding()
    {
        var t = new Two(); t.A.Me.GiveArm(); var land = t.Realm.Land; int c = Enumerable.Range(0, t.A.Now.Trees.Length).First(i => t.A.Now.Trees[i] > 60 && Clear(i)); t.A.At = Sim_(c);
        var tree = new Point(t.A.At.X + 1.5, t.A.At.Y); string ask = FormattableString.Invariant($"tree:1.5:{tree.X}:{tree.Y}"); int logs = Realm.LogsOf(1.5f); Assert.Contains("fell a tree", t.A.Stands().Prompt);
        // Not one a long way off, nor one larger than trees are.
        foreach (string odd in new[] { FormattableString.Invariant($"tree:1.5:{tree.X + 9}:{tree.Y}"), FormattableString.Invariant($"tree:9:{tree.X}:{tree.Y}"), "tree:NaN:0:0", "tree:1.5", "tree:::", "cut:1", "cut:7" }) { t.Do(t.A, odd); Assert.Equal(Busy.None, t.A.Doing); }
        // Hacking away without a pause gets nobody further than their arms allow, and a step away ends it.
        t.Do(t.A, ask); Assert.Equal(Busy.Fell, t.A.Doing); Assert.True(t.A.Stands().Pace > 0.5); for (int i = 0; i < 50; i++) t.Do(t.A, "cut:1"); Assert.Equal(Busy.Fell, t.A.Doing); Assert.Equal(0, t.A.Me.Has(Ware.Log)); t.A.At = new(t.A.At.X + 2, t.A.At.Y); t.Wait(t.A, 1); Assert.Equal(Busy.None, t.A.Doing); t.A.At = Sim_(c);
        // Thirty strokes, or fifteen clean ones.
        foreach (var (cut, least, most) in new[] { ("cut:0", 29, 31), ("cut:1", 14, 16) })
        {
            int had = t.A.Me.Has(Ware.Log), n = 0; t.Do(t.A, ask); while (t.A.Doing == Busy.Fell && n < 50) { t.Wait(t.A, 1.2); t.Do(t.A, cut); n++; } Assert.InRange(n, least, most); Assert.Equal(had + logs, t.A.Me.Has(Ware.Log)); Assert.True(t.A.Downed); t.A.Downed = false;
        }
        // A sapling with the last log of the wood here can be cut from the bare ground beside it, and then there is nothing left.
        int bare = LivingWorld.Sim.Land.At(new(Sim_(c).X + LivingWorld.Sim.Land.Cell, Sim_(c).Y)); foreach (int i in LivingWorld.Sim.Land.Round(Sim_(c), 60)) land.Trees[i] = 0; land.Trees[c] = (byte)LivingWorld.Sim.Land.WoodFor(1); double edge = Sim_(c).X + LivingWorld.Sim.Land.Cell / 2.0;
        t.A.At = new(edge + 1, Sim_(c).Y); Assert.Equal(bare, LivingWorld.Sim.Land.At(t.A.At)); Assert.Contains("fell a tree", t.A.Stands().Prompt); int before = t.A.Me.Has(Ware.Log); string last = FormattableString.Invariant($"tree:0.4:{edge - 1}:{Sim_(c).Y}"); t.Do(t.A, last); Assert.Equal(Busy.Fell, t.A.Doing);
        for (int n = 0; n < 12 && t.A.Doing == Busy.Fell; n++) { t.Wait(t.A, 1.2); t.Do(t.A, "cut:0"); } Assert.Equal(before + 1, t.A.Me.Has(Ware.Log)); Assert.Equal(0, land.Trees[c]); t.Do(t.A, last); Assert.True(t.A.Barren); Assert.DoesNotContain("fell a tree", t.A.Stands().Prompt);
        bool Clear(int i) { t.A.At = Sim_(i); return t.A.Stands().Prompt.Contains("fell a tree"); }
        static Point Sim_(int i) => LivingWorld.Sim.Land.Middle(i);
    }

    [Fact]
    public void AStripOfLandHasOneMasterAndASecondPressLetsNothingElseGo()
    {
        var t = new Two(); var spots = t.Realm.Fields.Select(x => x.At).Concat(t.Realm.Places.Where(p => p.Living).SelectMany(p => Enumerable.Range(0, 300).Select(i => new Point(p.Centre.X + (80 + i) * Math.Cos(i * 2.4), p.Centre.Y + (80 + i) * Math.Sin(i * 2.4))))); Knob? take = null; long all = t.Coins;
        // Ground may look free from where they stand and turn out too narrow for a furrow. Then nothing is paid, and they walk on.
        Knob? Take(Dealings d) { t.Do(d, "close"); return Find(t.Do(d, "land"), k => k.Can && (k.Id == "strip" || k.Id.StartsWith("ground:"))); }
        // What somebody else had an eye on is come to terms about; what nobody wants is simply taken.
        void Press(Dealings d, Knob k) { t.Do(d, k.Id); if (k.Id == "strip" && d.Write()?.Box is { Pledges: { Length: > 0 } p }) t.Agree(d, p[0].Id); }
        foreach (var at in spots) { t.A.At = t.B.At = at; if ((take = Take(t.A)) != null && Find(t.Do(t.B, "land"), k => k.Can && k.Id == take.Value.Id) != null) { Press(t.A, take.Value); if (t.Realm.HoldingOf(t.A.Me) != null) break; Assert.NotEqual("", t.A.Word()); Assert.Equal(all, t.Coins); } t.Do(t.B, "close"); take = null; }
        Assert.NotNull(take); Press(t.B, take.Value); var h = t.Realm.HoldingOf(t.A.Me)!; Assert.Single(h.Strips); Assert.DoesNotContain(h.Strips[0], t.Realm.HoldingOf(t.B.Me)?.Strips ?? Array.Empty<Croft>()); Assert.Equal(all, t.Coins);
        // One more for the first of them, close by, and then both presses on "Let it go" for the same one.
        for (int i = 0; i < 400 && h.Strips.Count < 2; i++) { t.A.At = new(h.At.X + i * 0.5 * Math.Cos(i * 2.4), h.At.Y + i * 0.5 * Math.Sin(i * 2.4)); if (Take(t.A) is { } more) Press(t.A, more); t.Do(t.A, "close"); t.Do(t.A, "land"); }
        Assert.Equal(2, h.Strips.Count); var go = Find(t.A.Write(), k => k.Id.StartsWith("leaveland:"))!.Value; t.Do(t.A, go.Id); t.Do(t.A, go.Id); Assert.Single(h.Strips);
    }

    [Fact]
    public void WhateverIsPressedNothingBreaksAndNoCoinIsLost()
    {
        var t = new Two(); var dice = new Random(4); var pressed = new HashSet<string>(); var places = t.Realm.Places.Where(p => p.Living).ToList();
        foreach (var d in new[] { t.A, t.B }) { d.Me.Take(Ware.Plank, 20); d.Me.Take(Ware.Hammer, 3); d.Me.Take(Ware.Grain, 20); d.Me.Take(Ware.Stone, 5); }
        for (int hour = 0; hour < 24 * 30; hour++)
        {
            long all = Whole(); var p = places[hour / 72 % places.Count]; var spots = p.Families.Select(i => t.Realm.Families[i]).Where(f => !f.Gone && Realm.Roofed(f)).Select(f => f.Home!.Pitch.Door).Concat(t.Realm.Fields.Select(x => x.At).Where(a => Map.Distance(a, p.Centre) < 700)).Concat(p.Works.Select(w => w.Place.At)).Append(p.Centre).ToList();
            foreach (var d in new[] { t.A, t.B })
            {
                if (dice.Next(3) == 0) d.At = spots[dice.Next(spots.Count)]; t.Do(d, new[] { "close", "use", "mine", "land", "shop", "hunt", "gather", "horse" }[dice.Next(8)]); t.Wait(d, 8);
                for (int i = 0; i < 6 && d.Write() is { } page; i++)
                {
                    if (page.Box is { } box && dice.Next(2) == 0)
                    {
                        string say = dice.Next(7) switch { 0 when box.Yours.Length > 0 => $"put:{(int)box.Yours[dice.Next(box.Yours.Length)].What}:{dice.Next(4)}", 1 when box.Theirs.Length > 0 => $"lift:{(int)box.Theirs[dice.Next(box.Theirs.Length)].What}:{dice.Next(4)}", 2 or 3 when box.Pledges.Length > 0 => "want:" + box.Pledges[dice.Next(box.Pledges.Length)].Id, 4 => $"coins:{dice.Next(-20, 60)}", _ => "even" };
                        t.Do(d, say); pressed.Add(say.StartsWith("want:") ? say.Split('.')[0] : say.Split(':')[0]); if (dice.Next(2) == 0 && d.Write()?.Box is { Can: true }) { t.Shake(d); pressed.Add("shake"); } d.Word(); continue;
                    }
                    var all2 = page.Lines.SelectMany(l => l.Knobs).Where(k => k.Can).ToList(); if (all2.Count == 0) break; var k = all2[dice.Next(all2.Count)]; pressed.Add(k.Id.Split(':')[0]); t.Do(d, k.Id); t.Wait(d, 8); _ = d.Stands(); d.Word(); }
            }
            Assert.True(all == Whole(), $"{all - Whole()} coins gone in hour {hour}, after {string.Join(" ", pressed)}"); t.Turn();
        }
        Assert.True(pressed.Count >= 25, string.Join(" ", pressed)); Console.WriteLine("pressed: " + string.Join(" ", pressed.Order()));
        long Whole() => t.Realm.CountCoins() - t.Realm.CoinsBrought;      // goods put by as money, and silver dug and struck, come and go by the book
    }

    [Fact]
    public void APlayerComesBackAsWhoTheyWereWithWhatTheyHad()
    {
        string file = Path.Combine(Path.GetTempPath(), $"back-{Guid.NewGuid():N}.land"), secret = Visit.NewSecret(); Point left;
        try
        {
            using (var host = SharedLand.Land(file: file))
            {
                using var a = new Visit("127.0.0.1", host.Port, secret); Assert.True(SharedLand.Until(host, new[] { a }, () => a.Now != null && a.Stands.Purse.StartsWith("500 "), 40), a.Gone);
                using (var twin = new Visit("127.0.0.1", host.Port, secret)) { Assert.True(SharedLand.Until(host, new[] { a, twin }, () => twin.Gone != null)); Assert.Contains("already", twin.Gone); }
                var from = a.At; Assert.True(SharedLand.Until(host, new[] { a }, () => { a.Stand(left = new(from.X + 2, from.Y), 0, 0, Gait.Walk); a.Do("mine"); return a.Page is { Title: "You" }; })); left = new(from.X + 2, from.Y);
                host.Realm.Settlers[0].Take(Ware.Plank, 7); a.Dispose(); Assert.True(SharedLand.Until(host, Array.Empty<Visit>(), () => host.Players == 0)); Assert.True(host.Realm.Settlers[0].Lodges); host.Run(new CancellationToken(true));
            }
            using var again = SharedLand.Land(file: file); Assert.True(again.Realm.Settlers[0].Lodges);
            using var b = new Visit("127.0.0.1", again.Port, secret); using var c = new Visit("127.0.0.1", again.Port); Assert.True(SharedLand.Until(again, new[] { b, c }, () => b.Now != null && c.Now != null, 40));
            Assert.True(Map.Distance(b.At, left) < 0.01); Assert.Equal(2, again.Realm.Settlers.Count); Assert.False(again.Realm.Settlers[0].Lodges); Assert.Equal(7, again.Realm.Settlers[0].Has(Ware.Plank));
            Assert.DoesNotContain(secret, File.ReadAllText(file + ".players"));
        }
        finally { File.Delete(file); File.Delete(file + ".players"); }
    }

    /// <summary>
    /// Trolls set out for a village. Both players in it hear the bell once. One gives their word in the trade box, the village stands and the other
    /// hears of that; it is told afterwards how it went, and remembered who came. One who leaves the land is not counted on.
    /// </summary>
    [Fact]
    public void TheBellIsHeardAndAVillageStandsWithWhoeverGivesTheirWord()
    {
        var t = new Two(4, 1); var r = t.Realm; bool kept = false, broken = false; int raids = 0; var why = new List<string>(); foreach (var d in new[] { t.A, t.B }) d.Me.Lodges = true;
        for (int day = 0; day < 8 * World.DaysPerYear && !(kept && broken); day++)
        {
            t.Frames.Skip(24 - t.A.Now.Hour - 1 + 9); t.Turn(); if (r.Places.FirstOrDefault(p => r.RaidOn(p.Id) is { Stand: 0 } && r.WouldStandWith(t.A.Me, p.Id) > 0) is not { } s) continue; raids++; var on = r.RaidOn(s.Id)!;
            var well = r.Works.Concat(s.Works).Where(w => w.Plan == "well").Select(w => w.Place.At).OrderBy(p => Map.Distance(p, s.Centre)).First(); foreach (var d in new[] { t.A, t.B }) { d.Do("close", 0); d.At = Dealings.Nowhere; t.Wait(d, 2); d.Word(); d.Bell = false; d.At = well; t.Wait(d, 2); }
            string a = t.A.Word(), b = t.B.Word(); Assert.StartsWith("The bell rings.", a); Assert.Contains($"{on.Trolls} trolls of", b); Assert.DoesNotContain("[", a); Assert.True(t.A.Bell && t.B.Bell); t.A.Bell = t.B.Bell = false; Assert.Equal("", t.A.Stands().Way);
            for (int i = 0; i < 3; i++) { t.Wait(t.A, 2); t.Wait(t.B, 2); } Assert.False(t.A.Bell || t.B.Bell); Assert.DoesNotContain("bell", t.A.Word());
            // The word is given as anything else is agreed to, to whoever is there to hear it: at a door there is always somebody.
            t.Ask(t.A, s.Id); if (t.Do(t.A, "muster")?.Box?.Pledges.Any(p => p.Id == $"stand.{s.Id}") != true) { why.Add($"{s.Name}: nobody to give it to"); continue; }
            t.Agree(t.A, $"stand.{s.Id}"); Assert.True(r.StandsWith(t.A.Me, s.Id)); int stand = r.RaidOn(s.Id)!.Stand; Assert.True(stand > 0); t.A.Word();
            t.Wait(t.B, 2); string heard = t.B.Word(); Assert.Contains($"{stand} of {s.Name} stand against them. A stranger has said they will stand with them.", heard); Assert.True(t.B.Bell); t.Wait(t.A, 2); Assert.Contains("You have said you will stand with them", t.A.Word()); Assert.Contains($"by {on.Hour - 1}:20", t.A.Stands().Way);
            // B leaves after giving their word too: nobody counts on them, and nothing is held against them.
            r.StandWith(t.B.Me, s.Id); Assert.True(r.StandsWith(t.B.Me, s.Id)); t.B.Forsake(); Assert.False(r.StandsWith(t.B.Me, s.Id)); Assert.Equal(stand, r.RaidOn(s.Id)!.Stand);
            // The first time they stay. The next time they go off, and it is found out.
            if (kept) t.A.At = new(s.Centre.X + 3000, s.Centre.Y); int had = r.WordKept(s, t.A.Me), broke = r.WordBroken(s, t.A.Me); string told = ""; int today = t.A.Now.Day; for (int h = 0; h < 24 && t.A.Now.Day == today; h++) { t.Turn(); t.Wait(t.A, 2); told += t.A.Word(); if (t.A.Now.Day == today && t.A.Now.Hour <= on.Hour) Assert.DoesNotContain("fall on", told); }
            Assert.Contains($"trolls fall on {s.Name}.", told); Assert.Equal(0, r.WordBroken(s, t.B.Me)); if (kept) { Assert.Contains("You were not there, and it will be remembered.", told); Assert.Equal(broke + 1, r.WordBroken(s, t.A.Me)); broken = true; } else { Assert.Contains("a stranger with them", told); Assert.Contains("will remember that you came", told); Assert.Equal(had + 1, r.WordKept(s, t.A.Me)); kept = true; }
        }
        Assert.True(kept && broken, $"{raids} raids, kept {kept}, broken {broken}. {string.Join("; ", why)}");
    }

    /// <summary>A baker with bread to spare is led to a stall of their own, and lives from what it takes: the ground, a helper, goods on it, and its coins without losing the helper.</summary>
    [Fact]
    public void AStallOfOnesOwnEarnsWhileItsKeeperIsAway()
    {
        var said = new List<string>(); for (int nth = 5; nth >= 0; nth--)      // two lands, three markets in each: a stall does not pay everywhere, and some places want a permit first
        {
            var t = new Two(8, nth < 3 ? 2 : 3); var r = t.Realm; var d = t.A; var me = d.Me; me.Lodges = true; var home = r.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).ElementAt(nth % 3); d.At = home.Centre; d.Aims();
            t.Do(d, "heart:stall"); r.Bring(me, 1500); me.Take(Ware.Hammer, 2); me.Take(Ware.Grain, 20); Bench? oven = null;
            for (int i = 0; i < 900 && oven == null; i++) { double q = 6 + i * .3; oven = r.BeginShop(me, new Point(home.Centre.X + q * Math.Cos(i * 2.4), home.Centre.Y + q * Math.Sin(i * 2.4)), Job.Baker); }
            if (oven == null) continue; foreach (var (w, n) in Callings.Of(Job.Baker)!.Kit) me.Take(w, (int)Math.Ceiling(n));
            for (int day = 0; day < 12 && !oven.Gear.Ready; day++) { while (r.WorkShop(me, oven.At).Done) { } Tomorrow(); }
            Assert.True(oven.Gear.Ready); me.Take(Ware.Bread, 40); me.Take(Ware.Plank, Realm.StallPlanks); if (r.StallFor(me) == null) { said.Add($"no stall would pay in {home.Name}"); continue; }
            long fetched = 0; int days = 0; Booth? stall = null; for (; days < 12 && fetched == 0; days++)
            {
                for (int step = 0; step < 6 && d.Aims().Here.FirstOrDefault(p => p.Id == "stall.best") is { } p; step++)
                {
                    said.Add($"{nth}.{days}: {p.What}"); d.At = p.At; long all = r.CountCoins();
                    if (p.What.StartsWith("Take a stall")) { t.Do(d, "close"); t.Do(d, "mine"); Assert.Contains("open", d.Write()!.Lines.SelectMany(l => l.Knobs).Where(k => k.Can).Select(k => k.Id)); t.Do(d, "open"); stall = r.Booths.Last(b => b.Keeper == me); }
                    else if (p.What.StartsWith("Find somebody"))
                    {
                        Seen(); t.Do(d, "till:100"); var box = t.Do(d, "hands")!.Box!; t.Do(d, $"want:{box.Pledges.First(x => x.Id.StartsWith($"clerk.{stall.Id}.")).Id}"); t.Shake(d); Assert.True(stall.Clerk >= 0);
                    }
                    else if (p.What.StartsWith("Put your"))
                    {
                        var what = Enum.GetValues<Ware>().First(w => !Callings.Service(w) && me.Has(w) > 0 && p.What.Contains(Realm.Named(w))); int had = me.Has(what) + stall!.Has(what); bool first = stall.Ask(what) == 0; var page = Seen();
                        if (Find(page, k => k.Can && k.Id.StartsWith($"shelve:{(int)what}:")) is not { } puts) { Assert.Fail($"{p.What}, but the page has\n{string.Join("\n", page.Lines.Select(l => $"{l.Text} [{string.Join(", ", l.Knobs.Select(k => k.Id))}]"))}"); return; }
                        t.Do(d, puts.Id); Assert.True(stall.Has(what) > 0); Assert.Equal(had, me.Has(what) + stall.Has(what)); if (first) Assert.Equal(r.GoesFor(home.Market, what), stall.Ask(what));
                    }
                    else if (p.What.StartsWith("Fetch"))
                    {
                        long purse = me.Coins; int clerk = stall!.Clerk; Assert.True(stall.Till > 100, "there is more in the till than was put in"); var take = Seen().Lines.SelectMany(l => l.Knobs).First(k => k.Label.Contains("leaving three days")); Assert.True(take.Can); t.Do(d, take.Id); fetched = me.Coins - purse;
                        Assert.Equal(p.Pay, fetched); Assert.Equal(r.StallCosts(home) * 3, stall.Till); Tomorrow(); Assert.Equal(clerk, stall.Clerk); break;
                    }
                    else break;
                    Assert.Equal(all, r.CountCoins());
                }
                if (stall != null && fetched == 0) { me.Take(Ware.Bread, 6); }      // what their oven makes in the day
                Tomorrow();
            }
            said.Add($"{nth}: {fetched} fetched after {days} days"); if (fetched > 0) return;

            Sheet Seen() { t.Do(d, "close"); t.Do(d, "mine"); return t.Do(d, "stall")!; } void Tomorrow() { do t.Turn(); while (t.A.Now.Hour != 9); d.Now = t.A.Now; }
        }
        Assert.Fail(string.Join("\n", said));
    }

    /// <summary>Whoever does what the list says, and nothing else, hires a bench, buys what it takes, works at it spell after spell and sells what they made, all through the pages a guest of a server has.</summary>
    [Fact]
    public void SomebodyLivesByACraftDoingWhatTheListSays()
    {
        var said = new List<string>(); foreach (int seed in new[] { 1, 2, 4 })
        {
            var t = new Two(8, seed); var r = t.Realm; var d = t.A; var me = d.Me; me.Lodges = true; d.At = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First().Centre; d.Aims(); t.Do(d, "heart:trade"); Assert.Equal("trade", me.HeartOn); int hired = 0, bought = 0, spells = 0, sold = 0;
            for (int day = 0; day < 8 && sold == 0; day++)
            {
                for (int step = 0, stuck = 0; step < 25 && stuck < 2 && sold == 0; step++)
                {
                    var all = d.Aims().Here; var p = all.FirstOrDefault(p => p.Id == "tool") ?? all.FirstOrDefault(p => p.Id == "craft.day.best") ?? (spells > 0 ? all.FirstOrDefault(p => p.Id == "sell.here.best") : null); if (p == null) break; said.Add($"{seed}.{day}: {p.What}"); d.At = p.At; string was = State(); t.Do(d, "close");
                    int family = r.Families.Where(f => !f.Gone).OrderBy(f => Map.Distance(Realm.Roofed(f) ? f.Home!.Pitch.Door : r.HomeOf(f), p.At)).First().Id;
                    if (p.What.StartsWith("Work as") && p.What.EndsWith("for a day")) { Knocks(family); if (r.Terms(me, family, d.At).FirstOrDefault(x => x.Id.StartsWith("bench.")) is not { } term) { said.Add("no bench at that door"); break; } t.Do(d, $"want:{term.Id}"); Even(); if (State() != was) hired++; }
                    else if (p.What.StartsWith("Work as") || p.What.StartsWith("Put ")) { t.Do(d, "use"); Assert.Equal(Busy.Craft, d.Stands().Doing); double left = me.DayLeft(r.Day); int n = 0; while (d.Stands().Doing == Busy.Craft && n++ < 40) t.Wait(d, 10); spells += n; if (left > 0.5 && p.What.StartsWith("Work as") && me.DayLeft(r.Day) < 0.01) Assert.True(n > 1, "one press goes on until the day is done"); }
                    else if (p.What.StartsWith("Buy"))
                    {
                        Knocks(family); foreach (var b in r.Dealing(me, family).Where(b => b.Sells && (p.Id == "tool" ? Callings.Tool(b.What) && p.What.Contains(Realm.Counted(1, b.What)[2..]) : p.What.Contains($"{Realm.Named(b.What)}") || p.What.Contains(Realm.Counted(1, b.What)))).Take(1)) t.Do(d, $"lift:{(int)b.What}:{(int.TryParse(p.What.Split(' ')[1], out int n) ? n : 1)}"); Even(); if (State() != was) bought++;
                    }
                    else if (p.What.StartsWith("Set up as")) { t.Do(d, "shop"); var page = d.Write()!; Assert.Contains("A day at it would leave you about", string.Join(" ", page.Lines.Select(l => l.Text))); var craft = Realm.OwnCrafts.First(c => p.What.EndsWith(" " + c.Name)); t.Do(d, $"beginshop:{(int)craft.Job}"); }
                    else if (p.What.StartsWith("Sell")) { long had = me.Coins; Knocks(family); foreach (var b in r.Dealing(me, family).Where(b => !b.Sells && me.Has(b.What) > 0 && !Callings.Tool(b.What))) t.Do(d, $"put:{(int)b.What}:{Math.Min(b.Count, me.Has(b.What))}"); Even(); if (me.Coins > had) sold++; }
                    stuck = State() == was ? stuck + 1 : 0;
                }
                if (sold == 0) { do t.Turn(); while (t.A.Now.Hour != 9); d.Now = t.A.Now; }
            }
            said.Add($"{seed}: hired {hired}, bought {bought}, spells {spells}, sold {sold}, {me.Coins} coins"); if (hired > 0 && spells > 0 && sold > 0) return;

            void Knocks(int family)
            {
                // Turned to the door they stand at, as anybody who walked up to it is: F answers only to what is before them.
                if (r.Families[family] is var near && Realm.Roofed(near) && Map.Distance(near.Home!.Pitch.Door, d.At) < 1) Two.AtDoor(d, near.Home);
                var p = t.Do(d, "use"); if (p?.Title.StartsWith($"The {r.NameOf(r.Families[family])} family") == true) return; if (Find(p, k => k.Id == $"trade:{family}") is { Can: true } k) t.Do(d, k.Id); else if (Find(t.Do(d, "shop"), k => k.Id == $"trade:{family}") is { Can: true } bench) t.Do(d, bench.Id);
            }
            string State() => $"{me.Coins} {me.Weight} {me.DayLeft(r.Day):0.00} {r.Benches.Count}"; void Even() { t.Do(d, "even"); if (d.Write()?.Box is { } b) t.Do(d, $"shake:{b.Stamp}"); }
        }
        Assert.Fail(string.Join("\n", said));
    }

    /// <summary>What is said to them, but for being told that they are at the camp before the others.</summary>
    static string Heard(Dealings d) => d.Word() is { } w && !w.Contains("keep off until they come") ? w : "";

    /// <summary>One waits at the camp and the other goes with those of the village, and both are there. What a camp has laid by is what there is to share once those of the village have what they asked for. With none, whoever was there is told so.</summary>
    [Theory, InlineData(50_000), InlineData(0)]
    public void TwoGoAlongAgainstTrollsAndShareAndOneWhoLeftDoesNot(long hoard)
    {
        // Lands where a march was won when this was written come first.
        var why = new List<string>(); foreach (int seed in new[] { 8, 21, 17 }.Concat(Enumerable.Range(1, 7)))
        {
            var t = new Two(8, seed); var r = t.Realm; var c = new Dealings(t.Frames, r.Settle(0)) { Now = t.A.Now, Part = 0.5 };
            // Every camp of a land is tried, not only the first: which village will go, and for how much, changes with the lands.
            var camps = r.Places.Where(p => p.Living).SelectMany(p => r.Threats(p.Id).Where(x => !x.Road && x.Trolls is > 2 and < 40 && r.MusterFor(p.Id, x.Clan, false) == null).Select(x => (S: p, x.Clan, x.At))).ToList();
            if (camps.Count == 0) { why.Add($"{seed}: no camp to march on, of {string.Join(",", r.Clans.Where(c => c.Members.Count > 0).Select(c => c.Members.Count))}"); continue; }
            foreach (var n in camps)
            {
                var well = r.Works.Concat(n.S.Works).Where(w => w.Plan == "well").Select(w => w.Place.At).OrderBy(p => Map.Distance(p, n.S.Centre)).FirstOrDefault(); foreach (var d in new[] { t.A, t.B, c }) d.At = well; var key = $"{n.Clan}:0";
                var page = t.Ask(t.A, n.S.Id); if (Find(page, k => k.Id == "muster") is null) { why.Add($"{seed}: nobody in {n.S.Name} to ask"); continue; } t.Do(t.A, "muster"); t.Agree(t.A, $"call.{key.Replace(':', '.')}"); var m = r.MusterFor(n.S.Id, n.Clan, false); if (m == null || m.Asks < 0) { why.Add($"{seed}: {(m == null ? "no call went out" : "nobody will go at any price")}"); continue; } r.CallOut(t.A.Me, n.S.Centre, n.Clan, false, 0);
                r.CallOut(r.Settle(m.Asks + 5000), n.S.Centre, n.Clan, false, m.Asks + 5000);
                foreach (var d in new[] { t.A, t.B, c }) { t.Ask(d, n.S.Id); t.Do(d, "muster"); t.Agree(d, $"go.{key.Replace(':', '.')}"); d.Word(); } Assert.Equal(3, m.With.Count); Assert.Contains("2 more strangers", string.Join(" ", t.A.Write()!.Lines.Select(l => l.Text)));
                c.Forsake(); Assert.Equal(2, m.With.Count); var coins = typeof(Clan).GetMember("Coins", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)[0]; if (coins is FieldInfo q) q.SetValue(r.Clans[n.Clan], hoard); else ((PropertyInfo)coins).SetValue(r.Clans[n.Clan], hoard); long a = t.A.Me.Coins, b = t.B.Me.Coins; int won = r.MarchesWon; string said = ""; bool way = false;
                for (int h = 0; h < 24 * 8 && said == ""; h++) { foreach (var d in new[] { t.A, t.B, c }) { d.At = d != t.B ? n.At : m.Party.Select(i => t.Frames.Where(i, d.Part, d.Now)).FirstOrDefault(w => w is { Indoors: false })?.At ?? well; t.Wait(d, 2); } way |= t.A.Stands().Way.Contains("trolls"); said += Heard(t.A); t.Turn(); c.Now = t.A.Now; }
                if (r.MarchesWon == won) { why.Add($"{seed}: not won, lost {r.MarchesLost}, told '{said}'"); continue; } Assert.True(way); Assert.Contains("2 strangers", said); Assert.Contains(t.A.Me.Coins > a ? "Your share is" : "nothing was left to share", said); if (hoard > 0) Assert.True(t.A.Me.Coins > a); Assert.Equal(t.A.Me.Coins - a, t.B.Me.Coins - b); Assert.Equal(0, c.Me.Coins); return;
            }
        }
        Assert.Fail("no march was won. " + string.Join("; ", why));
    }

    /// <summary>Where too many of those who said they would come stay away, nobody strikes a blow. Whoever came is told, and is still counted on; whoever did not is told that they are not.</summary>
    [Fact]
    public void WhenAMarchTurnsBackBothWhoeverCameAndWhoeverStayedAwayAreTold()
    {
        var why = new List<string>(); foreach (int seed in Enumerable.Range(1, 10))
        {
            var t = new Two(8, seed); var r = t.Realm;
            foreach (var n in r.Places.Where(p => p.Living).SelectMany(p => r.Threats(p.Id).Where(x => !x.Road && x.Trolls > 4 && r.MusterFor(p.Id, x.Clan, false) == null).Select(x => (S: p, x.Clan, x.At))).ToList())
            {
                r.CallOut(r.Settle(3_000_000), n.S.Centre, n.Clan, false, 0); if (r.MusterFor(n.S.Id, n.Clan, false) is not { Asks: >= 0, Out: < 0 } m) { why.Add($"{seed}: nobody would go"); continue; }
                var well = r.Works.Concat(n.S.Works).Where(w => w.Plan == "well").Select(w => w.Place.At).OrderBy(p => Map.Distance(p, n.S.Centre)).FirstOrDefault(); foreach (var d in new[] { t.A, t.B }) { t.Ask(d, n.S.Id); t.Do(d, "muster"); t.Agree(d, $"go.{n.Clan}.0"); d.Word(); } if (m.With.Count != 2) { why.Add($"{seed}: nobody in {n.S.Name} to ask"); continue; }
                foreach (var f in Enumerable.Range(0, 40).Select(_ => r.Settle(0)).ToList()) { r.GoAlong(f, m, true); r.Stands(f, new(0, 0)); } r.CallOut(r.Settlers[2], n.S.Centre, n.Clan, false, m.Asks + 2000); int turned = r.MarchesTurnedBack; string a = "", b = ""; int hour = -1, seen = -1;
                for (int h = 0; h < 24 * 7 && r.Musters.Contains(m) && (a == "" || b == ""); h++)
                {
                    t.A.At = n.At; t.B.At = well; t.Wait(t.A, 2); t.Wait(t.B, 2); if (m.Out >= 0) hour = m.Hour; a += Heard(t.A); b += Heard(t.B); if (a != "" && seen < 0) seen = t.A.Now.Hour; t.Turn();
                }
                if (r.MarchesTurnedBack == turned) { why.Add($"{seed}: they did not turn back, told '{a}'"); continue; }
                Assert.Contains("turn back without a blow", a); Assert.Contains("still count on you", a); Assert.Contains("turn back without a blow", b); Assert.Contains("You were not there", b); Assert.Equal((hour + 1) % 24, seen); Assert.Contains(t.A.Me, m.With); Assert.DoesNotContain(t.B.Me, m.With);
                // Once is enough.
                for (int h = 0; h < 5; h++) { t.B.At = well; t.Wait(t.A, 2); t.Wait(t.B, 2); Assert.DoesNotContain("turn back", t.A.Word() ?? ""); Assert.Null(t.B.Word()); t.Turn(); } return;
            }
        }
        Assert.Fail("no march turned back. " + string.Join("; ", why));
    }

    /// <summary>Three have said they will come. Once the village is on the road one loses their line, and is back in time; one stays where they are; one says that they will not come after all, and is told first what that is.</summary>
    [Fact]
    public void WhoeverComesBackInTimeHasKeptTheirWordAndWhoeverStaysAwayHasNot()
    {
        var why = new List<string>(); foreach (int seed in new[] { 8, 21, 17 }.Concat(Enumerable.Range(1, 7)))
        {
            var t = new Two(8, seed); var r = t.Realm; var c = new Dealings(t.Frames, r.Settle(0)) { Now = t.A.Now, Part = 0.5 };
            foreach (var n in r.Places.Where(p => p.Living).SelectMany(p => r.Threats(p.Id).Where(x => !x.Road && x.Trolls is > 2 and < 40 && r.MusterFor(p.Id, x.Clan, false) == null).Select(x => (S: p, x.Clan, x.At))).ToList())
            {
                r.CallOut(r.Settle(3_000_000), n.S.Centre, n.Clan, false, 0); if (r.MusterFor(n.S.Id, n.Clan, false) is not { Asks: >= 0, Out: < 0 } m) { why.Add($"{seed}: nobody would go"); continue; } r.CallOut(r.Settlers[^1], n.S.Centre, n.Clan, false, m.Asks + 5000);
                var key = $"{n.Clan}:0"; void Reads(Dealings d) { t.Ask(d, n.S.Id); t.Do(d, "muster"); }
                foreach (var d in new[] { t.A, t.B, c }) { Reads(d); t.Agree(d, $"go.{key.Replace(':', '.')}"); d.Word(); } if (m.With.Count != 3) { why.Add($"{seed}: nobody in {n.S.Name} to ask"); continue; }
                for (int h = 0; h < 24 * 7 && r.Musters.Contains(m) && !r.OnTheRoad(m); h++) { Reads(c); t.Turn(); c.Now = t.A.Now; } if (!r.Musters.Contains(m) || !r.OnTheRoad(m)) { why.Add($"{seed}: nobody set out"); continue; }
                // What was read before they set out does not break a word. What is read now does, and says so.
                t.Do(c, $"goalong:{key}:0"); Assert.Contains("break your word", c.Word()); Assert.Contains(c.Me, m.With); Reads(c); Assert.Equal("Stay behind and break your word", Find(c.Write()!, k => k.Id == $"goalong:{key}:2")?.Label); t.Do(c, $"goalong:{key}:2"); Assert.Contains("It will be remembered", c.Word()); Assert.DoesNotContain(c.Me, m.With);
                t.A.At = n.At; t.Wait(t.A, 1); t.A.Forsake(); t.B.At = n.At; t.Wait(t.B, 1); t.B.Forsake(); Assert.Contains(t.A.Me, m.With);
                var back = new Dealings(t.Frames, t.A.Me) { Now = t.A.Now, Part = 0.5, At = n.At }; for (int h = 0; h < 24 && r.WordKept(n.S, t.A.Me) + r.WordBroken(n.S, t.A.Me) == 0; h++) { t.Wait(back, 2); t.Turn(); back.Now = c.Now = t.A.Now; }
                Assert.Equal((1, 0), (r.WordKept(n.S, back.Me), r.WordBroken(n.S, back.Me))); foreach (var d in new[] { t.B, c }) Assert.Equal((0, 1), (r.WordKept(n.S, d.Me), r.WordBroken(n.S, d.Me)));
                Reads(c); Assert.Contains("stayed away once. Your word counts for 33%", string.Join(" ", c.Write()!.Title, c.Write()!.Note)); return;
            }
        }
        Assert.Fail("nobody set out. " + string.Join("; ", why));
    }

    [Fact]
    public void AVillagerHelpsAtAPlayersBenchForWages()
    {
        var t = new Two(); var r = t.Realm; var c = r.Places.OrderByDescending(p => p.People).First().Centre; Point? spot = null; for (int i = 0; i < 600 && spot == null; i++) { var p = new Point(c.X + (9 + i * 0.25) * Math.Cos(i * 2.4), c.Y + (9 + i * 0.25) * Math.Sin(i * 2.4)); if (r.NoShop(t.A.Me, p) == null) spot = p; } t.A.At = spot!.Value;
        t.A.Me.Take(Ware.Plank, 10); t.A.Me.Take(Ware.Iron, 1); t.A.Me.Take(Ware.Hammer, 1); t.Do(t.A, "shop"); t.Do(t.A, $"beginshop:{(int)Job.Weaver}"); var x = r.ShopAt(t.A.Me, t.A.At)!; for (int d = 0; d < 20 && !x.Gear.Ready; d++) { while (r.WorkShop(t.A.Me, t.A.At).Done && !x.Gear.Ready) { } for (int h = 0; h < 24; h++) t.Turn(); } Assert.True(x.Gear.Ready);
        t.Do(t.A, "close"); t.Do(t.A, "shop"); Assert.False(x.Shop); Assert.DoesNotContain(r.Terms(t.A.Me, x.Place, Talk.Hands, x.At), term => term.Id.StartsWith("benchhand."));
        Assert.NotNull(Find(t.A.Write(), k => k.Id == "shopstatus:1" && k.Can)); t.Do(t.A, "shopstatus:1"); Assert.True(x.Shop);
        Assert.Contains(r.Terms(t.A.Me, x.Place, Talk.Hands, x.At), term => term.Id.StartsWith("benchhand."));
        t.A.Me.Take(Ware.Wool, 12); long all = r.CountCoins() - r.CoinsBrought; if (Find(t.A.Write(), _ => true) == null) t.Do(t.A, "shop"); t.A.Write(); t.Do(t.A, "layby"); t.Do(t.A, "benchtill:1000"); Assert.Equal(1000, x.Till); Assert.True(x.Has(Ware.Wool) >= 12);
        for (int i = 0; i < 6; i++) if (Find(t.A.Write(), k => (k.Id == "hands" || k.Id.StartsWith("seekhand:")) && !k.Id.EndsWith(":0") && k.Label != "Offer less") is { } more) { t.Do(t.A, more.Id); if (more.Id != "hands") continue; long till = x.Till; t.Agree(t.A, t.A.Write()!.Box!.Pledges.First(p => p.Id.StartsWith("benchhand.")).Id); Assert.True(x.Most > 0 && x.Till == till + x.Most); t.Do(t.A, "shop"); t.Do(t.A, "benchtillout"); t.Do(t.A, "benchtill:1000"); } Assert.True(x.Most > 0);
        t.Do(t.A, "benchtill:-500"); Assert.Equal(1000, x.Till);       // not a button of the page
        int cloth = x.Has(Ware.Cloth); for (int h = 0; h < 72 && x.HandOn < 0; h++) t.Turn(); Assert.True(x.HandOn >= 0, x.Word); Assert.True(x.Has(Ware.Cloth) > cloth && x.Till < 1000); Assert.Equal(all, r.CountCoins() - r.CoinsBrought);       // a family new to the land may come in meanwhile, with money of its own
        t.Do(t.A, "close"); t.Do(t.A, "shop"); Assert.NotNull(Find(t.A.Write(), k => k.Id == "shopstatus:0" && k.Can)); t.Do(t.A, "shopstatus:0"); Assert.False(x.Shop); Assert.Equal(0, x.Most); Assert.Equal(0, x.Till);
    }

    [Fact]
    public void ShopStatusIsSeenByBothPlayers()
    {
        var (host, a, b, both, ann, bob) = SharedFights.Pair(); using var h = host; using var v = a; using var w = b;
        var r = host.Realm; r.OutfitBenches(ann); var bench = r.Benches.First(x => x.Keeper == ann && x.Gear.Ready);
        SharedFights.Place(host, a, bench.At); SharedFights.Place(host, b, new(bench.At.X + 2, bench.At.Y));
        bool Sees(Visit who, bool shop) => who.Things.Any(t => t.Craft == bench.Job && Map.Distance(new(t.X, t.Y), bench.At) < 0.1 && t.IsShop == shop);
        Assert.True(SharedLand.Until(host, both, () => Sees(a, false) && Sees(b, false)));
        a.Do("shop"); Assert.True(SharedLand.Until(host, both, () => Find(a.Page, k => k.Id == "shopstatus:1" && k.Can) != null));
        a.Do("shopstatus:1"); Assert.True(SharedLand.Until(host, both, () => bench.Shop && Sees(a, true) && Sees(b, true)));
        Assert.True(SharedLand.Until(host, both, () => Find(a.Page, k => k.Id == "shopstatus:0" && k.Can) != null)); a.Do("shopstatus:0"); Assert.True(SharedLand.Until(host, both, () => !bench.Shop && Sees(a, false) && Sees(b, false)));
    }

    /// <summary>Whoever is wanted by name pays for it of their own accord to whoever they ask in the village, once, with their face bare; those they harmed have their loss back.</summary>
    [Fact]
    public void AFineIsPaidOfOnesOwnAccord()
    {
        var t = new Two(); var r = t.Realm; var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var well = r.Works.First(w => w.Plan == "well" && r.PlaceAt(w.Place.At) == s).Place.At; foreach (var d in new[] { t.A, t.B }) d.At = new(well.X + 1, well.Y); var (me, harmed) = (t.A.Me, t.B.Me);
        r.Wronged(CrimeKind.Robbery, me, harmed, t.A.At, 300, new()); var wrong = Assert.Single(r.WrongsDoneTo(harmed)); wrong.Named.Add(s.Id); long fine = r.FineOn(me, s.Id), all = t.Coins, had = harmed.Coins, chest = s.Treasury; Assert.True(fine > 300);
        
        // Wanted there, they are shunned at every door, and are still told at it what is held against them. Nobody else is about.
        Sheet? page = null; int about = t.A.Now.Count; t.A.Now.Count = 0; foreach (var f in t.Housed.Where(f => f.Place == s.Id)) { Two.AtDoor(t.A, f.Home!); t.Do(t.A, "close"); page = t.Do(t.A, "use"); if (page?.Note == "They want nothing to do with you.") break; }
        t.A.Now.Count = about; Assert.Equal("They want nothing to do with you.", page?.Note); Assert.Null(Find(page, k => k.Id == "jobs")); Assert.NotNull(Find(page, k => k.Id == "debts")); page = t.Do(t.A, "debts"); var one = Assert.Single(page!.Box!.Pledges); Assert.Equal($"fine.{fine}", one.Id);
        me.Take(Ware.Cloth, 1); r.MakeHood(me); r.Hood(me, true); t.Agree(t.A, one.Id); Assert.Equal(5000, me.Coins); r.Hood(me, false); t.Do(t.A, "clear"); t.Agree(t.A, one.Id);
        Assert.Equal(5000 - fine, me.Coins); Assert.Equal(had + 300, harmed.Coins); Assert.Equal(chest + fine - 300, s.Treasury); Assert.Equal(all, t.Coins); Assert.Equal(0, r.FineOn(me, s.Id)); Assert.False(r.LookedFor(me, s.Id)); Assert.Empty(t.A.Write()!.Box!.Pledges);
    }
}
