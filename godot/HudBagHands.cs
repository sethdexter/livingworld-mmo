using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// The hand on the bag page: things dragged about, the menu under the right button, and the quick ways. Where things lie in one's own bags is one's own affair, so it is kept here; what moves from bag to cart, hand or ground goes to the server like any button.
public partial class RealmHud
{
    /// <summary>A thing on the bag page that a hand can take hold of.</summary>
    /// <param name="Use">What it is for: what a double click does, or dropping it on oneself.</param>
    /// <param name="Across">Sends it from the bags to the cart, or from the cart to the bags.</param>
    /// <param name="Lay">Lays it on the ground.</param>
    /// <param name="Stow">Puts it into the bags off the body, where it is worn.</param>
    /// <param name="Open">It lies in the chest that is open, and not on the player or their cart.</param>
    sealed record Held(Texture2D? Pic, string Name, int Count, Vector2 Size, Ware? What = null, Packed? In = null, int Slot = -1, string Use = "", Func<int, string>? Across = null, Func<int, string>? Lay = null, bool Open = false, string Stow = "") { public Vector2I Grab; }
    Held? _held; PopupMenu? _menu;

    List<Packed>? _wished; readonly Dictionary<int, int> _onCart = new(); const string Kept = "user://bags.txt";
    /// <summary>Where the player has put things in their bags, the last put first.</summary>
    List<Packed> Wished
    {
        get
        {
            if (_wished != null) return _wished; _wished = new(); if (!FileAccess.FileExists(Kept)) return _wished; using var f = FileAccess.Open(Kept, FileAccess.ModeFlags.Read);
            foreach (string line in f?.GetAsText().Split('\n') ?? []) { var n = line.Split(' ').Select(x => int.TryParse(x, out int v) ? v : -1).ToArray(); if (n.Length == 5 && n.All(v => v >= 0)) _wished.Add(new((Bag)n[1], n[2], n[3], 0, 0, (Ware)n[0], n[4])); }
            return _wished;
        }
        set { _wished = value; using var f = FileAccess.Open(Kept, FileAccess.ModeFlags.Write); f?.StoreString(string.Join('\n', value.Select(p => $"{(int)p.What} {(int)p.Bag} {p.X} {p.Y} {p.Count}"))); }
    }

