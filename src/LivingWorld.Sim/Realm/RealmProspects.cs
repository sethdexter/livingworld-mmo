namespace LivingWorld.Sim;

/// <summary>What sort of thing it would be to do: seeing to oneself, something to be had, work for somebody, or going against somebody.</summary>
public enum ProspectKind { Need, Gain, Work, Fight }

/// <summary>Something worth doing near by, and why anybody would.</summary>
/// <param name="Id">The same for the same thing from one hour to the next, so that a view can keep to one that was picked.</param>
/// <param name="What">What there is to do, in a few words.</param>
/// <param name="Why">Whose need it is and what is in it, in one line.</param>
/// <param name="At">Where to go to set about it.</param>
/// <param name="Danger">From 0 for none to 3 for more than one person should take on.</param>
public sealed record Prospect(string Id, ProspectKind Kind, string What, string Why, Point At, long Pay, int Danger, double Metres)
{
    internal double Worth { get; init; }
}

/// <summary>
/// What somebody new to a place would soon hear if they asked about. Nothing is set for the player here and nothing comes of reading it: every
/// line is something a household, a village or the player's own body wants that day, and it is gone once somebody has seen to it.
/// </summary>
public sealed partial class Realm
{
    /// <summary>How far off people know what is wanted, in metres, how fast somebody walks and how many seconds of walking a day's work is thought worth.</summary>
    const double Hears = 1800, Afoot = 4.2;

    /// <param name="most">How many at most. What the player needs comes first, then what pays best for the trouble, and one thing to be wary of.</param>
    public List<Prospect> Prospects(Settler who, Point at, int hour, int most = 5)
    {
        var all = new List<Prospect>(); if (!_settlers.Contains(who)) return all;
        var near = Places.Where(s => s.Living && Map.Distance(s.Centre, at) < s.Streets.Reach + Hears).OrderBy(s => Map.Distance(s.Centre, at)).Take(3).ToList();
        if (near.Count == 0 && Places.Where(s => s.Living).OrderBy(s => Map.Distance(s.Centre, at)).FirstOrDefault() is { } far) return new() { new($"place.{far.Id}", ProspectKind.Need, $"Find your way to {far.Name}", $"{far.People} people live there. Nobody is nearer.", far.Centre, 0, 0, Map.Distance(far.Centre, at)) };
        if (near.Count == 0) return all;
        var here = near[0]; var open = here.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Members.Count > 0 && !Shuns(f, who)).ToList();
        Needs(); foreach (var s in near) Work(s); Fights();
        var needs = all.Where(a => a.Kind == ProspectKind.Need).OrderByDescending(a => a.Worth).Take(2).ToList(); var fight = all.Where(a => a.Kind == ProspectKind.Fight).OrderByDescending(a => a.Worth).Take(1).ToList(); var gain = all.Where(a => a.Kind == ProspectKind.Gain).OrderByDescending(a => a.Worth).Take(1).ToList();
        // Not three of a kind: of work of one sort for one village only the best is worth a line.
        var work = all.Where(a => a.Kind == ProspectKind.Work).GroupBy(a => string.Join('.', a.Id.Split('.')[..3])).Select(g => g.MaxBy(a => a.Worth)!).OrderByDescending(a => a.Worth).Take(Math.Max(1, most - needs.Count - gain.Count - fight.Count));
        return needs.Concat(work).Concat(gain).Concat(fight).Take(most).ToList();

        void Put(string id, ProspectKind kind, string what, string why, Point to, double worth, long pay = 0, int danger = 0) => all.Add(new(id, kind, what, why, to, pay, danger, Map.Distance(at, to)) { Worth = worth });

