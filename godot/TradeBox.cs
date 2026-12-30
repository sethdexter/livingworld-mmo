using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

/// <summary>
/// The trade box: what you give on the left, what you get on the right, and one button to agree. It is the same window for a villager, a
/// stall and another player, on a server and in a land played alone. It is handed a <see cref="Box"/> and calls <see cref="Say"/> with what
/// the player did ("put:ware:count", "lift:ware:count", "want:pledge", "coins:count", "even", "clear", "shake:stamp"); it knows none of the rules.
/// </summary>
public partial class TradeBox : VBoxContainer
{
    public const float Wide = 560; const float Side = 272, Tall = 270;
    public Action<string>? Say;

    static readonly Color Dim = new(0.78f, 0.71f, 0.59f), Gold = new(0.89f, 0.66f, 0.34f), Agreed = new(0.62f, 0.76f, 0.45f), Plain = new(0.88f, 0.83f, 0.73f);
    sealed class Row { public Control All = null!; public Label Name = null!, Worth = null!; public LineEdit Count = null!; public Button Less = null!, More = null!, Every = null!; public long Most, Want, Told; public ulong At; public string Does = ""; }
    readonly Dictionary<string, Row> _rows = new(); readonly Dictionary<string, Button> _pledges = new(); string _kinds = ""; int _stamp;
    readonly VBoxContainer[] _sides = new VBoxContainer[2]; readonly ScrollContainer[] _scrolls = new ScrollContainer[2]; readonly Label[] _heads = new Label[2]; Label _wants = null!, _says = null!, _you = null!, _they = null!; Button _even = null!, _clear = null!, _shake = null!;

