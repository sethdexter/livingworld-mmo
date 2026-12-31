using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;
using Looks = LivingWorld.Net.Figure;

// Everybody in sight, as a guest of a server. They all come alike and are drawn alike: this does not know who is a player, and so cannot show it.
public partial class OnlineMain
{
    /// <summary>Somebody between two hearings: drawn a little late, so that they glide from where they were to where they are.</summary>
    sealed class Body
    {
        public readonly List<(double At, Seen Is)> Heard = new(); public Seen Is; public Vector3 Shown; public float Facing, Phase; public double Behind; public Train? Train; public bool Placed, Fresh = true; public Treads.Trail Trail;
        /// <summary>What they do now and since when, and what they did before, which gives way to it.</summary>
        public Clip Clip, Before; public float BeforePhase, LastPhase; public double Since = -9;
        /// <summary>A worker's tree or rock, where they stand to it, and how far that has them drawn from where the server has them.</summary>
        public StandingTree? Target; public Vector3 Stands, Off;
        /// <summary>The sawhorse they were last seen sawing at out of doors, and when.</summary>
        public Transform3D Trestle; public double Sawed = double.NegativeInfinity;
    }
    readonly Dictionary<int, Body> _folkSeen = new(); readonly Dictionary<int, double> _going = new(); int _spoke = -1; Moves? _trolls;
    static readonly int[] Worn = Enum.GetValues<Looks>().Select(f => f switch { Looks.Wagon => Crowd.Wagon, Looks.HorseWagon => Crowd.HorseWagon, Looks.Coach => Crowd.Coach, Looks.Wolf or Looks.Boar or >= Looks.Goblin => 0, Looks.Archer or Looks.Longbowman => Crowd.WornOf(nameof(Looks.Townsman)), _ => Crowd.WornOf(f.ToString()) }).ToArray();
    static int WornBy(Looks figure, int seed) => figure is Looks.Archer or Looks.Longbowman ? Crowd.PlainlyWorn(seed) : Worn[(int)figure];
    /// <summary>How long one thing somebody does takes to give way to the next, in seconds.</summary>
    const float Gives = 0.25f;

    /// <summary>For trying it without hands: whoever spoke to us last, which only a player does.</summary>
    Body? Friend => _folkSeen.GetValueOrDefault(_spoke);
    /// <summary>How late somebody this far off is drawn. Those farther off are told of less often, so there is longer to wait for the next word.</summary>
    double LateAt(float far) => Folk.Every(far) * 0.115 + 0.085 + _visit.Unsteady;

    void Hears(Seen s)
    {
        if (!_folkSeen.TryGetValue(s.Id, out var b)) { _folkSeen[s.Id] = b = new Body(); if (_begun) b.Behind = LateAt(Spot(s).DistanceTo(_me.Feet)); } _going.Remove(s.Id);
        // Whoever stood still was not told of again, so they set off now and not from the last word of them.
        if (b.Heard.Count > 0 && b.Heard[^1] is var (at, last) && _time > at + 1.3) b.Heard.Add((_time - (_begun ? Folk.Every(Spot(s).DistanceTo(_me.Feet)) * 0.1 : 0.1), last)); b.Heard.Add((_time, s));
    }
    /// <summary>They are out of sight once what is drawn has come as far as what is known.</summary>
    void Loses(int id) { if (_folkSeen.TryGetValue(id, out var b)) _going[id] = _time + b.Behind; }

    static Vector3 Spot(Seen s) => new(s.X, s.Up, -s.Y);

    /// <summary>The number the wagon they drive themselves is drawn by; the server tells nobody's by it.</summary>
    const int OwnWagon = 70_001;
    Treads.Trail _trail;
    void Everybody(float delta)
    {
        if (_visit.Stands.Along.Riding || _visit.Stands.Doing == Busy.Drive) _trail.Begun = false; else _land.Treads.Goes(ref _trail, _me.Feet, _me.Feet, _crouch || _sneak || Crawling ? 0.45f : Crowd.WalkStride / 2);
        foreach (var (id, at) in _going) if (_time >= at) { if (_folkSeen.Remove(id, out var b)) b.Train?.QueueFree(); _going.Remove(id); }
        _extras.Clear(); _trestles?.Clear(); foreach (var b in _folkSeen.Values) if (b.Heard.Count > 0) Show(b, delta); _trestles?.Upload(); if (_poseArmour > 0) InArmour(); _extras.AddRange(_poseThings); if (_visit.Stands.Doing == Busy.Drive) _extras.Add(new Crowd.Extra(OwnWagon, Look.Commoner, Job.None, _me.Feet + Vector3.Up * 0.02f, _me.Facing, Clip.Idle, 0, Worn: Crowd.Coach, Bare: true)); Wilds(); BowsAndArrows(delta); Bearing(); Torches();
    }

