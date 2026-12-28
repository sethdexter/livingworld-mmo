using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// The player's own land and beasts: working a strip of a shared field, the heap that lies beside it, the beasts they have at
// grass, and what goes along with them on the road. All the rules are in the simulation library (RealmHolding).
public partial class RealmMain
{
    const float TillSeconds = 7;
    float _tilling; Clip _tillingAs; Hand _tillingWhat;

    /// <summary>What F would do on the ground the player stands on, if it is a field or has their beasts on it.</summary>
    bool LookAtLand(Point at)
    {
        var me = _self!;
        if (_realm.HoldingOf(me) is { Beasts: > 0 } h && _realm.Pasture(h.Place) is { } grass && Map.Distance(grass, at) < 150) { _hand = Hand.Herd; _pegged = null; _prompt = Busy ? "" : $"F  mind your {Beasts(h.Beasts)}  ·  L  your land and beasts"; return true; }
        var g = _realm.GroundAt(me, at); bool seeks = me.HeartOn == "land" && _realm.HoldingOf(me) is not { Strips.Count: > 0 }; _pegged = g.No == null && (seeks || g.What is Footing.Free or Footing.Beside) ? g.Edge : null;
        if (g.What == Footing.None || g.What == Footing.New && !seeks || g is { What: Footing.Beside or Footing.New, No: not null } || g.What != Footing.Yours && _realm.ByWater(at)) return false;
        _hand = Hand.Ground;
        _prompt = Busy ? "" : g.What switch
        {
            Footing.Yours => (_realm.AsksHere(me, at) is not { } asks ? "F  let the days go by until something wants you" : me.DayLeft(_realm.Day) < 0.01 ? "F  let the time go by until morning" : $"F  {asks} your strip") + "  ·  L  your land and beasts",
            Footing.Taken => g.No, _ => g.No ?? (g.What == Footing.Free ? "L  this strip is nobody's" : g.What == Footing.New ? "L  you could break new ground here" : "L  there is room for one more strip here"),
        };
        return true;
    }
    // ---- a horse ----

    void Mount(bool up)
    {
        if (_self is not { HasHorse: true } me || up && (Busy || Rooted || _page != "")) return; bool did = false; Ask(() => did = _realm.Mount(me, up), wait: true);
        if (up && !did) _hud.Flash(me.Hitched ? "Not with a cart behind you." : "Your horse is too weak to carry you.");
    }
    /// <summary>Nobody works, fights or goes indoors from the saddle.</summary>
    void InTheSaddle()
    {
        if (_self is { Riding: true } && (Busy || Rooted || _realm.Houses.Exists(h => h.Household >= 0 && Map.Distance(h.Pitch.Door, MyPoint) < 1.6))) Mount(false);
        _me.Swifter = (float)(_self?.Swifter ?? 0); _me.Seat = _self is { Riding: true } ? 0.82f : 0;
    }

    static string Beasts(int n) => n == 1 ? "beast" : $"{n} beasts";

    void StartTilling()
    {
        if (Busy || Rooted || _hand == Hand.Ground && Idles()) return;
        bool rough = false; Ask(() => rough = _realm.GroundAt(_self!, MyPoint).Strip is { Rough: > 0 }, wait: true);
        _tillingWhat = _hand; _tilling = TillSeconds; _me.Goal = null; _tillingAs = _hand == Hand.Herd ? Clip.Knead : rough ? Clip.Chop : Clip.Fork; _me.Held = rough && _hand == Hand.Ground ? Tool.Axe : Tool.None;
    }
    void StopTilling() { if (_tilling <= 0) return; _tilling = 0; _me.Rest(); _me.Held = ToolOf(_arm); }
    void Tilling(float delta)
    {
        if (_tilling <= 0) return;
        _tilling -= delta; _me.Work(_tillingAs, (TillSeconds - _tilling) / 1.5f % 1); if (_tilling > 0) return;
        _me.Rest(); _me.Held = ToolOf(_arm); Spell did = default; Ask(() => did = _tillingWhat == Hand.Shop ? _realm.WorkShop(_self!, MyPoint) : _tillingWhat == Hand.Herd ? _realm.Mind(_self!, MyPoint) : _realm.TillHere(_self!, MyPoint), wait: true); _hud.Flash(did.Say); KeepsAt(did);
    }

