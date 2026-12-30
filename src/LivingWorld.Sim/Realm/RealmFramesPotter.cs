namespace LivingWorld.Sim;

/// <summary>
/// Nobody stands like a post at what they do. Between one errand and the next whoever works goes to and fro about the work, and children
/// run about, chase each other and creep up on the grown. Every round begins and ends where the errand put them, so the hour before and the
/// hour after find them where they ought to be. Nothing here changes the land's own business.
/// </summary>
public sealed partial class RealmFrames
{
    /// <summary>How many seconds an hour lasts for those who look on. Zero, or an hour too short to see anybody step aside in: nobody potters.</summary>
    public double HourSeconds;
    /// <summary>How far people get in an hour about their day as it is seen: at an easy walk where the hour is long enough to be watched. What a day's work comes to is reckoned by the realm, and not by this.</summary>
    double DayPace => HourSeconds >= 300 ? Math.Min(Map.WalkMetresPerHour, Map.WalksASecond * HourSeconds) : Map.WalkMetresPerHour;
    const double Strolls = 1.4, Runs = 4.4, Creeps = 1.1;

    // shortcut: two on their rounds may for a moment stand on one spot; have them claim their spots as Apart does if it is ever seen.
    void Potter(Frame f)
    {
        if (HourSeconds < 60) return; var pranks = new List<Prank>();
        // The grown first, so that the children know where they will be standing; then each child after those it may run behind.
        for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Look is Look.Commoner or Look.Guard) Rounds(f, i, pranks);
        for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Look == Look.Child) Rounds(f, i, pranks);
        Within(f); f.Pranks = pranks.ToArray();
    }

    void Rounds(Frame f, int i, List<Prank> pranks)
    {
        var w = f.Walkers[i]; if (w.Fights || w.FallsAt < 2) return; var stands = new List<(float From, float Until)>();
        if (w.Path == null) stands.Add((0, 1)); else { stands.Add((0, w.Start)); if (w.Halts != null) foreach (var h in w.Halts) stands.Add((h.From, h.Until)); stands.Add((w.Stop, 1)); }
        List<Round>? all = null;
        foreach (var (from, until) in stands)
        {
            // What they are at may change while they stand.
            var cuts = new List<float> { from }; if (w.Stances != null) foreach (var s in w.Stances) if (s.From > cuts[^1] && s.From < until) cuts.Add(s.From); cuts.Add(until);
            for (int k = 1; k < cuts.Count; k++)
            {
                float a = cuts[k - 1], b = cuts[k]; double mid = (a + b) / 2.0; if ((b - a) * HourSeconds < 12 || !w.At(mid, out var at, out double facing, out _)) continue;
                var pose = w.PoseAt(mid); bool works = w.WorksAt(mid); if (pose is not (Pose.None or Pose.Plays or Pose.Tends)) continue;
                all ??= new(); About(f, w, a, b, at, facing, works, pose == Pose.Plays, all, pranks);
            }
        }
        if (all is { Count: > 0 }) f.Walkers[i].Rounds = all;
    }

    void About(Frame f, Walker w, float from, float until, Point home, double facing, bool works, bool plays, List<Round> all, List<Prank> pranks)
    {
        var r = Realm; var p = r.Souls[w.Id]; var streets = p.Family >= 0 ? r.Places[r.Families[p.Family].Place].Streets : null; if (streets?.Knows(home) != true) streets = r.Places.FirstOrDefault(s => s.Living && s.Streets.Knows(home))?.Streets;
        int number = 0; double Dice() => World.Own(p.Seed + r.Day * 31 + _hour, (int)(from * 3600) + 7919 * number++, 211);
        bool minds = works && Array.Exists(f.Counters, c => Map.Distance(c.At, home) < 1.5), shut = streets != null && !streets.Open(home), small = plays && p.Years(r.Day) < 5, roams = w.Job is Job.Farmer or Job.Woodcutter or Job.Miner;
        // What stands in the way out of doors and has no plot: stalls, wells and notice boards.
        var things = f.Counters.Where(_ => !minds).Select(c => (c.At, Wide: 1.4)).Concat(r.Works.Where(x => x.Plan is "well" or "notice_board").Select(x => (x.Place.At, Wide: x.Plan == "well" ? 1.6 : 1.0))).Where(x => Map.Distance(x.At, home) < 30).ToList();
        // A byre or an inn beyond the lanes is nothing the streets know of.
        var walls = _roofs.Values.Where(o => o.Rooms != Rooms.Tent && Map.Distance(o.Place.At, home) < 30 && !o.Rooms.Covers(o.Place, home)).ToList();
        bool Clear(Point a, Point b)
        {
            double d = Map.Distance(a, b); int n = (int)Math.Ceiling(d / 0.4);
            for (int k = 1; k <= n; k++)
            {
                var q = Map.Between(a, b, (double)k / n); if (r.Land.Wet(q)) return false;
                // Whoever's place is hard by a wall may take the step away from it.
                if (streets != null && !streets.Open(q) && !(shut && Map.Distance(q, home) < 1)) return false;
                foreach (var o in walls) if (o.Rooms.Covers(o.Place, q)) return false;
                foreach (var c in things) if (Map.Distance(c.At, q) < c.Wide && Map.Distance(c.At, q) < Map.Distance(c.At, home)) return false;
            }
            return true;
        }
        // Behind a stall there is its own length to go along; a guard keeps close to the post; in a field or a wood there is room.
        double reach = minds ? 0.9 : small ? 2.5 : plays ? 9 : works ? w.Look == Look.Guard ? 2.5 : roams ? 6 : 2.6 : 4; var spots = new List<Point>();
        for (int k = 0; k < 16 && spots.Count < 6; k++)
        {
            double a = minds ? facing + (k % 2 == 0 ? 1 : -1) * Math.PI / 2 : 2 * Math.PI * Dice(), d = reach * (0.35 + 0.65 * Dice()); var q = new Point(home.X + d * Math.Cos(a), home.Y + d * Math.Sin(a));
            if (d > 0.5 && Clear(home, q)) spots.Add(q);
        }
        if (spots.Count == 0) return;
        double now = from * HourSeconds, end = until * HourSeconds; var here = home; double looks = facing;
        void Add(double till, Point to, Going how, Pose pose = Pose.None) { if (how != Going.Stays) looks = Math.Atan2(to.Y - here.Y, to.X - here.X); all.Add(new((float)(now / HourSeconds), (float)(till / HourSeconds), here, to, (float)looks, how, pose)); now = till; here = to; }
        void Stay(double seconds) { double till = Math.Min(end - Map.Distance(here, home) / Strolls, now + seconds); if (till > now) Add(till, here, Going.Stays); }      // never so long that they are late home
        void Go(Point to, Going how) { double far = Map.Distance(here, to); if (far > 0.05) Add(now + far / (how switch { Going.Runs => Runs, Going.Creeps => Creeps, _ => Strolls }), to, how); }
        // Everywhere they go is in plain sight of their own place, so what is not in sight from one spot is reached by way of that.
        void Reach(Point to, Going how) { if (!Clear(here, to)) Go(home, how); Go(to, how); }
        var gait = plays && !small ? Going.Runs : Going.Strolls; double back = 2 * reach / Strolls + 1;

        if (plays && !small && Dice() < 0.5)
            foreach (int j in Enumerable.Range(0, f.Count))
            {
                // Off after another child, a moment behind it all the way.
                ref readonly var o = ref f.Walkers[j]; if (o.Look != Look.Child || o.Id == w.Id || o.Rounds is not { } ahead || !o.At(from + 0.001, out var there, out _, out _) || Map.Distance(there, home) > 14) continue;
                double late = 0.7 + 0.8 * Dice(), aside = 2 * Math.PI * Dice(); int led = 0;
                foreach (var x in ahead)
                {
                    if (x.Going != Going.Runs || x.From * HourSeconds + late < now) continue; var to = new Point(x.B.X + 0.9 * Math.Cos(aside), x.B.Y + 0.9 * Math.Sin(aside)); if (Map.Distance(to, home) > 22 || !Clear(home, to)) continue;
                    double trip = (Map.Distance(here, home) + 2 * Map.Distance(home, to)) / Runs + 1; if (x.From * HourSeconds + late + trip > end) break;
                    // While the other is slow to run on, it does not stand and wait.
                    for (double free; (free = x.From * HourSeconds + late - now) > 2 * (reach + Map.Distance(here, home)) / Runs + 2;) { Reach(spots[(int)(Dice() * spots.Count)], Going.Runs); Stay(Math.Min(free / 3, 0.4 + 1.5 * Dice())); }
                    Stay(x.From * HourSeconds + late - now); Reach(to, Going.Runs); led++;
                }
                if (led > 0) { Reach(home, Going.Runs); Stay(end - now); return; }
            }

        // A household under canvas has its chest there, and whoever works by the tent goes to it for what they need.
        Point? chest = works && p.Family >= 0 && StoreOf(p.Family) is { } store && Map.Distance(store, home) is > 1 and < 9 ? store : null;
        double first = plays ? 2 : 5; Stay(first * Dice() + 0.5);
        while (now + back + 2 < end)
        {
            if (plays && !small && Dice() < 0.01 + 0.05 * p.Nature.Restless && Sneaks()) continue;
            if (!plays && w.Look != Look.Guard && !minds && Dice() < 0.12 + 0.2 * p.Nature.Sociable && Chats() || !plays && chest is { } open && Dice() < 0.3 && Opens(open)) continue;
            Reach(spots[(int)(Dice() * spots.Count)], gait); if (!plays) looks = roams && works ? 2 * Math.PI * Dice() : facing + 0.8 * (Dice() - 0.5);
            Stay(small ? 2 + 4 * Dice() : plays ? 0.4 + 2 * Dice() * Dice() : w.Look == Look.Guard ? 10 + 20 * Dice() : works ? 4 + 9 * Dice() : 5 + 12 * Dice());
        }
        if (here != home) Reach(home, gait); looks = facing; Stay(end - now);

        bool Opens(Point at)
        {
            double d = Map.Distance(home, at); var by = Map.Between(home, at, (d - 0.8) / d); if (!Clear(home, by) || now + 2 * d / Strolls + 8 + back > end) return false;
            Reach(by, gait); looks = Math.Atan2(at.Y - by.Y, at.X - by.X); Add(now + 4 + 3 * Dice(), here, Going.Stays, Pose.Reaches); Go(home, gait); return true;
        }

        // Over to whoever is at something close by, for a few words. Both turn to it, and then each goes on with what they were at.
        bool Chats()
        {
            int pick = (int)(Dice() * f.Count);
            for (int n = 0; n < f.Count; n++)
            {
                int j = (pick + n) % f.Count; ref readonly var o = ref f.Walkers[j]; if (o.Id == w.Id || o.Look is not (Look.Commoner or Look.Guard) || o.Fights || !o.At(now / HourSeconds, out var near, out _, out _) || Map.Distance(near, home) > 16) continue;
                double comes = now + (Map.Distance(here, home) + Map.Distance(home, near)) / Strolls; if (!o.At(comes / HourSeconds, out var there, out _, out bool moves) || moves || o.PoseAt(comes / HourSeconds) == Pose.Sleeps) continue;
                double d = Map.Distance(home, there); if (d is < 1.2 or > 16) continue; var by = Map.Between(home, there, (d - 1) / d); if (!Clear(home, by)) continue;
                comes = now + (Clear(here, by) ? Map.Distance(here, by) : Map.Distance(here, home) + Map.Distance(home, by)) / Strolls; double talks = 5 + 8 * Dice(); if (comes + talks + d / Strolls + back > end) continue;
                if (o.Rounds is { } ring)
                {
                    // Only for as long as they would have stood there anyway.
                    int at = ring.FindIndex(x => comes / HourSeconds < x.Until); if (at < 0 || ring[at] is not { Going: Going.Stays, Pose: Pose.None } stop || Map.Distance(stop.A, there) > 0.1 || stop.Until * HourSeconds - comes < 5 || stop.From > comes / HourSeconds) continue;
                    talks = Math.Min(talks, stop.Until * HourSeconds - comes); float a = (float)(comes / HourSeconds), z = (float)((comes + talks) / HourSeconds); ring.RemoveAt(at); if (stop.Until > z) ring.Insert(at, stop with { From = z });
                    ring.Insert(at, stop with { From = a, Until = Math.Min(z, stop.Until), Facing = (float)Math.Atan2(by.Y - there.Y, by.X - there.X), Pose = Pose.Talks }); ring.Insert(at, stop with { Until = a });
                }
                else if (!o.At((comes + talks) / HourSeconds, out var stays, out _, out moves) || moves || Map.Distance(stays, there) > 0.1) continue;
                Reach(by, gait); looks = Math.Atan2(there.Y - by.Y, there.X - by.X); Add(comes + talks, here, Going.Stays, Pose.Talks); Go(home, gait); return true;
            }
            return false;
        }

        // Up behind somebody grown who is busy, on tiptoe, and away as fast as they can go.
        bool Sneaks()
        {
            int pick = (int)(Dice() * f.Count);
            for (int n = 0; n < f.Count; n++)
            {
                ref readonly var o = ref f.Walkers[(pick + n) % f.Count]; if (o.Look is not (Look.Commoner or Look.Guard) || o.Fights || Map.Distance(o.To, home) > 30 || !o.At(now / HourSeconds, out var there, out _, out _) || Map.Distance(there, home) is < 4 or > 22) continue;
                double comes = now + (Map.Distance(here, home) + Map.Distance(home, there)) / Runs + 5 / Creeps, away = comes + 3 + 2 * Map.Distance(home, there) / Runs; if (away + back > end) continue;
                // They must be standing there still when the child comes up.
                if (!o.At(comes / HourSeconds, out var then, out double sees, out bool moves) || moves || !o.At((comes - 4) / HourSeconds, out var before, out _, out _) || Map.Distance(then, before) > 0.3) continue;
                Point Behind(double d) => new(then.X - d * Math.Cos(sees), then.Y - d * Math.Sin(sees)); Point far = Behind(5), close = Behind(0.95); if (!Clear(home, far) || !Clear(far, close) || !Clear(close, home)) continue;
                Reach(far, Going.Runs); Go(close, Going.Creeps); Stay(0.8); pranks.Add(new((float)(now / HourSeconds), w.Id, o.Id)); Go(home, Going.Runs); Reach(spots[(int)(Dice() * spots.Count)], Going.Runs); Stay(1 + 2 * Dice()); return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Under a roof: whoever works or cooks goes between their own bench or hearth, whatever else there is to work at, the chest and every barrel,
    /// sack and shelf, and over to whoever else is in the room. Children go from one end of the floor to the other.
    /// </summary>
    // shortcut: what they are seen to fetch is not counted off the household's stock here, which the day's reckoning does; count it by the handful when stock is kept by the hour.
    void Within(Frame f)
    {
        var rooms = new Dictionary<Roof, List<int>>(); var casks = Casks();
        for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Nooks is { Count: > 0 } n && UnderRoof(n[^1].At) is { } roof) { if (!rooms.TryGetValue(roof, out var l)) rooms[roof] = l = new(); l.Add(i); }
        foreach (var (roof, folk) in rooms)
        {
            if (roof.Rooms == Rooms.Tent) continue; var place = roof.Place; var taken = new List<(Stand At, double From, double Until)>(); var own = folk.ToDictionary(i => i, i => f.Walkers[i].Nooks!.ToArray());
            Stand Here(Point p, double facing) => Rooms.Here(place, p, facing); static double Far(Stand a, Stand b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
            Stand? By(Point p) { var q = Here(p, 0); return roof.Rooms.Beside(q.X, q.Z); }
            var goods = casks.Where(c => roof.Rooms.Covers(place, c)).Concat(roof.Family >= 0 ? new[] { roof.Store } : Array.Empty<Point>()).Select(By).OfType<Stand>().ToList(); var holds = roof.Rooms.Stops.Where(s => s.Pose == Pose.Reaches).ToArray();
            foreach (int i in folk) f.Walkers[i].Nooks = About(i);

            List<Nook> About(int i)
            {
                var w = f.Walkers[i]; var p = Realm.Souls[w.Id]; int number = 0; double Dice() => World.Own(p.Seed + Realm.Day * 31 + _hour, 7919 * number++, 212); var all = new List<Nook>();
                for (int k = 0; k < own[i].Length; k++)
                {
                    // An errand over in the moment it begins is no place to be: they walk straight on to the next.
                    if (k > 0 && k + 1 < own[i].Length && own[i][k] is not { Pose: Pose.None, Works: false } && (own[i][k + 1].From - own[i][k].From) * HourSeconds < 1) continue;
                    var n = own[i][k]; all.Add(n); bool cooks = n.Pose == Pose.Cooks, plays = n.Pose == Pose.Plays; if (n.Up > 0.5 || !(n.Works || cooks || plays) || !roof.Rooms.Covers(place, n.At)) continue;
                    var home = Here(n.At, n.Facing); var here = home; double now = n.From * HourSeconds, end = (k + 1 < own[i].Length ? own[i][k + 1].From : 1) * HourSeconds;
                    if (w.Path != null && w.HiddenBefore && w.Start > n.From) end = Math.Min(end, w.Start * HourSeconds - 1 - Map.Distance(n.At, w.From) / 1.3);
                    // They come in from the door first. Whoever has only looked in goes straight to the chest.
                    if (n.From > 0) now += Map.Distance(all.Count > 1 ? all[^2].At : w.To, n.At) / 1.3; bool brief = end - now < 45; if (!brief) now += (plays ? 3 : 8) * (0.3 + Dice());
                    double homeward = 0; while (now + 8 + homeward < end)
                    {
                        Stand to; var pose = Pose.Reaches; double stays = (plays ? 1 : 3) + 4 * Dice(), x = Dice(); var stops = cooks || plays ? holds : roof.Rooms.Stops; int things = goods.Count + stops.Length;
                        if (plays && (x < 0.6 || things == 0)) { if (roof.Rooms.Floor.Length == 0) break; to = roof.Rooms.Floor[(int)(Dice() * roof.Rooms.Floor.Length)]; pose = Pose.Plays; }
                        else if (!plays && !brief && x < 0.2 && folk.Count > 1)
                        {
                            // Over to somebody who is staying where they are: an innkeeper with something for them, anybody else for a word.
                            int o = folk[(int)(Dice() * folk.Count)]; var them = own[o].LastOrDefault(m => m.From * HourSeconds <= now);
                            if (o == i || them.Up > 0.7 || them.Pose is not (Pose.Sits or Pose.Seated or Pose.Dines or Pose.Drinks or Pose.Chats or Pose.Talks or Pose.Eats) || By(them.At) is not { } by) { now += 1; continue; }
                            to = by; pose = w.Job == Job.Innkeeper && n.Works ? Pose.Serves : Pose.Talks; stays += 3;
                        }
                        else if (things == 0) break;
                        else { int pick = (int)(Dice() * (brief && goods.Count > 0 ? goods.Count : things)); if (pick < goods.Count) to = goods[pick]; else { (to, pose) = stops[pick - goods.Count]; if (pose != Pose.Reaches) stays += 6; } }
                        // Not at what somebody else is at, nor at their own place under another name.
                        if (Far(to, here) < 0.3 || Far(to, home) < 0.3 || taken.Exists(t => t.From < now + 20 && now < t.Until && Far(t.At, to) < 0.6) || folk.Exists(o => o != i && Array.Exists(own[o], m => m.Up < 1 && Far(Here(m.At, 0), to) < 0.4)) || !Go(to, pose, stays)) { if (here != home && !plays) Go(home, n.Pose, -1); now += 3; continue; }
                        taken.Add((to, now, now + stays)); now += stays; if (brief) break;
                        // Back to their own bench, mostly, before the next thing.
                        if (!plays && Dice() < 0.8) { Go(home, n.Pose, -1); now += 5 + 12 * Dice(); }
                    }
                    if (here != home) Go(home, n.Pose, -1);

                    // Over the floor to there, if there is the time to stay so long and be back.
                    bool Go(Stand to, Pose pose, double stays)
                    {
                        if (here == to) return true; if (Way(here, to) is not { } way) return false; double Long(List<Stand> over) { double all = 0; for (int a = 1; a < over.Count; a++) all += Far(over[a - 1], over[a]); return all / 1.3; }
                        double back = 0; if (stays >= 0) { if (Way(to, home) is not { } over || now + Long(way) + stays + (back = Long(over)) + 1 > end) return false; }
                        for (int a = 1; a < way.Count; a++) { bool last = a == way.Count - 1; var (on, facing) = Rooms.On(place, way[a]); all.Add(new Nook((float)(now / HourSeconds), on, n.Up, facing, last ? pose : Pose.None, last && to == home && n.Works)); now += Far(way[a - 1], way[a]) / 1.3; }
                        here = to; homeward = back; return true;
                    }
                    List<Stand>? Way(Stand a, Stand b) => roof.Rooms.Across(a, b) is { } over ? over.Select(c => new Stand(c.X, 0, c.Z, 0)).Prepend(a).Append(b).ToList() : null;
                }
                return all;
            }
        }
    }
    Roof? UnderRoof(Point p) { foreach (var o in _roofs.Values) if (Map.Distance(o.Place.At, p) < 30 && o.Rooms.Covers(o.Place, p)) return o; return null; }
}
