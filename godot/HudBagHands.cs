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
    sealed record Held(Texture2D? Pic, string Name, int Count, Vector2 Size, Ware? What = null, Packed? In = null, int Slot = -1, string Use = "", Func<int, string>? Across = null, Func<int, string>? Lay = null) { public Vector2I Grab; }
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
        if (it.Across == null && it.Lay == null && it.Use == "" && it.In == null) return;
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
            on = default; if (h.What is not { } w || Bags.Shape(w) is not { Of: > 0 } s || h.In == null && h.Across == null) return null; bool mine = h.In != null; if (!mine && h.Slot < 0) return null;
            int x = Math.Clamp((int)(at.X / Sq) - (mine ? h.Grab.X : 0), 0, Math.Max(0, grid.Wide - s.W)), y = Math.Clamp((int)(at.Y / Sq) - (mine ? h.Grab.Y : 0), 0, Math.Max(0, grid.High - s.H)); on = new(x, y, s.W, s.H); if (s.W > grid.Wide || s.H > grid.High) return null;
            var to = new Packed((Bag)bag, x, y, s.W, s.H, w, mine ? h.In!.Value.Count : Math.Min(h.Count, s.Of)); var all = new List<Packed> { to }; all.AddRange(laid.Where(p => p != h.In));
            if (mine && !Bags.Lay(b.Has, b.HasPack, out _, all).Any(p => p.Bag == to.Bag && p.X == x && p.Y == y && p.What == w)) return null; return all;      // it would not all go in again
        }
        Takes(grid, (h, at) => { bool may = Would(h, at, out var on) != null; grid.Mark(on, may); return may; }, (h, at) => { if (Would(h, at, out _) is not { } all) return; Wished = all; if (h.In != null) Again(); else Command?.Invoke(h.Across!(h.Count)); });
    }
    /// <summary>What the cart's squares take: anything out of the bags, or a heap of its own put elsewhere on it.</summary>
    void TakesOnCart(Squares bed, int each, Dictionary<int, int> lie)
    {
        int Slot(Vector2 at) => Math.Clamp((int)(at.Y / Sq), 0, bed.High - 1) * (bed.Wide / each) + Math.Clamp((int)(at.X / Sq) / each, 0, bed.Wide / each - 1);
        Takes(bed, (h, at) => { bool may = h.Slot >= 0 || h.Across != null; int s = Slot(at); bed.Mark(new(s % (bed.Wide / each) * each, s / (bed.Wide / each), each, 1), may); return may; }, (h, at) =>
        {
            int to = Slot(at); if (h.Slot < 0) { if (h.What is { } w && !lie.ContainsKey((int)w) && !lie.ContainsValue(to)) _onCart[(int)w] = to; Command?.Invoke(h.Across!(h.Count)); return; }
            _onCart.Clear(); foreach (var (what, at0) in lie) _onCart[what] = at0 == h.Slot ? to : at0 == to ? h.Slot : at0; Again();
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
