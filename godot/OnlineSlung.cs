using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What the player has on them and in hand, to be drawn on them as everybody else's is (Things.Of).
public partial class OnlineMain
{
    /// <summary>Once a frame: the player's own things.</summary>
    void Bearing()
    {
        Opened();
        var arm = _visit.Stands.Arm; var does = _downAt >= 0 ? Does.Down : _held ? _roped ? Does.Bound : Does.Stocks : _visit.Stands.Hands != Does.Stand ? _visit.Stands.Hands : _visit.Stands.Doing != Busy.None ? Folk.At(_visit.Stands.Doing) : Does.Stand;
        var hand = _visit.Stands.Doing switch { Busy.Mine => Arm.Pick, Busy.Fell or Busy.Clear => Arm.Axe, Busy.Raise => Arm.Hammer, Busy.Hunt => Arm.Spear, _ => _visit.Stands.Hands != Does.Stand || _visit.Stands.Doing != Busy.None ? Arm.None : arm };
        var hold = _poseHold ?? _visit.Stands.Holds; if (_poseBow >= -1) (hand, hold) = (Arm.Longbow, Hold.None);
        float drawn = hand is Arm.Bow or Arm.Longbow ? Draws(MyBow, _me.Feet, _me.Facing, _poseBow >= 0 || Swinging, _poseBow >= 0 ? _poseBow : Swinging ? (float)((_time - _swungAt) / _visit.Body.Seconds) : 0, (float)Combat.Of(hand).Reach) : 0;
        var slung = _poseSlung ?? (_visit.Bag is { } bag ? Slung.Of(bag.Arms.Select(a => a.Arm), hand, bag.On, bag.Weight, bag.OnFoot) with { Marks = bag.Marks, Load = bag.Load } : default);
        Stand(); _me.Has = Things.Of(Workshop(does, hold, _me.Feet, _me.Facing), hand, slung, _visit.Stands.Shows, does, drawn, _lit, _visit.Stands.Lantern); _me.Burdened = slung.Load != Shouldered.Nothing; _me.Bare = hold != Hold.None || _visit.Stands.Shows != Palm.Nothing || hand is Arm.Bow or Arm.Longbow;
    }
    Hold? _poseHold;
    float _pace; Slung? _poseSlung;

    // ---- the bag page ----

    /// <summary>A chest or the like lies open beside the bags. It opens the bag page with it, and shuts with it.</summary>
    bool _opened;
    void Opened()
    {
        bool now = _visit.Bag?.Open != null && _visit.Page != null; if (now == _opened) return; _opened = now;
        if (now) { _hud.SetSheet(null); _hud.SetOpen(_visit.Page); OpenBag(true); } else { _hud.SetOpen(null); OpenBag(false); if (_visit.Page != null) _hud.SetSheet(_visit.Page); }
    }
    bool _bagOpen; (float Dist, float Yaw, float Pitch, bool Shoulder) _viewWas;
    /// <summary>Opens the bag, or shuts it. From behind the shoulder the view stays as it is. Else it comes round, low, to the front of the figure, whose things these are, and goes back where it was.</summary>
    void OpenBag(bool open)
    {
        if (open == _bagOpen) return; _bagOpen = open; if (!open) { if (_opened) { _opened = false; _visit.Do("close"); } _hud.Bag(null); if (!_rig.Level) return; _rig.Level = false; (_rig.GoalDist, _, _rig.Pitch, _rig.Shoulder) = _viewWas; _rig.TurnTo(_viewWas.Yaw); return; }
        if (_longOpen) LongRun(false); if (_guide) Guide(false); if (!_opened) _visit.Do("close"); _hud.ClearFlash(); _viewWas = (_rig.GoalDist, _rig.Yaw, _rig.Pitch, _rig.Shoulder);
        if (_rig.Shoulder) return; _rig.Level = true;
        var way = WayOf(_me.Facing); _rig.Pitch = 12; float front = Mathf.Atan2(way.X, way.Z);
        // From the front if nothing stands between, else from the side that is most open, and nearer in a small room.
        var (yaw, clear) = new[] { -0.5f, 0.5f, 0, 1.5f, -1.5f, 2.4f, -2.4f }.Select(t => (front + t, Clear(front + t))).MaxBy(q => q.Item2); _rig.TurnTo(yaw); _rig.GoalDist = Mathf.Max(2.5f, clear);
        float Clear(float yaw)
        {
            const float far = 6.5f; var from = _me.Feet + Vector3.Up * 1.1f; var ray = PhysicsRayQueryParameters3D.Create(from, from + new Vector3(Mathf.Sin(yaw), 0.2f, Mathf.Cos(yaw)) * (far + 0.3f)); ray.CollisionMask = Kit.WallLayer; ray.Exclude = [_me.GetRid()];
            return GetWorld3D().DirectSpaceState.IntersectRay(ray) is { Count: > 0 } met ? from.DistanceTo((Vector3)met["position"]) - 0.3f : far;
        }
    }
    /// <summary>With the bag open the figure stands to the left of it.</summary>
    Vector3 BesideTheBag() => _rig.Level ? new Vector3(Mathf.Cos(_rig.Yaw), 0, -Mathf.Sin(_rig.Yaw)) * _rig.Dist * 0.2f + Vector3.Down * 0.15f : Vector3.Zero;