    KitBatch? _trestles;
    /// <summary>A sawyer out of doors has a sawhorse with a log on it before them. It stays while they fetch the next one; under a roof the bench of the house is there already.</summary>
    void Saws(Body b)
    {
        if (b.Is.Does == Does.Saw && b.Is.Hold == Hold.Saw && !_houses.Roofs(b.Shown)) { b.Sawed = _time; b.Trestle = new(new Basis(Vector3.Up, b.Facing - Mathf.Pi / 2), b.Shown + WayOf(b.Facing) * 0.8f); }
        if (_time - b.Sawed > 120) return;
        (_trestles ??= new KitBatch(this, _houses.Kit.Pieces[_houses.Kit.PieceId("sawhorse")].Mesh)).Put(b.Trestle, 1, 2 + 32, Kit.AllBuilt, 2);
    }

    void Show(Body b, float delta)
    {
        // Between the last thing heard before the moment shown and the first after it.
        double late = LateAt((b.Placed ? b.Shown : Spot(b.Heard[0].Is)).DistanceTo(_me.Feet)); b.Behind = Mathf.MoveToward(b.Behind, late, delta * 0.4); double when = _time - b.Behind;
        int past = 0; while (past + 1 < b.Heard.Count && b.Heard[past + 1].At <= when) past++; if (past > 0) b.Heard.RemoveRange(0, past);
        var (t0, a) = b.Heard[0]; var was = b.Shown;
        b.Is = a; b.Shown = Spot(a); b.Facing = a.Facing;
        if (b.Heard.Count > 1 && when > t0) { var (t1, c) = b.Heard[1]; float k = (float)((when - t0) / Math.Max(t1 - t0, 0.001)); b.Shown = Spot(a).Lerp(Spot(c), k); b.Facing = Mathf.LerpAngle(a.Facing, c.Facing, k); if (c.Does < Does.Fray) b.Is = c; }
        AtTheResource(b, delta); if (!b.Placed) { b.Placed = true; was = b.Shown; } int worn = WornBy(b.Is.Figure, b.Is.Seed); bool troll = b.Is.Troll; float went = new Vector2(b.Shown.X - was.X, b.Shown.Z - was.Z).Length();
        if (b.Is.Beast) { ShowBeast(b, went, Math.Max(0, when - t0)); return; }
        var moves = troll ? _trolls ??= Moves.Of("troll") : _folk ??= Moves.Of("human"); double since = Math.Max(0, when - t0), own = b.Is.Id * 0.618034 % 1; Clip clip; float phase;
        float Loop(Clip c, float rest = 0) => (float)((_time / (moves.Length(c) + rest) + own) % 1);
        // A movement done once, then a breath, then again.
        float Again(Clip c, float rest) => Mathf.Min(1, Loop(c, rest) * (moves.Length(c) + rest) / moves.Length(c));
        float Done(Clip c) => (float)Math.Clamp((b.Is.Through + since) / moves.Length(c), 0, 1); float Step(float stride) => (b.Phase = (b.Phase + went / stride) % 1);
        switch (b.Is.Does)
        {
            // In the saddle: with the horse's own steps, and hardly moving while it stands.
            case Does.Stand or Does.Walk or Does.Run or Does.Climb or Does.Creep or Does.Sneak when b.Is.Along.Riding: clip = went > (b.Clip == Clip.RideTrot ? 4.4f : 5f) * delta ? Clip.RideTrot : Clip.Ride; phase = went > 0.2f * delta ? Step(clip == Clip.RideTrot ? Train.HorseTrots : Train.HorseStride) : b.Phase = (b.Phase + delta / 7) % 1; break;
            case Does.Walk or Does.Run when b.Is.Along.ByHand: clip = Clip.Push; phase = Step(Crowd.WalkStride * 0.7f); break;      // a cart by the shafts: short steps, leaning into it
            case Does.Walk when Crowd.Carries(worn, b.Is.Seed): clip = Clip.Carry; phase = Step(1.2f); break;
            case Does.Walk when b.Is.Limps && !troll: clip = Clip.Limp; phase = Step(Crowd.WalkStride * 0.8f); break;
            case Does.Walk when b.Is.Slung.Load != Shouldered.Nothing: clip = Clip.Carry; phase = Step((float)Crowd.PorterStride); break;
            case Does.Stagger: clip = Clip.Limp; phase = Step(Crowd.WalkStride * 0.8f); break;      // drunk: a lurching step, and the whole of them sways (below)
            case Does.Walk: clip = Clip.Walk; phase = Step(troll ? Crowd.StrideOf(b.Is.Seed) * b.Is.Size : Crowd.WalkStride); break;
            case Does.Run: clip = Clip.Run; phase = Step(Crowd.RunStride); break;
            case Does.Climb: clip = Clip.Climb; phase = b.Phase = (b.Phase + Math.Abs(b.Shown.Y - was.Y) / Player.ClimbStride) % 1; break;
            case Does.Fray: clip = Clip.Attack; phase = Again(clip, troll ? 0.9f : 0.55f); break;
            case Does.Guard: clip = Clip.Guard; phase = Loop(clip); break;
            case Does.Strike:
                var arm = b.Is.Arm; if (arm == Arm.None && !troll) arm = Arm.Axe; var (swing, share) = troll ? (Clip.Attack, 1f) : SwingOf(arm);
                clip = swing; phase = (float)Math.Clamp(b.Is.Through + since / (troll ? Combat.TrollSwing : Math.Max(0.1, Combat.Of(arm).Seconds)), 0, 1) * share; break;
            case Does.Reel: clip = Clip.Hit; phase = Done(clip); break;
            case Does.Fall: clip = Clip.Fall; phase = Done(clip); break;
            case Does.Sit: clip = Clip.SitGround; phase = (float)(Time.GetTicksMsec() / 4000.0 % 1); break;
            // What people are at where they stay: by a fire, at their table, on the floor with the children.
            case >= Does.Cook and <= Does.Drink:
                clip = b.Is.Does switch { Does.Cook => Clip.Stir, Does.Eat => Clip.EatGround, Does.Talk => Clip.Talk, Does.Warm => Clip.WarmHands, Does.Play => Clip.Play, Does.Seated => Clip.Sit, Does.Dine => Clip.Eat, Does.Chat => Clip.TalkSeated, _ => Clip.Drink };
                if (b.Is.Does == Does.Seated && Folk.BenchTold(b.Is.Up) == 6) clip = Clip.Drive; phase = Loop(clip); break;
            case Does.Creep: clip = Clip.Creep; phase = Step(0.9f); break;
            case Does.Sneak: clip = Clip.Sneak; phase = Step(0.9f); break;
            case Does.Bound: clip = went > 0.3f * delta ? Clip.BoundWalk : Clip.Bound; phase = clip == Clip.Bound ? Loop(clip) : Step(Crowd.WalkStride * 0.75f); break;      // led off, or standing there
            case Does.Stocks: clip = Clip.Stocks; phase = Loop(clip); break;
            case Does.Sleep: clip = Clip.Sleep; phase = (float)(Time.GetTicksMsec() / 4000.0 % 1); break;
            case Does.Down: clip = Clip.Knockdown; phase = (float)Math.Clamp(b.Is.Through + since / Combat.TrollDown, 0, 1); break;
            default: (clip, phase) = WorkAt(b.Is.Does, _time + own * 7); break;
        }
        if (b.Is.Does is Does.Walk or Does.Stagger or Does.Run or Does.Creep or Does.Sneak && !b.Is.Along.Riding && worn < Crowd.Wagon) _land.Treads.Goes(ref b.Trail, b.Shown, _me.Feet, b.Is.Does == Does.Run ? Crowd.RunStride / 2 : b.Is.Does is Does.Creep or Does.Sneak ? 0.45f : Crowd.WalkStride / 2, troll ? b.Is.Size * 1.5f : 1); else b.Trail.Begun = false;
        if (b.Is.Shows != Palm.Nothing && !b.Is.Along.Riding && b.Is.Does < Does.Strike && b.Is.Does != Does.Sleep) (clip, phase) = (Clip.Serve, 0.5f);
        var bow = b.Is.Arm; float drawn = bow is Arm.Bow or Arm.Longbow ? Draws(b.Is.Id, b.Shown, b.Facing, b.Is.Does == Does.Strike, b.Is.Does == Does.Strike ? phase : 0, (float)Combat.Of(bow).Reach) : 0;
        var has = troll || worn >= Crowd.Wagon ? null : Things.Of(b.Is.Hold, bow, b.Is.Slung, b.Is.Shows, b.Is.Does, drawn, b.Is.Lit, b.Is.Lantern);
        Saws(b); if (clip != b.Clip) { b.Before = b.Clip; b.BeforePhase = b.LastPhase; b.Since = b.Fresh ? -9 : _time; b.Clip = clip; } b.LastPhase = phase; b.Fresh = false;
        if (worn < Crowd.Wagon) b.Train = Follow(b.Train, delta, b.Shown, was, b.Is.Along, b.Facing); float mixed = b.Is.Does >= Does.Strike ? 0 : 1 - (float)(_time - b.Since) / Gives;
        // Drunk: they weave, off their line and turning with it.
        float weave = b.Is.Does == Does.Stagger && !b.Is.Along.Riding ? Mathf.Sin((float)(_time * 2.3 + own * 6)) : 0;
                _extras.Add(new Crowd.Extra(worn >= Crowd.Wagon ? b.Is.Id : b.Is.Seed, Look.Commoner, Job.None, b.Shown + new Vector3(0, 0.02f + (b.Is.Along.Riding ? Saddle : 0), 0) + WayOf(b.Facing + Mathf.Pi / 2) * (0.28f * weave), b.Facing + 0.35f * weave, clip, phase, b.Before, b.BeforePhase, Math.Max(0, mixed), Worn: worn, Size: b.Is.Size, Hooded: b.Is.Hooded, Armour: b.Is.Armour, Limbs: b.Is.Limbs, Lit: b.Is.Lit && !b.Is.Lantern, Has: has, Bare: worn >= Crowd.Wagon ? b.Is.Does == Does.Seated : b.Is.Hold != Hold.None || b.Is.Shows != Palm.Nothing, Bench: b.Is.Does == Does.Seated ? Folk.BenchTold(b.Is.Up) : -1, Load: b.Is.Along.Load)); if (b.Is.Lit) Lights(b.Shown, b.Facing, b.Is.Id, b.Is.Lantern);
    }

