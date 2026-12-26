using Godot;
using LivingWorld.Net;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// Says whether playing online works on this computer, without a window and in about a minute: "--headless -- --net-check [folder]". The
/// folder is where its small land is written meanwhile; left out, that is the place for passing files. It ends with 0 if all is well.
/// </summary>
public partial class NetCheck : Node3D
{
    Task<bool>? _runs;
    public static bool Wanted(string[] args) => args.Contains("--net-check");

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs(); int i = Array.IndexOf(args, "--net-check"); string dir = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[i + 1] : System.IO.Path.GetTempPath();
        _runs = Task.Run(() => SelfCheck.Run(dir, Console.WriteLine));
    }
    public override void _Process(double delta)
    {
        if (_runs is not { IsCompleted: true }) return; if (_runs.Exception is { } e) Console.WriteLine("online check FAILED: " + e.GetBaseException().Message); GetTree().Quit(_runs.IsFaulted || !_runs.Result ? 1 : 0); _runs = null;
    }
}
