using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Draws what was built, the salvage crates, and the outline of what is about to be built. The turret and the sandbags come from NoorArmory.</summary>
public partial class WorksView : Node3D
{
    sealed class Look { public Node3D Root = null!; public Node3D? Head, Barrels; public MeshInstance3D? Field; public float Fired = 9; }
    readonly Works works = null!; readonly Terrain land = null!; readonly Dictionary<Site, Look> looks = new(); readonly Dictionary<Vector3, Node3D> crates = new();
    readonly MultiMesh ghosts = null!; readonly Mesh[] shapes = new Mesh[5]; readonly ArrayMesh posts = null!, panels = null!; readonly ShaderMaterial field = null!; ArrayMesh box = null!; readonly PackedScene bags = null!, gun = null!, tube = null!;
    readonly GpuParticles3D[] puffs = new GpuParticles3D[8]; int nextPuff; readonly StandardMaterial3D outline = null!;

    public WorksView() { }
    public WorksView(Works w, Terrain t)
    {
        works = w; land = t; bags = GD.Load<PackedScene>("res://assets/defences/sandbags.glb"); gun = GD.Load<PackedScene>("res://assets/defences/turret.glb"); tube = GD.Load<PackedScene>("res://assets/defences/mortar.glb"); field = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/barrier.gdshader") };
        Color ivory = new(0.72f, 0.67f, 0.57f), dark = new(0.13f, 0.145f, 0.16f), rust = new(0.62f, 0.25f, 0.12f), cyan = new(0.3f, 0.85f, 1f);
        var k = new MeshKit(); foreach (int s in new[] { -1, 1 }) { float x = s * 2.92f; k.Set(dark, 0.7f).Box(new(x, 0.1f, 0), new(0.62f, 0.5f, 0.95f)); k.Set(ivory, 0.55f).Box(new(x, 1.3f, 0), new(0.26f, 2.2f, 0.4f)); k.Set(rust, 0.6f).Box(new(x, 2.42f, 0), new(0.32f, 0.16f, 0.46f)); k.Set(cyan, 0.3f, 3f).Box(new(x - s * 0.14f, 1.3f, 0), new(0.03f, 1.9f, 0.1f)); }
        posts = k.Build(Metal());
        k = new MeshKit(); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) { float x = (i - 1) * 1.66f; var lean = new Basis(Vector3.Right, s * 0.16f); k.Set(i == 1 ? ivory : dark, 0.75f).Box(new(x, 0.5f, s * 1.22f), new(1.6f, 1.3f, 0.09f), lean); k.Set(dark, 0.6f).Box(new(x + 0.83f, 0.52f, s * 1.18f), new(0.12f, 1.45f, 0.16f), lean); if (i == 1) k.Set(rust, 0.6f).Box(new(x, 1.12f, s * 1.32f), new(1.6f, 0.1f, 0.14f), lean); }
        panels = k.Build(Metal());

