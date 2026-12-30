using Godot;
using System;
namespace LivingWorld.View;

/// <summary>The camera, the weather and the light. A fixed angled view of about 50 degrees, and a steeper tactical one.</summary>
public partial class Rig : Node3D
{
    public Camera3D Cam = null!;
    DirectionalLight3D _sun = null!;
    Godot.Environment _env = null!;
    GpuParticles3D _rain = null!, _flakes = null!; bool _snows;
    QuadMesh _drop = null!, _flake = null!;

    /// <summary>Where the camera is heading. It glides there.</summary>
    public Vector3 Goal;
    public float GoalDist = 420; float _yaw = 0.5f; float? _yawGoal;
    /// <summary>Which way it looks. Turned by hand while it glides round, it carries on from there.</summary>
    public float Yaw { get => _yaw; set { _yawGoal += value - _yaw; _yaw = value; } }
    /// <summary>Glide round to look that way.</summary>
    public void TurnTo(float yaw) => _yawGoal = yaw;
    public bool Tactical;
    /// <summary>True while the camera follows the player on foot: the keys then walk the player and not the camera.</summary>
    public bool OnFoot;
    /// <summary>True to keep what it follows in the middle even when tilted low, and not look up over it.</summary>
    public bool Level;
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
        // In winter flakes come down in its stead, slowly and drifting.
        _flakes = new GpuParticles3D
        {
            Amount = 3000, Lifetime = 9, Preprocess = 9, LocalCoords = true, VisibilityAabb = new Aabb(new Vector3(-80, -40, -80), new Vector3(160, 80, 160)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(60, 2, 60), Direction = new Vector3(0.25f, -1, 0.1f), Spread = 14, InitialVelocityMin = 2.4f, InitialVelocityMax = 4.2f, Gravity = Vector3.Zero, ScaleMin = 0.6f, ScaleMax = 1.5f },
            DrawPass1 = _flake = new QuadMesh { Size = Vector2.One * 0.07f, Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0.86f, 0.9f, 0.96f, 0.85f), BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, AlbedoTexture = new GradientTexture2D { Width = 16, Height = 16, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0), Gradient = new Gradient { Offsets = new[] { 0f, 0.55f, 1f }, Colors = new[] { Colors.White, Colors.White, new Color(1, 1, 1, 0) } } } } },
        };
        AddChild(_flakes);
        Jump(Vector3.Zero, 420, 0.5f, false);
    }

    /// <summary>Glide to a place.</summary>
    public void Fly(Vector3 to, float dist) { Goal = to; GoalDist = dist; }

    /// <summary>Cut straight to a view.</summary>
    public void Jump(Vector3 to, float dist, float yaw, bool tactical)
    {
        Goal = _target = to; GoalDist = Dist = dist; _yawGoal = null; Yaw = yaw; Tactical = tactical; _pitch = tactical ? 78 : Pitch; Shoulder = false; _near = 0;
        Place();
    }

    /// <summary>How steeply the camera looks down, in degrees. Low down, the hills stand up against the sky.</summary>
    public float Pitch = 50;
    public void Tilt(float by) => Pitch = Mathf.Clamp(Pitch + by, 10, 75);

    /// <summary>How far back the camera may go, and how far its goal may wander: least x, most x, least z, most z.</summary>
    public float MaxDist = 9000;
    public Vector4 Bounds = new(-6000, 9500, -15000, 6000);
    /// <summary>The view from behind the shoulder, which the wheel comes down to on foot once the angled view is at its nearest. A trial.</summary>
    public bool Shoulder; float _near;
    /// <summary>How far down the view from behind the shoulder looks, in degrees: the mouse sets it.</summary>
    public float ShoulderPitch = 10; public void Look(float by) => ShoulderPitch = Mathf.Clamp(ShoulderPitch + by, -40, 65);
    const float ShoulderBack = 2.8f;
    public void Zoom(float factor)
    {
        if (Shoulder) { if (factor > 1) Shoulder = false; return; }
        if (OnFoot && factor < 1 && GoalDist <= 9.01f) { Shoulder = true; return; }
        GoalDist = Mathf.Clamp(GoalDist * factor, OnFoot ? 9 : 22, OnFoot ? 160 : MaxDist);
    }

    /// <summary>
    /// From behind the shoulder the pointer steers the view: out beyond the middle of the screen it comes round to that side, faster the nearer
    /// the edge. Across is -1 at the left edge and 1 at the right.
    /// </summary>
    public void Steer(float across, float dt) { if (Shoulder && Mathf.Abs(across) is > SteersBeyond and <= 1) Yaw -= Mathf.Sign(across) * (Mathf.Abs(across) - SteersBeyond) / (1 - SteersBeyond) * SteersAt * dt; }
    const float SteersBeyond = 0.5f, SteersAt = 1.4f;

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
        if (_yawGoal is { } to) { _yaw = Mathf.LerpAngle(_yaw, to, ease); if (Mathf.Abs(Mathf.AngleDifference(_yaw, to)) < 0.002f) _yawGoal = null; }
        if (!OnFoot) Shoulder = false;
        Dist = Mathf.Lerp(Dist, Shoulder ? ShoulderBack : GoalDist, ease);
        _pitch = Mathf.Lerp(_pitch, Shoulder ? ShoulderPitch : Tactical ? 78 : Pitch, ease);
        _near = Mathf.Lerp(_near, Shoulder ? 1 : 0, ease);
        Place();
    }

    /// <summary>Raised when the player steers the camera by hand, which stops it following anyone.</summary>
    public Action? Moved;

    void Place()
    {
        // It stands over the hill it looks at. The goal itself stays on the flat, as everything does.
        Lift = Rise.At(_target); var over = _target + new Vector3(0, Lift, 0);
        // Where a hillside would come between, it looks over that from higher up.
        float least = 0; for (int i = 1; i <= 12; i++) { float off = Dist * i / 12f; least = Mathf.Max(least, Mathf.Atan2(Rise.At(_target.X + Mathf.Sin(Yaw) * off, _target.Z + Mathf.Cos(Yaw) * off) + Mathf.Min(1.5f, 0.3f + off * 0.1f) - over.Y, off)); }
        float pitch = Mathf.Clamp(Mathf.Max(Mathf.DegToRad(_pitch), least + 0.06f), 0, 1.45f);
        // Behind the shoulder the mouse alone says how high it looks, up into the sky too: so near, no hillside comes between.
        pitch = Mathf.Lerp(pitch, Mathf.DegToRad(_pitch), _near); var back = new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(Yaw) * Mathf.Cos(pitch)); 
        // Behind the shoulder the eye sits above and to the right of whoever is followed, and comes forward rather than look through a wall. Walls stand on the flat, so that is where it is looked for.
        var eye = _target + (Vector3.Up * 0.5f + new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw)) * 0.55f) * _near; float dist = Dist;
        if (_near > 0.5f && IsInsideTree())
        {
            var ray = PhysicsRayQueryParameters3D.Create(eye, eye + back * (Dist + 0.3f)); ray.CollisionMask = Kit.WallLayer;
            if (GetWorld3D().DirectSpaceState.IntersectRay(ray) is { Count: > 0 } met) dist = Mathf.Max(0.3f, eye.DistanceTo((Vector3)met["position"]) - 0.3f);
        }
        Cam.Position = eye + new Vector3(0, Lift, 0) + back * dist; if (_near > 0.5f) Cam.Position = new Vector3(Cam.Position.X, Mathf.Max(Cam.Position.Y, Rise.At(Cam.Position) + 0.3f), Cam.Position.Z);
        // Tilted low, it also looks up from what it follows, so that far mountains come into sight over it.
        float up = Level ? 0 : Mathf.Max(0, 0.5f - pitch) * 0.55f * (1 - _near), look = pitch - up; Cam.Basis = Basis.LookingAt(-new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(look), Mathf.Sin(look), Mathf.Cos(Yaw) * Mathf.Cos(look)), Vector3.Up);
        Cam.Fov = Mathf.Lerp(28, 50, _near);
        Cam.Near = Mathf.Lerp(Mathf.Max(0.5f, Dist * 0.08f), 0.1f, _near);
        Cam.Far = Dist * 7 + 4000;
        _env.FogDensity = 0.08f / Mathf.Max(Dist, 40 * _near) * Mathf.Lerp(0.3f, 1, Mathf.Clamp((pitch - 0.2f) / 0.35f, 0, 1));
        _sun.DirectionalShadowMaxDistance = Mathf.Clamp(Dist * 2.6f, 120, 6000);
        _sun.ShadowEnabled = Dist < 3200;
        float box = Mathf.Clamp(Dist / 110f, 0.3f, 6);
        bool falls = Dist < 700 && _raining > 0.02f; _rain.Visible = falls && !_snows; _flakes.Visible = falls && _snows; _flakes.Position = over + new Vector3(0, 20 * box, 0); _flakes.Scale = Vector3.One * box; _flake.Size = Vector2.One * Mathf.Lerp(0.09f, 0.28f, Mathf.Clamp(Dist / 150f, 0, 1)); _flakes.AmountRatio = Mathf.Clamp(_raining, 0.15f, 1);
        _rain.Position = over + new Vector3(0, 26 * box, 0);
        _rain.Scale = Vector3.One * box;
        // Seen from close by, the same streaks would be as long as a person is tall: draw them finer and fewer.
        float close = Mathf.Clamp(Dist / 150f, 0, 1);
        _drop.Size = new Vector2(Mathf.Lerp(0.012f, 0.05f, close), Mathf.Lerp(0.3f, 1.5f, close));
        _rain.AmountRatio = Mathf.Lerp(0.3f, 1, close) * Mathf.Min(1, _raining); _rain.Rotation = new Vector3(0, 0, _storm * 0.35f);
    }

    static readonly Color SkyDay = new(0.38f, 0.41f, 0.46f), SkyNight = new(0.02f, 0.026f, 0.045f), SkyDusk = new(0.3f, 0.24f, 0.3f);
    static readonly Color SunDay = new(0.95f, 0.93f, 0.9f), Moon = new(0.45f, 0.55f, 0.9f), SunLow = new(0.95f, 0.66f, 0.52f);
    static readonly Color AmbientDay = new(0.6f, 0.62f, 0.67f), AmbientNight = new(0.24f, 0.3f, 0.52f), AmbientNear = new(0.42f, 0.5f, 0.66f);

    float _raining = 1, _cloud = 1, _storm, _flash;
    /// <summary>What the sky does, each from 0 to 1, and how bright a flash of lightning is just now. Until somebody says, it is overcast and rains.</summary>
    public void Weathered(float raining, float cloud, float storm, float flash, bool snows = false)
    {
        _snows = snows; _raining = raining; _cloud = cloud; _storm = storm; _flash = flash;
        ((StandardMaterial3D)_drop.Material).AlbedoColor = new Color(0.72f, 0.78f, 0.9f, 0.14f + 0.16f * storm);
    }
    static readonly Color SkyClear = new(0.42f, 0.56f, 0.74f), SunClear = new(1f, 0.93f, 0.78f), SkyStorm = new(0.13f, 0.15f, 0.19f);

    /// <summary>Sets the light for an hour of the day. Under cloud days are grey and nights are blue; under a clear sky the sun is warm and throws hard shadows, and a storm darkens the day. Whoever is on foot has eyes used to the dark.</summary>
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
        float clear = (1 - _cloud) * Day; sky = sky.Lerp(SkyClear, clear).Lerp(SkyStorm, _storm * Day * 0.85f).Lerp(Colors.White, _flash * 0.6f);
        _env.BackgroundColor = sky; _env.FogLightColor = sky.Lerp(SkyDay, clear * 0.7f); _sun.LightColor = _sun.LightColor.Lerp(SunClear, clear * 0.8f);
        _sun.LightEnergy *= (1 + 0.55f * clear) * (1 - 0.6f * _storm * Day); _env.AmbientLightEnergy = _env.AmbientLightEnergy * (1 - 0.35f * _storm * Day) + 2.2f * _flash;
    }
}