        // ---- what the player could do with ----
        void Needs()
        {
            int food = 0; for (int w = 0; w < Callings.Wares; w++) if (Callings.Food((Ware)w)) food += (int)(who.Has((Ware)w) * Callings.Feeds[w]);
            // Their own land comes before other people's work, and their own grain before other people's.
            var land = HoldingOf(who); bool heaped = food < 1 && land is { Strips.Count: > 0 } && land.Has(Ware.Grain) > 0;
            if (heaped) Put("food", ProspectKind.Need, "Fetch grain from your heap", $"{(who.DaysHungry > 0 ? "You are hungry" : "You have nothing in your pack to eat")}, and {land!.Has(Ware.Grain)} grain of your own lie there.", land.At, 5 + 3 * who.DaysHungry);
            if (LandAsks(who) is { } own && who.DayLeft(Day) > 0.01) Put("land", ProspectKind.Need, $"{char.ToUpper(own.What[0])}{own.What[1..]} your strip", $"About {Math.Max(1, DaysOn(land!, own.Strip)):0} {(DaysOn(land!, own.Strip) < 1.5 ? "day" : "days")} of work, and nobody does it for you.", own.Strip.At, 4);
            else if (who.HeartOn == "land" && land is not { Strips.Count: > 0 } && LandFor(who, at) is { } tract) Put("land", ProspectKind.Need, "Look at ground you could have", tract.Price > 0 ? $"The {NameOf(Families[tract.PaidTo])} family want {tract.Price:N0} coins for it. It brings about {tract.Brings} grain a year." : $"Nobody wants anything for it. It brings about {tract.Brings} grain a year.", tract.At, 4);
            if (food < 1 && !heaped)
            {
                var sold = open.SelectMany(f => Dealing(who, f.Id).Where(b => b.Sells && Callings.Food(b.What) && b.What != Ware.Flour && b.Price <= who.Coins).Select(b => (f, b, Each: b.Price / Math.Max(0.1, Callings.Feeds[(int)b.What])))).OrderBy(x => x.Each).FirstOrDefault();
                double worth = 5 + 3 * who.DaysHungry; string word = who.DaysHungry > 0 ? "You are hungry, and no wound mends on an empty stomach." : "You have nothing in your pack to eat.";
                if (sold.f != null) Put("food", ProspectKind.Need, $"Buy {Named(sold.b.What)} from the {NameOf(sold.f)} family", $"{word} They ask {sold.b.Price:N0} each.", Door(sold.f), worth);
                else Put("food", ProspectKind.Need, "Find something to eat", $"{word} Fish at the water, or gather and hunt in the woods.", at, worth);
            }
            if (who.DaysDry > 0 && here.Works.Where(w => w is { Plan: "well", Done: true }).OrderBy(w => Map.Distance(w.Place.At, at)).FirstOrDefault() is { } well) Put("water", ProspectKind.Need, $"Drink at the well in {here.Name}", "You have gone without water.", well.Place.At, 9);
            if (who.Bed < 0 && SteadOf(who) == null && (hour >= 15 || hour < 5 || who.Health < 60) && Beds(who, here.Id).FirstOrDefault(b => b.Price <= who.Coins) is { Price: > 0 } bed)
                Put("bed", ProspectKind.Need, $"A bed with the {NameOf(Families[bed.Family])} family", $"{bed.Price:N0} coins a night.{(who.Health < 100 ? " Wounds mend faster in a bed." : Season == 3 ? " It freezes out here at night." : "")}", Door(Families[bed.Family]), hour >= 18 || hour < 5 ? 6 : who.Health < 60 ? 5 : 3);
            // The first real thing to fight with, from whoever here makes such things.
            if (!who.Owns(Arm.Spear) && !who.Owns(Arm.SwordAndShield) && !who.Owns(Arm.Maul))
                foreach (var f in open) if (Forges(who, f.Id).Where(x => x.Arm is Arm.Spear or Arm.SwordAndShield or Arm.Maul).OrderBy(x => x.Price).FirstOrDefault() is { Price: > 0 } x) { Put("arm", ProspectKind.Gain, $"Have the {NameOf(f)} smith make you {Combat.Of(x.Arm).Name}", who.Coins >= x.Price ? $"{x.Price:N0} coins. You have only an axe to defend yourself." : $"You have {who.Coins:N0} of the {x.Price:N0} coins for it, and only an axe to defend yourself.", Door(f), 2); break; }
        }