    public TradeBox()
    {
        AddThemeConstantOverride("separation", 8); var both = new HBoxContainer(); both.AddThemeConstantOverride("separation", 16); AddChild(both);
        for (int i = 0; i < 2; i++)
        {
            var half = new VBoxContainer { CustomMinimumSize = new Vector2(Side, 0) }; both.AddChild(half); half.AddChild(_heads[i] = new Label()); _heads[i].AddThemeColorOverride("font_color", Gold); half.AddChild(new HSeparator());
            _scrolls[i] = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(Side, 60) }; half.AddChild(_scrolls[i]);
            _sides[i] = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; _sides[i].AddThemeConstantOverride("separation", 5); _scrolls[i].AddChild(_sides[i]);
        }
        AddChild(new HSeparator()); AddChild(_says = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Wide - 20, 0) });
        var last = new HBoxContainer(); last.AddThemeConstantOverride("separation", 10); AddChild(last);
        _shake = Knob("Agree", () => Say?.Invoke($"shake:{_stamp}")); _shake.CustomMinimumSize = new Vector2(130, 0); _even = Knob("Make it even with coins", () => Say?.Invoke("even")); _clear = Knob("Take it all back", () => Say?.Invoke("clear"));
        last.AddChild(_shake); last.AddChild(_even); last.AddChild(_clear); last.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill }); last.AddChild(_you = new Label()); last.AddChild(_they = new Label());
    }

    static Button Knob(string text, Action press) { var b = new Button { Text = text, FocusMode = FocusModeEnum.None }; b.Pressed += press; return b; }

    /// <summary>Shows the box as it stands. Rows are kept while the goods are the same, so that no button moves from under the mouse.</summary>
    public void Lay(Box box)
    {
        string kinds = $"{box.Take}|{string.Join(",", box.Yours.Select(g => (int)g.What))}|{string.Join(",", box.Theirs.Select(g => (int)g.What))}|{string.Join(",", box.Pledges.Select(p => p.Id))}";
        if (kinds != _kinds)
        {
            _kinds = kinds; var had = _rows.ToDictionary(r => r.Key, r => r.Value); _rows.Clear(); _pledges.Clear(); foreach (var side in _sides) foreach (var c in side.GetChildren()) { side.RemoveChild(c); c.QueueFree(); }
            Add(0, "coins", "coins", !box.Named, had); foreach (var p in box.Pledges) if (p.Yours) Pledge(p); foreach (var g in box.Yours) if (g.Have > 0) Add(0, $"put:{(int)g.What}", Large(Realm.Named(g.What)), true, had);
            Add(1, "theirs", "coins", box.Take, had); foreach (var p in box.Pledges) if (!p.Yours) Pledge(p); foreach (var g in box.Theirs) Add(1, $"lift:{(int)g.What}", Large(Realm.Named(g.What)), box.Take, had);
            _sides[0].AddChild(_wants = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(150, 0) }); _wants.AddThemeFontSizeOverride("font_size", 13); _wants.AddThemeColorOverride("font_color", Dim);
        }
        foreach (var p in box.Pledges) if (_pledges.TryGetValue(p.Id, out var at)) { at.Text = p.Put ? "✓" : p.Yours ? "do it" : "take it"; at.GetNode<Label>("../Words/Name").AddThemeColorOverride("font_color", p.Put ? Gold : Plain); }
        _heads[0].Text = "You give"; _heads[1].Text = "You get"; _stamp = box.Stamp;
        string money = box.InKind ? "Goods put by" : "Coins"; _even.Text = box.InKind ? "Make it even with goods" : "Make it even with coins"; Set("coins", money, $"you have {box.Purse:N0}", box.Coins, box.Purse); foreach (var g in box.Yours) Set($"put:{(int)g.What}", $"{Realm.Counted(g.Have, g.What)}", g.Worth, g.Put, g.Have);
        var wants = box.Yours.Where(g => g.Have == 0).Select(g => $"{Realm.Named(g.What)} ({g.Worth})").ToArray(); _wants.Text = wants.Length == 0 ? "" : $"They would also take {string.Join(", ", wants)}."; _wants.Visible = wants.Length > 0;
        Set("theirs", money, box.TheirPurse >= 0 ? $"they have {box.TheirPurse:N0}" : "", box.TheirCoins, box.TheirPurse >= 0 ? box.TheirPurse : 1_000_000); foreach (var g in box.Theirs) Set($"lift:{(int)g.What}", box.Take ? $"{Realm.Counted(g.Have, g.What)}" : Large(Realm.Named(g.What)), box.Take ? g.Worth : "", g.Put, g.Have);
        _says.Text = box.Says; _shake.Disabled = !box.Can; _even.Visible = !box.Named && box.Take; _even.Disabled = !box.Even; _clear.Disabled = box.Coins == 0 && box.TheirCoins == 0 && !box.Yours.Any(g => g.Put > 0) && !(box.Take && box.Theirs.Any(g => g.Put > 0)) && !box.Pledges.Any(p => p.Put);
        void Lamp(Label l, bool on, string who) { l.Text = on ? $"{who} agree" : ""; l.AddThemeColorOverride("font_color", Agreed); } Lamp(_you, box.Shook, "You"); Lamp(_they, box.TheyShook, "They");
        for (int i = 0; i < 2; i++) { float tall = Mathf.Clamp(_sides[i].GetCombinedMinimumSize().Y, 60, Tall); if (Mathf.Abs(_scrolls[i].CustomMinimumSize.Y - tall) > 0.5f) _scrolls[i].CustomMinimumSize = new Vector2(Side, tall); }
    }

    /// <summary>What is agreed to or not: work, a bed, something made to order.</summary>
    void Pledge(Pledge p)
    {
        var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", 4); _sides[p.Yours ? 0 : 1].AddChild(line);
        var words = new VBoxContainer { Name = "Words", SizeFlagsHorizontal = SizeFlags.ExpandFill }; words.AddThemeConstantOverride("separation", -4); line.AddChild(words);
        words.AddChild(new Label { Name = "Name", Text = Large(p.Name), AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(150, 0) }); var worth = new Label { Text = p.Worth, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(150, 0) }; worth.AddThemeFontSizeOverride("font_size", 12); worth.AddThemeColorOverride("font_color", Dim); words.AddChild(worth);
        var knob = Knob("", () => Say?.Invoke($"want:{p.Id}")); knob.CustomMinimumSize = new Vector2(70, 0); knob.SizeFlagsVertical = SizeFlags.ShrinkCenter; line.AddChild(knob); _pledges[p.Id] = knob;
    }

    static string Large(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    void Add(int side, string does, string name, bool mine, Dictionary<string, Row> had)
    {
        var r = new Row { Does = does }; if (had.TryGetValue(does, out var was)) (r.Want, r.Told, r.At) = (was.Want, was.Told, was.At); _rows[does] = r;
        var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", 4); r.All = line; _sides[side].AddChild(line);
        var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; words.AddThemeConstantOverride("separation", -4); var pic = does is "coins" or "theirs" ? RealmHud.Pic("coins") : int.TryParse(does.Split(':')[^1], out int ware) ? RealmHud.Pic((Ware)ware) : null; if (pic != null) line.AddChild(new TextureRect { Texture = pic, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(28, 28), MouseFilter = MouseFilterEnum.Ignore });
        line.AddChild(words); words.AddChild(r.Name = new Label { Text = name }); words.AddChild(r.Worth = new Label { ClipText = true, CustomMinimumSize = new Vector2(90, 0) }); r.Worth.AddThemeFontSizeOverride("font_size", 12); r.Worth.AddThemeColorOverride("font_color", Dim);
        long Step() => Input.IsKeyPressed(Key.Shift) ? 10 : 1;
        line.AddChild(r.Less = Knob("−", () => Ask(r, r.Want - Step()))); line.AddChild(r.Count = new LineEdit { CustomMinimumSize = new Vector2(40, 0), Alignment = HorizontalAlignment.Right, FocusMode = FocusModeEnum.Click, MaxLength = 7, ContextMenuEnabled = false }); line.AddChild(r.More = Knob("+", () => Ask(r, r.Want + Step()))); line.AddChild(r.Every = Knob("all", () => Ask(r, r.Most)));
        foreach (var b in new[] { r.Less, r.More, r.Every }) b.Visible = mine; r.Count.Editable = mine; if (does is "coins" or "theirs") r.Every.Visible = false;
        void Typed() { if (long.TryParse(r.Count.Text.Replace(",", "").Trim(), out long n)) Ask(r, n); else r.Count.Text = r.Want.ToString(); }
        r.Count.TextSubmitted += _ => { Typed(); r.Count.ReleaseFocus(); }; r.Count.FocusExited += () => { if (r.Count.Editable) Typed(); };
    }
    /// <summary>Asks for so many. It is shown at once, and put right by what comes back.</summary>
    void Ask(Row r, long n)
    {
        n = Math.Clamp(n, 0, r.Most); if (n == r.Want) { r.Count.Text = n.ToString(); return; } r.Want = n; r.At = Time.GetTicksMsec(); r.Count.Text = n.ToString();
        Say?.Invoke(r.Does == "coins" ? $"coins:{n}" : r.Does == "theirs" ? $"coins:{-n}" : $"{r.Does}:{n}");
    }
    void Set(string does, string name, string worth, long put, long most)
    {
        if (!_rows.TryGetValue(does, out var r)) return; r.Most = most; r.Told = put; r.Name.Text = name; r.Worth.Text = worth; r.Worth.Visible = worth != "";
        // What was asked for a moment ago may still be on its way: an older answer does not take it back.
        if (put == r.Want || Time.GetTicksMsec() > r.At + 1000) { r.Want = put; if (!r.Count.HasFocus()) r.Count.Text = put.ToString(); }
        r.Less.Disabled = r.Want <= 0; r.More.Disabled = r.Every.Disabled = r.Want >= most; r.Name.AddThemeColorOverride("font_color", put > 0 ? Gold : Plain);
    }
}
