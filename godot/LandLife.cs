using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// Daily life that is seen from afar: fires out of doors with their light, and smoke over every chimney where somebody cooks or keeps warm.
public partial class Land
{
    /// <summary>Where whoever is played stands, for the lights that are worth lighting.</summary>
    public Vector3? Walker;
    MultiMeshInstance3D? _smoke; readonly List<OmniLight3D> _fireLights = new();
    const int Puffs = 4, FireLights = 10;
    const string SmokeShader = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled, skip_vertex_transform;
#include ""res://rise.gdshaderinc""
void vertex() {
    float t = fract(TIME * 0.09 + INSTANCE_CUSTOM.x);
    float big = INSTANCE_CUSTOM.z;
    vec3 base = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz; base.y += rise_at(base.xz);
    vec3 wp = base + vec3(sin(t * 5.0 + INSTANCE_CUSTOM.y * 6.28) * 0.35 + t * 1.6, t * 6.0, t * 0.8) * big;
    float s = (0.45 + t * 1.9) * big;
    // Always turned to whoever looks: the middle is carried into the view, and the quad spread out flat there.
    VERTEX = (VIEW_MATRIX * vec4(wp, 1.0)).xyz + vec3(VERTEX.xy * s, 0.0);
    NORMAL = vec3(0.0, 0.0, 1.0);
    COLOR.a = (1.0 - t) * smoothstep(0.0, 0.12, t);
}
void fragment() {
    float d = length(UV - 0.5) * 2.0;
    ALBEDO = vec3(0.6, 0.58, 0.56);
    ALPHA = COLOR.a * 0.75 * smoothstep(1.0, 0.15, d);
}";

    /// <summary>Called with the other props whenever the hour's frame changes.</summary>
    void LifeProps(float size)
    {
        var fires = _frame.Fires;
        foreach (var fire in fires)
        {
            string prop = fire.Cooks ? _kit.Has("fire_cooking") ? "fire_cooking" : "hearth_cauldron" : _kit.Has("fire_open") ? "fire_open" : "campfire"; if (!_kit.Has(prop)) prop = "campfire"; if (!_kit.Has(prop)) continue;
            Prop(prop).Put(At(fire.At, 0), 1, size, Kit.AllBuilt, 2);
        }
        foreach (string prop in new[] { "campfire", "hearth_cauldron", "fire_open", "fire_cooking" }) if (_props.TryGetValue(prop, out var batch)) batch.Upload();
        // Light from the fires nearest to whoever is played. The rest are seen by their smoke.
        var me = Walker is { } feet ? new Point(feet.X, -feet.Z) : fires.Length > 0 ? fires[0].At : default; var near = fires.OrderBy(f => Map.Distance(f.At, me)).Take(FireLights).ToList();
        while (_fireLights.Count < near.Count) { var l = new OmniLight3D { OmniRange = 9, LightColor = new Color(1f, 0.58f, 0.26f), OmniAttenuation = 1.3f, ShadowEnabled = false }; AddChild(l); _fireLights.Add(l); }
        bool dark = _frame.Hour >= 18 || _frame.Hour < 7;
        for (int i = 0; i < _fireLights.Count; i++) { _fireLights[i].Visible = i < near.Count; if (i < near.Count) { _fireLights[i].Position = Rise.Up(Main.V(near[i].At, 0.9f)); _fireLights[i].LightEnergy = dark ? 2.6f : 0.8f; } }

        // Smoke: over each chimney the frame names, and a thinner thread over each fire out of doors.
        var at = new List<(Vector3 At, float Big)>();
        foreach (int i in _frame.Smoke)
        {
            if (i < 0 || i >= _frame.Homes.Length) continue; var h = _frame.Homes[i]; var d = h.Design; double x = (d.Left + d.Wide) * Lots.Cell - 1, z = 1, cos = Math.Cos(h.Place.Facing), sin = Math.Sin(h.Place.Facing);
            at.Add((Main.V(new Point(h.Place.At.X + z * cos - x * sin, h.Place.At.Y + z * sin + x * cos), d.Storeys * Lots.Storey + Lots.RoofRise + 1.2f), 1f));
        }
        foreach (var fire in fires) at.Add((Main.V(fire.At, 0.8f), 0.55f));
        if (_smoke == null)
        {
            var mat = new ShaderMaterial { Shader = new Shader { Code = SmokeShader } };
            _smoke = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = new Vector2(1, 1), Material = mat } }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16 };
            _smoke.CustomAabb = new Aabb(new Vector3(-20000, -100, -20000), new Vector3(40000, 400, 40000));
            AddChild(_smoke);
        }
        var mm = _smoke.Multimesh; if (mm.InstanceCount < at.Count * Puffs) { mm.InstanceCount = 0; mm.InstanceCount = Math.Max(64, at.Count * Puffs * 2); }
        mm.VisibleInstanceCount = at.Count * Puffs;
        for (int i = 0; i < at.Count; i++) for (int k = 0; k < Puffs; k++)
        {
            mm.SetInstanceTransform(i * Puffs + k, new Transform3D(Basis.Identity, at[i].At));
            mm.SetInstanceCustomData(i * Puffs + k, new Color((k + (i * 0.37f) % 1) / Puffs, (i * 0.61f) % 1, at[i].Big, 0));
        }
    }
}
