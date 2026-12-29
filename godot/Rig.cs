using Godot;
using System;
namespace LivingWorld.View;

/// <summary>The camera, the weather and the light. A fixed angled view of about 50 degrees, and a steeper tactical one.</summary>
public partial class Rig : Node3D
{
    public Camera3D Cam = null!;
    DirectionalLight3D _sun = null!;
    Godot.Environment _env = null!;
    GpuParticles3D _rain = null!;
    QuadMesh _drop = null!;

    /// <summary>Where the camera is heading. It glides there.</summary>
    public Vector3 Goal;
    public float GoalDist = 420, Yaw = 0.5f;
    public bool Tactical;
    /// <summary>True while the camera follows the player on foot: the keys then walk the player and not the camera.</summary>
    public bool OnFoot;
    public float Dist { get; private set; } = 420;
    /// <summary>1 in daylight, 0 at night.</summary>
    public float Day { get; private set; } = 1;
    Vector3 _target;
    float _pitch = 50;
    /// <summary>How far the camera has been raised for the hill under what it looks at.</summary>
    public float Lift { get; private set; }
    /// <summary>Where the eye is as the rules reckon, with the hills left out.</summary>
    public Vector3 Eye => Cam.GlobalPosition - new Vector3(0, Lift, 0);

    public override void _Ready()
    {
        Cam = new Camera3D { Fov = 28 };
        AddChild(Cam);
        _sun = new DirectionalLight3D { ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, ShadowOpacity = 0.8f, ShadowBlur = 1.5f };
        AddChild(_sun);
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.05f,
            GlowEnabled = true, GlowIntensity = 0.9f, GlowStrength = 1.1f, GlowBloom = 0.03f, GlowHdrThreshold = 0.95f,
            FogEnabled = true, FogSunScatter = 0.05f,
            SsaoEnabled = true,
            AdjustmentEnabled = true, AdjustmentContrast = 1.08f, AdjustmentSaturation = 0.95f,
        };
        AddChild(new WorldEnvironment { Environment = _env });

