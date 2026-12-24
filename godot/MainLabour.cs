using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Text.Json;
namespace LivingWorld.View;

// The player's working life: felling, quarrying, sawing, dressing stone, and selling at the market. The rules and
// every number are in the simulation library (Trades.cs); this part finds what is within reach, plays the strokes
// and tells the panels. One key does it all: F works at whatever is nearest, or opens the stall the player stands at.
public partial class Main
{
    Gather _gather = null!;
    /// <summary>The player as the world knows them: pack, purse and practice.</summary>
    Settler _settler = null!;
    /// <summary>True while building pieces cost nothing: for trying a design out before gathering for it.</summary>
    bool _free;

    enum Toil { None, Fell, Quarry, Saw, Dress }
    Toil _toil;
    Gather.Standing? _workedOn;
    /// <summary>How far through the stroke in hand, from 0 to 1, how many have landed, and what the work has made so far.</summary>
    float _stroke;
    int _strokes, _made;
    bool _struck;
    /// <summary>
    /// The blow that ended the work is still followed through: the movement, how many turns of it go to a stroke, how
    /// fast the stroke runs and how many seconds of it are left. The tool stays in the hand until it is done.
    /// </summary>
    (Clip Clip, int Turns, float Rate)? _swing;
    float _swingLeft;
    /// <summary>True while a blow is landing, which is when the work may end with the swing still in the air.</summary>
    bool _landing;

    /// <summary>What the F key would do where the player stands.</summary>
    enum Use { Nothing, Fell, Quarry, Saw, Dress, Trade, Town }
    Use _use;
    Gather.Standing? _useOn;
    Vector3 _useAt;
    int _useStall = -1;

    /// <summary>The market stall being traded at, or -1, and the two stallholders found there.</summary>
    int _stall = -1;
    Offer? _wood, _ore;

    int _packShown = -1, _packKept = -1, _dayKnown = -1;
    double _keepAt;

    const string SettlerIn = "user://settler.json";
    /// <summary>How near a tree's trunk, a bench or a stall's counter the player must stand to use it, in metres.</summary>
    const float ToolReach = 1.4f, BenchReach = 2.3f, StallReach = 3.4f;

    sealed class Kept
    {
        public long Coins { get; set; }
        public int[] Carries { get; set; } = Array.Empty<int>();
        public int[] Practice { get; set; } = Array.Empty<int>();
        public bool FreeBuilding { get; set; }
        /// <summary>Out of a hundred. A file from before wounds were kept has none, and its settler is whole.</summary>
        public int Health { get; set; } = 100;
        public CareerRecord? Career { get; set; }
        public GearRecord? Gear { get; set; }
    }