        outline = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        shapes[0] = new BoxMesh { Size = new Vector3(5, 0.3f, 2.6f), Material = outline }; shapes[1] = new BoxMesh { Size = new Vector3(3.2f, 0.95f, 0.8f), Material = outline }; shapes[2] = new BoxMesh { Size = new Vector3(6, 2.4f, 0.3f), Material = outline }; shapes[3] = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.7f, Height = 1.5f, Material = outline }; shapes[4] = shapes[3];
        AddChild(new MultiMeshInstance3D { Multimesh = ghosts = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = shapes[0], InstanceCount = 64, VisibleInstanceCount = 0 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        box = new MeshKit().Set(ivory, 0.55f).Box(new(0, 0.32f, 0), new(1.1f, 0.6f, 0.7f)).Set(rust, 0.6f).Box(new(-0.36f, 0.33f, 0), new(0.12f, 0.64f, 0.74f)).Box(new(0.36f, 0.33f, 0), new(0.12f, 0.64f, 0.74f)).Set(cyan, 0.3f, 5f).Box(new(0, 0.42f, 0.36f), new(0.34f, 0.08f, 0.02f)).Box(new(0, 0.63f, 0), new(0.34f, 0.02f, 0.1f)).Build(Metal());
        foreach (var at in works.Crates) Crate(at);
        var soft = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = Vector2.One * 0.5f, FillTo = new Vector2(1, 0.5f), Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } } };
        var how = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(2.2f, 0.2f, 1f), Direction = Vector3.Up, Spread = 70, InitialVelocityMin = 0.6f, InitialVelocityMax = 2.4f, DampingMin = 1, DampingMax = 2, Gravity = new Vector3(0.3f, 0.2f, 0), ScaleMin = 0.6f, ScaleMax = 1.5f, Color = new Color(0.45f, 0.36f, 0.29f, 0.4f), ColorRamp = new GradientTexture1D { Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } } } };
        for (int i = 0; i < puffs.Length; i++) AddChild(puffs[i] = new GpuParticles3D { Amount = 22, Lifetime = 1.6f, OneShot = true, Explosiveness = 0.8f, Emitting = false, ProcessMaterial = how, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, DrawPass1 = new QuadMesh { Size = Vector2.One * 2f, Material = new StandardMaterial3D { AlbedoTexture = soft, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, ProximityFadeEnabled = true, ProximityFadeDistance = 0.8f } } });
    }

    static ShaderMaterial Metal() { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/unit.gdshader") }; m.SetShaderParameter("stride", 0f); m.SetShaderParameter("lift", 0f); m.SetShaderParameter("shine", 0f); return m; }
    readonly AudioStream? dig = Sfx.One("dig"), machine = Sfx.One("machine"); readonly AudioStreamPlayer3D[] voices = new AudioStreamPlayer3D[3]; int nextVoice; ulong lastDig, lastMachine;
    /// <summary>A line of ten sandbags is one job, not ten.</summary>
    void Working(Site s)
    {
        bool earth = s.Kind is Work.Trench or Work.Sandbags; var what = earth ? dig : machine; ref ulong last = ref earth ? ref lastDig : ref lastMachine; ulong now = Time.GetTicksMsec(); if (what == null || now - last < 500) return;
        last = now; int i = nextVoice++ % voices.Length; if (voices[i] == null) AddChild(voices[i] = new AudioStreamPlayer3D { UnitSize = 14, MaxDistance = 160 }); voices[i].Stream = what; voices[i].Position = s.Pos; voices[i].VolumeDb = 0; voices[i].PitchScale = 0.94f + GD.Randf() * 0.12f; voices[i].Play();
    }
    /// <summary>A mortar fires: smoke at the mouth, a flash, and a dull thump (a big explosion, high and quiet).</summary>
    void Thump(Site s)
    {
        Vector3 mouth = s.Pos + new Vector3(MathF.Sin(s.Aim) * 0.8f, 1.75f, MathF.Cos(s.Aim) * 0.8f); var p = puffs[nextPuff++ % puffs.Length]; p.Transform = new Transform3D(Basis.FromScale(Vector3.One * 0.45f), mouth); p.Restart();
        var flash = new OmniLight3D { Position = mouth + Vector3.Up * 0.4f, LightColor = new Color(1f, 0.6f, 0.25f), LightEnergy = 9, OmniRange = 11 }; AddChild(flash); var fade = CreateTween(); fade.TweenProperty(flash, "light_energy", 0f, 0.14); fade.TweenCallback(Callable.From(flash.QueueFree));
        if (Sfx.One("explosion_1") is not { } bang) return; int i = nextVoice++ % voices.Length; if (voices[i] == null) AddChild(voices[i] = new AudioStreamPlayer3D { UnitSize = 14, MaxDistance = 160 }); voices[i].Stream = bang; voices[i].Position = s.Pos; voices[i].PitchScale = 1.7f; voices[i].VolumeDb = -9; voices[i].Play();
    }
    void Crate(Vector3 at)
    {
        Color cyan = new(0.3f, 0.85f, 1f); var n = new Node3D { Position = at, Rotation = new Vector3(0, at.X, 0) }; n.AddChild(new MeshInstance3D { Mesh = box }); n.AddChild(new OmniLight3D { Position = Vector3.Up * 1.3f, LightColor = cyan, LightEnergy = 1.6f, OmniRange = 5f, DistanceFadeEnabled = true, DistanceFadeBegin = 70 }); n.AddChild(new MeshInstance3D { Position = Vector3.Up * 3.2f, Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 5f, RadialSegments = 6 }, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoColor = new Color(cyan, 0.45f) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); AddChild(n); crates[at] = n;
    }
    void Puff(Site s) { var p = puffs[nextPuff++ % puffs.Length]; p.Transform = new Transform3D(s.Turn, s.Pos + Vector3.Up * 0.3f); p.Restart(); }

    Look Make(Site s)
    {
        var l = new Look { Root = new Node3D() }; AddChild(l.Root); var level = new Transform3D(s.Turn, Vector3.Zero);
        switch (s.Kind)
        {
            case Work.Trench: l.Root.AddChild(new MeshInstance3D { Mesh = panels, Visible = false }); break;
            case Work.Sandbags:
                // follow the slope along the wall
                float rise = land.Height(s.Pos.X + s.Turn.X.X * 1.4f, s.Pos.Z + s.Turn.X.Z * 1.4f) - land.Height(s.Pos.X - s.Turn.X.X * 1.4f, s.Pos.Z - s.Turn.X.Z * 1.4f); level.Basis *= new Basis(Vector3.Back, MathF.Atan2(rise, 2.8f));
                for (int i = 0; i < 2; i++) { var b = bags.Instantiate<Node3D>(); b.Position = new Vector3(i == 0 ? 0 : 0.12f, i * 0.44f - 0.03f, 0.3f - i * 0.05f); b.Scale = new Vector3(1.4f, 1.38f, 1.4f); if (i == 1) b.Rotation = new Vector3(0, 0.02f, 0); l.Root.AddChild(b); } break;
            case Work.Barrier: l.Root.AddChild(new MeshInstance3D { Mesh = posts }); l.Root.AddChild(l.Field = new MeshInstance3D { Position = Vector3.Up * 1.25f, Mesh = new QuadMesh { Size = new Vector2(5.6f, 2.3f), SubdivideWidth = 4 }, MaterialOverride = field, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }); break;
            case Work.Turret: var g = gun.Instantiate<Node3D>(); g.Scale = Vector3.One * 1.45f; l.Root.AddChild(g); l.Head = (Node3D)g.FindChild("traverse", true, false); l.Barrels = (Node3D)g.FindChild("elevate", true, false); break;
            case Work.Mortar: var m = tube.Instantiate<Node3D>(); m.Scale = Vector3.One * 1.4f; l.Root.AddChild(m); l.Head = (Node3D)m.FindChild("traverse", true, false); break;
        }
        l.Root.Transform = level with { Origin = s.Pos }; return l;
    }

    public void Draw()
    {
        foreach (var s in works.Sites)
        {
            if (!looks.TryGetValue(s, out var l)) { looks[s] = l = Make(s); Puff(s); Working(s); }
            float tall = s.Kind switch { Work.Sandbags => 1f, Work.Barrier => 2.6f, Work.Turret or Work.Mortar => 1.7f, _ => 0f }; l.Root.Position = land.Snap(s.Pos) + Vector3.Down * tall * (1 - Mathf.SmoothStep(0, 1, s.Built));
            if (s.Kind == Work.Trench && s.Done && !l.Root.GetChild<Node3D>(0).Visible) { l.Root.GetChild<Node3D>(0).Visible = true; Puff(s); }
            if (l.Field != null) { l.Field.Visible = s.Done; l.Field.SetInstanceShaderParameter("power", s.Hp / s.Plan.Hp); l.Field.SetInstanceShaderParameter("hit", s.Hurt); }
            if (l.Head != null) { l.Head.Rotation = new Vector3(0, s.Aim - s.Yaw, 0); if (l.Barrels != null) l.Barrels.Rotation = new Vector3(-s.Tilt, 0, 0); else { float kick = MathF.Max(0, 1 - s.Fired * 4); l.Head.Position = new Vector3(0, 0.075f - kick * 0.05f, -kick * 0.05f); if (s.Fired < l.Fired) Thump(s); l.Fired = s.Fired; } }
        }
        foreach (var s in works.Lost) if (looks.Remove(s, out var l)) { l.Root.QueueFree(); Puff(s); }
        works.Lost.Clear();
        foreach (var at in works.Crates) if (!crates.ContainsKey(at)) Crate(at);
        foreach (var at in works.Found) if (crates.Remove(at, out var n)) n.QueueFree();
    }

    public void Ghost(Work kind, List<(Vector3 At, float Yaw)> pieces)
    {
        ghosts.Mesh = shapes[(int)kind]; ghosts.VisibleInstanceCount = Math.Min(pieces.Count, 64); float up = kind switch { Work.Trench => 0.2f, Work.Sandbags => 0.45f, Work.Barrier => 1.2f, _ => 0.75f }; int money = works.Salvage;
        for (int i = 0; i < ghosts.VisibleInstanceCount; i++) { var (at, yaw) = pieces[i]; money -= Plan.Of(kind).Cost; bool ok = money >= 0 && works.Problem(kind, at, yaw) == null; ghosts.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, yaw), at + Vector3.Up * up)); ghosts.SetInstanceColor(i, ok ? new Color(0.35f, 0.9f, 1f, 0.42f) : new Color(1f, 0.25f, 0.1f, 0.42f)); }
    }
    public void NoGhost() => ghosts.VisibleInstanceCount = 0;
}
