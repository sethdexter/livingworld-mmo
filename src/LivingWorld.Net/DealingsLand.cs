using LivingWorld.Sim;
namespace LivingWorld.Net;

// Land, beasts, a horse and a cart: the pages for them and what their buttons do. The rules are in RealmHolding and RealmHorses.
sealed partial class Dealings
{
    void LandPage(List<Line> rows, out string title, out string note)
    {
        var me = Me; var at = At; var h = _realm.HoldingOf(me); var g = _realm.GroundAt(me, at); title = "Land and beasts";
        double left = me.DayLeft(_realm.Day) / Settler.ADay; note = $"{(left < 0.01 ? "You are exhausted." : $"You are {(left > 0.9 ? "fresh" : left > 0.6 ? "a little tired" : left > 0.3 ? "tired" : "nearly exhausted")}.")}{(me.HasTool(_realm.LandTool) ? "" : $" Without {Realm.ToolNamed(_realm.LandTool)} it goes slowly.")}";
        if (g.What is Footing.Free or Footing.Beside or Footing.New)
        {
            string what = g.What switch { Footing.Free => "This strip is nobody's.", Footing.Beside => "There is room for one more strip at the side of this field.", _ => "Nobody has ploughed here. You could break new ground, but you would plough alone." };
            rows.Add(new(g.No != null ? $"{what}\n[color=#998c75]{g.No}[/color]" : g.Price > 0 ? $"{what} The {_realm.NameOf(_realm.Families[g.PaidTo])} family had an eye on it, and want [color=#e3a857]{g.Price:N0}[/color] to let it go." : what, (g.Price > 0 ? "strip" : "ground", g.Price > 0 ? "Speak to them" : "Take it", g.No == null)));
        }
        else if (g.No != null) rows.Add(new($"[color=#998c75]{g.No}[/color]"));
        rows.Add(new("Set out a field of your own: you choose where it lies, which way and how big.", new Knob("layfield", "Lay out a field", true)));
        if (h != null)
        {
            var s = _realm.Places[h.Place]; if (h.Word != "") rows.Add(new(h.Word));
            for (int i = 0; i < h.Strips.Count; i++)
            {
                var x = h.Strips[i]; var (seed, brings) = _realm.Grows(x); double days = _realm.DaysOn(h, x);
                string state = x.Rough > 0 ? $"still has to be cleared: about {x.Rough:0.#} days" : _realm.Season switch
                {
                    0 => x.Sown >= 1 ? "ploughed and sown" : $"{(x.Sown > 0 ? $"{x.Sown * 100:0} of a hundred sown" : "bare")}. It takes {seed} grain for seed and about {days:0.#} days",
                    1 => x.Sown > 0 ? "growing" : "not sown this year", 2 => x.Sown <= 0 ? "not sown this year" : x.Reaped >= 1 ? "all in" : $"ripe, about {days:0.#} days to bring in", _ => "asleep for the winter",
                };
                var row = new List<Knob> { ($"toland:{Spot(x)}", "Point the way", _toLand != x) };
                if (_realm.Season == 0 && x.Rough <= 0 && x.Sown < 1 && h.Strips.Count > 0 && _realm.Lends(me, x) is { Oxen: > 0 } loan && !_borrowed) row.Add(("oxen", $"Ask for the neighbours' oxen ({loan.Oxen:0.#})", true));
                row.Add(($"leaveland:{Spot(x)}", "Let it go", true));
                rows.Add(new($"Your strip of {x.Size * Croft.Acre:0} square metres by {s.Name}: {state}.{(x.Tired ? " The ground is tired and wants a year of grass." : "")}{(x.Worn >= 0.05 ? $" Feet have worn {x.Worn * 100:0} of a hundred parts of it bare." : "")} In a fair year it brings about {brings} grain.", row.ToArray()));
            }
            bool near = _realm.AtHolding(me, at); var lies = Enum.GetValues<Ware>().Where(w => h.Has(w) > 0).ToList();
            if (lies.Count > 0 || near) rows.Add(new($"On your heap: {(lies.Count == 0 ? "nothing" : string.Join(", ", lies.Select(w => $"{Realm.Counted(h.Has(w), w)}")))}.{(near ? "" : " [color=#998c75]You have to be there to take anything off it.[/color]")}",
                (near ? new Knob[] { ("heap", "Look in it", true) } : Array.Empty<Knob>()).Concat(lies.Where(_ => near).Select(w => new Knob($"heapup:{(int)w}", $"Take {Realm.Named(w)}", me.RoomFor(w) > 0)).Concat(near && me.Has(Ware.Grain) > 0 ? new Knob[] { ($"heapdown:{(int)Ware.Grain}", $"Put down {me.Has(Ware.Grain)} grain", true) } : Array.Empty<Knob>())).ToArray()));
            if (h.Strips.Count > 0)
            {
                int asks = _realm.HandsAsk(s), step = Math.Max(1, asks / 10); long most = h.Most > 0 ? h.Most : (long)(asks * 1.3);
                rows.Add(new($"{(h.Hands == 0 ? "Nobody works for you." : $"You want {(h.Hands == 1 ? "one person" : $"{h.Hands} people")} to work your land and mind your beasts each day there is work, for up to [color=#e3a857]{h.Most}[/color] each. {(h.Came == 0 ? "Nobody" : h.Came)} came today.")} A day in the fields goes for about {asks} here. {h.Purse:N0} coins are put by for it{(h.Hands > 0 && h.Purse < asks ? ", which is not enough for one day" : "")}.",
                    ("hands", h.Hands == 0 ? "Ask for somebody in the village" : "One more", h.Hands < 12 && Here()?.Id == h.Place), ($"fieldhands:{h.Hands - 1}:{h.Most}", "One fewer", h.Hands > 0), ($"fieldhands:{h.Hands}:{Math.Max(1, h.Most - step)}", "Offer less", h.Hands > 0), ($"fieldhands:{h.Hands}:{h.Most + step}", "Offer more", h.Hands > 0),
                    ("purse:100", "Put 100 by", me.Coins >= 100), ("purse:1000", "1,000", me.Coins >= 1000), ("purse:-1", "Take it back", h.Purse > 0)));
            }
        }
        if (h != null && _realm.AnimalsOf(h) is { Count: > 0 } mine) rows.Add(new("Your animals here, each one:\n" + Faint(_realm.TellsHerd(mine))));
        if (_realm.AnimalsWith(me) is { Count: > 0 } along) rows.Add(new("With you:\n" + Faint(_realm.TellsHerd(along))));
        // Beasts, and what draws the cart.
        int rope = me.Has(Ware.Beast); string? no = rope > 0 && _realm.PlaceAt(at, 1000) is { } here ? _realm.NoGrass(me, here) : null; bool about = h != null && _realm.PlaceAt(at, 1000)?.Id == h.Place;
        if (rope > 0 || h is { } k && k.Beasts + k.Oxen > 0)
        {
            var row = new List<Knob>(); if (rope > 0) row.Add(("turnout", $"Turn {(rope == 1 ? "it" : "them")} out on the village's grass", no == null));
            if (h != null) row.AddRange(new Knob[] { ("lead", "Take one on the rope", about && h.Beasts > 0 && me.RoomFor(Ware.Beast) > 0), ("breakin", "Break one in to the yoke (half a day)", about && h.Beasts > 0 && h.Oxen < 4 && left >= 0.49), ("unyoke", "Turn an ox out", about && h.Oxen > 0), ("butcher", "Butcher one", about && h.Beasts > 0) });
            rows.Add(new($"{(rope > 0 ? $"You lead {(rope == 1 ? "one beast" : $"{rope} beasts")} on a rope. " : "")}{(h != null ? $"You have {(h.Beasts == 0 ? "no beasts" : h.Beasts == 1 ? "one beast" : $"{h.Beasts} beasts")} at grass in {_realm.Places[h.Place].Name}, and {(h.Oxen == 0 ? "no oxen" : h.Oxen == 1 ? "one ox" : $"{h.Oxen} oxen")}." : "")}{(h is { Owes: >= 1 } ? $" The village wants {h.Owes:N0} coins for keeping them." : "")}{(h is { Oxen: > 0 } ? h.WaterFrom == Spring.None ? "\n[color=#c9a227]There is no water in reach for your oxen.[/color]" : $"\n[color=#998c75]Your oxen drink at the {(h.WaterFrom == Spring.Well ? "well" : h.WaterFrom == Spring.Brook ? "brook" : "river")}, {h.WaterFar:N0} m off. Leading them there takes about {Math.Max(1, h.Watering * 600):0} minutes of a day: yours when you are about, a neighbour's for pay when you are not.[/color]" : "")}{(no != null ? $"\n[color=#998c75]{no}[/color]" : "")}", row.ToArray()));
        }
        if (me.HasHorse)
        {
            var bid = _realm.HorseFetches(me, at); string fed = me.HorseFed > 0.75 ? "well fed" : me.HorseFed > 0.4 ? "thin" : "starving"; var row = me.HorseStays is { } waits ? new List<Knob> { ("takehorse", "Take it along", Map.Distance(waits, at) <= Settler.TakesHorseWithin) } : new List<Knob> { ("leavehorse", "Leave it here", !me.ByHorse), (me.Riding ? "dismount" : "mount", me.Riding ? "Get down" : "Get in the saddle", me.Riding || !me.Hitched) };
            if (me.HorseStays is { } stays) row.Add(("horsefar", $"It waits {Map.Distance(stays, at):N0} m off", false));
            if (bid is { } b) row.Add(("horses", $"The {_realm.NameOf(_realm.Families[b.Family])} family would have it", true));
            rows.Add(new($"You have a horse, {fed}. It eats 3 grain from your pack on a day you ride, and 1 on a winter's day in any case. It drinks at any brook, river or well you lead it to. {me.HorseWord}".TrimEnd(), row.ToArray()));
        }
        else
        {
            var sold = _realm.HorsesFor(me, at).Take(3).ToList();
            if (sold.Count > 0) rows.Add(new("A horse carries you about twice as fast as your feet, and 60 kg more. It wants grain when you ride it.", new Knob("horses", "Ask who would sell one", true)));
            else if (_realm.Families.Where(f => f is { Gone: false, Horses: > 0, Trip: null }).Select(f => _realm.Places[f.Place]).OrderBy(p => Map.Distance(p.Centre, at)).FirstOrDefault() is { } where) rows.Add(new($"[color=#998c75]Nobody here has a horse to sell. The nearest is in {where.Name}, {Map.Distance(where.Centre, at) / 1000:0.0} km off.[/color]"));
        }
        if (_realm.ShedOf(me) is not { Done: true }) rows.Add(new(_realm.ShedOf(me) is { } shed ? $"Your shed is going up. It wants {Math.Ceiling(shed.NeedPlanks - shed.Planks):0} more planks." : "A shed by your land keeps four beasts under a roof: they come through hard weather twice as well. It takes 78 planks, brought as you can carry them.", ("shed", "Put your planks into a shed", me.Has(Ware.Plank) > 0)));
        else rows.Add(new("[color=#998c75]Your shed stands by your land.[/color]"));
        if (!me.HasCart) rows.Add(new($"A cart carries {Settler.ByHandOnTheCart} kg more pulled by hand, slowly, and {Settler.OnTheCart} kg behind an ox or a horse. It takes {Realm.PlanksForACart} planks and wears a hammer.", ("cart", "Make a cart", me.Has(Ware.Plank) >= Realm.PlanksForACart && me.HasTool(Ware.Hammer))));
        else rows.Add(me.Hitched ? new(me.ByHand ? "You have your cart by the shafts. It is slow going." : me.ByHorse ? "Your horse is before your cart. It eats as on a day you ride." : "Your ox and cart are with you.", ("unhitch", me.ByHand ? "Set the cart down" : me.ByHorse ? "Take the horse out" : "Take the ox out", true))
            : new(_realm.CartOf(me) is { } stands && Map.Distance(stands.At, at) > Chest.Near ? $"Your cart stands {Map.Distance(stands.At, at):N0} m from here. Go to it to take it along." : "You have a cart.", ("shafts", "Pull it yourself", _realm.WhyNoShafts(me, at) == null), ("hitch", "Put an ox before it", _realm.WhyNoOx(me, at) == null), ("hitchhorse", "Put your horse before it", _realm.WhyNoHorse(me, at) == null)));
        WagonRows(rows);
    }
    /// <summary>A strip by where it lies: a second press on the same button must not reach the next strip in the list.</summary>
    static string Spot(Croft x) => $"{(int)Math.Round(x.At.X)}:{(int)Math.Round(x.At.Y)}";
    /// <summary>Whether the neighbours' oxen are already before the plough today.</summary>
    bool _borrowed => _realm.HoldingOf(Me) is { } h && _realm.BorrowedToday(h);

    /// <summary>What a button on the land page does. Null if it is none of these.</summary>
    string? LandDo(string what, Func<int, int> N, Point at)
    {
        var me = Me; var h = _realm.HoldingOf(me); Croft? Mine() => h?.Strips.FirstOrDefault(x => Spot(x) == $"{N(1)}:{N(2)}");
        switch (what)
        {
            case "ground": if (_realm.GroundAt(me, at).Price > 0) return "This is another strip, and it costs more."; return _realm.TakeGround(me, at) is { } x ? x.Rough > 0 ? $"It is yours to work. First it has to be cleared: about {x.Rough:0.#} days." : "It is yours to work." : "There is no room to plough here after all.";
            case "leaveland": if (Mine() is { } z) { _realm.LeaveGround(me, z); if (_toLand == z) _toLand = null; } return "You let it go.";
            case "toland": _toLand = Mine(); _toDoor = -1; return "The arrow shows the way.";
            case "heapup": int up = _realm.PickUp(me, at, (Ware)N(1), 10_000); return up > 0 ? $"{Realm.Counted(up, (Ware)N(1))}." : "You cannot carry any more.";
            case "heapdown": int down = _realm.PutDown(me, at, (Ware)N(1), 10_000); return $"{Realm.Counted(down, (Ware)N(1))} on the heap.";
            case "fieldhands": _realm.SeekHands(me, N(1), N(2)); return h!.Purse == 0 && N(1) > 0 ? "Nobody will come until you have put coins by to pay them." : "";
            case "purse": _realm.FillPurse(me, N(1) < 0 ? -h!.Purse : N(1)); return "";
            case "turnout": int out_ = _realm.TurnOut(me, at, 99); return out_ > 0 ? $"{(out_ == 1 ? "It goes" : "They go")} to graze with the rest." : _realm.PlaceAt(at, 1000) is { } v && _realm.NoGrass(me, v) is { } why ? why : "There is no village here to graze with.";
            case "lead": return _realm.Lead(me, at, 1) > 0 ? "It comes along on the rope." : "It will not come.";
            case "breakin": return _realm.BreakIn(me, at) ? "It takes half the day, and then it walks in the yoke." : "Not today.";
            case "unyoke": return _realm.Unyoke(me, at) ? "It goes back to the grass." : "";
            case "butcher": return _realm.Butcher(me, at) ? "Meat and a hide lie on your heap." : "";
            case "leavehorse": return _realm.LeaveHorse(me, at, Facing) ?? "Your horse waits here. X beside it takes it along again.";
            case "takehorse": return _realm.TakeHorse(me, at) ?? "Your horse comes with you.";
            case "mount": Open(""); return Ride(true); case "dismount": return Ride(false);
            case "shed": return _realm.ShedPlanks(me, at);
            case "cart": if (!_realm.MakeCart(me)) return "You have not the wood for it."; _realm.StandCart(me, at, Facing); return "Your cart stands here. Pull it yourself, or put an ox or a horse before it.";
            case "shafts": return _realm.WhyNoShafts(me, at) is { } no ? no : _realm.TakeShafts(me, at) ? $"You take the cart by the shafts. It holds {Settler.ByHandOnTheCart} kg more, and you go slowly." : "Not from the saddle.";
            case "hitch": return _realm.WhyNoOx(me, at) is { } noOx ? noOx : _realm.Hitch(me, at) ? "The ox leans into the yoke." : "";
            case "hitchhorse": return _realm.WhyNoHorse(me, at) is { } noHorse ? noHorse : _realm.HitchHorse(me, at) ? "Your horse takes the weight." : "It is too weak for that.";
            case "unhitch":
                bool hand = me.ByHand, horse = me.ByHorse; var behind = new Point(at.X - Math.Cos(Facing) * 2.6, at.Y - Math.Sin(Facing) * 2.6);
                // Behind them, where it came along, unless a wall or deep water is there.
                if (Yards.Between(at, behind, 0, true) || Houses?.Between(at, behind, 0) == true || Protocol.Deep(_realm.Land, Now, behind)) behind = at;
                return !_realm.Unhitch(me, behind, Facing) ? "An ox is only let go in the village where it has its grass." : hand ? "You set the cart down." : horse ? "Your horse is free of the cart, which stands here." : "The ox goes back to the grass. The cart stands here.";
        }
        return null;
    }
}