        // ---- what others would pay for ----
        void Work(Settlement s)
        {
            foreach (var j in Board(s.Id))
            {
                if (WhyNot(who, j, listed: true) is { } no && !no.StartsWith("You have as many")) continue;
                double cost = 0, walk = Map.Distance(at, s.Centre) / Afoot; string how = "";
                if (j.Kind == TaskKind.Bring || j.Kind == TaskKind.Tend)
                {
                    var ware = j.Kind == TaskKind.Tend ? Ware.Herb : j.What; int lacks = Math.Max(0, j.Count - who.Has(ware));
                    if (lacks == 0) how = " You have it with you.";
                    else if (near.SelectMany(p => p.Families).Where(i => i != j.Client && !Families[i].Gone).SelectMany(i => Sold(i, ware)).OrderBy(b => b.Price).FirstOrDefault() is { Price: > 0 } b && b.Count >= lacks) { cost = (double)b.Price * lacks; how = cost < j.Pay ? $" The {NameOf(Families[b.Family])} family sell it at {b.Price:N0} each." : ""; if (cost >= j.Pay || cost > who.Coins) { if (Wilds(ware) is not { } own) continue; cost = 0; how = own; walk += 90 * lacks / 3.0; } }
                    else if (Wilds(ware) is { } wild) { how = wild; walk += 90 * lacks / 3.0; }
                    else continue;
                }
                else if (j.Kind == TaskKind.Build) walk += 400 * j.Count; else walk += Map.Distance(s.Centre, j.At) / Afoot;
                double left = j.Pay - cost; if (left < 1) continue; var to = j.Client >= 0 ? Door(Families[j.Client]) : s.Centre;
                Put($"job.{s.Id}.{(int)j.Kind}.{j.Client}.{(int)j.What}.{j.Target}", j.Kind == TaskKind.Clear ? ProspectKind.Fight : ProspectKind.Work, Said(j), $"{j.Pay:N0} coins.{(s == here ? "" : $" In {s.Name}.")}{how}", to, left / (60 + walk), j.Pay, j.Kind == TaskKind.Clear ? 3 : 0);
            }
        }
        static string Said(RealmJob j) => j.Kind == TaskKind.Tend && j.Text.IndexOf(" lies sick") is > 0 and var cut ? $"Bring herbs to {j.Text[..cut]}, who lies sick" : j.Kind == TaskKind.Build ? "Lend a hand: " + j.Text.TrimEnd('.') : j.Kind == TaskKind.Bring ? "Bring " + j.Text.Split(". ")[0].TrimEnd('.') : j.Text.TrimEnd('.');
        IEnumerable<(int Family, int Price, int Count)> Sold(int family, Ware ware) { foreach (var b in Dealing(who, family)) if (b.Sells && b.What == ware) yield return (family, b.Price, b.Count); }
        static string? Wilds(Ware w) => w switch { Ware.Log => " Fell a tree or two for it.", Ware.Herb => " They grow in the woods.", Ware.Fish => " Try the water.", Ware.Greens => " They grow wild.", Ware.Meat or Ware.Hide => " Hunt for it in the woods.", _ => null };

        // ---- who is a danger to people here ----
        void Fights()
        {
            foreach (var s in near)
            {
                if (WolfReward(who, s.Id) is > 0 and var skins) Put($"wolfpay.{s.Id}", ProspectKind.Need, $"Ask at the well in {s.Name} for what they owe you", $"{skins:N0} coins for the wolves you have killed.", s.Centre, 8, skins);
                if (s.Wolfed > 0.9 && _packs.Where(p => p.Robbed == s.Id && p.Wolves.Count > 0).OrderBy(p => Map.Distance(PackAt(p, hour), at)).FirstOrDefault() is { } pack && WolfPay(s) is > 0 and var each)
                    Put($"wolves.{pack.Id}", ProspectKind.Fight, $"Wolves are at the beasts of {s.Name}", $"{pack.Wolves.Count} in the pack. {s.Name} gives {each:N0} coins for each one killed.", PackAt(pack, hour), 0.6 + Math.Min(1, s.Wolfed / 8), each, pack.Wolves.Count > 3 ? 3 : 2);
                if (who.Trophies > 0 && RewardIn(who, s.Id) is > 0 and var reward) Put($"reward.{s.Id}", ProspectKind.Need, $"Ask at the well in {s.Name} for your reward", $"{reward:N0} coins for the trolls you have brought down.", s.Centre, 8, reward);
                foreach (var (clan, road, trolls, there) in Threats(s.Id)) if (trolls > 0) Put($"trolls.{clan}.{(road ? 1 : 0)}", ProspectKind.Fight, road ? $"{trolls} trolls of {Clans[clan].Name} watch the road" : $"The trolls of {Clans[clan].Name}: {trolls} who would fight", $"{s.Name} fears them. Ask at the well who would go with you.", s.Centre, road ? 2 : 1, 0, 3);
            }
        }
        Point Door(Family f) => Roofed(f) ? f.Home!.Pitch.Door : HomeOf(f);
    }
}
