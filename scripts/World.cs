using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Ground, rocks, sun, sky and air. Only looks: the heights come from Terrain.</summary>
public partial class World : Node3D
{
    static readonly Vector3 SunTurn = new(-21, 58, 0);
    /// <summary>The way from the ground to the sun.</summary>
    public static readonly Vector3 ToSun = Basis.FromEuler(SunTurn * Mathf.Pi / 180f).Z;
    const int Patch = 30, Across = (Terrain.Size - 1) / Patch;
    readonly Terrain land = null!; readonly ShaderMaterial ground = null!; readonly Plants plants = null!; public readonly RuinView Ruins = null!;
    readonly MeshInstance3D[] patches = new MeshInstance3D[Across * Across]; readonly Godot.Environment air = null!; readonly DirectionalLight3D sun = null!; readonly HashSet<int> stale = new(); static readonly int[] weave = Weave();

    public World() { }
    public World(Terrain t)
    {
        var noise = new NoiseTexture2D { Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, Noise = new FastNoiseLite { Seed = 3, Frequency = 0.02f, FractalOctaves = 5 } };
        var bumps = new NoiseTexture2D { Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, AsNormalMap = true, BumpStrength = 7f, Noise = new FastNoiseLite { Seed = 4, Frequency = 0.03f, FractalOctaves = 5 } };
        land = t; ground = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/ground.gdshader") };
        ground.SetShaderParameter("noise", noise); ground.SetShaderParameter("bumps", bumps);
        for (int k = 0; k < patches.Length; k++) AddChild(patches[k] = new MeshInstance3D { Mesh = Draw(k) });
        AddChild(plants = new Plants(t, 21));

        foreach (var r in t.Rocks) { var rock = GD.Load<PackedScene>($"res://assets/rocks/{r.Model}.glb").Instantiate<Node3D>(); rock.Transform = new Transform3D(new Basis(Vector3.Up, r.Turn).Scaled(Vector3.One * r.Scale), r.Pos); AddChild(rock); }
        AddChild(Ruins = new RuinView(t, noise, bumps));

        AddChild(sun = new DirectionalLight3D
        {
            RotationDegrees = SunTurn, LightColor = new Color(1f, 0.84f, 0.66f), LightEnergy = 2.7f, LightAngularDistance = 0.6f, LightVolumetricFogEnergy = 1.6f,
            ShadowEnabled = true, ShadowBlur = 1.2f, DirectionalShadowMaxDistance = 190f, DirectionalShadowBlendSplits = true,
        });
        var sky = new ProceduralSkyMaterial { SkyTopColor = new Color(0.07f, 0.17f, 0.3f), SkyHorizonColor = new Color(0.62f, 0.58f, 0.55f), GroundHorizonColor = new Color(0.36f, 0.38f, 0.4f), GroundBottomColor = new Color(0.07f, 0.06f, 0.07f), SkyCurve = 0.11f, SunAngleMax = 14f, SunCurve = 0.08f };
        AddChild(new WorldEnvironment
        {
            Environment = air = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky }, AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = 1.0f,
                TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 1.15f,
                SsaoEnabled = true, SsaoRadius = 1.4f, SsaoIntensity = 2.2f, SsilEnabled = true, SsilIntensity = 0.8f,
                GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.04f, GlowHdrThreshold = 1.1f,
                VolumetricFogEnabled = true, VolumetricFogDensity = 0.005f, VolumetricFogAlbedo = new Color(0.72f, 0.8f, 0.86f), VolumetricFogAnisotropy = 0.55f, VolumetricFogLength = 170f, VolumetricFogAmbientInject = 0.15f,
                FogEnabled = true, FogLightColor = new Color(0.36f, 0.42f, 0.48f), FogDensity = 0.0016f, FogSunScatter = 0.25f, FogAerialPerspective = 0.4f,
                AdjustmentEnabled = true, AdjustmentContrast = 1.08f, AdjustmentSaturation = 1.12f,
            },
        });
        // low mist lying in the hollows
        for (int i = 0; i < 5; i++)
            AddChild(new FogVolume { Position = t.Snap(new Vector3((i - 2) * 55f, 0, -30f + i % 2 * 50f)), Size = new Vector3(80, 9, 60), Material = new FogMaterial { Density = 0.035f, Albedo = new Color(0.75f, 0.72f, 0.8f), HeightFalloff = 0.4f, EdgeFade = 0.6f } });
    }

    /// <summary>Takes over what the player chose in the options.</summary>
    public void Apply()
    {
        int s = Settings.Shadows.Index; sun.ShadowEnabled = s > 0; sun.DirectionalShadowMaxDistance = Settings.ShadowReach.Value;
        sun.DirectionalShadowMode = s < 2 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Parallel4Splits; sun.DirectionalShadowBlendSplits = s > 2;
        RenderingServer.DirectionalShadowAtlasSetSize(new[] { 1024, 1024, 2048, 4096, 8192 }[s], true); RenderingServer.DirectionalSoftShadowFilterSetQuality(new[] { RenderingServer.ShadowQuality.Hard, RenderingServer.ShadowQuality.Hard, RenderingServer.ShadowQuality.SoftVeryLow, RenderingServer.ShadowQuality.SoftLow, RenderingServer.ShadowQuality.SoftMedium }[s]);

        int f = Settings.Fog.Index; air.VolumetricFogEnabled = f > 0; air.FogDensity = f > 0 ? 0.0016f : 0.0042f; // without the real fog the plain haze gets thicker, or the far hills look cut out
        if (f > 0) RenderingServer.EnvironmentSetVolumetricFogVolumeSize(new[] { 32, 48, 64, 112 }[f], new[] { 32, 32, 64, 96 }[f]);

        int o = Settings.Occlusion.Index; air.SsaoEnabled = o > 0; air.SsilEnabled = Settings.Bounce.On; var fine = new[] { RenderingServer.EnvironmentSsaoQuality.VeryLow, RenderingServer.EnvironmentSsaoQuality.VeryLow, RenderingServer.EnvironmentSsaoQuality.Medium, RenderingServer.EnvironmentSsaoQuality.High };
        RenderingServer.EnvironmentSetSsaoQuality(fine[o], o < 3, 0.5f, 2, 50, 300); RenderingServer.EnvironmentSetSsilQuality(o == 3 ? RenderingServer.EnvironmentSsilQuality.High : RenderingServer.EnvironmentSsilQuality.Medium, true, 0.5f, 4, 50, 300);
        air.GlowEnabled = Settings.Glow.Value > 0; air.GlowIntensity = 0.7f * Settings.Glow.Share; air.TonemapExposure = 1.15f * Settings.Brightness.Share; ground.SetShaderParameter("gore", Settings.Gore.Index); plants.Show(Settings.Plants.Share);
    }

    public void Bleed(Blood b) { ground.SetShaderParameter("blood", b.Map); ground.SetShaderParameter("fresh", b.Fresh); }

    /// <summary>Redraws only the patches a crater touched, and clears its plants.</summary>
    public void Tick(float dt)
    {
        Ruins.Tick(dt);
        foreach (var (at, reach) in land.Fresh)
        {
            plants.Clear(at, reach * 0.95f);
            int C(float v) => Math.Clamp((int)((v + Terrain.Half) / (Patch * Terrain.Cell)), 0, Across - 1);
            for (int j = C(at.Z - reach - 2); j <= C(at.Z + reach + 2); j++) for (int i = C(at.X - reach - 2); i <= C(at.X + reach + 2); i++) stale.Add(j * Across + i);
        }
        land.Fresh.Clear();
        foreach (int k in stale) patches[k].Mesh = Draw(k);
        stale.Clear();
    }

    ArrayMesh Draw(int patch)
    {
        const int n = Patch + 1; int i0 = patch % Across * Patch, j0 = patch / Across * Patch;
        var pos = new Vector3[n * n]; var nor = new Vector3[n * n]; var tan = new float[n * n * 4]; var uv = new Vector2[n * n]; var col = new Color[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * n + i, gi = i0 + i, gj = j0 + j; float x = gi * Terrain.Cell - Terrain.Half, z = gj * Terrain.Cell - Terrain.Half;
                float H(int a, int b) => land.Heights[Math.Clamp(b, 0, Terrain.Size - 1) * Terrain.Size + Math.Clamp(a, 0, Terrain.Size - 1)];
                pos[k] = new Vector3(x, H(gi, gj), z); uv[k] = new Vector2(x, z); col[k] = new Color(land.Dug[gj * Terrain.Size + gi], 0, 0);
                nor[k] = new Vector3(H(gi - 1, gj) - H(gi + 1, gj), 2 * Terrain.Cell, H(gi, gj - 1) - H(gi, gj + 1)).Normalized(); tan[k * 4] = 1; tan[k * 4 + 3] = 1;
            }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = pos; arr[(int)Mesh.ArrayType.Normal] = nor; arr[(int)Mesh.ArrayType.Tangent] = tan; arr[(int)Mesh.ArrayType.TexUV] = uv; arr[(int)Mesh.ArrayType.Color] = col; arr[(int)Mesh.ArrayType.Index] = weave;
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); mesh.SurfaceSetMaterial(0, ground); return mesh;
    }

    static int[] Weave()
    {
        const int n = Patch + 1; var idx = new int[Patch * Patch * 6]; int q = 0;
        for (int j = 0; j < Patch; j++) for (int i = 0; i < Patch; i++) { int a = j * n + i; foreach (int v in new[] { a, a + 1, a + n, a + 1, a + n + 1, a + n }) idx[q++] = v; }
        return idx;
    }
}