    /// <summary>For trying it without hands: the bare screen, everybody about with what they carry, the bag, a thing picked, and a chest-full laid down.</summary>
    async System.Threading.Tasks.Task Bagging(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        async System.Threading.Tasks.Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        await Till(() => _visit.Bag != null && _visit.Aims.Here.Length > 0, 20); await wait(2); await snap("1-the-screen"); _hud.Peek = true; await wait(0.3); await snap("2-tab-held"); _hud.Peek = false;
        OpenBag(true); await wait(2); await snap("3-the-bag"); _hud.PickInBag("ware:" + Ware.Cloth); await wait(0.3); await snap("4-something-picked"); if (_visit.Bag!.Has(Ware.Log) > 0) { _visit.Do($"bag:lay:{(int)Ware.Log}:{_visit.Bag.Has(Ware.Log)}"); await Till(() => _visit.Bag!.Has(Ware.Log) == 0, 5); } OpenBag(false); await wait(1);
        var way = WayOf(_me.Facing); _rig.GoalDist = 7; _rig.Pitch = 14; float back = Mathf.Atan2(-way.X, -way.Z);
        foreach (var (name, slung, turn) in new (string, Slung?, float)[] { ("5-from-behind", null, 0.5f), ("6-pack-sword-and-bow", new Slung(Arm.SwordAndShield, Arm.Bow, 4), 0.5f), ("7-pack-from-the-side", new Slung(Arm.Maul, Arm.None, 3), 1.4f), ("8-spear-and-axe", new Slung(Arm.Spear, Arm.Axe, 2), 0.3f), ("9-satchel", new Slung(Arm.SwordAndShield, Arm.None, 1), -1.2f), ("9a-planks", new Slung(Arm.Axe, Arm.None, 1, Load: Shouldered.Planks), 0.5f), ("9b-logs-from-the-front", new Slung(Arm.Axe, Arm.None, 1, Load: Shouldered.Logs), 2.6f), ("9c-blocks", new Slung(Arm.None, Arm.None, 3, Load: Shouldered.Blocks), 1.2f), ("9d-sack", new Slung(Arm.None, Arm.None, 1, Load: Shouldered.Sack), 2.2f) }) { _poseSlung = slung; _rig.Yaw = back + turn; await wait(1); await snap(name); }
        _poseSlung = new Slung(Arm.None, Arm.None, 1, Load: Shouldered.Planks); _rig.GoalDist = 9; _rig.Yaw = back + 1.6f; _me.Goal = _me.Feet + way * 9; await wait(1.2); await snap("9e-walking-under-planks"); _me.Goal = null;
        _poseSlung = null; var near = _folkSeen.Values.Where(b => b.Is.Slung.Bag > 0 && b.Is.Does is Does.Walk or Does.Stand).OrderByDescending(b => Math.Min(9, _frame!.Homes.Min(h => Map.Distance(new Point(b.Is.X, b.Is.Y), h.Place.At))) + (b.Is.Slung.Back != Arm.None ? 4 : 0)).Take(2).ToList();
        for (int i = 0; i < near.Count; i++) { _tour = near[i].Shown; _rig.GoalDist = 9; _rig.Pitch = 38; var to = WayOf(near[i].Facing); _rig.Yaw = Mathf.Atan2(-to.X, -to.Z) + 0.5f; await wait(1); _tour = near[i].Shown; await wait(0.1); await snap($"10-somebody-else-{i + 1}"); } _tour = null;
        GD.PrintErr($"bag: {_visit.Bag.Weight} of {_visit.Bag.Limit}, arms {string.Join(",", _visit.Bag.Arms.Select(a => a.Arm))}, seen {string.Join(" ", _visit.About.Values.GroupBy(q => q.Slung).Select(g => $"{g.Key.Back}/{g.Key.Bag}:{g.Count()}"))}; told '{string.Join(" / ", _told)}'");
    }