    // ---- the page ----

    void LandPage(List<TownRow> rows, out string title, out string note)
    {
        var me = _self!; var at = MyPoint; var h = _realm.HoldingOf(me); var g = _realm.GroundAt(me, at); title = "Land and beasts";
        double left = me.DayLeft(_realm.Day); note = $"{(left < 0.01 ? "You have done a day's work." : $"You could do {(left > 0.9 ? "a whole day's" : left > 0.6 ? "most of a day's" : left > 0.3 ? "half a day's" : "a little more")} work today.")}{(me.Has(Ware.Tool) == 0 ? " Without a tool it goes slowly." : "")}";
        rows.Add(new("", ("folk:morning", "Let the day go by until morning", _skip == null)));
        if (g.What is Footing.Free or Footing.Beside or Footing.New)
        {
            string what = g.What switch { Footing.Free => "This strip is nobody's.", Footing.Beside => "There is room for one more strip at the side of this field.", _ => "Nobody has ploughed here. You could break new ground, but you would plough alone." };
            rows.Add(new(g.No != null ? $"{what}\n[color=#998c75]{g.No}[/color]" : g.Price > 0 ? $"{what} The {_realm.NameOf(_realm.Families[g.PaidTo])} family had an eye on it, and want [color=#e3a857]{g.Price:N0}[/color] to let it go." : what, (g.Price > 0 ? "folk:strip" : "folk:ground", g.Price > 0 ? "Speak to them" : "Take it", g.No == null)));
        }
        else if (g.No != null) rows.Add(new($"[color=#998c75]{g.No}[/color]"));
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
                var row = new List<(string, string, bool)> { ($"folk:toland:{i}", "Point the way", _toLand != x) };
                if (_realm.Season == 0 && x.Rough <= 0 && x.Sown < 1 && h.Strips.Count > 0 && _realm.Lends(me, x) is { Oxen: > 0 } loan && !_borrowed) row.Add(("folk:oxen", $"Ask for the neighbours' oxen ({loan.Oxen:0.#})", true));
                row.Add(($"folk:leaveland:{i}", "Let it go", true));
                rows.Add(new($"Your strip of {x.Size * Croft.Acre:0} square metres by {s.Name}: {state}.{(x.Tired ? " The ground is tired and wants a year of grass." : "")} In a fair year it brings about {brings} grain.", row.ToArray()));
            }
            bool near = _realm.AtHolding(me, at); var lies = Enum.GetValues<Ware>().Where(w => h.Has(w) > 0).ToList();
            if (lies.Count > 0 || near) rows.Add(new($"On your heap: {(lies.Count == 0 ? "nothing" : string.Join(", ", lies.Select(w => $"{h.Has(w)} {Realm.Named(w)}")))}.{(near ? "" : " [color=#998c75]You have to be there to take anything off it.[/color]")}",
                lies.Where(_ => near).Select(w => ($"folk:heapup:{(int)w}", $"Take {Realm.Named(w)}", me.RoomFor(w) > 0)).Concat(near && me.Has(Ware.Grain) > 0 ? new[] { ($"folk:heapdown:{(int)Ware.Grain}", $"Put down {me.Has(Ware.Grain)} grain", true) } : Array.Empty<(string, string, bool)>()).ToArray()));
            if (h.Strips.Count > 0)
            {
                int asks = _realm.HandsAsk(s), step = Math.Max(1, asks / 10); long most = h.Most > 0 ? h.Most : (long)(asks * 1.3);
                rows.Add(new($"{(h.Hands == 0 ? "Nobody works for you." : $"You want {(h.Hands == 1 ? "one person" : $"{h.Hands} people")} to work your land and mind your beasts each day there is work, for up to [color=#e3a857]{h.Most}[/color] each. {(h.Came == 0 ? "Nobody" : h.Came)} came today.")} A day in the fields goes for about {asks} here. {h.Purse:N0} coins are put by for it{(h.Hands > 0 && h.Purse < asks ? ", which is not enough for one day" : "")}.",
                    ("folk:hands", h.Hands == 0 ? "Ask for somebody in the village" : "One more", h.Hands < 12 && Here()?.Id == h.Place), ($"folk:fieldhands:{h.Hands - 1}:{h.Most}", "One fewer", h.Hands > 0), ($"folk:fieldhands:{h.Hands}:{Math.Max(1, h.Most - step)}", "Offer less", h.Hands > 0), ($"folk:fieldhands:{h.Hands}:{h.Most + step}", "Offer more", h.Hands > 0),
                    ("folk:purse:100", "Put 100 by", me.Coins >= 100), ("folk:purse:1000", "1,000", me.Coins >= 1000), ("folk:purse:-1", "Take it back", h.Purse > 0)));
            }
        }
        if (h != null && _realm.AnimalsOf(h) is { Count: > 0 } mine) rows.Add(new("Your animals here, each one:\n[color=#998c75]" + _realm.TellsHerd(mine) + "[/color]"));
        if (_realm.AnimalsWith(me) is { Count: > 0 } along) rows.Add(new("With you:\n[color=#998c75]" + _realm.TellsHerd(along) + "[/color]"));
        // Beasts, and what draws the cart.
        int rope = me.Has(Ware.Beast); string? no = rope > 0 && _realm.PlaceAt(at, 1000) is { } here ? _realm.NoGrass(me, here) : null; bool about = h != null && _realm.PlaceAt(at, 1000)?.Id == h.Place;
        if (rope > 0 || h is { } k && k.Beasts + k.Oxen > 0)
        {
            var row = new List<(string, string, bool)>(); if (rope > 0) row.Add(("folk:turnout", $"Turn {(rope == 1 ? "it" : "them")} out on the village's grass", no == null));
            if (h != null) row.AddRange(new[] { ("folk:lead", "Take one on the rope", about && h.Beasts > 0 && me.RoomFor(Ware.Beast) > 0), ("folk:breakin", "Break one in to the yoke (half a day)", about && h.Beasts > 0 && h.Oxen < 4 && left >= 0.49), ("folk:unyoke", "Turn an ox out", about && h.Oxen > 0), ("folk:butcher", "Butcher one", about && h.Beasts > 0) });
            rows.Add(new($"{(rope > 0 ? $"You lead {(rope == 1 ? "one beast" : $"{rope} beasts")} on a rope. " : "")}{(h != null ? $"You have {(h.Beasts == 0 ? "no beasts" : h.Beasts == 1 ? "one beast" : $"{h.Beasts} beasts")} at grass in {_realm.Places[h.Place].Name}, and {(h.Oxen == 0 ? "no oxen" : h.Oxen == 1 ? "one ox" : $"{h.Oxen} oxen")}." : "")}{(h is { Owes: >= 1 } ? $" The village wants {h.Owes:N0} coins for keeping them." : "")}{(h is { Oxen: > 0 } ? h.WaterFrom == Spring.None ? "\n[color=#c9a227]There is no water in reach for your oxen.[/color]" : $"\n[color=#998c75]Your oxen drink at the {(h.WaterFrom == Spring.Well ? "well" : h.WaterFrom == Spring.Brook ? "brook" : "river")}, {h.WaterFar:N0} m off. Leading them there takes about {Math.Max(1, h.Watering * 600):0} minutes of a day: yours when you are about, a neighbour's for pay when you are not.[/color]" : "")}{(no != null ? $"\n[color=#998c75]{no}[/color]" : "")}", row.ToArray()));
        }
        if (me.HasHorse)
        {
            var bid = _realm.HorseFetches(me, at); string fed = me.HorseFed > 0.75 ? "well fed" : me.HorseFed > 0.4 ? "thin" : "starving"; var row = new List<(string, string, bool)> { (me.Riding ? "folk:dismount" : "folk:mount", me.Riding ? "Get down (X)" : "Get in the saddle (X)", me.Riding || !me.Hitched) };
            if (bid is { } b) row.Add(("folk:horses", $"The {_realm.NameOf(_realm.Families[b.Family])} family would have it", true));
            rows.Add(new($"You have a horse, {fed}. It eats 3 grain from your pack on a day you ride, and 1 on a winter's day in any case. It drinks at any brook, river or well you lead it to. {me.HorseWord}".TrimEnd(), row.ToArray()));
        }
        else
        {
            var sold = _realm.HorsesFor(me, at).Take(3).ToList();
            if (sold.Count > 0) rows.Add(new("A horse carries you about twice as fast as your feet, and 60 kg more. It wants grain when you ride it.", ("folk:horses", "Ask who would sell one", true)));
            else if (_realm.Families.Where(f => f is { Gone: false, Horses: > 0, Trip: null }).Select(f => _realm.Places[f.Place]).OrderBy(p => Map.Distance(p.Centre, at)).FirstOrDefault() is { } where) rows.Add(new($"[color=#998c75]Nobody here has a horse to sell. The nearest is in {where.Name}, {Map.Distance(where.Centre, at) / 1000:0.0} km off.[/color]"));
        }
        if (_realm.ShedOf(me) is not { Done: true }) rows.Add(new(_realm.ShedOf(me) is { } shed ? $"Your shed is going up. It wants {Math.Ceiling(shed.NeedPlanks - shed.Planks):0} more planks." : "A shed by your land keeps four beasts under a roof: they come through hard weather twice as well. It takes 78 planks, brought as you can carry them.", ("shed", "Put your planks into a shed", me.Has(Ware.Plank) > 0)));
        else rows.Add(new("[color=#998c75]Your shed stands by your land.[/color]"));
        if (!me.HasCart) rows.Add(new($"A cart carries {Settler.ByHandOnTheCart} kg more pulled by hand, slowly, and {Settler.OnTheCart} kg behind an ox or a horse. It takes {Realm.PlanksForACart} planks and wears a tool.", ("folk:cart", "Make a cart", me.Has(Ware.Plank) >= Realm.PlanksForACart && me.Has(Ware.Tool) > 0)));
        else rows.Add(me.Hitched ? new(me.ByHand ? "You have your cart by the shafts. It is slow going." : me.ByHorse ? "Your horse is before your cart. It eats as on a day you ride." : "Your ox and cart are with you.", ("folk:unhitch", me.ByHand ? "Set the cart down" : me.ByHorse ? "Take the horse out" : "Take the ox out", me.Weight <= me.Limit - me.CartHolds)) : new("You have a cart.", ("folk:shafts", "Pull it yourself", !me.Riding), ("folk:hitch", "Put an ox before it", about && h!.Oxen > 0), ("folk:hitchhorse", "Put your horse before it", me.HasHorse && !me.Riding)));
    }
    /// <summary>Whether the neighbours' oxen are already before the plough today.</summary>
    bool _borrowed => _self is { } me && _realm.HoldingOf(me) is { } h && _realm.BorrowedToday(h);
    Croft? _toLand;

    /// <summary>What a button on the land page does. Null if it is none of these.</summary>
    string? LandDo(string what, Func<int, int> N, Point at)
    {
        var me = _self!; var h = _realm.HoldingOf(me); Croft? Mine() => h != null && N(2) < h.Strips.Count ? h.Strips[N(2)] : null;
        switch (what)
        {
            case "ground": if (_realm.GroundAt(me, at).Price > 0) return "This is another strip, and it costs more."; return _realm.TakeGround(me, at) is { } x ? x.Rough > 0 ? $"It is yours to work. First it has to be cleared: about {x.Rough:0.#} days." : "It is yours to work." : "There is no room to plough here after all.";
            case "leaveland": if (Mine() is { } z) { _realm.LeaveGround(me, z); if (_toLand == z) _toLand = null; } return "You let it go.";
            case "toland": _toLand = Mine(); return "The arrow shows the way.";
            case "heapup": int up = _realm.PickUp(me, at, (Ware)N(2), 10_000); return up > 0 ? $"{up} {Realm.Named((Ware)N(2))}." : "You cannot carry any more.";
            case "heapdown": int down = _realm.PutDown(me, at, (Ware)N(2), 10_000); return $"{down} {Realm.Named((Ware)N(2))} on the heap.";
            case "fieldhands": _realm.SeekHands(me, N(2), N(3)); return h!.Purse == 0 && N(2) > 0 ? "Nobody will come until you have put coins by to pay them." : "";
            case "purse": _realm.FillPurse(me, N(2) < 0 ? -h!.Purse : N(2)); return "";
            case "turnout": int out_ = _realm.TurnOut(me, at, 99); return out_ > 0 ? $"{(out_ == 1 ? "It goes" : "They go")} to graze with the rest." : _realm.PlaceAt(at, 1000) is { } v && _realm.NoGrass(me, v) is { } why ? why : "There is no village here to graze with.";
            case "lead": return _realm.Lead(me, at, 1) > 0 ? "It comes along on the rope." : "It will not come.";
            case "breakin": return _realm.BreakIn(me, at) ? "It takes half the day, and then it walks in the yoke." : "Not today.";
            case "unyoke": return _realm.Unyoke(me, at) ? "It goes back to the grass." : "";
            case "butcher": return _realm.Butcher(me, at) ? "Meat and a hide lie on your heap." : "";
            case "mount": ClosePage(); Mount(true); return ""; case "dismount": Mount(false); return "";
            case "shed": return _realm.ShedPlanks(me, at);
            case "cart": return _realm.MakeCart(me) ? "You have a cart. Pull it yourself, or put an ox or a horse before it." : "You have not the wood for it.";
            case "shafts": return _realm.TakeShafts(me) ? $"You take the cart by the shafts. It holds {Settler.ByHandOnTheCart} kg more, and you go slowly." : "Not from the saddle.";
            case "hitch": return _realm.Hitch(me, at) ? "The ox leans into the yoke." : "";
            case "hitchhorse": return _realm.HitchHorse(me) ? "Your horse takes the weight." : "It is too weak for that.";
            case "unhitch": return me.ByHand ? _realm.Unhitch(me, at) ? "You set the cart down." : "Not with such a load." : me.ByHorse ? _realm.Unhitch(me, at) ? "Your horse is free of the cart." : "Not with such a load." : _realm.Unhitch(me, at) ? "The ox goes back to the grass." : "Not here, or not with such a load.";
        }
        return null;
    }
    void PointToLand()
    {
        if (_toLand is not { } x || x.Holder?.Keeper != _self) { _toLand = null; return; }
        var to = Main.V(x.At) - _me.Feet; to.Y = 0; float yaw = _rig.Yaw, far = to.Length(); if (far < 6) { _toLand = null; return; }
        _hud.SetWay($"{(far < 1000 ? $"{far:0} m" : $"{far / 1000:0.0} km")}  ·  your strip", Mathf.Atan2(to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw)));
    }

    // ---- what comes along ----

    /// <summary>Beasts on the rope, the ox and cart, and the heap: things of the player's that no frame knows of.</summary>
    Train? _train;
    void DrawAlong(float delta)
    {
        if (_train == null) AddChild(_train = new Train()); var me = _self;
        _train.Go(delta, _me.Feet, _me.Feet - _wasAt, _afoot ? me?.Has(Ware.Beast) ?? 0 : 0, _afoot && me is { Hitched: true }, _afoot && me is { HasHorse: true, ByHorse: false }, me is { ByHorse: true }, _me.Seat > 0, _me.Facing, me is { ByHand: true }); _wasAt = _me.Feet;
        if (_afoot && me != null && _time >= _drankAt + 1)
        {
            // By a brook, a river or a well they drink and fill the skin, and so does the horse.
            _drankAt = _time; bool horse = false, mine = false, was = me.DaysDry > 0; var here = MyPoint;
            if (Ask(() => { horse = me.HasHorse && _realm.Water(me, here); mine = _realm.Drink(me, here); }, wait: false) && (mine || horse)) _hud.Flash(mine ? was ? "You drink your fill, and fill your waterskin." : horse ? "You fill your waterskin, and your horse drinks its fill." : "You fill your waterskin." : "Your horse drinks its fill.");
        }
        if (_time < _heapAt + 1) return; _heapAt = _time; Ask(() => _train.Heap(me != null && _realm.HoldingOf(me) is { Strips.Count: > 0 } h ? (Main.V(h.At), h.Has(Ware.Grain), h.Has(Ware.Log)) : null), wait: false);
    }
    Vector3 _wasAt; double _heapAt = -9, _drankAt = -9;
}

/// <summary>Beasts led on a rope and an ox before a cart, which follow in the steps of whoever leads them, and a heap of sheaves and logs.</summary>
public partial class Train : Node3D
{
    readonly List<Vector3> _steps = new(); MultiMesh _cows = null!, _oxen = null!, _horse = null!; Moves _moves = null!; MeshInstance3D _cart = null!, _heap = null!; double _clock; float _walks; (int, int) _heaped = (-1, -1);
    public override void _Ready()
    {
        var solid = new ShaderMaterial { Shader = GD.Load<Shader>("res://solid.gdshader") }; var everywhere = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000));
        MultiMesh Herd(string name) { var figure = Figures.Load(Figures.Jointed, name, 1f); _moves = figure.Moves; var m = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = figure.Mesh, CustomAabb = everywhere }; AddChild(new MultiMeshInstance3D { Multimesh = m, MaterialOverride = figure.Material, CustomAabb = everywhere }); return m; }
        _cows = Herd("cow"); _oxen = Herd("ox"); _horse = Herd("horse");
        var b = new MeshBuilder(); b.Box(new Vector3(0, 0.62f, 0), new Vector3(2.4f, 0.14f, 1.4f), Pal.Wood); foreach (float z in new[] { -0.68f, 0.68f }) b.Box(new Vector3(0, 0.76f, z), new Vector3(2.4f, 0.4f, 0.08f), Pal.Wood);
        foreach (float z in new[] { -0.82f, 0.82f }) b.Box(new Vector3(-0.1f, 0, z), new Vector3(1.15f, 1.15f, 0.12f), Pal.Timber, 0.75f); foreach (float z in new[] { -0.42f, 0.42f }) b.Box(new Vector3(2.2f, 0.72f, z), new Vector3(2.2f, 0.08f, 0.08f), Pal.Timber);
        AddChild(_cart = new MeshInstance3D { Mesh = b.Build(), MaterialOverride = solid, Visible = false }); AddChild(_heap = new MeshInstance3D { MaterialOverride = solid, Visible = false });
    }
    /// <summary>Where somebody so many metres behind on the same way is, and where they are heading.</summary>
    (Vector3 At, float Turn) Behind(float far, Vector3 feet)
    {
        var last = feet; for (int i = _steps.Count - 1; i >= 0; i--) { float d = last.DistanceTo(_steps[i]); if (d >= far) { var p = last.Lerp(_steps[i], far / d); var on = last - p; return (p, Mathf.Atan2(-on.Z, on.X)); } far -= d; last = _steps[i]; }
        return (last - new Vector3(far, 0, 0), 0);
    }
    public void Go(float delta, Vector3 feet, Vector3 moved, int led, bool cart, bool horse, bool horseCart, bool ridden, float facing, bool byHand = false)
    {
        _clock += delta; feet.Y = 0; if (_steps.Count == 0 || moved.Length() > 12) { _steps.Clear(); for (int i = 24; i > 0; i--) _steps.Add(feet - new Vector3(i * 0.5f, 0, 0)); }
        if (feet.DistanceTo(_steps[^1]) > 0.5f) { _steps.Add(feet); if (_steps.Count > 60) _steps.RemoveAt(0); }
        _walks = Mathf.Max(0, moved.Length() > 0.002f ? 0.3f : _walks - delta); bool walks = _walks > 0; float back = 1.9f;
        // A horse goes under its rider, or comes along behind.
        if (ridden) Put(_horse, 1, _ => (feet, facing), walks); else if (!horseCart) { Put(_horse, horse ? 1 : 0, _ => Behind(back, feet), walks); if (horse) back += 2.6f; }
        if (horseCart) Put(_oxen, 0, _ => default, walks);
        if (byHand) Put(_oxen, 0, _ => default, walks);      // by the shafts there is nothing before the cart but whoever pulls it
        else Put(horseCart ? _horse : _oxen, cart ? 1 : 0, _ => { var at = Behind(back, feet); back += 3.0f; return at; }, walks);
        _cart.Visible = cart; if (cart) { var (at, turn) = Behind(back, feet); _cart.Transform = new Transform3D(new Basis(Vector3.Up, turn), at); back += 3.2f; }
        Put(_cows, led, i => { var (at, turn) = Behind(back + i / 2 * 2.5f, feet); return (at + new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)) * (i % 2 == 0 ? -0.6f : 0.6f), turn); }, walks);
    }
    void Put(MultiMesh into, int n, Func<int, (Vector3 At, float Turn)> where, bool walks)
    {
        if (into.InstanceCount != n) into.InstanceCount = n; var clip = walks ? Clip.Walk : Clip.Idle;
        for (int i = 0; i < n; i++) { var (at, turn) = where(i); into.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, turn), at)); into.SetInstanceColor(i, Colors.White * (0.86f + 0.05f * i)); into.SetInstanceCustomData(i, new Color((int)clip, (float)((_clock / _moves.Length(clip) + i * 0.37) % 1), 0, 0)); }
    }
    public void Heap((Vector3 At, int Grain, int Logs)? what)
    {
        _heap.Visible = what is { } w0 && w0.Grain + w0.Logs > 0; if (what is not { } w || !_heap.Visible) return; _heap.Position = w.At; var now = (Math.Min(24, (w.Grain + 11) / 12), Math.Min(18, (w.Logs + 1) / 2)); if (now == _heaped) return; _heaped = now; var b = new MeshBuilder();
        // Sheaves stand in twos and threes, logs lie crosswise.
        for (int i = 0; i < now.Item1; i++) { uint h = Pal.Hash((uint)i + 77); b.Box(new Vector3(i % 6 * 0.62f + 0.2f * Pal.Unit(h), 0, i / 6 * 0.7f + 0.2f * Pal.Unit(h >> 9)), new Vector3(0.36f, 0.85f + 0.2f * Pal.Unit(h >> 17), 0.36f), new Color(0.62f, 0.5f, 0.22f).Darkened(0.2f * Pal.Unit(h >> 3)), 0.6f); }
        for (int i = 0; i < now.Item2; i++) b.Box(new Vector3(-1.6f, i / 6 * 0.26f, i % 6 * 0.27f), new Vector3(2.2f, 0.24f, 0.24f), Pal.Timber.Darkened(0.15f * Pal.Unit(Pal.Hash((uint)i))));
        _heap.Mesh = b.Build();
    }
}
