namespace LivingWorld.Sim;

// Work done by hand at a bench, one piece at a time. It is written once for every trade: a recipe names the stock, the parts of the piece and how
// much working each wants, and whether it is worked hot. What comes of it is decided by what the one at the bench does and when: how hot the piece
// is when it is struck, where and how hard, when it is taken from the fire and when it is quenched. Practice widens what the hand gets away with
// and sharpens what the eye can tell; it does not make the choices.
//
// shortcut: the fire is a lit campfire or hearth within reach, or else the fuel in the recipe burnt at the bench; benches have no forge fire of their own yet.

/// <param name="Oven">Shaped cold and then baked: once it is in there it browns until it is taken out, and that is the end of it.</param>
/// <param name="Count">How many of <paramref name="Gives"/> a faultless piece comes to.</param>
/// <summary>A thing made by hand: what it is called, whose trade it is, what goes into it, the parts of the piece and the working each wants, and what it is when done.</summary>
public sealed record Handwork(string Name, Job Craft, bool Hot, (Ware W, int N)[] Takes, (string Part, int Needs)[] Parts, Arm Makes, Ware? Gives = null, Armour Wears = Armour.None, int Arrows = 0, int Count = 1, bool Oven = false);

/// <summary>A piece somebody has on the bench: how far each part is worked, how hot it is and since when, and what has gone wrong in it so far.</summary>
public sealed class Workpiece
{
    public required Handwork Of { get; init; } public double[] Done = Array.Empty<double>(); public double Heat, At; public bool InFire; public float Flaw; public int Blows;
    /// <summary>The bench it lies on, for anybody who comes by to see and to take. One that was taken is carried until it is worked again.</summary>
    public Point Where; public bool Carried;
    /// <summary>Visible geometry drift or twist accumulated while drawing/cutting fast, before truing.</summary>
    public float Bend;
}

public sealed partial class Settler
{
    /// <summary>What they have on the bench, half made.</summary>
    public Workpiece? Piece { get; internal set; }
}