    /// <summary>
    /// Brings the player into the world: with what they had last time in an ordinary game, or with a newcomer's
    /// bundle of planks and blocks. Also stands the two work yards.
    /// </summary>
    void Settle()
    {
        Kept? kept = null;
        if (_keeps && FileAccess.FileExists(SettlerIn))
        {
            try { kept = JsonSerializer.Deserialize<Kept>(FileAccess.GetFileAsString(SettlerIn)); }
            catch (Exception e) { GD.PrintErr($"What the player carried last time could not be read back: {e.Message}"); }
        }
        _settler = _maker.World.Settle(Math.Max(0, kept?.Coins ?? 0));
        if (kept != null)
        {
            // Read with care: a file changed by hand cannot give a pack more than it can hold.
            for (int i = 0; i < Labour.Kinds && i < (kept.Carries?.Length ?? 0); i++) _settler.Take((Stuff)i, kept.Carries![i]);
            for (int i = 0; i < Labour.Callings && i < (kept.Practice?.Length ?? 0); i++) _settler.Learn((Calling)i, kept.Practice![i]);
            _free = kept.FreeBuilding;
            _settler.Restore(kept.Health);
            _settler.Career.Restore(kept.Career, _maker.World.Day);
            _settler.Restore(kept.Gear);
        }
        else
        {
            _settler.Take(Stuff.Plank, Labour.StartPlanks);
            _settler.Take(Stuff.Block, Labour.StartBlocks);
        }
        _packKept = _settler.Version;

        // The sawyers' yard at the edge of the woods, and the masons' yard by the old quarry.
        var wood = V(Map.WoodYard);
        foreach (var (piece, x, z, turns) in new[]
        {
            ("workbench", -0.5f, 4.5f, 0), ("sawhorse", -3f, -1f, 2), ("sawhorse", -3.5f, 2f, 1), ("log_pile", 2.5f, -3.5f, 0), ("log_pile", 3.5f, 0.5f, 2),
            ("cart", 4.5f, 4.5f, 5), ("lantern_post", -6f, 4.5f, 0), ("notice_board", -6f, -4f, 2), ("barrel", 1.5f, 5.5f, 0), ("crate", -2f, 5.5f, 1),
            ("plank_stack", -0.5f, -4.5f, 1), ("plank_stack", 0f, 1.5f, 0),
        }) _built.PutCommon(piece, wood.X + x, wood.Z + z, turns);
        var stone = V(Map.QuarryYard);
        foreach (var (piece, x, z, turns) in new[]
        {
            ("workbench", 0.5f, -4.5f, 0), ("mason_bench", -3f, -1f, 2), ("mason_bench", -3f, 2.5f, 2), ("stone_pile", 3f, -1.5f, 1), ("stone_pile", 3.5f, 2f, 0),
            ("cart", -5f, 5f, 3), ("lantern_post", 5.5f, -5f, 0), ("crate", 2f, -5f, 0), ("barrel", 5f, 4.5f, 0),
            ("block_stack", 0.5f, 4.5f, 0), ("block_stack", 0.5f, 0.5f, 1), ("ore_lump", 2.5f, 5.5f, 0),
        }) _built.PutCommon(piece, stone.X + x, stone.Z + z, turns);

        SettleTown();

        // The chapel's graveyard, on the side its tower is: three rows of stones and crosses that look the way the chapel does.
        if (TownPlan.Landmarks.FirstOrDefault(m => m.Plan == "chapel") is { Plan: not null } chapel)
        {
            float yaw = (float)chapel.Facing + Mathf.Pi / 2;
            var ground = new Transform3D(new Basis(Vector3.Up, yaw), V(chapel.At));
            int turns = Mathf.RoundToInt(Mathf.RadToDeg(yaw) / 45);
            for (int row = 0; row < GraveRows; row++)
                for (int n = 0; n < Graves / GraveRows; n++)
                {
                    var at = ground * new Vector3(-8.6f - 1.8f * n, 0, -1.2f + 2.4f * row);
                    _built.PutCommon((row + n * 2) % 5 == 0 ? "grave_cross" : "gravestone", at.X, at.Z, turns);
                }
            var lamp = ground * new Vector3(-7.4f, 0, 5.4f);
            _built.PutCommon("lantern_post", lamp.X, lamp.Z, turns);
        }
    }

    /// <summary>How many graves the chapel's yard starts with, and in how many rows.</summary>
    const int Graves = 12, GraveRows = 3;