    /// <summary>The bag page worked with the mouse itself: things dragged about in a bag, onto the cart and back, into the hand and onto the ground, and the menu under the right button. HOST="--outfit --free-building yes".</summary>
    async System.Threading.Tasks.Task Handling(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        async System.Threading.Tasks.Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        var was = Vector2.Zero; var pane = GetViewport().GetFinalTransform(); void Move(Vector2 to, bool held) { to = pane * to; Input.WarpMouse(to); Input.ParseInputEvent(new InputEventMouseMotion { Position = to, GlobalPosition = to, Relative = to - was, ButtonMask = held ? MouseButtonMask.Left : 0 }); was = to; }
        void Button(Vector2 at, bool down, MouseButton which = MouseButton.Left, bool twice = false, bool ctrl = false) => Input.ParseInputEvent(new InputEventMouseButton { Position = pane * at, GlobalPosition = pane * at, ButtonIndex = which, Pressed = down, DoubleClick = twice, CtrlPressed = ctrl, ButtonMask = down && which == MouseButton.Left ? MouseButtonMask.Left : 0 });
        async System.Threading.Tasks.Task Drag(Vector2? from, Vector2? to, string? picture = null)
        {
            if (from is not { } a || to is not { } z) { GD.PrintErr($"hands: nothing to drag, {from} {to}"); return; }
            Move(a, false); await wait(0.05); Button(a, true); await wait(0.05); for (int i = 1; i <= 6; i++) { Move(a.Lerp(z, i / 6f), true); await wait(0.05); } if (picture != null) await snap(picture); Button(z, false); await wait(0.6);
        }
        void Tell(string what) => GD.PrintErr($"hands: {what}: bread {_visit.Bag!.Has(Ware.Bread)}, cloth {_visit.Bag.Has(Ware.Cloth)} and {_visit.Bag.OnCart[(int)Ware.Cloth]} on the cart, in hand {_visit.Bag.InHand}, bread at {_hud.WhereInBag("bread")}, cloth at {_hud.WhereInBag("cloth")}, told '{(_told.Count > 0 ? _told[^1] : "")}'");
        await Till(() => _visit.Bag != null, 10); var way = WayOf(_me.Facing); _visit.PutUp(_visit.Who, "cart", _me.Feet.X + way.X, _me.Feet.Z + way.Z, 0, 0); await Till(() => _visit.Bag is { Hauls: true }, 8); OpenBag(true); await wait(1.5); Tell("at first");
        await Drag(_hud.WhereInBag("bread"), _hud.SquareInBag(5, 3, 3), "1-dragging-bread"); Tell("bread to the satchel's corner");
        await Drag(_hud.WhereInBag("cloth"), _hud.SquareInBag(8, 6, 2), "2-dragging-onto-the-cart"); Tell("a bundle of cloth on the cart that is along"); await Drag(_hud.WhereInBag("cloth", true), _hud.SquareInBag(5, 1, 3)); Tell("and back");
        _visit.Do("bag:cart:unhitch"); await Till(() => _visit.Bag!.Cart == CartIs.Here, 5); await wait(0.5); await Drag(_hud.WhereInBag("cloth"), _hud.SquareInBag(8, 6, 2)); Tell("cloth on the cart that stands");
        await Drag(_hud.WhereInBag("bread"), new Vector2(250, 650)); Tell("bread dropped on the ground"); if (_hud.WhereInBag("on your back") is { } back) { Move(back, false); Button(back, true, twice: true); await wait(0.05); Button(back, false); await wait(0.8); Tell("a double click on what is on the back"); }
        // A weapon off the back into the satchel and onto the hand again, the mail into a bag, and the satchel off onto the ground.
        void Gear(string what) => GD.PrintErr($"hands: {what}: bears {string.Join(",", _visit.Bag!.Arms.Select(x => x.Arm))}, wears {_visit.Bag.Armour}, in bags {string.Join(",", _visit.Bag.Packed.Select(x => x.Arm))} {string.Join(",", _visit.Bag.Suits.Select(x => x.Armour))}, on {_visit.Bag.On}, told '{(_told.Count > 0 ? _told[^1] : "")}'");
        _visit.Do("bag:hold:0"); await wait(0.6); Gear("before"); await Drag(_hud.WhereInBag("axe", false), _hud.SquareInBag(5, 0, 0), "5-axe-into-the-satchel"); Gear("the axe dragged into the satchel"); await snap("6-axe-in-the-satchel"); await Drag(_hud.WhereInBag("axe"), _hud.WhereInBag("Nothing in your hand")); Gear("and onto the hand");
        await Drag(_hud.WhereInBag("mail shirt"), _hud.SquareInBag(5, 0, 0)); Gear("the mail into the satchel"); await snap("7-mail-in-the-satchel"); await Drag(_hud.WhereInBag("mail shirt"), _hud.WhereInBag("No armour")); Gear("and on again");
        await Drag(_hud.WhereInBag("Your satchel"), new Vector2(250, 650)); await wait(0.6); Gear("the satchel off"); await snap("8-satchel-off"); OpenBag(false); await wait(1); _rig.GoalDist = 5; _rig.Pitch = 35; await wait(1); await snap("9-it-lies-there"); _visit.Do("use"); await wait(1.5); await snap("10-opened"); if (_visit.Bag.Open is { } lain) { _visit.Do($"chestwear:{lain.Id}"); await wait(1); Gear("and on again"); } OpenBag(true); await wait(1.5);
        if (_hud.WhereInBag("cloth", true) is { } heap) { Move(heap, false); await wait(0.1); Button(heap, true, MouseButton.Right); await wait(0.05); Button(heap, false, MouseButton.Right); await wait(0.5); await snap("3-the-menu"); } Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, Pressed = true }); await wait(0.3);
        if (_hud.WhereInBag("cloth", true) is { } quick) { Button(quick, true, ctrl: true); await wait(0.05); Button(quick, false); await wait(0.8); Tell("ctrl and click takes it off"); } await snap("4-after"); OpenBag(false);
    }

    /// <summary>What lies spilled, opened and taken from. HOST="--outfit".</summary>
    async System.Threading.Tasks.Task Spilled(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        await wait(2); _visit.Do($"bag:lay:{(int)Ware.Bread}:5"); _visit.Do($"bag:layarm:{(int)Arm.Axe}"); await wait(1); _visit.Do("use"); await wait(2); await snap("1-spilled"); GD.PrintErr($"bins: open {_visit.Bag?.Open != null}, page '{_visit.Page?.Title}', told '{string.Join(" / ", _told)}'");
    }

    /// <summary>A cart by the shafts, set down, loaded, looked at from a little way off, and taken along again. HOST="--outfit --free-building yes".</summary>
    async System.Threading.Tasks.Task Carting(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        async System.Threading.Tasks.Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        async System.Threading.Tasks.Task Press(string id, Func<bool> so) { _visit.Do(id); await Till(so, 6); await wait(0.4); }
        var way = WayOf(_me.Facing); _visit.PutUp(_visit.Who, "cart", _me.Feet.X + way.X, _me.Feet.Z + way.Z, 0, 0); await Till(() => _visit.Bag is { Hauls: true }, 8); _me.Goal = _me.Feet + way * 6; await wait(2.5); _me.Goal = null; await wait(0.5); await snap("1-by-the-shafts");
        OpenBag(true); await wait(1.5); await snap("2-with-the-cart-along"); await Press("bag:cart:unhitch", () => _visit.Bag!.Cart == CartIs.Here); await snap("3-set-down"); await Press($"bag:load:{(int)Ware.Cloth}:10000", () => _visit.Bag!.Has(Ware.Cloth) == 0); _hud.PickInBag("cart:" + Ware.Cloth); await wait(0.3); await snap("4-loaded"); OpenBag(false);
        var at = _me.Feet; var cart = _visit.Things.First(t => t.Own == Own.Cart); _me.Face(new Vector3(cart.X, 0, -cart.Y)); await wait(1); GD.PrintErr($"cart: prompt '{_visit.Stands.Prompt}', full {cart.Logs}"); _rig.GoalDist = 9; _rig.Pitch = 30; await wait(1); await snap("5-it-stands");
        _me.Goal = _me.Feet + way * 9; await wait(3.5); _me.Goal = null; await wait(0.5); OpenBag(true); await wait(1); await snap("6-left-behind"); OpenBag(false); _rig.Yaw = Mathf.Atan2(-way.X, -way.Z); _rig.Shoulder = true; OpenBag(true); await wait(1.5); await snap("7-behind-the-shoulder"); OpenBag(false); await wait(0.5); GD.PrintErr($"cart: still behind the shoulder {_rig.Shoulder}"); _rig.Shoulder = false; _me.Goal = at; await Till(() => _me.Feet.DistanceTo(at) < 0.5f, 8); _me.Goal = null; await wait(0.5); await Press("bag:cart:shafts", () => _visit.Bag!.Hauls); GD.PrintErr($"cart: {_visit.Bag!.Cart}, {_visit.Bag.CartWeighs} kg on it, told '{string.Join(" / ", _told)}'");
    }
}
