using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>
/// Blood that stays. The whole battlefield has one map, 9 cm to the pixel, that is never wiped: each splat is painted into it once
/// and costs nothing afterwards. A second, coarser map forgets within a minute: that is how long the blood of bugs glows.
/// ground.gdshader reads it, so blood follows every slope and crater. Red channel: troopers, green: bugs, blue: Slingers.
/// </summary>
public partial class Blood : Node3D
{
    const int Side = 4096; const float Metre = Side / (Terrain.Half * 2);
    sealed partial class Brush : Node2D
    {
        public readonly List<(Vector2 At, float Turn, Vector2 Size, int Shape, Color Ink)> Marks = new(); public readonly ImageTexture[] Shapes = new ImageTexture[6];
        public override void _Draw() { foreach (var m in Marks) { DrawSetTransform(m.At, m.Turn, m.Size); DrawTextureRect(Shapes[m.Shape], new Rect2(-1, -1, 2, 2), false, m.Ink); } }
    }
    readonly SubViewport map, shine; readonly Brush brush, glowing; bool wet, fresh = true; const int Coarse = 1024; float fade; readonly List<(Vector2, float, Vector2, int, Color)> lit = new();
    readonly AudioStream[] goo = Sfx.Load("goo"); readonly AudioStreamPlayer3D[] squelch = new AudioStreamPlayer3D[4]; int nextSquelch; ulong lastSquelch;
    /// <summary>How much of it still glows.</summary>
    public Texture2D Fresh => shine.GetTexture();
    readonly List<(Vector3 At, float Size, Color Ink, float Age, int Done)> pools = new();
    readonly GpuParticles3D[][] sprays = new GpuParticles3D[3][], mists = new GpuParticles3D[3][]; readonly int[] nextSpray = new int[3], nextMist = new int[3];
    public Texture2D Map => map.GetTexture();
    public int Painted { get; private set; }

    static readonly Color[] Inks = { new(1, 0, 0), new(0, 1, 0), new(0, 0, 1) }, Drops = { new(0.42f, 0.012f, 0.008f), new(0.03f, 0.62f, 0.5f), new(0.5f, 0.85f, 0.1f) };
    static int Sort(Kind k) => k switch { Kind.Trooper => 0, Kind.Slinger => 2, _ => 1 };

