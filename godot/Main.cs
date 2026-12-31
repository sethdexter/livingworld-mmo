using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
namespace LivingWorld.View;

/// <summary>
/// Where the game starts: it opens the door to the shared lands, or, by its words, goes straight to a server, is one, or checks whether online play works here.
/// </summary>
public partial class Main : Node3D
{
    /// <summary>Simulation metres to Godot: east is +X, north is -Z, up is +Y.</summary>
    public static Vector3 V(Point p, float y = 0) => new((float)p.X, y, (float)-p.Y);

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs(); string? After(string word) => Array.IndexOf(args, word) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;
        Node first = NetCheck.Wanted(args) ? new NetCheck { Name = "Online check" } : HostMain.Wanted(args) ? new HostMain { Name = "Host" } : OnlineMain.Wanted(args) ? new OnlineMain { Name = "Online" } : new OnlineDoor { Name = "Door", Straight = OnlineDoor.Plain };
        if (first is OnlineMain or OnlineDoor) Engine.MaxFps = 60;
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, first);
        if (After("--together") is { } dir) GetTree().Root.CallDeferred(Node.MethodName.AddChild, new DoorRun { Name = "Door run", Dir = dir, Closes = args.Contains("--closes"), Far = args.Contains("--far"), New = args.Contains("--new"), Password = After("--password") ?? "", Join = After("--join") });
        QueueFree();
    }
}