        // Rain, always. It falls in a box that follows the camera's target and grows with the zoom.
        _rain = new GpuParticles3D
        {
            Amount = 3600, Lifetime = 0.75, Preprocess = 1, LocalCoords = true,
            VisibilityAabb = new Aabb(new Vector3(-80, -40, -80), new Vector3(160, 80, 160)),
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(70, 1, 70),
                Direction = new Vector3(0.1f, -1, 0.04f), Spread = 2, InitialVelocityMin = 42, InitialVelocityMax = 50, Gravity = Vector3.Zero,
            },
            DrawPass1 = _drop = new QuadMesh
            {
                Size = new Vector2(0.05f, 1.5f),
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoColor = new Color(0.72f, 0.78f, 0.9f, 0.14f), BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                },
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_rain);
        Jump(Vector3.Zero, 420, 0.5f, false);
    }

    /// <summary>Glide to a place.</summary>
    public void Fly(Vector3 to, float dist) { Goal = to; GoalDist = dist; }

    /// <summary>Cut straight to a view.</summary>
    public void Jump(Vector3 to, float dist, float yaw, bool tactical)
    {
        Goal = _target = to; GoalDist = Dist = dist; Yaw = yaw; Tactical = tactical; _pitch = tactical ? 78 : Pitch;
        Place();
    }

    /// <summary>How steeply the camera looks down, in degrees. Low down, the hills stand up against the sky.</summary>
    public float Pitch = 50;
    public void Tilt(float by) => Pitch = Mathf.Clamp(Pitch + by, 10, 75);

    /// <summary>How far back the camera may go, and how far its goal may wander: least x, most x, least z, most z.</summary>
    public float MaxDist = 9000;
    public Vector4 Bounds = new(-6000, 9500, -15000, 6000);
    public void Zoom(float factor) => GoalDist = Mathf.Clamp(GoalDist * factor, OnFoot ? 9 : 22, OnFoot ? 160 : MaxDist);

    public void Pan(Vector2 screen)
    {
        var right = new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw));
        var ahead = new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw));
        Goal += (right * screen.X + ahead * screen.Y) * Dist;
        Goal = new Vector3(Mathf.Clamp(Goal.X, Bounds.X, Bounds.Y), 0, Mathf.Clamp(Goal.Z, Bounds.Z, Bounds.W));
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var move = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y += 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
        if (move != Vector2.Zero && !OnFoot) { Pan(move.Normalized() * dt * 0.9f); Moved?.Invoke(); }
        if (Input.IsKeyPressed(Key.Q)) Yaw += dt * 1.3f;
        if (Input.IsKeyPressed(Key.E)) Yaw -= dt * 1.3f;

        float ease = 1 - Mathf.Exp(-8 * dt);
        _target = _target.Lerp(Goal, ease);
        Dist = Mathf.Lerp(Dist, GoalDist, ease);
        _pitch = Mathf.Lerp(_pitch, Tactical ? 78 : Pitch, ease);
        Place();
    }

    /// <summary>Raised when the player steers the camera by hand, which stops it following anyone.</summary>
    public Action? Moved;

    void Place()
    {
        // It stands over the hill it looks at. The goal itself stays on the flat, as everything does.
        Lift = Rise.At(_target); var over = _target + new Vector3(0, Lift, 0);
        // Where a hillside would come between, it looks over that from higher up.
        float least = 0; for (int i = 1; i <= 12; i++) { float off = Dist * i / 12f; least = Mathf.Max(least, Mathf.Atan2(Rise.At(_target.X + Mathf.Sin(Yaw) * off, _target.Z + Mathf.Cos(Yaw) * off) + 1.5f - over.Y, off)); }
        float pitch = Mathf.Clamp(Mathf.Max(Mathf.DegToRad(_pitch), least + 0.06f), 0, 1.45f); var back = new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(Yaw) * Mathf.Cos(pitch)); Cam.Position = over + back * Dist;
        // Tilted low, it also looks up from what it follows, so that far mountains come into sight over it.
        float up = Mathf.Max(0, 0.5f - pitch) * 0.55f, look = pitch - up; Cam.Basis = Basis.LookingAt(-new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(look), Mathf.Sin(look), Mathf.Cos(Yaw) * Mathf.Cos(look)), Vector3.Up);
        Cam.Near = Mathf.Max(0.5f, Dist * 0.08f);
        Cam.Far = Dist * 7 + 4000;
        _env.FogDensity = 0.08f / Dist * Mathf.Lerp(0.3f, 1, Mathf.Clamp((pitch - 0.2f) / 0.35f, 0, 1));
        _sun.DirectionalShadowMaxDistance = Mathf.Clamp(Dist * 2.6f, 120, 6000);
        _sun.ShadowEnabled = Dist < 3200;
        float box = Mathf.Clamp(Dist / 110f, 0.3f, 6);
        _rain.Visible = Dist < 700;
        _rain.Position = over + new Vector3(0, 26 * box, 0);
        _rain.Scale = Vector3.One * box;
        // Seen from close by, the same streaks would be as long as a person is tall: draw them finer and fewer.
        float close = Mathf.Clamp(Dist / 150f, 0, 1);
        _drop.Size = new Vector2(Mathf.Lerp(0.012f, 0.05f, close), Mathf.Lerp(0.3f, 1.5f, close));
        _rain.AmountRatio = Mathf.Lerp(0.3f, 1, close);
    }

    static readonly Color SkyDay = new(0.38f, 0.41f, 0.46f), SkyNight = new(0.02f, 0.026f, 0.045f), SkyDusk = new(0.3f, 0.24f, 0.3f);
    static readonly Color SunDay = new(0.95f, 0.93f, 0.9f), Moon = new(0.45f, 0.55f, 0.9f), SunLow = new(0.95f, 0.66f, 0.52f);
    static readonly Color AmbientDay = new(0.6f, 0.62f, 0.67f), AmbientNight = new(0.24f, 0.3f, 0.52f), AmbientNear = new(0.42f, 0.5f, 0.66f);

    /// <summary>Sets the light for an hour of the day. It is always overcast, so days are grey and nights are blue. Whoever is on foot has eyes used to the dark.</summary>
    public void SetTime(float hour)
    {
        hour %= 24;
        Day = Pal.Smooth(5.2f, 7.6f, hour) * (1 - Pal.Smooth(17.6f, 20.4f, hour));
        float low = Mathf.Max(0, 1 - Mathf.Abs(hour - 18.6f) / 1.9f) + Mathf.Max(0, 1 - Mathf.Abs(hour - 6.3f) / 1.5f);
        var sky = SkyNight.Lerp(SkyDay, Day).Lerp(SkyDusk, low * 0.3f);
        _env.BackgroundColor = sky;
        _env.FogLightColor = sky;
        _env.AmbientLightColor = (OnFoot ? AmbientNear : AmbientNight).Lerp(AmbientDay, Day);
        _env.AmbientLightEnergy = Mathf.Lerp(OnFoot ? 1.5f : 0.55f, 0.58f, Day);
        _sun.LightColor = Moon.Lerp(SunDay, Day).Lerp(SunLow, low * 0.35f);
        _sun.LightEnergy = Mathf.Lerp(0.3f, 0.66f, Day);
        float across = Mathf.Clamp((hour - 6) / 12f, 0, 1);
        float height = Mathf.Lerp(55, Mathf.Lerp(26, 64, Mathf.Sin(Mathf.Pi * across)), Day), side = Mathf.Lerp(35, Mathf.Lerp(-75, 75, across), Day);
        _sun.RotationDegrees = new Vector3(-height, side, 0);
    }
}
