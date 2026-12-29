using Godot;
using System;
namespace LivingWorld.View;

/// <summary>
/// Every key of walking, steering and fighting, in one place for playing alone and with others: what a settings page
/// will change, and what a controller will be laid over. The pages' own letters are still read where the pages are.
/// </summary>
public static class Keys
{
    public static Key Forward = Key.W, Back = Key.S, Left = Key.A, Right = Key.D;
    public static Key ForwardToo = Key.Up, BackToo = Key.Down, LeftToo = Key.Left, RightToo = Key.Right;
    public static Key Run = Key.Shift, RunOn = Key.Quoteleft, RunOnToo = Key.Numlock;
    public static Key TurnLeft = Key.Q, TurnRight = Key.E;
    public static Key Use = Key.F, Strike = Key.V, Spring = Key.Space, Guard = Key.Ctrl, Arm = Key.G;
    /// <summary>Kept for walking softly, which is not built yet.</summary>
    public static Key Softly = Key.None;

    public static bool Down(Key key) => key != Key.None && Input.IsKeyPressed(key);

    /// <summary>Which way the walking keys lean: right and forward, each from -1 to 1.</summary>
    public static Vector2 Lean()
    {
        var keys = Vector2.Zero;
        if (Down(Forward) || Down(ForwardToo)) keys.Y += 1;
        if (Down(Back) || Down(BackToo)) keys.Y -= 1;
        if (Down(Right) || Down(RightToo)) keys.X += 1;
        if (Down(Left) || Down(LeftToo)) keys.X -= 1;
        return keys;
    }

    /// <summary>Where the keys send the feet over the ground, by the way the camera looks. Running on goes forward until any walking key is touched.</summary>
    public static Vector3 Wish(float yaw, Vector2 lean, ref bool runOn)
    {
        if (lean != Vector2.Zero) runOn = false; else if (runOn) lean = new Vector2(0, 1);
        return (new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)) * lean.X + new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw)) * lean.Y).Normalized();
    }

    /// <summary>The spot of ground under the pointer, at the height of somebody's feet.</summary>
    public static Vector3? Ground(Camera3D cam, Vector2 mouse, float height)
    {
        Vector3 from = cam.ProjectRayOrigin(mouse), way = cam.ProjectRayNormal(mouse);
        return way.Y < -0.001f ? from + way * ((height - from.Y) / way.Y) : null;
    }

    /// <summary>
    /// Which way the pointer's own line runs, as an angle on the map from somebody to a spot twenty metres out along it. For a view from low
    /// down, where the ground under the pointer may be sky, or lie between the eye and whoever looks.
    /// </summary>
    public static float? Along(Camera3D cam, Vector2 mouse, Vector3 feet)
    {
        Vector3 from = cam.ProjectRayOrigin(mouse), way = cam.ProjectRayNormal(mouse); var flat = new Vector2(way.X, way.Z); if (flat.LengthSquared() < 0.0001f) return null;
        flat = flat.Normalized() * 20; return Mathf.Atan2(-(from.Z + flat.Y - feet.Z), from.X + flat.X - feet.X);
    }

    /// <summary>Which way the pointer lies from somebody, as an angle on the map, if it is far enough from them to say.</summary>
    public static float? Toward(Camera3D cam, Vector2 mouse, Vector3 feet)
    {
        if (Ground(cam, mouse, feet.Y + 1) is not { } hit) return null; float dx = hit.X - feet.X, dz = hit.Z - feet.Z;
        return dx * dx + dz * dz < 0.09f ? null : Mathf.Atan2(-dz, dx);
    }
}