    /// <summary>Writes down what the player carries, if it has changed. Only in an ordinary game.</summary>
    void KeepSettler()
    {
        if (!_keeps || (_settler.Version == _packKept && _free == _freeKept)) return;
        int version = _settler.Version; bool free = _free;
        // Someone struck down comes round with a wound: if the game is closed while they lie there, that is how they are found next time.
        string words = JsonSerializer.Serialize(new Kept { Coins = _settler.Coins, Carries = _settler.Carries.ToArray(), Practice = _settler.Practice.ToArray(), FreeBuilding = free, Health = _settler.Health > 0 ? _settler.Health : Combat.WakesWith, Career = _settler.Career.Record(_frame.Day), Gear = _settler.RecordGear() });
        // Only a file that was written whole counts as kept: a failed write is tried again, and the old file stays as it was.
        if (Built.WriteWhole(SettlerIn, words)) { _packKept = version; _freeKept = free; }
        else if (!_saveFailed) { _saveFailed = true; GD.PrintErr("What the player carries could not be saved."); }
    }
    bool _freeKept, _saveFailed;

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && _settler != null) KeepSettler();
    }

    /// <summary>Call every frame. Plays the work in hand, finds what F would do, and keeps the panels and the saved pack up to date.</summary>
    void Toiling(float delta)
    {
        if (_walking)
        {
            var feet = _player.Feet;
            if (_stall >= 0 && (_building || StallNear(feet, StallReach + 2.5f) != _stall)) CloseTrade();       // walked off
            bool away = _building || Wish().LengthSquared() > 0.001f || _player.Goal != null;
            if (_toil != Toil.None)
            {
                if (away) StopWork(null);
                else Stroke(delta);
            }
            else if (_swing is { } swing)
            {
                // The work is done and its last blow is followed through. Walking off cuts it short.
                _stroke += delta * swing.Rate;
                if (away || (_swingLeft -= delta) <= 0) PutAway();
                else _player.Work(swing.Clip, Shown(swing.Turns));
            }
            Towning(delta, feet, away);
            LookAbout(feet);
        }
        if (_settler.Version != _packShown)
        {
            _packShown = _settler.Version;
            _hud.SetPack(_walking ? _settler : null);
            _hud.SetPrice(_built.Part, _settler, _free);
        }
        if (_time >= _keepAt) { _keepAt = _time + 3; KeepSettler(); }
        // An open stall is looked at again every second, so its prices are the day's and never yesterday's.
        if (_stall >= 0 && _time >= _tradeSeenAt + 1) ShowTrade(wait: false);
    }
    double _tradeSeenAt;

    /// <summary>Works out what the F key would do here, and says so at the foot of the screen.</summary>
    void LookAbout(Vector3 feet)
    {
        _use = Use.Nothing; _useOn = null;
        if (_toil != Toil.None) { _hud.SetPrompt(Doing()); return; }
        if (_task != null) { _hud.SetPrompt($"{_task.Doing}  ·  walk away to stop"); return; }
        if (_building || _stall >= 0 || _page != "" || !_player.OnGround) { _hud.SetPrompt(null); return; }
        string? prompt = null;
        int stall = StallNear(feet, StallReach);
        if (stall >= 0) { _use = Use.Trade; _useStall = stall; prompt = "F  trade at this stall"; }
        else if (TownHere(feet) is { } here) { _use = Use.Town; prompt = here; }
        else if (_built.Station(feet, BenchReach, "sawhorse", "workbench") is { } saw)
        {
            _use = Use.Saw; _useAt = saw;
            prompt = _settler.Has(Stuff.Log) > 0 ? $"F  saw your {Labour.Count(Stuff.Log, _settler.Has(Stuff.Log))} into planks" : "A place to saw. Bring logs here to make planks of them.";
        }
        else if (_built.Station(feet, BenchReach, "mason_bench") is { } bench)
        {
            _use = Use.Dress; _useAt = bench;
            prompt = _settler.Has(Stuff.Stone) > 0 ? $"F  dress your {_settler.Has(Stuff.Stone)} stone into blocks" : "A mason's bench. Bring rough stone here to dress it into blocks.";
        }
        else if (_gather.Nearest(feet, ToolReach) is { } thing)
        {
            _useOn = thing; _useAt = thing.At;
            if (thing.IsTree) { _use = Use.Fell; prompt = $"F  fell this {thing.Name}  ·  {Labour.Count(Stuff.Log, Labour.LogsIn(thing.Size))}"; }
            else { _use = Use.Quarry; int loads = _gather.LoadsLeft(thing); prompt = $"F  quarry this {thing.Name}  ·  {loads} {(loads == 1 ? "load" : "loads")} of stone left"; }
        }
        _hud.SetPrompt(prompt);
    }

    string Doing() => _toil switch
    {
        Toil.Fell when _workedOn is { } tree => $"Felling the {tree.Name}  ·  stroke {Math.Min(_strokes + 1, Labour.StrokesToFell(tree.Size))} of {Labour.StrokesToFell(tree.Size)}  ·  walk away to stop",
        Toil.Quarry => "Quarrying  ·  walk away to stop",
        Toil.Saw => $"Sawing  ·  {Labour.Count(Stuff.Log, _settler.Has(Stuff.Log))} to go  ·  walk away to stop",
        Toil.Dress => $"Dressing stone  ·  {_settler.Has(Stuff.Stone)} to go  ·  walk away to stop",
        _ => "",
    };

    /// <summary>The F key: work at what is nearest, open the stall, or stop what is being done.</summary>
    void UseNearest()
    {
        if (!_walking || _building || _down >= 0) return;
        if (_stall >= 0) { CloseTrade(); return; }
        if (_toil != Toil.None) { StopWork(null); return; }
        if (_task != null) { StopTask(); return; }
        if (_page != "") { ClosePage(); return; }
        LookAbout(_player.Feet);        // where the player stands at this moment, not where they stood a frame ago
        switch (_use)
        {
            case Use.Trade: OpenTrade(_useStall); break;
            case Use.Town: UseTown(); break;
            case Use.Fell:
                if (_settler.RoomFor(Stuff.Log) < 1) _hud.Flash("Your pack is full."); else Begin(Toil.Fell);
                break;
            case Use.Quarry:
                if (_settler.RoomFor(Stuff.Stone) < Labour.StonePerLoad) _hud.Flash("Your pack is full."); else Begin(Toil.Quarry);
                break;
            case Use.Saw:
                if (_settler.Has(Stuff.Log) == 0) _hud.Flash("You have no logs to saw. Fell a tree, or buy timber at the market."); else Begin(Toil.Saw);
                break;
            case Use.Dress:
                if (_settler.Has(Stuff.Stone) == 0) _hud.Flash("You have no rough stone. Quarry a rock over the east bridge."); else Begin(Toil.Dress);
                break;
        }
    }

    void Begin(Toil toil)
    {
        if (_arm != Arm.None) TakeUp(Arm.None, false);       // hands are for one thing at a time
        _toil = toil; _workedOn = _useOn;
        _stroke = 0; _strokes = 0; _made = 0; _struck = false; _swing = null;
        _player.Goal = null;
        _player.Face(_useAt);
        _player.Held = toil switch { Toil.Fell => Tool.Axe, Toil.Quarry => Tool.Pick, Toil.Dress => Tool.Hammer, _ => Tool.Saw };
    }

    /// <summary>Ends the work. If it is the blow just landed that ended it, the swing is seen through before the tool is put away.</summary>
    void StopWork(string? say)
    {
        _toil = Toil.None; _workedOn = null;
        if (!_landing) PutAway();
        if (say != null) _hud.Flash(say);
    }

    void PutAway()
    {
        _swing = null;
        _player.Rest();
        _player.Held = Tool.None;
    }

    /// <summary>How far through its movement the body is shown, for a stroke that takes so many turns of it.</summary>
    float Shown(int turns) => turns == 1 ? Mathf.Min(_stroke, 1) : _stroke * turns % 1;

    /// <summary>How long a movement that goes round is carried on after the blow that ended the work, in seconds.</summary>
    const float FollowThrough = 0.25f;

    /// <summary>
    /// Moves the work on by one frame. The body goes through the art's movement for the work, and something happens
    /// when the blow lands: the axe and the pick where their movements say, the saw and the hammer part way through a piece.
    /// </summary>
    void Stroke(float delta)
    {
        var calling = _toil is Toil.Fell or Toil.Quarry ? Calling.Resources : Calling.Infrastructure;
        float seconds = _toil switch { Toil.Saw => Labour.SawSeconds, Toil.Dress => Labour.DressSeconds, _ => Labour.StrokeSeconds };
        float rate = Labour.Quicker(_settler.Level(calling)) * (_toil == Toil.Saw ? 1 : _settler.Keenness(ToolOf(_toil))) / seconds;
        // A frame that took very long counts as a short one, so that a hitch cannot swallow a blow or two.
        _stroke += Mathf.Min(delta, 0.25f) * rate;
        // One swing of the axe or the pick to a stroke. A log takes two pushes and pulls of the saw, a block two turns of
        // the hammer, and the block is done at the first blow of the second turn.
        var (clip, turns, lands) = _toil switch
        {
            Toil.Fell => (Clip.Chop, 1, Moves.HitAt(Clip.Chop)),
            Toil.Quarry => (Clip.Mine, 1, Moves.HitAt(Clip.Mine)),
            Toil.Saw => (Clip.Saw, 2, 0.62f),
            _ => (Clip.Hammer, 2, (1 + Moves.HitAt(Clip.Hammer)) / 2),
        };
        _player.Work(clip, Shown(turns));
        if (!_struck && _stroke >= lands)
        {
            _struck = true;
            _landing = true;
            Land();
            _landing = false;
            // If this blow ended the work, the swing is still seen through: to its end if it is done once, a moment more if it goes round.
            if (_toil == Toil.None)
            {
                _swing = (clip, turns, rate);
                _swingLeft = turns == 1 ? (1 - Mathf.Min(_stroke, 1)) / rate : FollowThrough;
            }
        }
        if (_stroke >= 1 && _toil != Toil.None) { _stroke -= 1; _struck = false; }
    }

    static Gear ToolOf(Toil toil) => toil switch { Toil.Fell => Gear.Axe, Toil.Quarry => Gear.Pick, _ => Gear.Hammer };

    /// <summary>The stroke lands.</summary>
    void Land()
    {
        int day = _frame.Day;
        if (_toil != Toil.Saw && _settler.Stroke(ToolOf(_toil))) _hud.Flash($"Your {Upkeep.Names[(int)ToolOf(_toil)]} has gone dull. J shows your gear.");
        switch (_toil)
        {
            case Toil.Fell when _workedOn is { } tree:
            {
                if (tree.Down) { StopWork(null); break; }
                if (++_strokes < Labour.StrokesToFell(tree.Size)) break;
                int logs = _gather.Fell(tree, _player.Feet, day), took = _settler.Take(Stuff.Log, logs);
                string up = Learn(Calling.Resources, Labour.FellPractice);
                StopWork((took < logs ? $"{Labour.Count(Stuff.Log, took)}. Your pack is full, so the rest is left lying." : $"{Labour.Count(Stuff.Log, took)}.") + up);
                break;
            }
            case Toil.Quarry when _workedOn is { } rock:
            {
                if (rock.Down) { StopWork("This rock is worked out."); break; }
                if (++_strokes < Labour.StrokesPerLoad) break;
                _strokes = 0;
                var (stone, ore) = _gather.Quarry(rock, day);
                int got = _settler.Take(Stuff.Stone, stone);
                bool lump = ore && _settler.Take(Stuff.Ore, 1) == 1;
                _made += got;
                string up = Learn(Calling.Resources, Labour.QuarryPractice);
                string so = $"{_made} stone.";
                if (got < stone || _settler.RoomFor(Stuff.Stone) < Labour.StonePerLoad) StopWork(so + " Your pack is full." + up);
                else if (rock.Down) StopWork(so + " This rock is worked out." + up);
                else if (lump || up != "") _hud.Flash((lump ? "A lump of ore in the stone." : "") + up);
                break;
            }
            case Toil.Saw:
            {
                if (!_settler.Saw()) { StopWork(null); break; }
                _made += Labour.PlanksPerLog;
                string up = Learn(Calling.Infrastructure, Labour.SawPractice);
                if (_settler.Has(Stuff.Log) == 0) StopWork($"{Labour.Count(Stuff.Plank, _made)} sawn." + up);
                else if (up != "") _hud.Flash(up.Trim());
                break;
            }
            case Toil.Dress:
            {
                if (!_settler.Dress()) { StopWork(null); break; }
                _made += Labour.BlocksPerStone;
                string up = Learn(Calling.Infrastructure, Labour.DressPractice);
                if (_settler.Has(Stuff.Stone) == 0) StopWork($"{Labour.Count(Stuff.Block, _made)} dressed." + up);
                else if (up != "") _hud.Flash(up.Trim());
                break;
            }
            default: StopWork(null); break;
        }
    }

    /// <summary>Adds practice. Returns words to add to what the player is told, if it brought a new level.</summary>
    string Learn(Calling calling, int practice) =>
        _settler.Learn(calling, practice) ? $"  {Labour.CallingNames[(int)calling]} is now level {_settler.Level(calling)}: the work goes quicker." : "";

    // ---- the market ----

    /// <summary>The stall whose counter someone stands at, or -1. Stalls are numbered round the square as the scenery builds them.</summary>
    static int StallNear(Vector3 feet, float within)
    {
        for (int n = 0; n < Scenery.Stalls; n++)
        {
            var front = V(Scenery.StallFront(n));
            float dx = front.X - feet.X, dz = front.Z - feet.Z;
            if (dx * dx + dz * dz < within * within) return n;
        }
        return -1;
    }

    void OpenTrade(int stall)
    {
        if (_skip != null) return;      // days are passing: the simulation holds its lock until they are done
        ClosePage();
        _stall = stall;
        Follow(-1);
        ShowTrade();
    }

    /// <param name="wait">Whether to wait for the simulation if it is in the middle of an hour. Without waiting, the panel is left as it is until the next look.</param>
    void ShowTrade(bool wait = true)
    {
        if (!System.Threading.Monitor.TryEnter(_gate, wait ? System.Threading.Timeout.Infinite : 0)) return;
        try
        {
            _wood = _maker.World.OfferAt(Good.Wood, _stall);
            _ore = _maker.World.OfferAt(Good.Ore, _stall);
        }
        finally { System.Threading.Monitor.Exit(_gate); }
        _tradeSeenAt = _time;
        _hud.SetTrade(_wood, _ore, _settler);
    }

    void CloseTrade() { _stall = -1; _hud.HideTrade(); }

    /// <summary>A button of the stall panel: "sell:Log:1", "sell:Plank:all", "buy:Log:5" or "close".</summary>
    void Trade(string order)
    {
        if (order == "close") { CloseTrade(); return; }
        var words = order.Split(':');
        if (_stall < 0 || _skip != null || words.Length != 3 || !Enum.TryParse<Stuff>(words[1], out var what)) return;
        int units = words[2] == "all" ? int.MaxValue : int.Parse(words[2]);
        if ((World.GoodOf(what) == Good.Ore ? _ore : _wood) is not { } keeper) return;
        string said;
        lock (_gate)
        {
            // The panel may have been open a while: nothing changes hands unless the offer on it still stands.
            if (!_maker.World.StillStands(keeper)) said = $"{keeper.Name}'s stall is not as it was. Look again.";
            else if (words[0] == "sell")
            {
                var (n, paid) = _maker.World.SellTo(_settler, keeper.Seller, what, units);
                said = n > 0 ? $"Sold {Labour.Count(what, n * World.Bundle(what))} to {keeper.Name} for {paid:N0} coins." : $"{keeper.Name} will not take that today.";
            }
            else
            {
                var (n, cost) = _maker.World.BuyFrom(_settler, keeper.Seller, what, units);
                said = n > 0 ? $"Bought {Labour.Count(what, n)} from {keeper.Name} for {cost:N0} coins." : "That cannot be bought just now.";
            }
        }
        _hud.Flash(said);
        ShowTrade();
    }

    // ---- building with what is in the pack ----

    /// <summary>Puts up the piece in hand, using the planks and blocks it takes unless building is free.</summary>
    void PutPiece()
    {
        var part = _built.Part;
        if (part != null && !_free && !_settler.CanPutUp(part))
        {
            _hud.Flash($"{part.Label} takes {Takes(part)}, and you carry {Labour.Count(Stuff.Plank, _settler.Has(Stuff.Plank))} and {Labour.Count(Stuff.Block, _settler.Has(Stuff.Block))}.");
            return;
        }
        bool paid = !_free;
        if (_built.Put(paid))
        {
            if (paid && part != null)
            {
                _settler.PutUp(part);
                string up = Learn(Calling.Infrastructure, Labour.BuildPractice);
                if (up != "") _hud.Flash(up.Trim());
            }
            Keep();
        }
        else if (_built.Problem is { } why) _hud.Flash(why);
    }

    /// <summary>What comes down goes back in the pack, if it was paid for when it went up.</summary>
    void Reclaim((BuildPart Part, bool Paid)? down)
    {
        if (down is not { } piece) return;
        if (piece.Paid) _settler.TakeDown(piece.Part);
        Keep();
    }

    static string Takes(BuildPart part) => part.Planks > 0 && part.Blocks > 0 ? $"{Labour.Count(Stuff.Plank, part.Planks)} and {Labour.Count(Stuff.Block, part.Blocks)}"
        : part.Planks > 0 ? Labour.Count(Stuff.Plank, part.Planks) : Labour.Count(Stuff.Block, part.Blocks);

    /// <summary>
    /// Whether someone can be set down at a spot: not on a house of the town and not in its wall. Used when stepping
    /// down from the view above, which for now puts the player where they are looking.
    /// </summary>
    bool CanStandAt(Vector3 spot)
    {
        var p = new Point(spot.X, -spot.Z);
        return !_houses.OnPlot(p, 8) && TownPlan.LandmarkAt(p) == null && Math.Abs(TownPlan.Radius(p) - TownPlan.WallAt(Math.Atan2(p.Y, p.X))) > 7 && TownPlan.Radius(p) > 6;
    }
}