public sealed partial class Realm
{
    static readonly (Ware, int)[] Iron = { (Ware.Ore, 2), (Ware.Charcoal, 1) };
    public static readonly Handwork[] Handworks = new Handwork[]
    {
        new("spear", Job.Smith, true, Iron, new[] { ("point", 6), ("socket", 4) }, Arm.Spear),
        new("axe", Job.Smith, true, Iron, new[] { ("edge", 7), ("eye", 5) }, Arm.Axe),
        new("pick", Job.Smith, true, Iron, new[] { ("point", 6), ("eye", 5) }, Arm.Pick),
        new("hammer", Job.Smith, true, Iron, new[] { ("face", 5), ("eye", 4) }, Arm.Hammer),
        new("maul", Job.Smith, true, new[] { (Ware.Ore, 3), (Ware.Charcoal, 1) }, new[] { ("head", 9), ("eye", 5) }, Arm.Maul),
        // Worked cold: nothing to heat, but what is cut off cannot be put back, so haste shows.
        new("piece of furniture", Job.Joiner, false, new[] { (Ware.Plank, 4) }, new[] { ("tenons", 5), ("faces", 6), ("joints", 4) }, Arm.None, Ware.Furniture),
        new("sheaf of arrows", Job.Joiner, false, new[] { (Ware.Plank, 1) }, new[] { ("shafts", 6), ("fletching", 4) }, Arm.None, Arrows: Sheaf),
        new("short bow", Job.Joiner, false, new[] { (Ware.Plank, 1) }, new[] { ("stave", 5), ("nocks", 3) }, Arm.Bow),
        new("long bow", Job.Joiner, false, new[] { (Ware.Plank, 2) }, new[] { ("stave", 9), ("tiller", 6), ("nocks", 3) }, Arm.Longbow),
        new("padded jack", Job.Tailor, false, new[] { (Ware.Cloth, 3) }, new[] { ("panels", 5), ("quilting", 7), ("seams", 4) }, Arm.None, Wears: Armour.Padded),
        new("mail shirt", Job.Smith, true, new[] { (Ware.Ore, 4), (Ware.Charcoal, 2) }, new[] { ("wire", 8), ("rings", 10), ("rivets", 6) }, Arm.None, Wears: Armour.Mail),
        new("coat of plates", Job.Smith, true, new[] { (Ware.Ore, 8), (Ware.Charcoal, 4) }, new[] { ("breast", 10), ("back", 9), ("lames", 8), ("rivets", 6) }, Arm.None, Wears: Armour.Plate),
        // What they take and give is what a day at the same bench would, for as many.
        new("batch of loaves", Job.Baker, false, new[] { (Ware.Flour, 8), (Ware.Log, 1) }, new[] { ("dough", 6), ("loaves", 4) }, Arm.None, Ware.Bread, Count: 10, Oven: true),
        new("length of cloth", Job.Weaver, false, new[] { (Ware.Wool, 2) }, new[] { ("warp", 5), ("weft", 8), ("edges", 3) }, Arm.None, Ware.Cloth, Count: 2),
        new("suit of clothes", Job.Tailor, false, new[] { (Ware.Cloth, 1) }, new[] { ("panels", 4), ("seams", 6), ("hems", 3) }, Arm.None, Ware.Clothes),
        new("pair of shoes", Job.Shoemaker, false, new[] { (Ware.Leather, 1) }, new[] { ("uppers", 5), ("soles", 5), ("stitching", 5) }, Arm.None, Ware.Shoes),
        new("sword and shield", Job.Smith, true, new[] { (Ware.Ore, 3), (Ware.Charcoal, 2), (Ware.Plank, 1) }, new[] { ("point", 4), ("edge", 8), ("tang", 3) }, Arm.SwordAndShield),
        new("dagger", Job.Smith, true, new[] { (Ware.Ore, 1), (Ware.Charcoal, 1) }, new[] { ("point", 4), ("edge", 4) }, Arm.Dagger),
        new("pair of lanterns", Job.Chandler, false, new[] { (Ware.Iron, 1), (Ware.Hide, 1) }, new[] { ("frames", 6), ("horn panes", 5), ("handles", 3) }, Arm.None, Ware.Lantern, Count: 2),
        new("pair of iron bars", Job.Smith, true, new[] { (Ware.Ore, 3), (Ware.Charcoal, 2) }, new[] { ("bloom", 6), ("bars", 5) }, Arm.None, Ware.Iron, Count: 2),
    }.Concat(Callings.Crafted.Where(c => c.What is not (Ware.Axe or Ware.Pick or Ware.Hammer) && c.By is Job.Smith or Job.Joiner or Job.Shoemaker or Job.Scribe).Select(OfTool)).ToArray();      // those three are made above, as things to fight with that work as well
    static Handwork OfTool(Craftwork c) => new(c.What.ToString().ToLowerInvariant(), c.By, c.By == Job.Smith, c.Of.Select(o => (o.W, (int)Math.Ceiling(o.N))).ToArray(), c.What switch
    {
        Ware.Lock => new[] { ("case", 6), ("bolt", 5), ("spring", 3) }, Ware.Pan => new[] { ("bowl", 7), ("handle", 4) }, Ware.Ledger => new[] { ("pages", 6), ("binding", 5) }, Ware.Whip => new[] { ("thong", 6), ("grip", 4) },
        _ when c.By == Job.Joiner => new[] { ("shape", 6), ("faces", 4) }, _ => new[] { ("shape", 6), ("edge", 5) },
    }, Arm.None, c.What);
    /// <summary>For pictures and for trying things out: finished workshops for somebody at the edge of the largest village, with stuff for two pieces at each. Returns where they stand.</summary>
    public Point OutfitBenches(Settler who)
    {
        var s = Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); Point first = s.Centre; int n = 0; var jobs = new[] { Job.Baker, Job.Weaver, Job.Tailor, Job.Shoemaker, Job.Smith };
        for (int i = 0; i < 4000 && n < jobs.Length; i++)
        {
            double r = 12 + i * 0.05; var at = new Point(s.Centre.X + r * Math.Cos(i * 2.4), s.Centre.Y + r * Math.Sin(i * 2.4)); if (n > 0 && Map.Distance(at, first) > 14 && i < 3000 || BeginShop(who, at, jobs[n]) is not { } x) continue;
            for (int k = 0; k < x.Gear.In.Count; k++) x.Gear.In[k] = Callings.Of(x.Job)!.Kit[k].N; x.Gear.Ready = true; if (n++ == 0) first = at;
        }
        foreach (var h in Handworks.Where(h => h.Name is "batch of loaves" or "length of cloth" or "suit of clothes" or "pair of shoes" or "spear")) foreach (var (w, k) in h.Takes) who.Take(w, k);
        foreach (var job in jobs) who.Take(Callings.ToolsOf(job)[0], 1); who.Touch(); return first;
    }
    const double FireHeats = 0.07, OvenBakes = 0.04, AirCools = 0.02, Scorches = 0.92, RightToQuench = 0.65;
    /// <summary>How sure their hand is at a trade, from 0 for a beginner to 1 for a master.</summary>
    public static double Sure(Settler who, Job craft) => Math.Clamp((who.CraftSkill(craft) - Mastery.Least) / (Mastery.Most - Mastery.Least), 0, 1);

    /// <summary>The piece as it is this moment: it has gone on heating in the fire, or cooling out of it, since it was last touched.</summary>
    static void Warm(Workpiece p, double now)
    {
        double dt = Math.Clamp(now - p.At, 0, 120); p.At = now; if (!p.Of.Hot && !p.Of.Oven) return; double by = p.Of.Oven ? OvenBakes : FireHeats;
        if (p.InFire) { double before = p.Heat; p.Heat = Math.Min(1, p.Heat + by * dt); if (p.Heat > Scorches) p.Flaw = Math.Min(1, p.Flaw + (float)(0.03 * (dt - Math.Max(0, Scorches - before) / by))); }
        else if (p.Of.Hot) p.Heat = Math.Max(0, p.Heat - AirCools * dt);
    }
    /// <summary>What shows of the piece on a bench, for anybody who comes by: which of <see cref="Handworks"/>, how much of the working is done, whether it is in the fire or the oven, and how hot or brown it is. Null if none lies there.</summary>
    public (int Which, double Done, bool InFire, double Heat)? PieceOn(Bench x, double now)
    {
        if (x.Keeper.Piece is not { Carried: false } p || p.Where != x.At) return null; Warm(p, now);
        return (Array.FindIndex(Handworks, h => h.Name == p.Of.Name), p.Done.Select((d, i) => Math.Min(d, p.Of.Parts[i].Needs)).Sum() / p.Of.Parts.Sum(k => k.Needs), p.InFire, p.Heat);
    }
    /// <summary>The share of a day's strength a piece takes: what as many would take of a day at the same bench. Weapons and armour take none.</summary>
    static double DayOf(Handwork h) => h.Gives is not { } w ? 0 : Callings.Making(w) is { } c ? c.Days : Math.Max(1, h.Count) / Callings.Of(h.Craft)!.DayFor(w).Makes.First(m => m.W == w).N;
    /// <summary>Why they cannot begin this here and now, or null.</summary>
    public string? WhyNoHandwork(Settler who, Point at, Handwork h, double hour = 12)
    {
        if (ShopAt(who, at) is not { } x || x.Job != h.Craft || !x.Gear.Ready) return $"That wants {Callings.Of(h.Craft)!.KitName} of your own, and you at it.";
        if (h.Wears != Armour.None && who.Armour != Armour.None) return "You wear armour already."; if (who.Piece != null) return who.Piece.Carried ? "You carry a half-made piece. Work it or finish it first." : "You have a piece on a bench already."; if (h.Makes != Arm.None && who.Owns(h.Makes) && !who.RoomInBag(Bags.As(h.Makes))) return "You have one already.";
        if (!h.Oven && !who.HasTool(Callings.ToolsOf(h.Craft)[0])) return $"You need {ToolNamed(Callings.ToolsOf(h.Craft)[0])}."; if (h.Gives != null && who.DayLeft(Day) < 0.01) return "You are exhausted."; Ware? lit = (h.Hot || h.Oven) && HasLitForgeFire(at, hour) ? h.Oven ? Ware.Log : Ware.Charcoal : null; foreach (var (w, n) in h.Takes) if (w != lit && who.Has(w) < n) return $"It takes {string.Join(" and ", h.Takes.Select(t => Counted(t.N, t.W)))}, and you carry {Counted(who.Has(w), w)}.";
        return null;
    }
    /// <summary>Takes the stock for a thing and lays the piece in the fire, cold.</summary>
    public string BeginHandwork(Settler who, Point at, Handwork h, double now, double hour = 12)
    {
        if (WhyNoHandwork(who, at, h, hour) is { } no) return no; Ware? lit = (h.Hot || h.Oven) && HasLitForgeFire(at, hour) ? h.Oven ? Ware.Log : Ware.Charcoal : null; foreach (var (w, n) in h.Takes) if (w != lit) who.Spend(w, n); if (who.WorkedOn != Day) { who.WorkedOn = Day; who.Worked = 0; } Tires(who, Math.Min(Settler.ADay - who.Worked, DayOf(h)));
        who.Piece = new Workpiece { Of = h, Done = new double[h.Parts.Length], At = now, InFire = h.Hot, Where = at }; who.Touch(); return h.Hot ? "The iron is in the fire. Watch its colour." : "The stock lies on the bench.";
    }
    /// <summary>Whether they stand at a bench of their own that this piece can be worked at. A piece that was carried there lies on it from now on.</summary>
    bool AtItsBench(Settler who, Point at, Workpiece p) { if (ShopAt(who, at) is not { } x || x.Job != p.Of.Craft || !x.Gear.Ready) return false; p.Where = x.At; p.Carried = false; return true; }
    const string NotHere = "That wants your own bench for it, and you at it.";
    /// <summary>The half-made things that lie on other people's benches here, for anybody to see.</summary>
    public IEnumerable<Settler> PiecesLying(Settler who, Point at) => _settlers.Where(s => s != who && s.Piece is { Carried: false } p && Map.Distance(p.Where, at) <= AtTheBench);
    /// <summary>Lifts somebody's half-made piece off their bench. It is theirs, so it is a theft; the taker can finish it at a bench of their own.</summary>
    public (string Said, long Value) TakePiece(Settler who, Settler from, Point at, double now)
    {
        if (from.Piece is not { Carried: false } p || Map.Distance(p.Where, at) > AtTheBench) return ("There is nothing lying there.", 0); if (who.Piece != null) return ("You have a piece of your own on a bench.", 0);
        Warm(p, now); p.InFire = false; p.Carried = true; from.Piece = null; who.Piece = p; from.Touch(); who.Touch(); var price = Nearest(at).Market.Price;
        return ($"You lift the half-made {p.Of.Name} off the bench.", (long)p.Of.Takes.Sum(t => t.N * price[(int)t.W]));
    }
    /// <summary>Into the fire, or out of it on to the bench.</summary>
    public string ToFire(Settler who, Point at, bool into, double now)
    {
        if (who.Piece is { Of.Oven: true } b) { if (!AtItsBench(who, at, b)) return NotHere; if (b.InFire) return "It is in the oven."; if (!into) return "It is not in the oven."; Warm(b, now); b.InFire = true; who.Touch(); return "In it goes. Watch the crust."; }
        if (who.Piece is not { Of.Hot: true } p) return "You have nothing to heat."; if (!AtItsBench(who, at, p)) return NotHere; Warm(p, now); p.InFire = into; who.Touch(); return into ? "It goes back in the fire." : "You draw it out on to the anvil.";
    }
    public const int AngleSteady = 0, AngleDraw = 1, AngleTrue = 2;

    /// <summary>One blow: on which part, how hard (1 lightly, 2 firmly, 3 with all they have), and at what tool orientation (0 flat/steady, 1 draw/edge for speed at geometry cost, 2 true/align to straighten Bend).</summary>
    public string StrikePiece(Settler who, Point at, int part, int force, double now, int angle = 0)
    {
        if (who.Piece is not { } p || part < 0 || part >= p.Done.Length) return "You have nothing on the bench."; if (!AtItsBench(who, at, p)) return NotHere; Warm(p, now); if (p.InFire) return p.Of.Oven ? "It is in the oven." : "It is in the fire.";
        force = Math.Clamp(force, 1, 3); angle = Math.Clamp(angle, 0, 2);
        double sure = Sure(who, p.Of.Craft), low = 0.5 - 0.1 * sure, needs = p.Of.Parts[part].Needs; string said;

        if (angle == AngleTrue)
        {
            if (p.Of.Hot && p.Heat < low)
            {
                if (force == 3) p.Flaw = Math.Min(1, p.Flaw + 0.06f);
                p.Bend = Math.Max(0, p.Bend - 0.03f);
                said = "It rings stiff and cold; warm it before truing the line.";
            }
            else
            {
                if (p.Of.Hot && p.Heat > Scorches) p.Flaw = Math.Min(1, p.Flaw + 0.04f);
                p.Bend = Math.Max(0, p.Bend - (float)((0.14 + 0.12 * sure) * (0.6 + 0.2 * force)));
                p.Done[part] += 0.25;
                said = p.Bend <= 0.05f ? "You sight along the piece and dress its line true." : "You tap the twist down toward true.";
            }
            if (p.Of.Hot) p.Heat = Math.Max(0, p.Heat - 0.01);
            p.Blows++; who.Touch(); return said;
        }

        double rate = angle == AngleDraw ? 1.35 : 1.0;
        if (p.Of.Hot && p.Heat < low) { p.Done[part] += 0.3 * force * rate; if (force == 3) { p.Flaw = Math.Min(1, p.Flaw + 0.12f); said = "It rings dull. Struck that hard and that cold, something in it gives."; } else said = "It rings dull and barely moves. It wants the fire."; }
        else if (p.Of.Hot && p.Heat > Scorches) { p.Done[part] += force * rate; p.Flaw = Math.Min(1, p.Flaw + 0.06f); said = "It spits sparks under the hammer. It is burning."; }
        else { p.Done[part] += force * rate; said = p.Of.Hot ? (angle == AngleDraw ? "The edge of the hammer draws the metal out fast." : "It moves under the hammer.") : p.Of.Craft switch { Job.Baker => "It gives under your hands.", Job.Weaver => "The threads close up.", Job.Tailor => "The needle goes through.", Job.Shoemaker => "The leather takes the shape.", _ => angle == AngleDraw ? "A deep stroke pare-cuts the stock fast." : "The shavings curl away." }; }

        if (angle == AngleDraw)
            p.Bend = Math.Min(1, p.Bend + (float)((0.045 + 0.03 * force) * (1.1 - 0.55 * sure)));
        else if (force == 3)
            p.Bend = Math.Min(1, p.Bend + (float)(0.04 * (1 - 0.5 * sure)));

        double over = p.Done[part] - needs - 1 - sure; if (over > 0) { p.Flaw = Math.Min(1, p.Flaw + (float)((p.Of.Hot ? 0.04 : 0.15) * Math.Min(force * rate, over))); said += p.Of.Hot ? $" The {p.Of.Parts[part].Part} is getting thin." : p.Of.Craft == Job.Baker ? $" You have worked the {p.Of.Parts[part].Part} tough." : p.Of.Craft == Job.Weaver ? $" You have pulled the {p.Of.Parts[part].Part} too tight." : $" You have cut the {p.Of.Parts[part].Part} too far."; }
        if (p.Of.Hot) p.Heat = Math.Max(0, p.Heat - 0.015 - 0.01 * force); p.Blows++; who.Touch(); return said;
    }
    /// <summary>
    /// Who is there to learn from: a piece made at a bench hired from a household whose own hand at the trade is better than theirs is made under
    /// that person's eye, and teaches the more the further ahead they are. A household that will have nothing to do with them shows them nothing.
    /// </summary>
    (double Times, string Said) Taught(Settler who, Point at, Job craft)
    {
        if (ShopAt(who, at) is not { Lent: >= 0 } x || Families[x.Lent] is not { Gone: false } f || Shuns(f, who)) return (1, "");
        var best = f.Members.Select(i => Souls[i]).Where(p => p.Alive).OrderByDescending(p => p.SkillAt(craft)).FirstOrDefault(); double ahead = best == null ? 0 : best.SkillAt(craft) - who.CraftSkill(craft);
        if (ahead <= 0.02) return (1, ""); Know(who, f.Id); return (1 + 5 * ahead / (Mastery.Most - Mastery.Least), $" {best!.Name} looks it over and shows you where your hand went wrong.");
    }
    /// <summary>Done with it: quenched if it was worked hot. Whatever is short, and a quench at the wrong heat, stay in it for good.</summary>
    public string FinishPiece(Settler who, Point at, double now)
    {
        if (who.Piece is not { } p) return "You have nothing on the bench."; if (!AtItsBench(who, at, p)) return NotHere; if (p.Of.Wears != Armour.None && who.Armour != Armour.None) return "You wear armour already, and cannot put this on over it."; Warm(p, now); if (p.InFire && !p.Of.Oven) return "It is in the fire."; if (p.Of.Oven && !p.InFire) return "It has not been in the oven."; var h = p.Of; double sure = Sure(who, h.Craft), need = 0, lacks = 0;
        for (int i = 0; i < p.Done.Length; i++) { need += h.Parts[i].Needs; lacks += Math.Max(0, h.Parts[i].Needs - p.Done[i]); }
        if (lacks / need > 0.5) return "It is nowhere near a shape yet."; float flaw = p.Flaw + (float)(0.8 * lacks / need);
        if (h.Hot || h.Oven) flaw += (float)(1.5 * Math.Max(0, Math.Abs(p.Heat - RightToQuench) - 0.05 - 0.1 * sure));
        who.Piece = null; flaw = Math.Clamp(flaw, 0, 1); var (times, shown) = Taught(who, at, h.Craft);
        if (h.Arrows > 0) { Blunts(who, 0.3, Callings.ToolsOf(h.Craft)[0]); int made = flaw > 0.4f ? h.Arrows / 2 : h.Arrows; who.Arrows += made; who.Practise(h.Craft, Mastery.PerFind * times); who.Touch(); return $"You have made {made} arrows." + shown; }
        if (h.Wears != Armour.None) { Blunts(who, 0.5, Callings.ToolsOf(h.Craft)[0]); int learnt = who.Practise(h.Craft, Mastery.PerFind * 3 * times); PutOn(who, h.Wears, flaw); return (h.Hot ? "It hisses in the trough. " : "") + $"You have made {Named(h.Wears)} and put it on. It will take {who.ArmourLeft} {(who.ArmourLeft == 1 ? "blow" : "blows")} for you." + shown + (learnt > 0 ? " Your hand is surer at this than it was." : ""); }
        if (h.Gives is { } ware) { if (!h.Oven) Blunts(who, 0.5, Callings.ToolsOf(h.Craft)[0]); int learnt = who.Practise(h.Craft, Mastery.PerFind * 3 * times); who.Touch(); if (flaw > 0.4f) return h.Craft switch { Job.Joiner => "It rocks and gapes at every joint. It is good for the fire, and the planks are gone.", Job.Baker => p.Heat > RightToQuench ? "Burnt black. Nobody could eat that." : "Raw in the middle. Nobody could eat that.", _ => "It comes apart in your hands. What went into it is gone." } + shown;
            // A faulty batch comes to fewer. What they cannot carry lies by the bench.
            int all = Math.Max(1, (int)Math.Round(Math.Max(1, h.Count) * (1 - flaw))), took = who.Take(ware, all); if (all > took && ShopAt(who, at) is { } bench) bench.Stock[(int)ware] += all - took;
            return (h.Count > 1 || Callings.Making(ware) != null ? $"You have made {Counted(all, ware)}." : $"You have made a {h.Name}.") + (took < all ? " What you cannot carry lies by the bench." : "") + shown + (learnt > 0 ? " Your hand is surer at this than it was." : ""); }
        int madeAt = PlaceAt(at)?.Id ?? -1; var mark = new Mark { Arm = h.Makes, Maker = PersonOf(who)?.Name ?? "an unknown hand", Place = madeAt, Source = madeAt, Day = Day, Flaw = flaw, Bend = (float)Math.Clamp(p.Bend + lacks / need * 1.6, 0, 1), Owner = who };
        if (who.Owns(h.Makes) && who.RoomInBag(Bags.As(h.Makes))) { AddArm(who.Packed.Arms, who.Packed.Marks, ref who.Packed.ArmMarks, (h.Makes, 100, 0), mark); who.Touch(); } else GiveArm(who, at, h.Makes, mark);
        Blunts(who, 0.5, Callings.ToolsOf(h.Craft)[0]); int level = who.Practise(h.Craft, Mastery.PerFind * 3 * times); who.Touch();
        return (h.Hot ? "It hisses in the trough. " : "") + $"You have made a {h.Name}." + shown + (level > 0 ? " Your hand is surer at this than it was." : "") + " Look it over to see what you make of it.";
    }
    /// <summary>What they can tell of the piece by looking: a beginner sees that it glows, a practised eye sees how.</summary>
    public string PieceInWords(Settler who, double now)
    {
        if (who.Piece is not { } p) return ""; Warm(p, now); double sure = Sure(who, p.Of.Craft); var said = new List<string>();
        if (p.Of.Hot)
        {
            string glow = sure < 0.2 ? p.Heat < 0.45 ? "dark" : p.Heat < 0.88 ? "glowing" : "very bright"
                : p.Heat < 0.3 ? "black" : p.Heat < 0.45 ? "dull red" : p.Heat < 0.58 ? "cherry red" : p.Heat < 0.72 ? "orange" : p.Heat < 0.86 ? "yellow" : "white, and beginning to spark";
            said.Add($"The {p.Of.Name} is {(p.InFire ? "in the fire" : "on the anvil")}, {glow}.");
        }
        else if (p.Of.Oven && p.InFire) { said.Add($"The {p.Of.Name} is in the oven, {(sure < 0.2 ? p.Heat < 0.5 ? "pale" : p.Heat < 0.8 ? "browning" : "dark" : p.Heat < 0.3 ? "pale" : p.Heat < 0.52 ? "straw-coloured" : p.Heat < 0.76 ? "golden" : p.Heat < Scorches ? "deep brown" : "blackening")}."); return said[0]; }
        else said.Add($"The {p.Of.Name} lies on the bench.");
        if (!p.InFire && p.Bend >= 0.18f)
            said.Add(p.Bend >= 0.45f ? "Its line sits visibly crooked." : "Its line is drifting slightly off true.");
        for (int i = 0; i < p.Done.Length; i++)
        {
            double d = p.Done[i], n = p.Of.Parts[i].Needs; string part = p.Of.Parts[i].Part; bool many = part.EndsWith('s');
            said.Add(sure >= 0.5 ? $"The {part}: about {Math.Min(d, n + 9):0} of {n:0} blows' work." : d < n * 0.4 ? $"The {part} {(many ? "are" : "is")} hardly begun." : d < n - 0.5 ? $"The {part} {(many ? "want" : "wants")} more work." : d <= n + 1 + sure ? $"The {part} {(many ? "look" : "looks")} about right." : $"The {part} {(many ? "are" : "is")} {(p.Of.Craft == Job.Baker ? "tough" : "thin")}.");
        }
        return string.Join("\n", said);
    }
}
