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
    public static Texture2D? Pic(Ware w) => Pic(w == Ware.Stone ? "block" : w.ToString().ToLowerInvariant());
    public static Texture2D? Pic(Arm a) => Pic(a == Arm.SwordAndShield ? "sword" : a.ToString().ToLowerInvariant());
    /// <summary>The picture of what a button on a page puts in or takes out, if it is a thing with one.</summary>
    static Texture2D? PicOf(string id) => id.Split(':') is { Length: >= 2 } p && int.TryParse(p[1], out int n) ? p[0] switch { "chestin" or "chestout" or "heapup" or "heapdown" => Pic((Ware)n), "cheststow" or "chestarm" => Pic((Arm)n), _ => null } : null;

    const float Sq = 40; PanelContainer? _bag; Belongings? _bagWas; Point _bagAt; string _bagPick = "", _bagPicked = "";
    // Each bag's picture: how many squares it is wide and high, and where on it the squares begin. They were cut so that the opening is as large as its squares.
    static readonly (string Pic, float W, float H, float X, float Y)[] Opened = { ("open_pouch", 5.213f, 4.812f, 0.603f, 2.371f), ("open_satchel", 7.112f, 7.662f, 1.054f, 2.819f), ("open_pack", 9.9f, 12.088f, 1.937f, 4.93f), ("open_cart", 12.175f, 7.825f, 2.092f, 1.261f) };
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

    /// <summary>As if a thing in the bag had been clicked.</summary>
    public void PickInBag(string id) { _bagPick = id; if (_bagWas is { } b) Bag(b, _bagAt); }
    /// <summary>Lays the bag page out, or puts it away.</summary>
    public void Bag(Belongings? b, Point at = default)
    {
        if (b == null) { _bag?.QueueFree(); _bag = null; _bagWas = null; _bagPick = ""; return; }
        if (_bag != null && ReferenceEquals(b, _bagWas) && _bagPick == _bagPicked) return; _bagWas = b; _bagAt = at; _bagPicked = _bagPick; _bag?.QueueFree();
        var all = new VBoxContainer(); all.AddThemeConstantOverride("separation", 6); string said = ""; var does = new List<(string Id, string Label, bool Can)>();
        void Pick(string id) { _bagPick = _bagPick == id ? "" : id; if (_bagWas is { } now) Bag(now, at); }
        // Whatever is picked says what it is at the foot, with what can be done with it.
        Button Thing(string id, Texture2D? pic, string name, string count, float wide, float high, params (string, string, bool)[] can) { if (_bagPick == id) { said = name; does.AddRange(can); } return Tile(pic, name, count, wide, high, _bagPick == id, () => Pick(id)); }

        var two = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; two.AddThemeConstantOverride("separation", 6); all.AddChild(two);
        var worn = new GridContainer { Columns = 2 }; worn.AddThemeConstantOverride("h_separation", 5); worn.AddThemeConstantOverride("v_separation", 5); var side = Panel(worn); side.AddThemeStyleboxOverride("panel", Framed(16)); side.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd; two.AddChild(side); const float Slot = 48;
        void Empty(string what) => worn.AddChild(Tile(null, what, "", Slot, Slot, false, () => { }));
        void Weapon(Arm a, bool hand)
        {
            var (_, state) = b.Arms.First(x => x.Arm == a); string name = $"{Large(Combat.Of(a).Name)}, {(hand ? "in your hand" : "on your back")}. {(state > 80 ? "Sound" : state > 50 ? "Worn" : state > 25 ? "Badly worn" : "Nearly done for")}.";
            worn.AddChild(Thing("arm:" + a, Pic(a), name, "", Slot, Slot, hand ? ("bag:hold:0", "Put it on your back", true) : ($"bag:hold:{(int)a}", "Take it in hand", true), ($"bag:layarm:{(int)a}", "Lay it down", true)));
        }
        var back = b.Arms.Select(a => a.Arm).Where(a => a != b.InHand).ToList(); if (b.InHand != Arm.None && b.Arms.Any(a => a.Arm == b.InHand)) Weapon(b.InHand, true); else Empty("Nothing in your hand"); foreach (var a in back) Weapon(a, false); if (back.Count == 0) Empty("Nothing on your back");
        if (b.Armour != Armour.None) worn.AddChild(Thing("armour", Pic(b.Armour switch { Armour.Padded => "jack", Armour.Mail => "mail", _ => "plates" }), $"{Large(Realm.Named(b.Armour))}. {(b.ArmourLeft > 0 ? $"It will take {b.ArmourLeft} more {(b.ArmourLeft == 1 ? "blow" : "blows")}." : "It is spent, until it is mended.")}", b.ArmourLeft.ToString(), Slot, Slot, ("bag:doff", "Take it off", true))); else Empty("No armour");
        worn.AddChild(Thing("worn", Pic("worn"), $"The clothes you wear. {(b.Clothes > 80 ? "Good as new." : b.Clothes > 50 ? "Worn, but whole." : b.Clothes > Upkeep.Rags ? "Threadbare." : "Rags.")}", "", Slot, Slot, ("bag:coat", "Change into others", Total(Ware.Clothes) > 0)));
        if (b.HasHood) worn.AddChild(Thing("hood", Pic("hood"), b.Hooded ? "Your hood is up." : "Your hood is down.", "", Slot, Slot, ("bag:hood", b.Hooded ? "Put it down" : "Put it up", true)));
        if (b.Arrows > 0) worn.AddChild(Thing("arrows", Pic("arrows"), $"{b.Arrows} arrows.", b.Arrows.ToString(), Slot, Slot));

        var bags = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; bags.AddThemeConstantOverride("separation", 0); two.AddChild(bags); var small = worn;
        double purse = b.Weight - b.Blocks * Labour.Weight[(int)Stuff.Block] - Enum.GetValues<Ware>().Sum(w => b.Has(w) * Settler.Heft(w));      // money that is goods weighs what they weigh
        small.AddChild(Thing("coins", Pic("coins"), $"Your purse, worth {b.Coins:N0}{(purse >= 1 ? $", {purse:0} kg" : "")}.", b.Coins >= 10_000 ? $"{b.Coins / 1000}k" : b.Coins.ToString(), Slot, Slot, ("purse", "Look in it", true)));
        if (b.Keys > 0) small.AddChild(Thing("keys", Pic("key"), b.Keys == 1 ? "A key. J says to what." : $"{b.Keys} keys. J says to what.", b.Keys > 1 ? b.Keys.ToString() : "", Slot, Slot));
        if (b.Papers > 0) small.AddChild(Thing("papers", Pic("paper"), b.Papers == 1 ? "A paper. J reads it." : $"{b.Papers} papers. J reads them.", b.Papers > 1 ? b.Papers.ToString() : "", Slot, Slot));
        if (b.Doses > 0) small.AddChild(Thing("doses", Pic("dose"), b.Doses == 1 ? "A dose of poison." : $"{b.Doses} doses of poison.", b.Doses > 1 ? b.Doses.ToString() : "", Slot, Slot));
        if (b.Torch) small.AddChild(Thing("torch", Pic("torch"), "A lit torch. T puts it out.", "", Slot, Slot));

        (string, string, bool)[] Can(Ware w)
        {
            var can = new List<(string, string, bool)>(); int n = Total(w); if (b.Cart == CartIs.Here && w != Ware.Beast && b.Has(w) > 0) { if (b.Has(w) > 1) can.Add(($"bag:load:{(int)w}:1", "Put one on the cart", true)); can.Add(($"bag:load:{(int)w}:10000", b.Has(w) > 1 ? "Put all on the cart" : "Put it on the cart", true)); }
            if (w == Ware.Clothes) can.Add(("bag:coat", "Put them on", true)); if (w == Ware.Herb) can.Add(("bag:bind", "Bind a wound", b.Hurt)); if (w == Ware.Cloth && !b.HasHood) can.Add(("bag:makehood", "Cut a hood", true)); if (w == Ware.Leather && !b.HasPack) can.Add(("bag:sew", $"Sew a back pack ({Bags.LeatherForAPack})", n >= Bags.LeatherForAPack));
            if (w != Ware.Beast) { can.Add(($"bag:lay:{(int)w}:1", n == 1 ? "Lay it down" : "Lay down one", true)); if (n > 1) can.Add(($"bag:lay:{(int)w}:{n}", $"Lay down all {n}", true)); } return can.ToArray();
        }
        string Tells(Ware w) => w == Ware.Beast ? $"{Large(Realm.Counted(b.Has(w), w))} on the rope." : $"{Large(Realm.Counted(b.Has(w), w))}, {b.Has(w) * Settler.Heft(w):0.#} kg.";
        // The cart lies open beside the bags, whether it is along or stands here. Each ware is one heap on it.
        int Total(Ware w) => b.Has(w) + (b.Hauls ? b.OnCart[(int)w] : 0); var bottom = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; bottom.AddThemeConstantOverride("separation", 6); var spilt = new List<Button>();
        if (b.Cart is not (CartIs.None or CartIs.Away))
        {
            const int Wide = 8, High = 3; var o = Opened[3]; var cart = new TextureRect { Texture = Pic(o.Pic), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(o.W, o.H) * Sq, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd }; two.AddChild(cart); two.MoveChild(cart, 0);
            var bed = new Squares { Wide = Wide, High = High, Position = new Vector2(o.X, o.Y) * Sq, Size = new Vector2(Wide, High) * Sq }; cart.AddChild(bed); var on = Enum.GetValues<Ware>().Where(w => b.OnCart[(int)w] > 0).ToList(); int w2 = on.Count + (b.CartBlocks > 0 ? 1 : 0) <= Wide * High / 2 ? 2 : 1, i = 0;
            void Put(Button t) { if (i >= Wide * High / w2) { t.CustomMinimumSize = new Vector2(Slot, Slot); spilt.Add(t); return; } t.Position = new Vector2(i % (Wide / w2) * w2, i / (Wide / w2)) * Sq + new Vector2(1.5f, 1.5f); bed.AddChild(t); i++; }
            foreach (var w in on)
            {
                int n = b.OnCart[(int)w]; var can = b.Hauls ? Can(w) : n > 1 ? new[] { ($"bag:unload:{(int)w}:1", "Take one", true), ($"bag:unload:{(int)w}:10000", "Take what you can carry", true) } : new[] { ($"bag:unload:{(int)w}:1", "Take it", true) };
                Put(Thing($"cart:{w}", Pic(w), $"{Large(Realm.Counted(n, w))} on the cart, {n * Settler.Heft(w):0.#} kg.", n > 1 ? n.ToString() : "", w2 * Sq - 3, Sq - 3, can));
            }
            if (b.CartBlocks > 0) Put(Thing("cart:blocks", Pic("block"), $"{Labour.Count(Stuff.Block, b.CartBlocks)} on the cart, {b.CartBlocks * Labour.Weight[(int)Stuff.Block]} kg.", b.CartBlocks.ToString(), w2 * Sq - 3, Sq - 3, b.Hauls ? Array.Empty<(string, string, bool)>() : new[] { ("bag:blocks:0", "Take what you can carry", true) }));
            var beside = new VBoxContainer(); beside.AddThemeConstantOverride("separation", 5); var panel = Panel(beside); panel.AddThemeStyleboxOverride("panel", Framed(18)); panel.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin; bottom.AddChild(panel); const float Broad = 420;
            beside.AddChild(Bar(b.CartWeighs, b.CartHolds)); beside.AddChild(Line($"{b.CartWeighs} of {b.CartHolds} kg on the cart. {b.Cart switch { CartIs.ByHand => "You have it by the shafts.", CartIs.ByOx => "Your ox draws it.", CartIs.ByHorse => "Your horse draws it.", _ => "It stands here." }}", 14, Dim, Broad));
            var goes = new HFlowContainer(); beside.AddChild(goes); if (b.Hauls) goes.AddChild(FolkButton("bag:cart:unhitch", b.Cart == CartIs.ByHand ? "Set the cart down" : b.Cart == CartIs.ByHorse ? "Take the horse out" : "Take the ox out", true));
            else { goes.AddChild(FolkButton("bag:cart:shafts", "Pull it yourself", b.CartWeighs <= Settler.ByHandOnTheCart)); goes.AddChild(FolkButton("bag:cart:hitch", "Put an ox before it", true)); if (b.HasHorse) goes.AddChild(FolkButton("bag:cart:hitchhorse", "Put your horse before it", true)); }
        }
        ProgressBar Bar(int has, int most) { var bar = new ProgressBar { ShowPercentage = false, MaxValue = most, Value = has, CustomMinimumSize = new Vector2(0, 4), MouseFilter = Control.MouseFilterEnum.Ignore }; bar.AddThemeStyleboxOverride("background", Flat(new Color(1, 0.92f, 0.78f, 0.12f))); bar.AddThemeStyleboxOverride("fill", Flat(has > most * 0.9 ? new Color(0.75f, 0.36f, 0.22f) : new Color(0.72f, 0.6f, 0.38f))); return bar; }
        var laid = Bags.Lay(b.Has, b.HasPack, out _);
        for (int k = 0; k < (b.HasPack ? 3 : 2); k++)
        {
            var (wide, high) = Bags.Size[k]; var o = Opened[k]; var bag = new TextureRect { Texture = Pic(o.Pic), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(o.W, o.H) * Sq, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd }; (k == 2 ? two : (Control)bags).AddChild(bag);
            var grid = new Squares { Wide = wide, High = high, Position = new Vector2(o.X, o.Y) * Sq, Size = new Vector2(wide, high) * Sq }; bag.AddChild(grid);
            foreach (var p in laid.Where(p => (int)p.Bag == k)) { var t = Thing($"ware:{p.What}", Pic(p.What), Tells(p.What), p.Count > 1 ? p.Count.ToString() : "", p.W * Sq - 3, p.H * Sq - 3, does.Count == 0 ? Can(p.What) : Array.Empty<(string, string, bool)>()); t.Position = new Vector2(p.X, p.Y) * Sq + new Vector2(1.5f, 1.5f); grid.AddChild(t); }
        }
        var foot = new VBoxContainer(); foot.AddThemeConstantOverride("separation", 5); var under = Panel(foot); under.AddThemeStyleboxOverride("panel", Framed(18)); under.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd; bottom.AddChild(under); all.AddChild(bottom); const float Foot = 470;
        // What no bag holds: over the shoulder, on the rope, or on the cart.
        var bagged = laid.GroupBy(p => p.What).ToDictionary(g => g.Key, g => g.Sum(p => p.Count)); var rest = Enum.GetValues<Ware>().Select(w => (W: w, N: b.Has(w) - bagged.GetValueOrDefault(w))).Where(r => r.N > 0).ToList();
        if (rest.Count > 0 || b.Blocks > 0 || spilt.Count > 0)
        {
            foot.AddChild(Line(b.Loaded ? "Over the shoulder, and on what goes with you" : "Over the shoulder", 14, Dim, 0)); var row = new HFlowContainer { CustomMinimumSize = new Vector2(Foot, 0) }; row.AddThemeConstantOverride("h_separation", 4); row.AddThemeConstantOverride("v_separation", 4); foot.AddChild(row);
            foreach (var (w, n) in rest) row.AddChild(Thing($"ware:{w}", Pic(w), Tells(w), n > 1 ? n.ToString() : "", Slot, Slot, does.Count == 0 ? Can(w) : Array.Empty<(string, string, bool)>()));
            foreach (var t in spilt) row.AddChild(t);
            if (b.Blocks > 0) row.AddChild(Thing("blocks", Pic("block"), $"{Labour.Count(Stuff.Block, b.Blocks)}, {b.Blocks * Labour.Weight[(int)Stuff.Block]} kg.", b.Blocks.ToString(), Slot, Slot, b.Cart == CartIs.Here ? new[] { ("bag:blocks:1", "Put them on the cart", true) } : Array.Empty<(string, string, bool)>()));
        }

        var weight = Bar(b.Weight, b.Limit);
        foot.AddChild(weight); foot.AddChild(Line($"{b.Weight} of {b.Limit} kg{(b.Cart == CartIs.Away ? $". Your cart stands {Map.Distance(at, b.CartAt):N0} m from here, where you left it." : "")}", 14, Dim, 0));
        // The foot keeps its height, so that nothing jumps when something is picked.
        var picked = new VBoxContainer { CustomMinimumSize = new Vector2(0, 56) }; foot.AddChild(picked); picked.AddChild(Line(said == "" ? "Click a thing to see what it is and what you can do with it." : said, 15, said == "" ? Dim : Ink, Foot)); var knobs = new HFlowContainer(); foreach (var (id, label, can) in does.DistinctBy(d => d.Id)) knobs.AddChild(FolkButton(id, label, can)); picked.AddChild(knobs);
        _bag = Panel(all); _bag.Theme = Small(); _bag.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); _prompt.GetParent().AddChild(_bag); AtRight(_bag);
    }
    /// <summary>Lays a page half way up at the right, smaller if it would not fit.</summary>
    static void AtRight(Control page)
    {
        void Lie() { page.Size = page.GetCombinedMinimumSize(); var room = page.GetViewportRect().Size; page.Scale = Vector2.One * Math.Min(1, (room.Y - 32) / page.Size.Y); page.Position = new Vector2(room.X - page.Size.X * page.Scale.X - 32, (room.Y - page.Size.Y * page.Scale.Y) / 2); }
        Lie(); Callable.From(() => { if (IsInstanceValid(page)) Lie(); }).CallDeferred();      // the words take their height only once they are laid out
    }
    static string Large(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    /// <summary>The empty squares of a bag.</summary>
    partial class Squares : Control
    {
        public int Wide, High;
        public override void _Draw() { for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++) DrawRect(new Rect2(x * Sq + 1.5f, y * Sq + 1.5f, Sq - 3, Sq - 3), new Color(1, 0.88f, 0.7f, 0.07f)); for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++) DrawRect(new Rect2(x * Sq + 1.5f, y * Sq + 1.5f, Sq - 3, Sq - 3), new Color(0.75f, 0.58f, 0.36f, 0.28f), false, 1); }
    }
}
