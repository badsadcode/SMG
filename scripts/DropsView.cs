using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>Draws the drop zones and the dropship. The ship is BadMotor's: its engines tilt, its fans spin, the legs fold and the ramp opens at the joints it came with.</summary>
public partial class DropsView : Node3D
{
    readonly Drops drops = null!; readonly Terrain land = null!; readonly List<(ShaderMaterial Mark, OmniLight3D[] Lamps, StandardMaterial3D Bulb)> zones = new();
    readonly Node3D ship = null!, lean = new(); readonly Node3D[] engines = new Node3D[4], fans = new Node3D[4], legs = new Node3D[4]; readonly Vector3[] legAt = new Vector3[4]; readonly Node3D ramp = null!, turret = null!;
    readonly MeshInstance3D[] jets = new MeshInstance3D[4]; readonly OmniLight3D[] glow = new OmniLight3D[2]; readonly SpotLight3D beam = null!; readonly GpuParticles3D dust = null!, smoke = null!;
    readonly AudioStreamPlayer3D roar = null!, hiss = null!; float time, tilt = 1.2f, thrust; bool open;
    static readonly Color Amber = new(1f, 0.58f, 0.14f), Cyan = new(0.35f, 0.9f, 1f);

    public DropsView() { }
    public DropsView(Drops d, Terrain t, Func<int, ShaderMaterial> lying)
    {
        drops = d; land = t;
        foreach (var z in d.Zones)
        {
            var mark = lying(2); AddChild(new MeshInstance3D { Position = z.Pos, Mesh = new PlaneMesh { Size = Vector2.One * Zone.Radius * 2.1f, SubdivideWidth = 47, SubdivideDepth = 47, Material = mark }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-13, -12, -13, 26, 24, 26) });
            var bulb = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }; var lamps = new OmniLight3D[4];
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.Pi / 4 + i * Mathf.Pi / 2; Vector3 p = t.Snap(z.Pos + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * Zone.Radius);
                AddChild(new MeshInstance3D { Position = p, Mesh = Post }); AddChild(new MeshInstance3D { Position = p + Vector3.Up * 1.36f, Mesh = new SphereMesh { Radius = 0.13f, Height = 0.26f, RadialSegments = 12, Rings = 6 }, MaterialOverride = bulb, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                AddChild(lamps[i] = new OmniLight3D { Position = p + Vector3.Up * 1.7f, OmniRange = 6, DistanceFadeEnabled = true, DistanceFadeBegin = 90 });
            }
            zones.Add((mark, lamps, bulb));
        }