    /// <summary>Lets a tile be dragged, clicked twice, sent across with Ctrl, and asked with the right button what can be done with it.</summary>
    void Handy(Button b, Held it, (string Id, string Label, bool Can)[] can)
    {
        b.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } m) return;
            if (m.ButtonIndex == MouseButton.Right) { b.AcceptEvent(); Menu(it.Name, can); }
            else if (m.ButtonIndex == MouseButton.Left && m.CtrlPressed && it.Across != null) { b.AcceptEvent(); Command?.Invoke(it.Across(it.Count)); }
            else if (m.ButtonIndex == MouseButton.Left && m.DoubleClick && it.Use != "") { b.AcceptEvent(); Command?.Invoke(it.Use); }
        };
        if (it.Across == null && it.Lay == null && it.Use == "" && it.In == null && it.Stow == "") return;
        _drags[b] = at =>
        {
            _held = Input.IsKeyPressed(Godot.Key.Shift) && it.Count > 1 ? it with { Count = 1, In = null } : it; _held.Grab = new Vector2I((int)(at.X / Sq), (int)(at.Y / Sq));
            var ghost = new TextureRect { Texture = it.Pic, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Size = it.Size, Position = -at, Modulate = new Color(1, 1, 1, 0.9f) }; var holder = new Control(); holder.AddChild(ghost); b.SetDragPreview(holder); return "held";
        };
    }
    readonly Dictionary<Control, Func<Vector2, string>> _drags = new();
    /// <summary>Hands what is dropped on a control to whoever answers for it. Tiles that lie on it pass it on, each from where it lies.</summary>
    void Takes(Control on, Func<Held, Vector2, bool> may, Action<Held, Vector2> drop, Control? of = null)
    {
        Vector2 At(Vector2 at) => of == null ? at : of.GetGlobalTransform().AffineInverse() * (on.GetGlobalTransform() * at);
        on.SetMeta("taken", true); on.SetDragForwarding(Callable.From<Vector2, Variant>(at => _drags.TryGetValue(on, out var d) ? d(at) : default(Variant)), Callable.From<Vector2, Variant, bool>((at, _) => _held != null && may(_held, At(at))), Callable.From<Vector2, Variant>((at, _) => { if (_held is { } h) { _held = null; drop(h, At(at)); } }));
        foreach (var c in on.GetChildren().OfType<Control>()) if (c.MouseFilter != Control.MouseFilterEnum.Ignore) Takes(c, may, drop, of ?? on);
    }

    /// <summary>What a bag's squares take: a thing of the bags, put elsewhere, or one off the cart.</summary>
    void TakesInBag(Squares grid, int bag, Belongings b, List<Packed> laid)
    {
        List<Packed>? Would(Held h, Vector2 at, out Rect2I on)
        {
            on = default; if (h.What is not { } w || Bags.Shape(w) is not { Of: > 0 } s || h.In == null && h.Across == null && h.Stow == "") return null; bool mine = h.In != null; if (!mine && h.Slot < 0 && h.Stow == "") return null;
            int x = Math.Clamp((int)(at.X / Sq) - (mine ? h.Grab.X : 0), 0, Math.Max(0, grid.Wide - s.W)), y = Math.Clamp((int)(at.Y / Sq) - (mine ? h.Grab.Y : 0), 0, Math.Max(0, grid.High - s.H)); on = new(x, y, s.W, s.H); if (s.W > grid.Wide || s.H > grid.High) return null;
            var to = new Packed((Bag)bag, x, y, s.W, s.H, w, mine ? h.In!.Value.Count : Math.Min(h.Count, s.Of)); var all = new List<Packed> { to }; all.AddRange(laid.Where(p => p != h.In));
            if ((mine || h.Stow != "") && !Bags.Lay(k => b.InBag(k) + (h.Stow != "" && k == w ? 1 : 0), b.On, out _, all).Any(p => p.Bag == to.Bag && p.X == x && p.Y == y && p.What == w)) return null; return all;      // it would not all go in again
        }
        // Coins and weapons out of a chest go to the purse and the hand, wherever in the bags they are let go of.
        Takes(grid, (h, at) => { if (h.Open && h.What == null) return true; bool may = Would(h, at, out var on) != null; grid.Mark(on, may); return may; }, (h, at) => { if (h.Open && h.What == null) { Command?.Invoke(h.Across!(1)); return; } if (Would(h, at, out _) is not { } all) return; Wished = all; if (h.In != null) Again(); else Command?.Invoke(h.Stow != "" ? h.Stow : h.Across!(h.Count)); });
    }
    /// <summary>What the squares of a cart or a chest take: anything out of the bags, or a heap of its own put elsewhere in it.</summary>
    /// <param name="lie">Where each heap lies now, and <paramref name="put"/> where the player has put them.</param>
    /// <param name="brings">What brings so many of a thing here, or null if it does not go in.</param>
    void TakesHeaps(Squares bed, int each, Dictionary<int, int> lie, Dictionary<int, int> put, bool cart, Func<Held, int, string?> brings)
    {
        bool Own(Held h) => h.Slot >= 0 && h.Open != cart;
        int Slot(Vector2 at) => Math.Clamp((int)(at.Y / Sq), 0, bed.High - 1) * (bed.Wide / each) + Math.Clamp((int)(at.X / Sq) / each, 0, bed.Wide / each - 1);
        Takes(bed, (h, at) => { bool may = Own(h) || brings(h, h.Count) != null; int s = Slot(at); bed.Mark(new(s % (bed.Wide / each) * each, s / (bed.Wide / each), each, 1), may); return may; }, (h, at) =>
        {
            int to = Slot(at); if (!Own(h)) { if (h.What is { } w && !lie.ContainsKey((int)w) && !lie.ContainsValue(to)) put[(int)w] = to; if (brings(h, h.Count) is { } id) Command?.Invoke(id); return; }
            put.Clear(); foreach (var (what, at0) in lie) put[what] = at0 == h.Slot ? to : at0 == to ? h.Slot : at0; Again();
        });
    }
    void Again() { if (_bagWas is not { } b) return; _bagWas = null; Bag(b, _bagAt); }

    /// <summary>All that can be done with a thing, by the pointer.</summary>
    void Menu(string name, (string Id, string Label, bool Can)[] can)
    {
        _menu?.QueueFree(); var menu = _menu = new PopupMenu { Theme = Small() }; var sheet = Flat(new Color(0.09f, 0.07f, 0.055f, 0.95f), 12); sheet.BorderColor = new Color(0.72f, 0.5f, 0.3f, 0.7f); sheet.SetBorderWidthAll(1); menu.AddThemeStyleboxOverride("panel", sheet); menu.AddThemeColorOverride("font_disabled_color", Dim); menu.AddThemeStyleboxOverride("hover", Flat(new Color(0.55f, 0.43f, 0.25f, 0.6f))); menu.AddThemeFontSizeOverride("font_size", 16); menu.AddThemeConstantOverride("v_separation", 7); menu.TransparentBg = true;
        menu.AddItem(name.Split(". ")[0].TrimEnd('.')); menu.SetItemDisabled(0, true); foreach (var (_, label, may) in can) { menu.AddItem(label); menu.SetItemDisabled(menu.ItemCount - 1, !may); }
        menu.IndexPressed += i => { if (i > 0 && i <= can.Length) Command?.Invoke(can[i - 1].Id); }; _prompt.GetParent().AddChild(menu); menu.Position = (Vector2I)_prompt.GetViewport().GetMousePosition(); menu.Popup();
    }

    /// <summary>Lies under the bag page and hears when a hand lets go: what is let go of outside the page falls to the ground.</summary>
    partial class LetGo : Control
    {
        public Action? Outside, Over;
        public override void _Notification(int what) { if (what != NotificationDragEnd) return; if (!IsDragSuccessful() && !Input.IsMouseButtonPressed(MouseButton.Left)) Outside?.Invoke(); Over?.Invoke(); }
    }
    Control Ground()
    {
        var g = new LetGo { MouseFilter = Control.MouseFilterEnum.Ignore };
        g.Outside = () => { if (_held is { Lay: { } lay } h && _bag is { } page && !page.GetGlobalRect().HasPoint(page.GetGlobalMousePosition())) Command?.Invoke(lay(h.Count)); };
        g.Over = () => _held = null; return g;
    }
}
