namespace LivingWorld.Sim;

public sealed partial class Settler
{
    /// <summary>What they have brought down in their life, paid for or not.</summary>
    public int BoarKilled { get; internal set; } public int WolvesKilled { get; internal set; } public int TrollsKilled { get; internal set; }
    /// <summary>What they have once done on the way to something, so that it is not forgotten when the corn is eaten or the till is emptied.</summary>
    internal readonly HashSet<string> Done = new();
    /// <summary>What they have set their heart on, by its <see cref="Ambition.Id"/>, or nothing in particular.</summary>
    public string HeartOn { get; internal set; } = "";
}

/// <summary>One step on the way: what it is, how to come by it, whether they have it, and how far along it they are.</summary>
public readonly record struct Rung(string What, string How, bool Done, double Part = 0);

/// <summary>Something to work towards for a season or a year.</summary>
public sealed record Ambition(string Id, string What, string Why, IReadOnlyList<Rung> Rungs)
{
    public int Steps => Rungs.Count(r => r.Done);
    public bool Whole => Rungs.All(r => r.Done);
    /// <summary>What is still to do first, if anything is.</summary>
    public Rung? Next => Whole ? null : Rungs.First(r => !r.Done);
    /// <summary>From 0 to 1, the part of the step they are at counted in.</summary>
    public double Part => (Steps + (Next is { } n ? Math.Clamp(n.Part, 0, 0.95) : 0)) / Rungs.Count;
}

/// <summary>
/// What a life here can come to, as somebody would say it who has seen others make their way. Every line is read off what the player has and has
/// done by the rules everybody lives by. Nothing is given for getting there but the thing itself, and nobody has to want any of it.
/// </summary>
public sealed partial class Realm
{
    /// <summary>What the smallest house there is a plan for takes in planks.</summary>
    public static readonly int PlanksForAHut = HousePlan.Hut.Planks;
    /// <summary>The level at which others would call somebody able.</summary>
    const int AbleAt = 5;