        AddChild(ship = new Node3D { Visible = false }); ship.AddChild(lean); lean.Position = Vector3.Up * 2; var model = GD.Load<PackedScene>("res://assets/ships/dropship.glb").Instantiate<Node3D>(); model.Position = Vector3.Down * 2; lean.AddChild(model);
        foreach (var n in model.FindChildren("*", "", true, false).ToList()) if (n is AnimationPlayer or CollisionObject3D && IsInstanceValid(n)) { n.GetParent().RemoveChild(n); n.Free(); }
        foreach (MeshInstance3D m in model.FindChildren("*", "MeshInstance3D", true, false)) for (int i = 0; i < m.Mesh.GetSurfaceCount(); i++) if (m.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D { ResourceName: "LightGlow" } hot) { hot.EmissionEnabled = true; hot.Emission = new Color(1f, 0.55f, 0.2f); hot.EmissionEnergyMultiplier = 5; }
        Node3D Part(string name) => (Node3D)model.FindChild(name, true, false); string[] ids = { "FL", "FR", "RL", "RR" }; ramp = Part("Ramp"); turret = Part("Turret");
        var flame = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/jet.gdshader") };
        for (int i = 0; i < 4; i++)
        {
            engines[i] = Part("Engine_" + ids[i]); fans[i] = Part("Fan_" + ids[i]); legs[i] = Part("Leg_" + ids[i]); legAt[i] = legs[i].Position;
            engines[i].AddChild(jets[i] = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.62f, BottomRadius = 0.3f, Height = 1, RadialSegments = 24, Rings = 6, CapTop = false, CapBottom = false }, MaterialOverride = flame, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        for (int i = 0; i < 2; i++) lean.AddChild(glow[i] = new OmniLight3D { Position = new Vector3(0, -1.6f, i == 0 ? 3 : -3.6f), LightColor = new Color(1f, 0.62f, 0.3f), OmniRange = 15, LightVolumetricFogEnergy = 1.5f });
        lean.AddChild(beam = new SpotLight3D { Position = new Vector3(0, -1.1f, 6.4f), Rotation = new Vector3(-0.75f, Mathf.Pi, 0), LightColor = new Color(0.9f, 0.95f, 1f), LightEnergy = 9, SpotRange = 46, SpotAngle = 24, ShadowEnabled = true, LightVolumetricFogEnergy = 3 });

        var soft = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = Vector2.One * 0.5f, FillTo = new Vector2(1, 0.5f), Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } } };
        var fade = new GradientTexture1D { Gradient = new Gradient { Colors = new[] { new Color(1, 1, 1, 0), Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 0.15f, 1f } } };
        QuadMesh Puff(float size) => new() { Size = Vector2.One * size, Material = new StandardMaterial3D { AlbedoTexture = soft, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, ProximityFadeEnabled = true, ProximityFadeDistance = 1f, Roughness = 1 } };
        AddChild(dust = new GpuParticles3D { Amount = 150, Lifetime = 1.8f, Emitting = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityAabb = new Aabb(-32, -8, -32, 64, 24, 64), DrawPass1 = Puff(3.4f), ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingRadius = 5.5f, EmissionRingInnerRadius = 2.5f, EmissionRingHeight = 0.3f, Direction = Vector3.Up, Spread = 20, InitialVelocityMin = 0.4f, InitialVelocityMax = 1.6f, RadialVelocityMin = 9, RadialVelocityMax = 16, DampingMin = 5, DampingMax = 8, Gravity = Vector3.Up * 0.5f, ScaleMin = 0.6f, ScaleMax = 1.7f, AngleMax = 360, Color = new Color(0.5f, 0.43f, 0.35f, 0.3f), ColorRamp = fade } });
        AddChild(smoke = new GpuParticles3D { Amount = 90, Lifetime = 5, Emitting = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityAabb = new Aabb(-14, -2, -14, 28, 34, 28), DrawPass1 = Puff(1.8f), ProcessMaterial = new ParticleProcessMaterial { Direction = Vector3.Up, Spread = 7, InitialVelocityMin = 3.2f, InitialVelocityMax = 4.6f, Gravity = new Vector3(0.6f, 0, 0.15f), ScaleMin = 0.6f, ScaleMax = 1.6f, AngleMax = 360, Color = new Color(1f, 0.42f, 0.12f, 0.5f), ColorRamp = fade } });
        var sound = Sfx.One("ship") ?? FireView.Roar(); if (sound is AudioStreamOggVorbis o) o.Loop = true; AddChild(roar = new AudioStreamPlayer3D { Stream = sound, UnitSize = 26, MaxDistance = 420, DopplerTracking = AudioStreamPlayer3D.DopplerTrackingEnum.IdleStep }); AddChild(hiss = new AudioStreamPlayer3D { Stream = Sfx.One("ramp"), UnitSize = 14, MaxDistance = 160 });
    }

    static readonly ArrayMesh Post = MakePost();
    static ArrayMesh MakePost()
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/unit.gdshader") }; m.SetShaderParameter("stride", 0f); m.SetShaderParameter("lift", 0f); m.SetShaderParameter("shine", 0f);
        return new MeshKit().Set(new Color(0.13f, 0.145f, 0.16f), 0.7f).Box(new(0, 0.12f, 0), new(0.5f, 0.26f, 0.5f)).Set(new Color(0.72f, 0.67f, 0.57f), 0.55f).Limb(new(0, 0.2f, 0), new(0, 1.24f, 0), 0.1f, 0.07f, 8).Set(new Color(0.62f, 0.25f, 0.12f), 0.6f).Limb(new(0, 0.75f, 0), new(0, 0.95f, 0), 0.125f, 0.125f, 8).Build(m);
    }

    public void Draw(float dt)
    {
        time += dt;
        for (int i = 0; i < zones.Count; i++)
        {
            var z = drops.Zones[i]; var (mark, lamps, bulb) = zones[i]; bool alarm = z.Bugs > 0 && (z.Ours || z.Men > 0), called = drops.Ship?.To == z; Color c = alarm && time % 0.5f < 0.25f ? new Color(1f, 0.2f, 0.08f) : z.Ours ? Cyan : Amber; float beat = called ? 0.4f + 0.6f * MathF.Abs(MathF.Sin(time * 5)) : 0.75f;
            mark.SetShaderParameter("tint", new Color(c, z.Ours || z.Hold > 0 ? 0.9f : 0.5f)); mark.SetShaderParameter("hold", z.Hold); bulb.AlbedoColor = c * (1.5f + beat * 2.5f); foreach (var l in lamps) { l.LightColor = c; l.LightEnergy = beat * 1.5f; }
        }
        var s = drops.Ship; bool here = s != null && s.Now != Dropship.Leg.Called; ship.Visible = here; bool flare = s != null && s.Now <= Dropship.Leg.Down; smoke.Emitting = flare; if (flare) smoke.Position = land.Snap(s!.To.Pos + new Vector3(Zone.Radius * 0.72f, 0, Zone.Radius * 0.72f));
        if (!here) { dust.Emitting = false; if (roar.Playing) roar.Stop(); return; }
        ship.Position = s!.Pos; ship.Rotation = new Vector3(0, s.Yaw, 0); lean.Rotation = new Vector3(s.Lean.X, 0, -s.Lean.Y); float up = s.Pos.Y - land.Height(s.Pos.X, s.Pos.Z), fast = s.Speed.Dot(s.Ahead); bool down = s.Now == Dropship.Leg.Landed;
        tilt = Mathf.Lerp(tilt, Mathf.Clamp(fast * 0.03f + s.Lean.X * 1.2f, -0.35f, 1.3f), 1 - MathF.Exp(-dt * 3)); thrust = Mathf.MoveToward(thrust, down ? 0.3f : 1, dt * 0.8f); float out_ = Mathf.Clamp((up - 6) / 8, 0, 1), flicker = 0.9f + 0.1f * MathF.Sin(time * 60);
        for (int i = 0; i < 4; i++) { engines[i].Rotation = new Vector3(tilt, 0, 0); fans[i].Rotation = new Vector3(0, time * (i % 2 == 0 ? 31 : -31), 0); legs[i].Position = legAt[i] + Vector3.Up * 0.53f * out_; float l = (1.2f + 2.2f * thrust) * flicker; jets[i].Scale = new Vector3(1, l, 1); jets[i].Position = Vector3.Down * (0.95f + l / 2); }
        ramp.Rotation = new Vector3(-2.085f * Mathf.SmoothStep(0, 1, s.Ramp), 0, 0); turret.Rotation = new Vector3(0, Mathf.LerpAngle(turret.Rotation.Y, s.Aim, 1 - MathF.Exp(-dt * 9)), 0); foreach (var g in glow) g.LightEnergy = thrust * 3.5f * flicker; beam.LightEnergy = up < 45 ? 9 : 0;
        dust.Emitting = up < 13 && !(down && s.Age > 1); dust.Position = new Vector3(s.Pos.X, land.Height(s.Pos.X, s.Pos.Z) + 0.4f, s.Pos.Z); dust.AmountRatio = Mathf.Clamp(1.2f - up / 13, 0.1f, 1);
        roar.Position = s.Pos + Vector3.Up * 2; roar.PitchScale = 0.72f + 0.3f * thrust; roar.VolumeDb = Mathf.Lerp(-12, 0, thrust); if (!roar.Playing) roar.Play();
        bool opening = down && s.Ramp is > 0 and < 1; if (opening && !open && hiss.Stream != null) { hiss.Position = s.Pos - s.Ahead * 6; hiss.Play(); } open = opening;
    }
}
