using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What the player has on them, as pictures: what they wear and bear beside their figure, and each bag with its squares. The server says what there is; Bags.Lay says where it lies.
public partial class RealmHud
{
    static readonly Dictionary<string, Texture2D?> _pics = new();
    public static Texture2D? Pic(string name) { if (!_pics.TryGetValue(name, out var t)) _pics[name] = t = ResourceLoader.Exists($"res://ui/{name}.png") ? GD.Load<Texture2D>($"res://ui/{name}.png") : null; return t; }
    public static Texture2D? Pic(Ware w) => Pic(w == Ware.Stone ? "block" : w == Ware.Clay ? "ore" : w.ToString().ToLowerInvariant());
    public static Texture2D? Pic(Arm a) => Pic(a == Arm.SwordAndShield ? "sword" : a.ToString().ToLowerInvariant());
    /// <summary>The picture of what a button on a page puts in or takes out, if it is a thing with one.</summary>
    static Texture2D? PicOf(string id) => id.Split(':') is { Length: >= 2 } p && int.TryParse(p[1], out int n) ? p[0] switch { "chestin" or "chestout" or "heapup" or "heapdown" => Pic((Ware)n), "cheststow" or "chestarm" => Pic((Arm)n), _ => null } : null;

    const float Sq = 40; PanelContainer? _bag; Belongings? _bagWas; Point _bagAt; string _bagPick = "", _bagPicked = "";
    // Each bag's picture: how many squares it is wide and high, and where on it the squares begin. They were cut so that the opening is as large as its squares.
    static readonly (string Pic, float W, float H, float X, float Y)[] Opened = { ("open_pouch", 5.213f, 4.812f, 0.603f, 2.371f), ("open_satchel", 7.112f, 7.662f, 1.054f, 2.819f), ("open_pack", 9.9f, 12.088f, 1.937f, 4.93f), ("open_saddlebags", 13.162f, 9.812f, 0.802f, 3.207f) }; const float OffSide = 6.551f;      // the other saddlebag, so many squares further on
    static readonly (string Pic, float W, float H, float X, float Y) CartOpened = ("open_cart", 12.175f, 7.825f, 2.092f, 1.261f);
    // The same for all that holds goods, in the order of Vessel, with how many squares there are.
    static readonly (string Pic, float W, float H, float X, float Y, int Wide, int High)[] Holders = { ("open_chest", 10.125f, 10.662f, 1.050f, 3.435f, 8, 5), ("open_barrel", 9.438f, 10.537f, 1.700f, 3.392f, 6, 5), ("open_crate", 11.537f, 10.200f, 1.755f, 2.189f, 8, 6), ("open_sack", 9.025f, 8.312f, 1.522f, 2.094f, 6, 5), ("open_cupboard", 9.900f, 9.012f, 1.947f, 1.493f, 6, 6), ("open_trunk", 10.588f, 10.088f, 1.289f, 3.577f, 8, 5), ("open_basket", 7.438f, 6.125f, 1.219f, 1.105f, 5, 4), ("open_shelf", 9.375f, 8.887f, 1.184f, 1.507f, 7, 6), ("open_cart", 12.175f, 7.825f, 2.092f, 1.261f, 8, 3),
        ("open_pouch", 5.213f, 4.812f, 0.603f, 2.371f, 4, 2), ("open_satchel", 7.112f, 7.662f, 1.054f, 2.819f, 5, 4), ("open_pack", 9.9f, 12.088f, 1.937f, 4.93f, 6, 6), ("open_saddlebags", 13.162f, 9.812f, 0.802f, 3.207f, 5, 5) };      // laid down, each ware in them is one heap, so one side of the saddlebags has room for all
    readonly Dictionary<int, int> _inOpen = new(); int _openIs = int.MinValue; Sheet? _besideOpen;
    /// <summary>What there is to say of the chest that lies open, and to do with it: its lock, who shares it, what keys and papers are in it.</summary>
    public void SetOpen(Sheet? page) { _besideOpen = page; Again(); }
    /// <summary>A see-through page with a thin painted edge.</summary>
    static StyleBoxTexture Framed(float margin) { var s = new StyleBoxTexture { Texture = Pic("page_frame") }; s.SetTextureMarginAll(40); s.SetContentMarginAll(margin); return s; }
    static StyleBoxFlat Flat(Color c, float margin = 0) { var s = new StyleBoxFlat { BgColor = c }; s.SetCornerRadiusAll(2); s.SetContentMarginAll(margin); return s; }

