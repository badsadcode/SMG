using System;
using Godot;

namespace SMG;

/// <summary>
/// Big bangs. Each one is a ray-marched fireball that cools into smoke, a flash with shadows, sparks, rocks that bounce on the
/// ground, a skirt of dust, a shockwave that bends the view, smoke in the volumetric fog, a glowing scorch mark and a boom that arrives late.
/// Everything is made once and used again, oldest first.
/// </summary>
public partial class Explosions : Node3D
{
    sealed class Bang
    {
        public float Age = 99, Size = 1, Life = 1, Sound = -1; public Vector3 At;
        public MeshInstance3D Fire = null!, Wave = null!; public OmniLight3D Light = null!; public GpuParticles3D Sparks = null!, Rocks = null!, Dust = null!;
        public FogVolume Smoke = null!; public FogMaterial Mist = null!; public AudioStreamPlayer3D Voice = null!;
    }
    readonly Bang[] bangs = new Bang[16];
    readonly Decal[] scorches = new Decal[110]; readonly float[] embers = new float[110];
    AudioStream[] booms = null!;
    ShaderMaterial flames = null!; int next, nextScorch; GpuParticlesCollisionHeightField3D floor = null!; float remap;
    /// <summary>0..1, how hard the camera shakes right now.</summary>
    public float Trauma;