    /// <summary>What they could work towards, and how far they have come with each, seen from where they are.</summary>
    public List<Ambition> Ambitions(Settler who, Point at)
    {
        var all = new List<Ambition>(); if (!_settlers.Contains(who)) return all; Roof(); Bread(); Trade(); Others(); Name(); Feared(); Sleeps(); Unseen(); return all;

        // What they have done once stays done. What they only have can be lost again.
        bool Once(string id, bool now) { if (now) who.Done.Add(id); return who.Done.Contains(id); }

        // What they lack for a bed, and who has it.
        string BedWants()
        {
            if (!who.HasTool(Ware.Hammer)) return "You want a hammer to make one. " + Sold(Ware.Hammer, 1); if (Lacking(Ware.Plank, PlanksForABed)) return $"It takes {PlanksForABed} planks, and you carry {who.Has(Ware.Plank)}. " + Sold(Ware.Plank, PlanksForABed - who.Has(Ware.Plank));
            return Lacking(Ware.Cloth, ClothForABed) && Lacking(Ware.Hide, ClothForABed) ? "It wants a length of cloth to lie on, or a hide. Hunt for one, or buy it. " + Sold(Ware.Cloth, ClothForABed) : "You have all it takes. Make it where you stand, in your own room."; bool Lacking(Ware w, int n) => who.Has(w) < n;
        }
        // Who would sell them some, the nearest village first, as anybody asked would say.
        string Sold(Ware w, int lacks)
        {
            if (lacks <= 0) return ""; foreach (var s in Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, at)).Take(5))
                if (s.Families.SelectMany(i => Dealing(who, i).Where(b => b.Sells && b.What == w && b.Count > 0).Select(b => (Family: i, b.Price, Enough: b.Count >= lacks))).OrderByDescending(x => x.Enough).ThenBy(x => x.Price).FirstOrDefault() is { Price: > 0 } x)
                    return $"The {NameOf(Families[x.Family])} family of {s.Name} sell {Named(w)} at {x.Price:N0}{(Map.Distance(s.Centre, at) > s.Streets.Reach + 100 ? $", {Map.Distance(s.Centre, at) / 1000:0.0} km off" : "")}.";
            return $"Nobody near has {Named(w)} to sell just now.";
        }

        void Roof()
        {
            var st = SteadOf(who); bool walls = false, roof = false;
            if (st is { Said: true }) foreach (var c in st.Cells) if (Room(st, c) is { Open: 0, Shut: > 0 } r) { walls = true; if (st.RoofSaid && OpenToTheSky(st, r.Squares) == 0) { roof = true; break; } }
            int planks = who.Has(Ware.Plank); bool bed = _berths.Exists(b => b.Keeper == who);
            all.Add(new("roof", "A roof of your own", "A bed that costs nothing, and a door to shut on what is yours.", new Rung[]
            {
                new("Timber for it", $"The smallest hut takes {PlanksForAHut} planks. You carry {planks}. {Sold(Ware.Plank, PlanksForAHut - planks)} Or fell trees: every log splits into a plank. A back carries thirteen: put up what you have and come again, or bring a cart.", st is { Cells.Count: > 0 } || planks >= PlanksForAHut, planks / (double)PlanksForAHut),
                new("Four walls and a door", "Mark a hut out from a plan and raise it, or put up walls of your own with no gap between them.", walls, st is { Cells.Count: > 0 } ? 0.5 : 0),
                new("A roof over it", "Every square of the room wants covering.", roof),
                new("A bed in it", BedWants(), bed),
                new("A night slept at home", "Be there when night falls, and stay.", Once("home", who.SleptHomeOn >= 0)),
            }));
        }

        void Bread()
        {
            var h = HoldingOf(who); var x = h?.Strips; double sown = x is { Count: > 0 } ? x.Max(s => s.Sown) : 0, reaped = x is { Count: > 0 } ? x.Max(s => s.Sown > 0 ? s.Reaped : 0) : 0;
            all.Add(new("land", "Bread from your own field", "Whoever has land does not have to buy what they eat.", new Rung[]
            {
                new("A strip of land", x is { Count: > 0 } ? "" : LandFor(who, at) is { } land ? $"{Map.Distance(land.At, at):0} m from here. {Told(land, who)}" : "Nobody near has ground to spare.", Once("strip", x is { Count: > 0 })),
                new("Ploughed and sown", (Season == 0 ? $"Seed goes in now: spring has {30 - DayOfYear} days left." : $"That is for spring, {World.DaysPerYear - DayOfYear} days off.") + Seed(), Once("sown", sown >= 1), sown),
                new("A harvest brought in", Season == 2 ? $"Reap it now: winter is {90 - DayOfYear} days off." : Season < 2 ? $"It is ripe in autumn, {60 - DayOfYear} days from now. Weed it in summer. When it wants nothing, F there lets the days go by." : "It is ripe in autumn.", Once("reaped", reaped > 0.95), reaped),
                new("Beasts on the grass", "Buy one, and lead it to your land.", Once("beasts", h is { Beasts: > 0 } or { Oxen: > 0 })),
                new("An ox before the plough", "A beast can be broken in. It ploughs several times as fast as you dig.", Once("ox", h is { Oxen: > 0 })),
            }));
        }

        // What seed they still lack, and who has it.
        string Seed()
        {
            if (HoldingOf(who) is not { Strips.Count: > 0 } h) return " It takes seed corn."; int lacks = h.Strips.Min(x => Grows(x).Seed) - who.Has(Ware.Grain) - h.Has(Ware.Grain);
            return lacks <= 0 ? " You have the grain for it. Ask on the land page for the neighbours' oxen: with them it goes far quicker." : $" You want {lacks} more grain for seed. {Sold(Ware.Grain, lacks)}";
        }

        void Trade()
        {
            var own = _benches.Where(b => b.Keeper == who && b.Lent < 0).ToList(); var best = who.Crafts.Where(c => OwnCrafts.Any(o => o.Job == c.Key)).OrderByDescending(c => c.Value).FirstOrDefault(); double skill = best.Value > 0 ? best.Value : Mastery.Least; int level = Mastery.Level(skill); double kit = 0;
            foreach (var b in own) { if (b.Gear.Ready) kit = 1; else { var need = Callings.Of(b.Job)!.Kit; kit = Math.Max(kit, 1 - Lacks(b).Sum(l => (double)l.N) / Math.Max(1, need.Sum(k => k.N))); } }
            all.Add(new("trade", "A trade and a workshop", "What you make with your hands is worth more than what you carry.", new Rung[]
            {
                new("A day at a craft", ADay(), Once("craft", who.Crafts.Keys.Any(k => OwnCrafts.Any(o => o.Job == k)))),
                new("A workshop of your own", Begins(), own.Count > 0),
                new("All the gear in it", own.Count > 0 && kit < 1 ? "It still wants " + string.Join(", ", Lacks(own[0]).Select(l => $"{l.N} {Named(l.W)}")) + ". " + (Lacks(own[0]) is { Count: > 0 } wants ? Sold(wants[0].W, wants[0].N) : "") : "Bring what it lacks, and put it together.", own.Exists(b => b.Gear.Ready), kit),
                new("Able at your craft", $"Level {AbleAt} of {Mastery.Levels}. You are at {level}.", Once("able", level >= AbleAt), (level - 1 + Mastery.Towards(skill)) / AbleAt),
                new("A guild behind you", "Three or more of one craft keep a chest between them. Ask to join, or call them together.", GuildOf(who) != null),
            }));
        }

        // The best that a day at somebody's bench would come to here, with what it takes and what it brings.
        string ADay()
        {
            if (_benches.Exists(b => b.Keeper == who && (b.Lent < 0 || b.PaidOn == Day))) return "You have a bench to work at. F there, with what it takes in your pack.";
            Settlement? s = null; Living l = default; foreach (var p in Places.Where(p => p.Living && !Shuns(p, who)).OrderBy(p => Map.Distance(p.Centre, at)).Take(4)) if (LivingsHere(who, p).FirstOrDefault(x => x.Family >= 0 && x.Gain > 0) is { Share: > 0 } x) { (s, l) = (p, x); break; }
            if (s == null) return "Nobody near has a bench standing idle today that would pay. Ask again tomorrow, or set up with gear of your own (K in a village).";
            var c = Callings.Of(l.Job)!; return $"In {s.Name}{(Map.Distance(s.Centre, at) > s.Streets.Reach + 100 ? $", {Map.Distance(s.Centre, at) / 1000:0.0} km off," : "")} a day as a {c.Name} would leave you about {l.Gain:N0} coins. The {NameOf(Families[l.Family])} family let {c.KitName} for {l.Hire:N0}. Ask at their door.{(!who.HasTool(Callings.ToolsOf(l.Job)[0]) ? $" With {ToolNamed(Callings.ToolsOf(l.Job)[0])} of your own you would get far more done." : "")}";
        }
        string Begins()
        {
            const string Any = "Earn enough first for the gear, food while you put it together and the first day's stuff: a hired bench or a job will do. Then mark it out in a village (K), or buy a set somebody has done with."; if (Nearest() is not { } s) return Any; if (SetsUpAs(who, s) is not { } l) return Any;
            var c = Callings.Of(l.Job)!; var set = GearHere(who, s.Centre).FirstOrDefault(g => g.Job == l.Job);
            return $"What {s.Name} pays best for is a {c.Name}: about {l.Gain + l.Hire:N0} coins a day with your own gear. For {c.KitName} it takes {string.Join(", ", c.Kit.Select(k => Counted(Math.Ceiling(k.N), k.W)))} and about {ADays(c.KitDays / 0.7)}{(set.Price > 0 ? $", or {set.Price:N0} coins for the {NameOf(Families[set.Family])} family's" : "")}. K where you want it.";
        }
        // Where a stall would pay, and what it would live on.
        string Pitch()
        {
            string planks = $"It takes {StallPlanks} planks, and you carry {who.Has(Ware.Plank)}.";
            if (StallFor(who) is not { } best) return _benches.Exists(x => x.Keeper == who && x.Lent < 0 && x.Gear.Ready) ? $"Have a day's goods from your workshop in hand and three days' pay for a helper and the ground. Bread, meat, flour and ale go fastest. {planks}" : $"Get a workshop first. A helper and the ground cost {(Nearest() is { } by ? $"about {StallCosts(by):N0} coins" : "coins")} every day, and only goods you make yourself pay for that. {planks}";
            string of = best.Of.Count > 0 ? $" {Large(Named(best.Of[0].What))} at {best.Of[0].Price:N0} from the {NameOf(Families[best.Of[0].Family])} family in {Places[Families[best.Of[0].Family].Place].Name} would go for about {best.Of[0].Sells:N0} there." : "";
            return $"One in {best.Seat.Name} would bring about {best.ADay:N0} coins a day, with a helper and the ground paid.{of} {planks} J opens it.";
        }
        string Short() { if (Nearest() is not { } s) return ""; var m = s.Market; var all = Callings.Goods.Where(w => m.Unmet[w] >= 0.5).OrderByDescending(w => m.Unmet[w] * m.Price[w]).Take(3).Select(w => Named((Ware)w)).ToList(); return all.Count == 0 ? "" : $" In {s.Name} there is not enough {string.Join(", ", all)}."; }
        Settlement? Nearest() => Places.Where(p => p.Living && !Shuns(p, who)).OrderBy(p => Map.Distance(p.Centre, at)).FirstOrDefault();

        void Others()
        {
            var stalls = _booths.Where(b => b.Keeper == who && b.Stands).ToList(); bool helped = _benches.Exists(b => b.Keeper == who && b.HandOn >= 0) || HoldingOf(who) is { Came: > 0 } || _hostels.Exists(h => h.Keeper == who && h.Host >= 0);
            all.Add(new("stall", "A business that runs without you", "Coin that comes in while you are off in the woods.", new Rung[]
            {
                new("A stall at the market", Pitch(), stalls.Count > 0, who.Has(Ware.Plank) / (double)StallPlanks),
                new("Something sold from it", $"Put on it what people are short of, for less than the others ask.{Short()}", Once("sold", stalls.Exists(b => b.TookToday > 0))),
                new("Somebody to mind it", "Whoever has no work of their own will do it for a wage.", Once("clerk", stalls.Exists(b => b.Clerk >= 0))),
                new("Hands for other work", "At your bench, on your land or at your door: they come if the pay is right.", Once("hands", helped)),
            }));
        }

        void Name()
        {
            var s = Places.Where(p => p.Living).OrderByDescending(p => p.Families.Count(i => who.DealingsWith(i) > 0)).ThenBy(p => Map.Distance(p.Centre, at)).FirstOrDefault(); if (s == null) return;
            var open = s.Families.Where(i => !Families[i].Gone).ToList(); int met = open.Count(i => who.DealingsWith(i) > 0), well = open.Count(i => who.DealingsWith(i) >= Justice.KnowsWell), few = Math.Min(3, open.Count), many = Math.Max(1, (open.Count + 1) / 2); string how = "Buy from them, sell to them, do what they need done.";
            all.Add(new("name", $"A name in {s.Name}", "People who know you speak up for you, and lend where they would not to a stranger.", new Rung[]
            {
                new($"Dealings with {few} households", $"{how} {met} so far.", Once($"met.{s.Id}", met >= few), met / (double)few),
                new("One that knows you well", $"It takes {Justice.KnowsWell} dealings with the same people.", Once($"well.{s.Id}", well >= 1), open.Count == 0 ? 0 : open.Max(who.DealingsWith) / (double)Justice.KnowsWell),
                new($"Dealings with half of {s.Name}", $"{met} of {many} households so far.", Once($"half.{s.Id}", met >= many), met / (double)many),
                new($"{few} that know you well", $"{well} so far.", Once($"few.{s.Id}", well >= few), well / (double)few),
            }));
        }

        // Things to try, each ticked when it has really been done: lying down to sleep, and going unseen.
        void Sleeps()
        {
            bool bed = _berths.Exists(b => b.Keeper == who) || who.Bed >= 0 || KinOf(who) is { } kin && Roofed(kin);
            all.Add(new("rest", "A good sleep", "Sleep mends. In a bed it mends fast and all the way. On the bare ground it is poor, and makes nobody whole.", new Rung[]
            {
                new("Lain down to sleep", "Z lies you down where you stand, and Z again or a step gets you up. Everybody sees you lie there, and a thief may go through you.", who.Done.Contains("lain")),
                new("A quarter of an hour asleep on the bare ground", $"Away from any bed of yours. Poor sleep: it mends {RoughMendsAnHour:0} an hour, never past {RestedWithoutABed * 100:0} of 100, and in winter only a fire keeps the frost off.", who.Done.Contains("rough")),
                new("A bed to sleep in", "Ask anybody in a village who has a bed (F, what people want done, then who has a bed), or make one in a room of your own.", Once("bed", bed)),
                new("A quarter of an hour asleep in a bed", $"Stand by your bed, or under the roof where you have one, and press Z. A bed mends {BedMendsAnHour:0} an hour, {BedMends} a day at most.", who.Done.Contains("abed")),
            }));
            all.Add(new("tent", "A tent of your own", "Canvas over your head wherever you stop: better sleep than the bare ground, and yours to take down and carry on.", new Rung[]
            {
                new("A tent pitched", $"B, then Tent under Street: it takes {ClothForATent} lengths of cloth or {ClothForATent} hides, and {PolesForATent} logs for its poles, and goes up two steps in front of you on free ground. Everybody sees it stand there.", who.Done.Contains("tent")),
                new("A quarter of an hour asleep in it", $"Stand by your tent and press Z. A tent mends {TentMendsAnHour:0} an hour, {TentMendsADay} a day at most, and never past {RestedWithoutABed * 100:0} of 100.", who.Done.Contains("tented")),
                new("Struck, and carried on", "B by your tent, then Here: doors, fire, chests, shrines and ground, and strike it: the cloth and the poles are in your pack again.", who.Done.Contains("struck")),
            }));
        }
        void Unseen()
        {
            all.Add(new("unseen", "Going unseen", "People see what is in front of them and hear what is close. Whoever goes low and quiet gets where others do not. Nothing tells you that you were noticed: watch whether they turn.", new Rung[]
            {
                new("Gone low", "C crouches, and C again stands up: in the dark you are seen from less far. R sneaks, crouched or standing: you are heard from less far. Mail and plate are heard whatever you do.", who.Done.Contains("low")),
                new("At somebody's back, unnoticed", "Sneak with R, and come within two steps of somebody from behind.", who.Done.Contains("crept")),
                new("A hood up", "Tab, then Hood, clothes, keys and papers: cut a hood of a length of cloth and put it up: from afar nobody knows your face.", Once("hood", who.Hooded)),
                new("Something taken from a household, unseen", "It is theft, and whoever sees or hears it will say so. Their chest is under their roof: crouch and sneak, at an hour when they sleep or are out, F at it.", who.Done.Contains("stole")),
            }));
        }

        void Feared()
        {
            var arms = who.Arms.OrderByDescending(a => a.Value).FirstOrDefault(); double skill = arms.Value > 0 ? arms.Value : Mastery.Least; int level = Mastery.Level(skill);
            all.Add(new("feared", "One the trolls tell of", "They think twice about whoever has beaten them, and villages pay for it.", new Rung[]
            {
                new("A weapon that is no tool", "A smith makes a spear, a sword or a maul to order.", Once("weapon", who.Owns(Arm.Spear) || who.Owns(Arm.SwordAndShield) || who.Owns(Arm.Maul))),
                new("A boar brought down", "Follow their tracks in the woods. Step aside when one charges.", who.BoarKilled > 0),
                new("A wolf brought down", "They come where beasts have been taken. Look out for the rest of the pack.", who.WolvesKilled > 0),
                new("A troll brought down", "One alone, watching a road. Spring aside as the club falls.", who.TrollsKilled > 0),
                new("Able with a weapon", $"Level {AbleAt} of {Mastery.Levels}. You are at {level}.", Once("arms", level >= AbleAt), (level - 1 + Mastery.Towards(skill)) / AbleAt),
            }));
        }
    }

    /// <summary>Something they have really done, which a step on the way to something waits for. It stays done.</summary>
    public void Did(Settler who, string step) { if (_settlers.Contains(who) && who.Done.Add(step)) who.Touch(); }

    /// <summary>Sets their heart on one of these, or on nothing in particular if it is the one they had.</summary>
    public void SetHeart(Settler who, string id) { who.HeartOn = who.HeartOn == id ? "" : id; who.Touch(); }
    /// <summary>What to show somebody who wants to see one: what they set their heart on, or else what they are furthest along with and have not finished.</summary>
    public static Ambition? Foremost(IReadOnlyList<Ambition> all, Settler who) => all.FirstOrDefault(a => a.Id == who.HeartOn && !a.Whole) ?? all.Where(a => !a.Whole).MaxBy(a => a.Steps + a.Part);
}