    /// <summary>A thing as a picture on so many squares, with how many there are in its corner.</summary>
    Button Tile(Texture2D? pic, string name, string count, float wide, float high, bool on, Action press)
    {
        var b = new Button { Icon = pic, ExpandIcon = true, IconAlignment = HorizontalAlignment.Center, FocusMode = Control.FocusModeEnum.None, TooltipText = name, CustomMinimumSize = new Vector2(wide, high), Size = new Vector2(wide, high), ClipContents = true };
        foreach (var (state, c) in new[] { ("normal", on ? new Color(0.5f, 0.38f, 0.2f, 0.75f) : new Color(1, 0.92f, 0.78f, 0.1f)), ("hover", new Color(0.55f, 0.43f, 0.25f, 0.6f)), ("pressed", new Color(0.6f, 0.46f, 0.26f, 0.8f)), ("disabled", new Color(1, 0.92f, 0.78f, 0.04f)) }) b.AddThemeStyleboxOverride(state, Flat(c, 3));
        b.AddThemeColorOverride("icon_disabled_color", new Color(1, 1, 1, 0.3f)); b.Pressed += press; if (count == "") return b;
        var l = new Label { Text = count, MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom }; l.AddThemeFontSizeOverride("font_size", 15); Outlined(l); b.AddChild(l); l.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.KeepSize, 3); return b;
    }

    /// <summary>Where on the screen a thing on the bag page lies, for trying it without hands.</summary>
    public Vector2? WhereInBag(string name, bool cart = false) => _drags.Keys.Where(IsInstanceValid).OfType<Button>().Concat(_bag?.FindChildren("*", "Button", true, false).OfType<Button>() ?? []).Where(b => b.TooltipText.Contains(name) && (b.TooltipText.Contains("on the cart") || b.TooltipText.Contains(" in the ")) == cart).Select(b => (Vector2?)b.GetGlobalRect().GetCenter()).FirstOrDefault();
    /// <summary>The middle of a square of a bag, or of the cart, on the screen.</summary>
    public Vector2? SquareInBag(int wide, int x, int y) => _bag?.FindChildren("*", "Control", true, false).OfType<Squares>().Where(g => g.Wide == wide).Select(g => (Vector2?)(g.GetGlobalTransform() * (new Vector2(x + 0.5f, y + 0.5f) * Sq))).FirstOrDefault();
    /// <summary>As if a thing in the bag had been clicked.</summary>
    public void PickInBag(string id) { _bagPick = id; if (_bagWas is { } b) Bag(b, _bagAt); }
    /// <summary>Lays the bag page out, or puts it away.</summary>
    public void Bag(Belongings? b, Point at = default)
    {
        if (b == null) { _menu?.QueueFree(); _menu = null; _held = null; _bag?.QueueFree(); _bag = null; _bagWas = null; _bagPick = ""; return; }
        if (_bag != null && (ReferenceEquals(b, _bagWas) && _bagPick == _bagPicked || GetViewport().GuiIsDragging())) return; _drags.Clear(); _bagWas = b; _bagAt = at; _bagPicked = _bagPick; _bag?.QueueFree();
        var all = new VBoxContainer(); all.AddThemeConstantOverride("separation", 6); string said = ""; var does = new List<(string Id, string Label, bool Can)>();
        void Pick(string id) { _bagPick = _bagPick == id ? "" : id; if (_bagWas is { } now) Bag(now, at); }
        // Whatever is picked says what it is at the foot, with what can be done with it.
        Button Thing(string id, Texture2D? pic, string name, string count, float wide, float high, params (string, string, bool)[] can) => Held(new(pic, name, 1, new(wide, high)), id, count, can);
        Button Held(Held it, string id, string count, params (string Id, string Label, bool Can)[] can)
        {
            if (_bagPick == id) { said = it.Name; if (does.Count == 0) does.AddRange(can); }
            var t = Tile(it.Pic, it.Name, count, it.Size.X, it.Size.Y, _bagPick == id, () => Pick(id)); Handy(t, it, can); return t;
        }

        var two = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; two.AddThemeConstantOverride("separation", 6); all.AddChild(two);
        var worn = new GridContainer { Columns = 2 }; worn.AddThemeConstantOverride("h_separation", 5); worn.AddThemeConstantOverride("v_separation", 5); var side = Panel(worn); side.AddThemeStyleboxOverride("panel", Framed(16)); side.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd; two.AddChild(side); const float Slot = 48;
        var laid = Bags.Lay(b.InBag, b.On, out _, Wished);
        // What a place on the body takes when something is let go of there, set once the whole side has been told what it takes.
        var places = new List<(Button On, Func<Held, string[]?> Gets)>();
        void Empty(string what, Func<Held, string[]?>? gets = null) { var t = Tile(null, what, "", Slot, Slot, false, () => { }); worn.AddChild(t); if (gets != null) places.Add((t, gets)); }
        Func<Held, string[]?> ArmTo(bool hand, Arm there) => h => h.What is not { } w || Bags.ArmOf(w) is not (not Arm.None and var a) || a == there ? null : h.In == null ? new[] { $"bag:hold:{(hand ? (int)a : 0)}" } : hand ? new[] { $"bag:unpack:{(int)w}:{(int)there}", $"bag:hold:{(int)a}" } : new[] { $"bag:unpack:{(int)w}:{(int)there}" };
        string[]? SuitTo(Held h) => h.In != null && h.What is { } w && Bags.ArmourOf(w) != Armour.None ? new[] { $"bag:unpack:{(int)w}" } : null;
        string State(int state) => state > 80 ? "Sound" : state > 50 ? "Worn" : state > 25 ? "Badly worn" : "Nearly done for"; string Blows(int left) => left > 0 ? $"It will take {left} more {(left == 1 ? "blow" : "blows")}." : "It is spent, until it is mended.";
        static Texture2D? PicOfSuit(Armour a) => Pic(a switch { Armour.Padded => "jack", Armour.Mail => "mail", _ => "plates" });
        // Weapons and armour go into a bag or an open chest off the body, and out of a bag.
        Func<int, string>? Over(Ware gear, bool off) => b.Open?.TakesGear(gear) == true ? _ => $"bag:ingear:{(int)gear}:{(off ? 1 : 0)}" : null;
        List<(string, string, bool)> GearCan(Ware gear, bool off) { var can = new List<(string, string, bool)>(); if (off && Bags.Shape(gear).Of > 0) can.Add(($"bag:pack:{(int)gear}", "Put it in your bags", true)); if (Over(gear, off) is { } over) can.Add((over(1), $"Put it in the {Holder.Of(b.Open!.Kind).Name}", true)); return can; }
        void Weapon(Arm a, bool hand)
        {
            var (_, state) = b.Arms.First(x => x.Arm == a); string name = $"{Large(Combat.Of(a).Name)}, {(hand ? "in your hand" : "on your back")}. {State(state)}.";
            string hold = hand ? "bag:hold:0" : $"bag:hold:{(int)a}", lay = $"bag:layarm:{(int)a}";
            var t = Held(new(Pic(a), name, 1, new(Slot, Slot), Bags.As(a), Use: hold, Across: Over(Bags.As(a), true), Lay: _ => lay, Stow: $"bag:pack:{(int)Bags.As(a)}"), "arm:" + a, "", new[] { (hold, hand ? "Put it on your back" : "Take it in hand", true), ($"look:{a}", "Look it over", true), (lay, "Lay it down", true) }.Concat(GearCan(Bags.As(a), true)).ToArray()); worn.AddChild(t); places.Add((t, ArmTo(hand, a)));
        }
        var back = b.Arms.Select(a => a.Arm).Where(a => a != b.InHand).ToList(); if (b.InHand != Arm.None && b.Arms.Any(a => a.Arm == b.InHand)) Weapon(b.InHand, true); else Empty("Nothing in your hand", ArmTo(true, Arm.None)); foreach (var a in back) Weapon(a, false); if (back.Count == 0) Empty("Nothing on your back", ArmTo(false, Arm.None));
        if (b.Armour != Armour.None)
        {
            var gear = Bags.As(b.Armour); var t = Held(new(PicOfSuit(b.Armour), $"{Large(Realm.Named(b.Armour))}. {Blows(b.ArmourLeft)}", 1, new(Slot, Slot), gear, Across: Over(gear, true), Lay: _ => "bag:doff", Stow: $"bag:pack:{(int)gear}"), "armour", b.ArmourLeft.ToString(), new[] { ("bag:doff", "Take it off and lay it down", true), ("mendarmour", "Mend it", true) }.Concat(GearCan(gear, true)).ToArray());
            worn.AddChild(t); places.Add((t, SuitTo));
        }
        else Empty("No armour", SuitTo);
        worn.AddChild(Thing("worn", Pic("worn"), $"The clothes you wear. {(b.Clothes > 80 ? "Good as new." : b.Clothes > 50 ? "Worn, but whole." : b.Clothes > Upkeep.Rags ? "Threadbare." : "Rags.")}", "", Slot, Slot, ("bag:coat", "Change into others", Total(Ware.Clothes) > 0)));
        if (b.HasHood) worn.AddChild(Thing("hood", Pic("hood"), b.Hooded ? "Your hood is up." : "Your hood is down.", "", Slot, Slot, ("bag:hood", b.Hooded ? "Put it down" : "Put it up", true)));
        // The bags are worn like the rest: taken off with what is in them, and put on again where they lie.
        foreach (var one in Bags.Each)
        {
            string name = Bags.Named(one); bool saddle = one == Slings.Saddlebags; if (saddle && !b.HasHorse) continue;
            if (!b.On.HasFlag(one)) { Empty(one switch { Slings.Pouch => "No pouch at your belt", Slings.Satchel => "No satchel", Slings.Pack => $"No pack on your back. One is sewn from {Realm.Counted(Bags.Leather(one), Ware.Leather)}", _ => "Your horse has no saddlebags on" }); continue; }
            string off = $"bag:off:{(int)one}:{string.Join('.', laid.Where(p => Bags.Of(p.Bag) == one).GroupBy(p => p.What).Select(g => $"{(int)g.Key}x{g.Sum(p => p.Count)}"))}";
            worn.AddChild(Held(new(Pic(Opened[Array.IndexOf(Bags.Each, one)].Pic), $"Your {name}. Taken off, {(saddle ? "they lie" : "it lies")} before you with all that is in {(saddle ? "them" : "it")}.", 1, new(Slot, Slot), Lay: _ => off), "bag:" + one, "", (off, saddle ? "Take them off and lay them down" : "Take it off and lay it down", true)));
        }
        if (b.Arrows > 0) worn.AddChild(Thing("arrows", Pic("arrows"), $"{b.Arrows} arrows.", b.Arrows.ToString(), Slot, Slot));

        var bags = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; bags.AddThemeConstantOverride("separation", 0); two.AddChild(bags); var small = worn;
        double purse = b.Weight - b.Blocks * Labour.Weight[(int)Stuff.Block] - Enum.GetValues<Ware>().Sum(w => b.Has(w) * Settler.Heft(w)) - b.GearWeighs;      // money that is goods weighs what they weigh
        var money = new List<(string, string, bool)> { ("purse", "Look in it", true) }; bool banks = b.Open is { Shuts: true } && b.Coins > 0; if (banks) { money.Add(($"bag:incoins:{b.Coins}", $"Put all of it in the {Holder.Of(b.Open!.Kind).Name}", true)); if (b.Coins > 1) money.Add(($"bag:incoins:{b.Coins / 2}", $"Put half of it in ({b.Coins / 2:N0})", true)); }
        small.AddChild(Held(new(Pic("coins"), $"Your purse, worth {b.Coins:N0}{(purse >= 1 ? $", {purse:0} kg" : "")}.", 1, new(Slot, Slot), Across: banks ? _ => $"bag:incoins:{b.Coins}" : null), "coins", b.Coins >= 10_000 ? $"{b.Coins / 1000}k" : b.Coins.ToString(), money.ToArray()));
        if (b.Keys > 0) small.AddChild(Thing("keys", Pic("key"), b.Keys == 1 ? "A key. Right click says to what." : $"{b.Keys} keys. Right click says to what.", b.Keys > 1 ? b.Keys.ToString() : "", Slot, Slot, new[] { ("carried", "What they open", true) }));
        if (b.Papers > 0) small.AddChild(Thing("papers", Pic("paper"), b.Papers == 1 ? "A paper. Right click reads it." : $"{b.Papers} papers. Right click reads them.", b.Papers > 1 ? b.Papers.ToString() : "", Slot, Slot, new[] { ("carried", "Read them", true) }));
        if (b.Doses > 0) small.AddChild(Thing("doses", Pic("dose"), b.Doses == 1 ? "A dose of poison." : $"{b.Doses} doses of poison.", b.Doses > 1 ? b.Doses.ToString() : "", Slot, Slot));
        if (b.Torch) small.AddChild(b.Lantern ? Thing("torch", Pic("lantern"), "Your lantern, alight. T puts it out.", "", Slot, Slot) : Thing("torch", Pic("torch"), "A lit torch. T puts it out.", "", Slot, Slot));

        bool Carted = b.Cart is not (CartIs.None or CartIs.Away);
        (string, string, bool)[] Can(Ware w)
        {
            var can = new List<(string, string, bool)>(); int n = b.Has(w);
            if (Realm.Eatable(w)) { can.Add(($"bag:eat:{(int)w}", "Eat one", true)); can.Add(($"bag:share:{(int)w}", "Share it round the fire", Total(w) > 1)); }
            if (w == Ware.Clothes) can.Add(("bag:coat", "Put them on", true)); if (w == Ware.Herb) can.Add(("bag:bind", "Bind a wound", b.Hurt)); if (w == Ware.Cloth && !b.HasHood) can.Add(("bag:makehood", "Cut a hood", true)); if (w == Ware.Leather) foreach (var one in Bags.Each) if (!b.On.HasFlag(one) && (one != Slings.Saddlebags || b.HasHorse)) can.Add(($"bag:sew:{(int)one}", $"Sew {(one == Slings.Saddlebags ? "" : "a ")}{Bags.Named(one)} ({Bags.Leather(one)})", Total(w) >= Bags.Leather(one))); if (w == Ware.Log) can.Add(("split", "Split them into planks", true));
            if (w == Ware.Beast) return can.ToArray(); if (b.Open?.Takes(w) == true) Some(can, n, $"bag:in:{(int)w}:", "", "Put", $"in the {Holder.Of(b.Open.Kind).Name}"); if (Carted) Some(can, n, $"bag:load:{(int)w}:", "", "Put", "on the cart"); Some(can, n, $"bag:lay:{(int)w}:", "", "Lay", "down"); return can.ToArray();
        }
        // One of them, half of them, or all.
        static void Some(List<(string, string, bool)> can, int n, string id, string end, string verb, string where)
        {
            if (n < 2) { can.Add(($"{id}1{end}", $"{verb} it {where}", true)); return; } can.Add(($"{id}1{end}", $"{verb} one {where}", true)); if (n > 3) can.Add(($"{id}{n / 2}{end}", $"{verb} half {where} ({n / 2})", true)); can.Add(($"{id}{n}{end}", $"{verb} all {where} ({n})", true));
        }
        string UseOf(Ware w) => Realm.Eatable(w) ? $"bag:eat:{(int)w}" : w switch { Ware.Clothes => "bag:coat", Ware.Herb when b.Hurt => "bag:bind", Ware.Cloth when !b.HasHood => "bag:makehood", Ware.Leather when !b.On.HasFlag(Slings.Pack) && Total(w) >= Bags.Leather(Slings.Pack) => $"bag:sew:{(int)Slings.Pack}", _ => "" };
        // A weapon or armour in a bag.
        Button Gear(Ware w, float wide, float high, Packed? at)
        {
            string tells = Bags.ArmOf(w) is not Arm.None and var a ? $"{Large(Combat.Of(a).Name)}, in your bags. {State(b.Packed.First(x => x.Arm == a).Condition)}." : $"{Large(Realm.Named(Bags.ArmourOf(w)))}, in your bags. {Blows(b.Suits.First(x => x.Armour == Bags.ArmourOf(w)).Left)}"; string use = $"bag:unpack:{(int)w}", lay = $"bag:laygear:{(int)w}";
            return Held(new(Bags.ArmOf(w) != Arm.None ? Pic(Bags.ArmOf(w)) : PicOfSuit(Bags.ArmourOf(w)), tells, 1, new(wide, high), w, at, Use: use, Across: Over(w, false), Lay: _ => lay), $"gear:{(int)w}", "", new[] { (use, Bags.ArmOf(w) != Arm.None ? "Take it on you" : "Put it on", true), (lay, "Lay it down", true) }.Concat(GearCan(w, false)).ToArray());
        }
        Held Mine(Ware w, int n, float wide, float high, Packed? at = null) => new(Pic(w), Tells(w), n, new(wide, high), w, at, Use: UseOf(w), Across: b.Open?.Takes(w) == true ? k => $"bag:in:{(int)w}:{k}" : Carted && w != Ware.Beast ? k => $"bag:load:{(int)w}:{k}" : null, Lay: w == Ware.Beast ? null : k => $"bag:lay:{(int)w}:{k}");
        string Tells(Ware w) => w == Ware.Beast ? $"{Large(Realm.Counted(b.Has(w), w))} on the rope." : $"{Large(Realm.Counted(b.Has(w), w))}, {b.Has(w) * Settler.Heft(w):0.#} kg.";
        // The cart lies open beside the bags, whether it is along or stands here. Each ware is one heap on it.
        int Total(Ware w) => b.Has(w) + (b.Hauls ? b.OnCart[(int)w] : 0); var bottom = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; bottom.AddThemeConstantOverride("separation", 6); var spilt = new List<Button>();
        if (Carted)
        {
            const int Wide = 8, High = 3; var o = CartOpened; var cart = new TextureRect { Texture = Pic(o.Pic), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(o.W, o.H) * Sq, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd }; two.AddChild(cart); two.MoveChild(cart, 0);
            var bed = new Squares { Wide = Wide, High = High, Position = new Vector2(o.X, o.Y) * Sq, Size = new Vector2(Wide, High) * Sq }; cart.AddChild(bed); var on = Enum.GetValues<Ware>().Where(w => b.OnCart[(int)w] > 0).ToList(); int w2 = on.Count + (b.CartBlocks > 0 ? 1 : 0) <= Wide * High / 2 ? 2 : 1, slots = Wide * High / w2; var lie = new Dictionary<int, int>();
            foreach (int what in on.Select(w => (int)w).Append(-1)) if (_onCart.TryGetValue(what, out int s) && s < slots && !lie.ContainsValue(s) && (what >= 0 || b.CartBlocks > 0)) lie[what] = s;
            int SlotOf(int what) { if (!lie.TryGetValue(what, out int s)) { while (lie.ContainsValue(s)) s++; lie[what] = s; } return s; }
            void Put(Button t, int i) { if (i >= slots) { t.CustomMinimumSize = new Vector2(Slot, Slot); spilt.Add(t); return; } t.Position = new Vector2(i % (Wide / w2) * w2, i / (Wide / w2)) * Sq + new Vector2(1.5f, 1.5f); bed.AddChild(t); }
            foreach (var w in on)
            {
                int n = b.OnCart[(int)w], slot = SlotOf((int)w); var can = new List<(string, string, bool)>(); if (b.Hauls && w == Ware.Log) can.Add(("split", "Split them into planks", true)); Some(can, n, $"bag:unload:{(int)w}:", "", "Take", "off the cart"); Some(can, n, $"bag:lay:{(int)w}:", ":1", "Lay", "down");
                Put(Held(new(Pic(w), $"{Large(Realm.Counted(n, w))} on the cart, {n * Settler.Heft(w):0.#} kg.", n, new(w2 * Sq - 3, Sq - 3), w, null, slot, Across: k => $"bag:unload:{(int)w}:{k}", Lay: k => $"bag:lay:{(int)w}:{k}:1"), $"cart:{w}", n > 1 ? n.ToString() : "", can.ToArray()), slot);
            }
            if (b.CartBlocks > 0) Put(Thing("cart:blocks", Pic("block"), $"{Labour.Count(Stuff.Block, b.CartBlocks)} on the cart, {b.CartBlocks * Labour.Weight[(int)Stuff.Block]} kg.", b.CartBlocks.ToString(), w2 * Sq - 3, Sq - 3, b.Hauls ? Array.Empty<(string, string, bool)>() : new[] { ("bag:blocks:0", "Take what you can carry", true) }), SlotOf(-1));
            TakesHeaps(bed, w2, lie, _onCart, true, (h, k) => h.What is { } w && w != Ware.Beast && !h.Open && !Bags.IsGear(w) ? $"bag:load:{(int)w}:{k}" : null); var beside = new VBoxContainer(); beside.AddThemeConstantOverride("separation", 5); var panel = Panel(beside); panel.AddThemeStyleboxOverride("panel", Framed(18)); panel.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin; bottom.AddChild(panel); const float Broad = 420;
            beside.AddChild(Bar(b.CartWeighs, b.CartHolds)); beside.AddChild(Line($"{b.CartWeighs} of {b.CartHolds} kg on the cart. {b.Cart switch { CartIs.ByHand => "You have it by the shafts.", CartIs.ByOx => "Your ox draws it.", CartIs.ByHorse => "Your horse draws it.", _ => "It stands here." }}", 14, Dim, Broad));
            var goes = new HFlowContainer(); beside.AddChild(goes); if (b.Hauls) goes.AddChild(FolkButton("bag:cart:unhitch", b.Cart == CartIs.ByHand ? "Set the cart down" : b.Cart == CartIs.ByHorse ? "Take the horse out" : "Take the ox out", true));
            else { goes.AddChild(FolkButton("bag:cart:shafts", "Pull it yourself", b.CartWeighs <= Settler.ByHandOnTheCart)); goes.AddChild(FolkButton("bag:cart:hitch", "Put an ox before it", true)); if (b.HasHorse) goes.AddChild(FolkButton("bag:cart:hitchhorse", "Put your horse before it", true)); }
        }
        if (b.Open is { } open) Opens(open);
        // A chest or whatever else they opened lies before the bags. Each ware is one heap in it, and so are its coins and each weapon.
        void Opens(LivingWorld.Net.Holding h)
        {
            if (h.Id != _openIs) { _openIs = h.Id; _inOpen.Clear(); } var o = Holders[(int)h.Kind]; string name = Holder.Of(h.Kind).Name; var body = new TextureRect { Texture = Pic(o.Pic), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(o.W, o.H) * Sq, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd }; two.AddChild(body); two.MoveChild(body, 0);
            var inside = new Squares { Wide = o.Wide, High = o.High, Position = new Vector2(o.X, o.Y) * Sq, Size = new Vector2(o.Wide, o.High) * Sq }; body.AddChild(inside);
            // What lies there is known by a number: the ware, a hundred and the weapon with its place among its like, or minus one for the coins.
            var lies = new List<(int Key, Held It, string Count, (string, string, bool)[] Can)>(); string takes = h.Whose == 2 ? "Steal" : "Take";
            if (h.Coins > 0) { var can = new List<(string, string, bool)> { ($"bag:outcoins:{h.Coins}", $"{takes} all of it", true) }; if (h.Coins > 1) can.Add(($"bag:outcoins:{h.Coins / 2}", $"{takes} half of it ({h.Coins / 2:N0})", true)); lies.Add((-1, new(Pic("coins"), $"{h.Coins:N0} coins in the {name}.", 1, default, Across: _ => $"bag:outcoins:{h.Coins}", Open: true), h.Coins >= 10_000 ? $"{h.Coins / 1000}k" : h.Coins.ToString(), can.ToArray())); }
            foreach (var w in Enum.GetValues<Ware>().Where(w => h.Goods[(int)w] > 0)) { int n = h.Goods[(int)w]; var can = new List<(string, string, bool)>(); Some(can, n, $"bag:out:{(int)w}:", "", takes, "out"); lies.Add(((int)w, new(Pic(w), $"{Large(Realm.Counted(n, w))} in the {name}, {n * Settler.Heft(w):0.#} kg.", n, default, w, Across: k => $"bag:out:{(int)w}:{k}", Open: true), n > 1 ? n.ToString() : "", can.ToArray())); }
            foreach (var kind in h.Arms.GroupBy(a => a.Arm)) { int i = 0; foreach (var (a, state) in kind) lies.Add((100 + (int)a * 100 + i++, new(Pic(a), $"{Large(Combat.Of(a).Name)} in the {name}. {(state > 80 ? "Sound" : state > 50 ? "Worn" : state > 25 ? "Badly worn" : "Nearly done for")}.", 1, default, Across: _ => $"bag:outarm:{(int)a}", Open: true), "", new[] { ($"bag:outarm:{(int)a}", $"{takes} it", true) })); }
            { int i = 0; foreach (var (a, left) in h.Suits) lies.Add((2000 + i++, new(PicOfSuit(a), $"{Large(Realm.Named(a))} in the {name}. {Blows(left)}", 1, default, Across: _ => $"bag:outsuit:{(int)a}", Open: true), left.ToString(), new[] { ($"bag:outsuit:{(int)a}", $"{takes} it", true) })); }
            int each = lies.Count <= o.Wide / 2 * o.High ? 2 : 1, slots = o.Wide / each * o.High; var lie = new Dictionary<int, int>(); foreach (var l in lies) if (_inOpen.TryGetValue(l.Key, out int s) && s < slots && !lie.ContainsValue(s)) lie[l.Key] = s;
            foreach (var l in lies)
            {
                if (!lie.TryGetValue(l.Key, out int s)) { while (lie.ContainsValue(s)) s++; lie[l.Key] = s; } var t = Held(l.It with { Slot = s, Size = s < slots ? new(each * Sq - 3, Sq - 3) : new(Slot, Slot) }, $"open:{l.Key}", l.Count, l.Can);
                if (s >= slots) { t.CustomMinimumSize = new Vector2(Slot, Slot); spilt.Add(t); } else { t.Position = new Vector2(s % (o.Wide / each) * each, s / (o.Wide / each)) * Sq + new Vector2(1.5f, 1.5f); inside.AddChild(t); }
            }
            TakesHeaps(inside, each, lie, _inOpen, false, (x, k) => x.Open || x.Slot >= 0 || h.Whose == 2 ? null : x.What is { } w && !Bags.IsGear(w) ? h.Takes(w) ? $"bag:in:{(int)w}:{k}" : null : x.Across?.Invoke(1));
            var beside = new VBoxContainer(); beside.AddThemeConstantOverride("separation", 5); var panel = Panel(beside); panel.AddThemeStyleboxOverride("panel", Framed(18)); panel.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin; bottom.AddChild(panel); const float Broad = 420;
            beside.AddChild(Line(_besideOpen?.Title ?? "", 17, Ink, 0)); if (h.Holds > 0) { beside.AddChild(Bar(h.Weighs, h.Holds)); beside.AddChild(Line($"{h.Weighs} of {h.Holds} kg in the {name}.{(h.Whose == 2 ? " It is not yours." : "")}", 14, Dim, Broad)); }
            foreach (var l in _besideOpen?.Lines ?? [])
            {
                if (l.Text != "") { var text = Rich(Broad); text.Text = Lit(l.Text); beside.AddChild(text); } if (l.Knobs.Length == 0) continue; var row = new HFlowContainer { CustomMinimumSize = new Vector2(Broad, 0) }; foreach (var k in l.Knobs) row.AddChild(FolkButton(k.Id, k.Label, k.Can)); beside.AddChild(row);
            }
        }
        ProgressBar Bar(int has, int most) { var bar = new ProgressBar { ShowPercentage = false, MaxValue = most, Value = has, CustomMinimumSize = new Vector2(0, 4), MouseFilter = Control.MouseFilterEnum.Ignore }; bar.AddThemeStyleboxOverride("background", Flat(new Color(1, 0.92f, 0.78f, 0.12f))); bar.AddThemeStyleboxOverride("fill", Flat(has > most * 0.9 ? new Color(0.75f, 0.36f, 0.22f) : new Color(0.72f, 0.6f, 0.38f))); return bar; }
        for (int k = 0; k < Bags.Each.Length; k++)
        {
            if (!b.On.HasFlag(Bags.Each[k])) continue; var o = Opened[k]; var bag = new TextureRect { Texture = Pic(o.Pic), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(o.W, o.H) * Sq, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd }; (k < 2 ? bags : (Control)two).AddChild(bag); if (k == 3) two.MoveChild(bag, side.GetIndex());
            for (int half = k; half < Bags.Size.Length && Bags.Of((Bag)half) == Bags.Each[k]; half++)
            {
                var (wide, high) = Bags.Size[half]; var grid = new Squares { Wide = wide, High = high, Position = new Vector2(o.X + (half - k) * OffSide, o.Y) * Sq, Size = new Vector2(wide, high) * Sq }; bag.AddChild(grid);
                foreach (var p in laid.Where(p => (int)p.Bag == half)) { var t = Bags.IsGear(p.What) ? Gear(p.What, p.W * Sq - 3, p.H * Sq - 3, p) : Held(Mine(p.What, p.Count, p.W * Sq - 3, p.H * Sq - 3, p), $"ware:{p.What}", p.Count > 1 ? p.Count.ToString() : "", Can(p.What)); t.Position = new Vector2(p.X, p.Y) * Sq + new Vector2(1.5f, 1.5f); grid.AddChild(t); }
                TakesInBag(grid, half, b, laid);
            }
        }
        // Let go of on oneself, a thing is worn, taken in hand or put to its use.
        Takes(side, (h, _) => h.Use != "" || h.Open && h.What == null, (h, _) => Command?.Invoke(h.Use != "" ? h.Use : h.Across!(1)));
        foreach (var (on, gets) in places) Takes(on, (h, _) => gets(h) != null || h.Use != "" || h.Open && h.What == null, (h, _) => { if (gets(h) is { } does) foreach (string id in does) Command?.Invoke(id); else Command?.Invoke(h.Use != "" ? h.Use : h.Across!(1)); });
        var foot = new VBoxContainer(); foot.AddThemeConstantOverride("separation", 5); var under = Panel(foot); under.AddThemeStyleboxOverride("panel", Framed(18)); under.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd; bottom.AddChild(under); all.AddChild(bottom); const float Foot = 470;
        // What no bag holds: over the shoulder, on the rope, or on the cart.
        var bagged = laid.GroupBy(p => p.What).ToDictionary(g => g.Key, g => g.Sum(p => p.Count)); var rest = Enum.GetValues<Ware>().Select(w => (W: w, N: b.Has(w) - bagged.GetValueOrDefault(w))).Where(r => r.N > 0).ToList();
        var hands = b.Packed.Select(x => Bags.As(x.Arm)).Concat(b.Suits.Select(x => Bags.As(x.Armour))).GroupBy(w => w).SelectMany(g => g.Skip(bagged.GetValueOrDefault(g.Key))).ToList();
        if (rest.Count > 0 || hands.Count > 0 || b.Blocks > 0 || spilt.Count > 0)
        {
            foot.AddChild(Line(b.Loaded ? "Over the shoulder, and on what goes with you" : "Over the shoulder", 14, Dim, 0)); var row = new HFlowContainer { CustomMinimumSize = new Vector2(Foot, 0) }; row.AddThemeConstantOverride("h_separation", 4); row.AddThemeConstantOverride("v_separation", 4); foot.AddChild(row);
            foreach (var (w, n) in rest) { var t = Held(Mine(w, n, Slot, Slot), $"ware:{w}", n > 1 ? n.ToString() : "", Can(w)); row.AddChild(t); }
            foreach (var w in hands) row.AddChild(Gear(w, Slot, Slot, null)); foreach (var t in spilt) row.AddChild(t);
            if (b.Blocks > 0) row.AddChild(Thing("blocks", Pic("block"), $"{Labour.Count(Stuff.Block, b.Blocks)}, {b.Blocks * Labour.Weight[(int)Stuff.Block]} kg.", b.Blocks.ToString(), Slot, Slot, b.Cart == CartIs.Here ? new[] { ("bag:blocks:1", "Put them on the cart", true) } : Array.Empty<(string, string, bool)>()));
        }

        foot.AddChild(FolkButton("carried", "Hood, clothes, keys and papers", true));
        var weight = Bar(b.Weight, b.Limit);
        foot.AddChild(weight); foot.AddChild(Line($"{b.Weight} of {b.Limit} kg{(b.Cart == CartIs.Away ? $". Your cart stands {Map.Distance(at, b.CartAt):N0} m from here, where you left it." : "")}", 14, Dim, 0));
        // The foot keeps its height, so that nothing jumps when something is picked.
        var picked = new VBoxContainer { CustomMinimumSize = new Vector2(0, 56) }; foot.AddChild(picked); picked.AddChild(Line(said == "" ? "Drag things about, out onto the ground, or onto yourself to use them. Right click shows all you can do." : said, 15, said == "" ? Dim : Ink, Foot)); var knobs = new HFlowContainer(); foreach (var (id, label, can) in does.DistinctBy(d => d.Id)) knobs.AddChild(FolkButton(id, label, can)); picked.AddChild(knobs);
        _bag = Panel(all); _bag.Theme = Small(); _bag.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); _prompt.GetParent().AddChild(_bag); _bag.AddChild(Ground()); foreach (var loose in _drags.Keys.ToList()) if (!loose.HasMeta("taken")) Takes(loose, (_, _) => false, (_, _) => { }); AtRight(_bag);
    }
    /// <summary>Lays a page half way up at the right, smaller if it would not fit.</summary>
    static void AtRight(Control page)
    {
        void Lie() { page.Size = page.GetCombinedMinimumSize(); var room = page.GetViewportRect().Size; page.Scale = Vector2.One * Math.Min(1, Math.Min((room.Y - 32) / page.Size.Y, (room.X - 64) / page.Size.X)); page.Position = new Vector2(room.X - page.Size.X * page.Scale.X - 32, (room.Y - page.Size.Y * page.Scale.Y) / 2); }
        Lie(); Callable.From(() => { if (IsInstanceValid(page)) Lie(); }).CallDeferred();      // the words take their height only once they are laid out
    }
    static string Large(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    /// <summary>The empty squares of a bag.</summary>
    partial class Squares : Control
    {
        public int Wide, High; Rect2I _mark; bool _may;
        /// <summary>Shows where what is held would lie, and whether it can.</summary>
        public void Mark(Rect2I on, bool may) { if (_mark == on && _may == may) return; (_mark, _may) = (on, may); QueueRedraw(); }
        public override void _Process(double delta) { if (_mark.Size.X > 0 && (!GetViewport().GuiIsDragging() || !GetGlobalRect().HasPoint(GetGlobalMousePosition()))) Mark(default, false); }
        public override void _Draw() { for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++) DrawRect(new Rect2(x * Sq + 1.5f, y * Sq + 1.5f, Sq - 3, Sq - 3), new Color(1, 0.88f, 0.7f, 0.07f)); for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++) DrawRect(new Rect2(x * Sq + 1.5f, y * Sq + 1.5f, Sq - 3, Sq - 3), new Color(0.75f, 0.58f, 0.36f, 0.28f), false, 1); if (_mark.Size.X > 0) DrawRect(new Rect2((Vector2)_mark.Position * Sq, (Vector2)_mark.Size * Sq), _may ? new Color(0.65f, 0.75f, 0.35f, 0.4f) : new Color(0.8f, 0.25f, 0.15f, 0.4f)); }
    }
}
