using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// The doors of homes, inns, chapels, barns and sawmills: each leaf hangs on its own hinge, stands as the land says, and is something to bump into while it is shut.
public partial class Houses
{
    /// <summary>How far a leaf turns from shut to open, in degrees, and how much of that it goes in a second.</summary>
    public const float Wide = 100, Swings = 2.8f;
    /// <summary>A door opens by itself, to the eye, for one of the land this near its middle, and moves at all only so near the player.</summary>
    const float PassesWithin = 1.1f, SwingsWithin = 60;
    const int NoDoor = int.MinValue;
    /// <summary>Whether the door of a building stands open, by its key. Null when nobody tells: then every door stands ajar and lets everybody by.</summary>
    public Func<int, bool>? DoorOpen;
    /// <summary>Where whoever else is about stands just now. The people of the land open doors for themselves and shut them again.</summary>
    public readonly List<Vector3> Passers = new();
    readonly Dictionary<int, float> _swung = new();

    /// <summary>Whether somebody is in a doorway.</summary>
    public bool Passes(Vector3 door) { foreach (var p in Passers) { float x = p.X - door.X, z = p.Z - door.Z; if (x * x + z * z < PassesWithin * PassesWithin) return true; } return false; }
    static bool Right(in Placed leaf) => leaf.Turn > Mathf.Pi / 2;
    /// <summary>The way a leaf hangs when it is shut. The kit has a plank door 35 degrees open, and a barn's two leaves 50 each.</summary>
    float ShutAt(in Placed leaf) => _kit.Pieces[leaf.Piece].Name == "door_plank" ? leaf.Turn + Mathf.DegToRad(35) : leaf.Turn + Mathf.DegToRad(Right(leaf) ? -50 : 50);

    void Hang(ref Home home, int key)
    {
        home.Key = NoDoor; home.Leaves = Array.Empty<Placed>(); foreach (var p in home.Up) if (_kit.Pieces[p.Piece].Leaf) { home.Leaves = home.Up.Where(q => _kit.Pieces[q.Piece].Leaf).ToArray(); break; }
        if (home.Leaves.Length == 0) return; home.Key = key; var first = home.Leaves[0]; bool plank = _kit.Pieces[first.Piece].Name == "door_plank"; home.Along = ShutAt(first);
        home.Doorway = first.At + new Basis(Vector3.Up, home.Along) * new Vector3(plank ? 0.5f : 0.9f, 0, 0);
    }
    bool Shut(in Home home) => home.Key != NoDoor && DoorOpen != null && !DoorOpen(home.Key);
    /// <summary>What a house's walls were made for: its pieces, and whether its door is shut.</summary>
    int Solidity(in Home home) => home.Version * 2 + (Shut(home) ? 1 : 0);
    /// <summary>A wall from corner to corner, to be bumped into from either side.</summary>
    public static void Barrier(List<Vector3> walls, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => walls.AddRange(new[] { a, b, c, a, c, d, a, c, b, a, d, c });

    /// <summary>Turns the doors near the player toward where they should be, and draws every leaf again if one has moved.</summary>
    void Swing(float delta, bool redraw)
    {
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i]; if (home.Key == NoDoor || !home.Near || DoorOpen == null) continue; var door = home.Xf * home.Doorway;
            bool close = _player is { } feet && new Vector2(door.X - feet.X, door.Z - feet.Z).LengthSquared() < SwingsWithin * SwingsWithin; float goal = DoorOpen(home.Key) || close && Passes(door) ? 1 : 0, was = _swung.GetValueOrDefault(home.Key); if (was == goal) continue;
            _swung[home.Key] = close ? Mathf.MoveToward(was, goal, delta * Swings) : goal; redraw = true;
        }
        if (!redraw) return; var used = new HashSet<int>(); _locks.Clear();
        for (int i = 0; i < _pieces.Length; i++) if (_kit.Pieces[i].Leaf) { _pieces[i].Clear(); used.Add(i); }
        for (int i = 0; i < _count; i++)
        {
            ref var home = ref _homes[i]; if (!home.Near) continue; float open = home.Key == NoDoor || DoorOpen == null ? 35 / Wide : _swung.GetValueOrDefault(home.Key), upTo = i == _cutHome ? _cut : Kit.AllBuilt;
            if (home.Locked && home.Leaves.Length > 0 && home.Leaves[0] is var hung) _locks.Put(home.Xf, home.Seed, home.Plan.Size, upTo, home.LightsAt, hung.At, ShutAt(hung) + Mathf.DegToRad(open * Wide) * (Right(hung) ? 1 : -1));
            foreach (var leaf in home.Leaves) _pieces[leaf.Piece].Put(home.Xf, home.Seed, home.Plan.Size, upTo, home.LightsAt, leaf.At, ShutAt(leaf) + Mathf.DegToRad(open * Wide) * (Right(leaf) ? 1 : -1));
        }
        foreach (int i in used) _pieces[i].Upload(); _locks.Upload();
    }
}