    public Blood()
    {
        AddChild(map = new SubViewport { Size = new Vector2I(Side, Side), Disable3D = true, RenderTargetClearMode = SubViewport.ClearMode.Once, RenderTargetUpdateMode = SubViewport.UpdateMode.Once, TransparentBg = false });
        map.AddChild(new ColorRect { Color = Colors.Black, Size = new Vector2(Side, Side) }); map.AddChild(brush = new Brush { Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } });
        for (int i = 0; i < brush.Shapes.Length; i++) brush.Shapes[i] = Shape(i);
        AddChild(shine = new SubViewport { Size = new Vector2I(Coarse, Coarse), Disable3D = true, RenderTargetClearMode = SubViewport.ClearMode.Once, RenderTargetUpdateMode = SubViewport.UpdateMode.Once, TransparentBg = false });
        shine.AddChild(new ColorRect { Color = Colors.Black, Size = new Vector2(Coarse, Coarse) }); shine.AddChild(glowing = new Brush { Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } }); for (int i = 0; i < 6; i++) glowing.Shapes[i] = brush.Shapes[i];
        for (int i = 0; i < squelch.Length; i++) AddChild(squelch[i] = new AudioStreamPlayer3D { UnitSize = 7, MaxDistance = 60, VolumeDb = -4 });
        var torn = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, Noise = new FastNoiseLite { Seed = 31, Frequency = 0.035f, FractalOctaves = 4 } };
        for (int k = 0; k < 3; k++)
        {
            var sheet = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/spatter.gdshader") }; sheet.SetShaderParameter("noise", torn); sheet.SetShaderParameter("ink", Drops[k]); sheet.SetShaderParameter("glow", k == 2 ? 0.8f : k == 1 ? 1.1f : 0f);
            var grow = new CurveTexture { Curve = new Curve() }; grow.Curve.AddPoint(new Vector2(0, 0.35f)); grow.Curve.AddPoint(new Vector2(0.3f, 1)); grow.Curve.AddPoint(new Vector2(1, 0.8f));
            var fly = new ParticleProcessMaterial { Direction = Vector3.Back, Spread = 30f, InitialVelocityMin = 1.2f, InitialVelocityMax = k == 0 ? 8.5f : 7f, Gravity = new Vector3(0, k == 0 ? -13 : -10, 0), DampingMin = 0.5f, DampingMax = 2.5f, ScaleMin = 0.25f, ScaleMax = k == 0 ? 1.5f : 1.9f, ScaleCurve = grow, ParticleFlagAlignY = true, EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.15f };
            sprays[k] = Some(k == 1 ? 26 : 12, () => new GpuParticles3D { Amount = 18, Lifetime = k == 0 ? 0.75f : 0.95f, OneShot = true, Explosiveness = 0.95f, Randomness = 0.5f, Emitting = false, ProcessMaterial = fly, VisibilityAabb = new Aabb(-8, -8, -8, 16, 16, 16), DrawPass1 = new QuadMesh { Size = new Vector2(0.34f, 0.6f), Material = sheet }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            var soft = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = Vector2.One * 0.5f, FillTo = new Vector2(1, 0.5f), Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } } };
            var haze = new ParticleProcessMaterial { Direction = Vector3.Back, Spread = 60f, InitialVelocityMin = 0.6f, InitialVelocityMax = 2.6f, DampingMin = 3, DampingMax = 5, Gravity = new Vector3(0, -1.5f, 0), ScaleMin = 0.4f, ScaleMax = 1.2f, Color = new Color(Drops[k], k == 0 ? 0.28f : 0.16f), ColorRamp = new GradientTexture1D { Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } } } };
            mists[k] = Some(8, () => new GpuParticles3D { Amount = 12, Lifetime = 0.45f, OneShot = true, Explosiveness = 1f, Emitting = false, ProcessMaterial = haze, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, DrawPass1 = new QuadMesh { Size = Vector2.One * 0.9f, Material = new StandardMaterial3D { AlbedoTexture = soft, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, ProximityFadeEnabled = true, ProximityFadeDistance = 0.4f } } });
        }
    }

    GpuParticles3D[] Some(int n, Func<GpuParticles3D> make) { var a = new GpuParticles3D[n]; for (int i = 0; i < n; i++) AddChild(a[i] = make()); return a; }

    /// <summary>
    /// Stains, white with the thickness in alpha. 0 and 1: a pool with a torn edge. 2 and 3: a burst, thin rays of unequal length that
    /// break up. 4 and 5: cast off in one direction (+x), a fan of thin tails. Finer detail than a map pixel comes from ground.gdshader.
    /// </summary>
    static ImageTexture Shape(int seed)
    {
        const int n = 192; var bytes = new byte[n * n * 4]; var a = new FastNoiseLite { Seed = seed * 13 + 1, Frequency = 1f, FractalOctaves = 4 }; var b = new FastNoiseLite { Seed = seed * 13 + 2, Frequency = 1f, FractalOctaves = 2 };
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
        {
            float x = i / (n - 1f) * 2 - 1, y = j / (n - 1f) * 2 - 1, v; float wx = x + a.GetNoise2D(x * 2.2f, y * 2.2f) * 0.35f, wy = y + a.GetNoise2D(x * 2.2f + 40, y * 2.2f) * 0.35f, d = MathF.Sqrt(wx * wx + wy * wy);
            if (seed < 2) v = Mathf.SmoothStep(0.62f, 0.3f, d + a.GetNoise2D(x * 6, y * 6 + 9) * 0.3f);
            else if (seed < 4)
            {
                float t = MathF.Atan2(wy, wx), ray = b.GetNoise2D(MathF.Cos(t) * 7f, MathF.Sin(t) * 7f), far = 0.22f + MathF.Pow(MathF.Max(0, ray + 0.35f), 1.6f) * 0.95f, broken = a.GetNoise2D(MathF.Cos(t) * 9f + d * 5f, MathF.Sin(t) * 9f - d * 5f);
                v = Mathf.SmoothStep(far, far * 0.55f, d) * Mathf.Clamp(1.25f - d * 0.9f + broken * (0.4f + d * 2.6f), 0, 1);
            }
            else
            {
                float u = (x + 1) / 2, fan = wy / (0.16f + u * 0.75f), tails = b.GetNoise2D(u * 1.6f, fan * 7f), broken = a.GetNoise2D(u * 9f, fan * 9f + 3); if (MathF.Abs(fan) > 1) { v = 0; }
                else v = Mathf.SmoothStep(-0.02f + u * 0.3f, 0.3f + u * 0.3f, tails + 0.28f - MathF.Abs(fan) * 0.35f + broken * u * 0.5f) * Mathf.SmoothStep(0, 0.06f, u) * Mathf.SmoothStep(1f, 0.62f, u + broken * 0.3f);
            }
            float rim = Mathf.SmoothStep(1f, 0.93f, MathF.Max(MathF.Abs(x), MathF.Abs(y))); int k = (j * n + i) * 4; bytes[k] = bytes[k + 1] = bytes[k + 2] = 255; bytes[k + 3] = (byte)(Math.Clamp(v, 0, 1) * rim * 255);
        }
        return ImageTexture.CreateFromImage(Image.CreateFromData(n, n, false, Image.Format.Rgba8, bytes));
    }

    void Paint(Vector3 at, float size, float turn, float stretch, int shape, Color ink, float much)
    {
        if (brush.Marks.Count >= 500) return;
        if (ink.R == 0) lit.Add((new Vector2(at.X + Terrain.Half, at.Z + Terrain.Half) * (Coarse / (Terrain.Half * 2)), turn, new Vector2(size * stretch, size) * (Coarse / (Terrain.Half * 2)), shape, new Color(ink, much)));
        brush.Marks.Add((new Vector2(at.X + Terrain.Half, at.Z + Terrain.Half) * Metre, turn, new Vector2(size * stretch, size) * Metre, shape, new Color(ink, much))); wet = true; Painted++;
    }

    /// <summary>One wound. Way is where the hit pushed; a last hit bursts.</summary>
    public void Spill(Bleed b, bool near)
    {
        if (Settings.Gore.Index == 0) return;
        int k = Sort(b.Who.Kind); Vector3 way = Battle.Flat(b.Way); way = way.LengthSquared() > 0.001f ? way.Normalized() : new Basis(Vector3.Up, GD.Randf() * 6.28f).Z; float turn = MathF.Atan2(way.Z, way.X), big = b.Who.Kind switch { Kind.Trooper => 0.95f, Kind.Skitter or Kind.Moth => 1f, Kind.Slinger => 1.25f, Kind.Brute => 3f, _ => 5f }; var ink = Inks[k];
        Vector3 At(float a, float d) => b.Who.Pos + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * d;
        if (b.Last)
        {
            Paint(b.Who.Pos, big * 1.5f, GD.Randf() * 6.28f, 1, 2 + (int)(GD.Randi() % 2), ink, 0.95f);
            for (int i = 0; i < 4; i++) { float a = turn + (GD.Randf() - 0.5f) * 0.9f, size = big * (0.7f + GD.Randf() * 0.7f); Paint(At(a, size * (1.1f + GD.Randf())), size, a, 1.8f, 4 + i % 2, ink, 0.6f + GD.Randf() * 0.4f); }
            for (int i = 0; i < 3; i++) Paint(At(GD.Randf() * 6.28f, big * (0.8f + GD.Randf() * 1.4f)), big * (0.35f + GD.Randf() * 0.5f), GD.Randf() * 6.28f, 1, 2 + i % 2, ink, 0.7f);
            if (pools.Count < 200) pools.Add((b.Who.Pos + way * 0.3f, big * 0.8f, ink, 0, 0));
        }
        else if (GD.Randf() < 0.4f) { float a = turn + (GD.Randf() - 0.5f) * 0.7f, size = 0.4f + GD.Randf() * 0.5f; Paint(At(a, 0.4f + size * 1.5f), size, a, 1.9f, 4 + (int)(GD.Randi() % 2), ink, 0.75f); }
        if (!near || !b.Last && !b.Player && GD.Randf() > b.Much) return;
        bool broad = !b.Last && big > 1.1f; if (broad) way = -way; // it sprays back out of a big body, or nobody would see it
        Vector3 aim = (way + Vector3.Up * (b.Last ? 0.75f : 0.35f)).Normalized(); var turned = new Basis(Vector3.Up.Cross(aim).Normalized(), aim.Cross(Vector3.Up.Cross(aim).Normalized()), aim); float full = b.Last ? MathF.Min(1.9f, 0.8f + big * 0.35f) : broad && b.Player ? 0.7f : 0.55f;
        var p = sprays[k][nextSpray[k]++ % sprays[k].Length]; p.Transform = new Transform3D(turned.Scaled(Vector3.One * full), b.At); p.Restart();
        if (b.Last && k > 0 && goo.Length > 0 && Time.GetTicksMsec() - lastSquelch > 110) { lastSquelch = Time.GetTicksMsec(); var q = squelch[nextSquelch++ % squelch.Length]; q.Stream = Sfx.Any(goo); q.Position = b.At; q.PitchScale = (big > 2 ? 0.7f : 1) * (0.88f + GD.Randf() * 0.24f); q.Play(); }
        if (b.Last) { var m = mists[k][nextMist[k]++ % mists[k].Length]; m.Transform = new Transform3D(turned.Scaled(Vector3.One * full), b.At); m.Restart(); }
    }

    public void Tick(float dt)
    {
        // the pool under a body spreads for a few seconds
        for (int i = pools.Count - 1; i >= 0; i--)
        {
            var p = pools[i]; p.Age += dt; if (p.Age > 0.7f + p.Done * 0.9f) { Paint(p.At, p.Size * (0.6f + p.Done * 0.2f), GD.Randf() * 6.28f, 1, (int)(GD.Randi() % 2), p.Ink, 0.45f); p.Done++; }
            pools[i] = p; if (p.Done > 3) { pools[i] = pools[^1]; pools.RemoveAt(pools.Count - 1); }
        }
        if (fresh) { fresh = false; return; } // the first frame only blackens the map
        if (map.GetChildCount() > 1 && map.GetChild(0) is ColorRect black) { map.RemoveChild(black); black.QueueFree(); map.RenderTargetClearMode = SubViewport.ClearMode.Never; }
        // the glow gets one step of 255 darker at a time, and new marks go on top
        if ((fade -= dt) <= 0)
        {
            fade = 0.2f; if (shine.GetChild(0) is ColorRect { Material: null } dark) { dark.Color = new Color(1 / 255f, 1 / 255f, 1 / 255f); dark.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Sub }; shine.RenderTargetClearMode = SubViewport.ClearMode.Never; }
            glowing.Marks.Clear(); glowing.Marks.AddRange(lit); lit.Clear(); glowing.QueueRedraw(); shine.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        if (!wet) { if (brush.Marks.Count > 0 && !drawn) { brush.Marks.Clear(); } return; }
        // what was drawn last frame is in the map now: only new marks go in, or they would get thicker
        brush.QueueRedraw(); map.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; wet = false; drawn = true; ready.AddRange(brush.Marks); RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, Callable.From(Dry), (uint)ConnectFlags.OneShot);
    }
    readonly List<(Vector2, float, Vector2, int, Color)> ready = new(); bool drawn;
    void Dry() { brush.Marks.RemoveRange(0, Math.Min(ready.Count, brush.Marks.Count)); ready.Clear(); drawn = false; }
}