    /// <summary>How somebody looks so far into a piece of work: mostly still over the water, with a quick stab now and then.</summary>
    static (Clip Clip, float Phase) WorkAt(Does doing, double gone) => doing switch
    {
        Does.Chop => (Clip.Chop, (float)(gone / Labour.StrokeSeconds % 1)), Does.Mine => (Clip.Mine, (float)(gone / Labour.StrokeSeconds % 1)), Does.Hammer => (Clip.Hammer, (float)(gone / 1.5 % 1)),
        Does.Fork => (Clip.Fork, (float)(gone / 1.6 % 1)), Does.Saw => (Clip.Saw, (float)(gone / 1.6 % 1)), Does.Knead => (Clip.Knead, (float)(gone / 1.5 % 1)), Does.Serve => (Clip.Serve, (float)(gone / 2.5 % 1)),
        Does.Stab when gone % 3.2 > 2.4 => (Clip.Thrust, (float)((gone % 3.2 - 2.4) / 0.8)), Does.Sleep => (Clip.Sleep, (float)(gone / 4 % 1)), Does.Talk => (Clip.Talk, (float)(gone / 4 % 1)), Does.Drink => (Clip.Drink, (float)(gone / 4 % 1)), Does.Eat => (Clip.EatGround, (float)(gone / 4 % 1)), Does.Dine => (Clip.Eat, (float)(gone / 4 % 1)), Does.Sit => (Clip.SitGround, (float)(gone / 4 % 1)), Does.Seated => (Clip.Sit, (float)(gone / 4 % 1)), _ => (Clip.Idle, (float)(gone / 4 % 1)),
    };
}