    public override void _Ready()
    {
        var noise = new NoiseTexture3D { Width = 64, Height = 64, Depth = 64, Seamless = true, Noise = new FastNoiseLite { Seed = 9, Frequency = 0.045f, FractalOctaves = 4 } };
        var fire = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/fireball.gdshader") }; fire.SetShaderParameter("noise", noise); fire.SetShaderParameter("sun", World.ToSun);
        flames = fire; var wave = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shockwave.gdshader") };
        var box = new BoxMesh { Size = Vector3.One * 2, Material = fire }; var ball = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 48, Rings = 24, Material = wave };
        var soft = new GradientTexture2D { Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = Vector2.One * 0.5f, FillTo = new Vector2(1, 0.5f), Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0.45f), new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 0.45f, 1f } } };

        var spark = new BoxMesh { Size = new Vector3(0.035f, 0.75f, 0.035f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, AlbedoColor = new Color(3.6f, 1.9f, 0.7f) } };
        var sparks = new ParticleProcessMaterial { Direction = Vector3.Up, Spread = 80, InitialVelocityMin = 9, InitialVelocityMax = 27, Gravity = new Vector3(0, -15, 0), DampingMin = 2, DampingMax = 6, ScaleMin = 0.4f, ScaleMax = 1.2f, ParticleFlagAlignY = true, ColorRamp = Ramp((0, Colors.White), (0.5f, new Color(1, 0.5f, 0.25f)), (1, new Color(0.25f, 0.03f, 0.01f, 0))), ScaleCurve = Fade(), CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid, CollisionBounce = 0.35f, CollisionFriction = 0.2f };
        var chunk = new MeshKit().Set(new Color(0.2f, 0.16f, 0.14f), 0.95f).Ball(Vector3.Zero, new Vector3(0.17f, 0.12f, 0.14f), 5, 3).Build(new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f });
        var rocks = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.7f, Direction = Vector3.Up, Spread = 55, InitialVelocityMin = 7, InitialVelocityMax = 19, Gravity = new Vector3(0, -17, 0), ScaleMin = 0.4f, ScaleMax = 2.1f, AngularVelocityMin = -500, AngularVelocityMax = 500, ParticleFlagRotateY = true, ScaleCurve = Fade(), CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid, CollisionBounce = 0.4f, CollisionFriction = 0.5f };
        var puff = new QuadMesh { Size = Vector2.One * 3.2f, Material = new StandardMaterial3D { AlbedoTexture = soft, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, ProximityFadeEnabled = true, ProximityFadeDistance = 1.2f, Roughness = 1, ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel } };
        var dust = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingRadius = 1.4f, EmissionRingInnerRadius = 0.4f, EmissionRingHeight = 0.3f, Direction = Vector3.Up, Spread = 30, InitialVelocityMin = 0.5f, InitialVelocityMax = 2.2f, RadialVelocityMin = 5, RadialVelocityMax = 11, DampingMin = 5, DampingMax = 8, Gravity = new Vector3(0.5f, 0.25f, 0), AngleMin = -180, AngleMax = 180, ScaleMin = 0.6f, ScaleMax = 1.5f, ScaleCurve = Swell(), Color = new Color(0.42f, 0.33f, 0.27f), ColorRamp = Ramp((0, new Color(1, 1, 1, 0.55f)), (0.3f, new Color(1, 1, 1, 0.32f)), (1, new Color(1, 1, 1, 0))) };
        GpuParticles3D Puffs(int amount, float life, ParticleProcessMaterial how, Mesh what, bool shadow) => new() { Amount = amount, Lifetime = life, OneShot = true, Explosiveness = 0.97f, Randomness = 0.4f, Emitting = false, ProcessMaterial = how, DrawPass1 = what, VisibilityAabb = new Aabb(-40, -20, -40, 80, 60, 80), CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };

        booms = Sfx.Load("explosion", Boom());
        for (int i = 0; i < bangs.Length; i++)
        {
            var b = bangs[i] = new Bang();
            AddChild(b.Fire = new MeshInstance3D { Mesh = box, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); AddChild(b.Wave = new MeshInstance3D { Mesh = ball, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(b.Light = new OmniLight3D { LightColor = new Color(1f, 0.6f, 0.28f), LightEnergy = 0, ShadowEnabled = i % 4 == 0, LightVolumetricFogEnergy = 2.2f, Visible = false });
            AddChild(b.Sparks = Puffs(80, 1.5f, sparks, spark, false)); AddChild(b.Rocks = Puffs(30, 3.2f, rocks, chunk, true)); AddChild(b.Dust = Puffs(26, 3.4f, dust, puff, false));
            b.Mist = new FogMaterial { Density = 0, Albedo = new Color(0.45f, 0.42f, 0.42f), EdgeFade = 0.7f }; AddChild(b.Smoke = new FogVolume { Shape = RenderingServer.FogVolumeShape.Ellipsoid, Material = b.Mist, Visible = false });
            AddChild(b.Voice = new AudioStreamPlayer3D { Stream = booms[0], UnitSize = 32, MaxDistance = 500, MaxDb = 3 });
        }
        var burnt = Burn(false); var hot = Burn(true);
        for (int i = 0; i < scorches.Length; i++) AddChild(scorches[i] = new Decal { TextureAlbedo = burnt, TextureEmission = hot, EmissionEnergy = 0, NormalFade = 0.3f, UpperFade = 0.2f, LowerFade = 0.2f, Visible = false });
        // lets sparks and rocks bounce on the real ground
        AddChild(floor = new GpuParticlesCollisionHeightField3D { Size = new Vector3(Terrain.Half * 2, 80, Terrain.Half * 2), Resolution = GpuParticlesCollisionHeightField3D.ResolutionEnum.Resolution1024, UpdateMode = GpuParticlesCollisionHeightField3D.UpdateModeEnum.WhenMoved });
    }

    public void Apply()
    {
        flames.SetShaderParameter("steps", (int)(30 * Settings.Fireballs.Share)); for (int i = 0; i < bangs.Length; i++) bangs[i].Light.ShadowEnabled = i % 4 == 0 && Settings.BlastShadows.On;
        for (int i = 0; i < scorches.Length; i++) if (i >= Settings.Scorches.Index) scorches[i].Visible = false;
    }

    public void Burst(Vector3 at, float size, Vector3 ear, bool quiet = false)
    {
        var b = bangs[next++ % bangs.Length]; b.At = at; b.Size = size; b.Age = 0; b.Life = size < 6 ? 1.1f + size * 0.2f : 2.6f + size * 0.28f;
        float reach = size * 1.5f;
        b.Fire.Position = at + Vector3.Up * reach * 0.5f; b.Fire.Scale = Vector3.One * reach; b.Fire.Visible = true; b.Fire.SetInstanceShaderParameter("seed", GD.Randf() * 20f); b.Fire.SetInstanceShaderParameter("age", 0f);
        b.Wave.Position = at; b.Wave.Visible = Settings.Shockwaves.On; b.Light.Position = at + Vector3.Up * (0.6f + size * 0.35f); b.Light.OmniRange = size * 6.5f;
        foreach (var p in new[] { b.Sparks, b.Rocks, b.Dust }) { p.Position = at + Vector3.Up * 0.35f; p.Scale = Vector3.One * Mathf.Lerp(0.45f, 1.9f, Mathf.Clamp(size / 14f, 0, 1)); p.Restart(); }
        b.Smoke.Position = at + Vector3.Up * size * 0.4f; b.Smoke.Size = new Vector3(size * 3f, size * 2f, size * 3f); b.Smoke.Visible = true;
        if (quiet) return;
        if (remap <= 0) remap = 0.4f;
        float far = ear.DistanceTo(at); b.Sound = far / 340f; b.Voice.Stream = Sfx.Any(booms); b.Voice.Position = at; b.Voice.PitchScale = Mathf.Clamp(1.25f - size * 0.045f + GD.Randf() * 0.12f, 0.55f, 1.3f); b.Voice.VolumeDb = Mathf.Lerp(-7, 3, Mathf.Clamp(size / 12f, 0, 1));
        Trauma = Math.Min(1, Trauma + Mathf.Clamp(size * 1.3f / (far + 4f), 0, 0.85f));
        Scorch(at, size * 1.7f, 1);
    }

    /// <summary>A burnt mark on the ground, glowing for a while.</summary>
    public void Scorch(Vector3 at, float wide, float hot)
    {
        int most = Settings.Scorches.Index; if (most == 0) return;
        int k = nextScorch++ % most; var d = scorches[k]; d.Position = at; d.Size = new Vector3(wide, 6, wide); d.Rotation = new Vector3(0, GD.Randf() * Mathf.Tau, 0); d.Visible = true; embers[k] = hot;
    }

    public void Tick(float dt)
    {
        Trauma = Math.Max(0, Trauma - dt * 1.15f);
        if (remap > 0 && (remap -= dt) <= 0) floor.Position = new Vector3(0, floor.Position.Y > 0 ? 0 : 0.01f, 0); // a nudge makes it measure the new craters
        for (int i = 0; i < bangs.Length; i++)
        {
            var b = bangs[i]; if (b.Sound >= 0 && (b.Sound -= dt) < 0) b.Voice.Play();
            if (b.Age > 20) continue;
            b.Age += dt; float a = b.Age / b.Life;
            b.Fire.Visible = a < 1; if (a < 1) b.Fire.SetInstanceShaderParameter("age", a);
            float w = b.Age / 0.42f; b.Wave.Visible = w < 1 && Settings.Shockwaves.On; b.Wave.Scale = Vector3.One * (0.3f + b.Size * 2.6f * (1 - MathF.Pow(1 - Math.Min(w, 1), 2.2f))); b.Wave.SetInstanceShaderParameter("strength", Math.Max(0, 1 - w));
            float glow = MathF.Exp(-b.Age * 9f) * 18f + MathF.Exp(-b.Age * 2.6f) * 3f * (0.8f + 0.2f * MathF.Sin(b.Age * 47f)); b.Light.LightEnergy = glow; b.Light.Visible = b.Age < 1.8f && i < bangs.Length * Settings.Lights.Share;
            float mist = Math.Min(b.Age / 0.8f, 1) * Math.Max(0, 1 - b.Age / 11f); b.Mist.Density = 0.16f * mist; b.Smoke.Visible = b.Age < 11f && Settings.Fog.Index > 0; b.Smoke.Position += new Vector3(0.5f, 0.12f, 0.15f) * dt;
        }
        for (int i = 0; i < scorches.Length; i++) if (embers[i] > 0) { embers[i] = Math.Max(0, embers[i] - dt * 0.11f); scorches[i].EmissionEnergy = embers[i] * embers[i] * 5f; }
    }

    static GradientTexture1D Ramp(params (float At, Color C)[] stops) => new() { Gradient = new Gradient { Offsets = Array.ConvertAll(stops, s => s.At), Colors = Array.ConvertAll(stops, s => s.C) } };
    static CurveTexture Fade() { var c = new Curve(); c.AddPoint(new Vector2(0, 1)); c.AddPoint(new Vector2(0.75f, 0.9f)); c.AddPoint(new Vector2(1, 0)); return new CurveTexture { Curve = c }; }
    static CurveTexture Swell() { var c = new Curve(); c.AddPoint(new Vector2(0, 0.25f)); c.AddPoint(new Vector2(0.25f, 0.75f)); c.AddPoint(new Vector2(1, 1)); return new CurveTexture { Curve = c }; }

    /// <summary>A ragged black star, or the embers in its cracks.</summary>
    static ImageTexture Burn(bool hot)
    {
        const int n = 256; var img = Image.CreateEmpty(n, n, true, Image.Format.Rgba8); var rag = new FastNoiseLite { Seed = 12, Frequency = 0.02f, FractalOctaves = 4 }; var crack = new FastNoiseLite { Seed = 13, Frequency = 0.035f, FractalType = FastNoiseLite.FractalTypeEnum.Ridged, FractalOctaves = 3 };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x - n / 2, y - n / 2) / (n / 2); float r = p.Length() + rag.GetNoise2D(x, y) * 0.4f + rag.GetNoise2D(p.Angle() * 60f, 0) * 0.22f, cover = Mathf.SmoothStep(0.85f, 0.25f, r) * Mathf.SmoothStep(1f, 0.8f, p.Length());
                float e = Mathf.SmoothStep(0.45f, 0.9f, crack.GetNoise2D(x, y)) * Mathf.SmoothStep(0.6f, 0.1f, r); img.SetPixel(x, y, hot ? new Color(e, e * 0.32f, e * 0.05f, 1) : new Color(0.018f, 0.015f, 0.014f, cover * 0.93f));
            }
        img.GenerateMipmaps(); return ImageTexture.CreateFromImage(img);
    }

    static AudioStreamWav Boom()
    {
        const int rate = 22050; var r = new Random(2); var data = new byte[(int)(rate * 2.6f) * 2]; float low = 0, lower = 0;
        for (int i = 0; i < data.Length / 2; i++)
        {
            float t = i / (float)rate, noise = r.NextSingle() * 2 - 1; low += (noise - low) * (0.03f + 0.35f * MathF.Exp(-t * 14f)); lower += (low - lower) * 0.06f;
            float v = noise * MathF.Exp(-t * 45f) * 0.5f + low * MathF.Exp(-t * 4.5f) * 1.7f + lower * MathF.Exp(-t * 1.6f) * 4f + MathF.Sin(Mathf.Tau * (30f * t + 14f * (1 - MathF.Exp(-t * 5f)) / 5f * 4f)) * MathF.Exp(-t * 3.4f) * 0.8f;
            short s = (short)(MathF.Tanh(v * 1.3f) * 31000); data[i * 2] = (byte)s; data[i * 2 + 1] = (byte)(s >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }
}
