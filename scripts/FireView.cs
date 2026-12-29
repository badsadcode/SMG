using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Draws all fire in one go: jets, burning ground and whoever is alight. Six lights follow the hottest places, three voices the loudest.</summary>
public partial class FireView : Node3D
{
    readonly MultiMesh tongues = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, InstanceCount = 1600, VisibleInstanceCount = 0 };
    readonly OmniLight3D[] lights = new OmniLight3D[6]; readonly AudioStreamPlayer3D[] roars = new AudioStreamPlayer3D[3]; readonly List<(Vector3 At, float Heat)> hot = new(); int n; float time, spat;
    readonly AudioStream[] spits = Sfx.Load("bugfire"); readonly AudioStreamPlayer3D spit = new() { UnitSize = 12, MaxDistance = 180 };

    public override void _Ready()
    {
        AddChild(spit);
        var noise = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, Noise = new FastNoiseLite { Seed = 31, Frequency = 0.018f, FractalOctaves = 4 } };
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/flame.gdshader") }; m.SetShaderParameter("noise", noise); tongues.Mesh = new QuadMesh { Size = Vector2.One, Material = m };
        AddChild(new MultiMeshInstance3D { Multimesh = tongues, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-190, -40, -190, 380, 120, 380) });
        for (int i = 0; i < lights.Length; i++) AddChild(lights[i] = new OmniLight3D { LightColor = new Color(1f, 0.5f, 0.16f), OmniRange = 13, LightEnergy = 0, LightVolumetricFogEnergy = 1.6f });
        var roar = Sfx.One("flame") ?? Roar(); if (roar is AudioStreamOggVorbis o) o.Loop = true; for (int i = 0; i < roars.Length; i++) { AddChild(roars[i] = new AudioStreamPlayer3D { Stream = roar, UnitSize = 9, MaxDistance = 150, VolumeDb = -60, PitchScale = 0.92f + i * 0.08f }); }
    }

    void Tongue(Vector3 at, Vector3 along, float wide, float tall, float age, float id, float rising, float bright)
    {
        if (n >= tongues.InstanceCount) return;
        along = along.LengthSquared() > 0.001f ? along.Normalized() : Vector3.Up; Vector3 x = along.Cross(MathF.Abs(along.Y) > 0.95f ? Vector3.Right : Vector3.Up).Normalized();
        tongues.SetInstanceTransform(n, new Transform3D(x * wide, along * tall, x.Cross(along), at)); tongues.SetInstanceCustomData(n++, new Color(age, id, rising, bright));
    }

    public void Draw(Battle b, float dt, Vector3 ear)
    {
        n = 0; time += dt; hot.Clear();
        void Heat(Vector3 at, float much) { for (int i = 0; i < hot.Count; i++) if (hot[i].At.DistanceSquaredTo(at) < 30) { hot[i] = (hot[i].At.Lerp(at, much / (hot[i].Heat + much)), hot[i].Heat + much); return; } hot.Add((at, much)); }
        foreach (var f in b.Blazes)
        {
            float grow = Mathf.Min(1, f.Age * 2.5f) * Mathf.Min(1, f.Left * 0.7f), id = f.Pos.X * 0.37f + f.Pos.Z * 0.71f; id -= MathF.Floor(id); int many = f.Pos.DistanceSquaredTo(ear) < 1600 ? 5 : 3;
            for (int i = 0; i < many; i++) { float a = (id + i / (float)many) * Mathf.Tau, r = i == 0 ? 0 : f.Size * 0.62f, tall = f.Size * (i == 0 ? 1.7f : 1.15f) * (0.85f + 0.15f * MathF.Sin(time * 5 + i * 2 + id * 9)) * grow; Tongue(b.Ground.Snap(f.Pos + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * r) + Vector3.Up * tall * 0.4f, Vector3.Up, f.Size * 1.05f, tall, 1 - grow, id + i * 0.23f, 1, 1); }
            Heat(f.Pos + Vector3.Up * 0.8f, 0.5f * grow);
        }
        foreach (var u in b.Units)
        {
            if (u.Kind == Kind.Nest) { float worn = 1 - u.Hp / u.MaxHp; int spots = u.Alive ? (int)MathF.Ceiling(worn * 10 - 0.3f) : u.DeadFor < 30 ? 9 : 0; for (int i = 0; i < spots; i++) { float a = i * 2.4f, tall = 3f + worn * 2.6f, r = 5.1f - i % 3 * 0.9f; Tongue(u.Pos + new Vector3(MathF.Sin(a) * r, 1.9f + i % 3 * 1.3f, MathF.Cos(a) * r), Vector3.Up, 2.4f, tall, 0.1f, i * 0.137f, 1, 1); } if (spots > 0) Heat(u.Pos + Vector3.Up * 3, spots * 0.4f); }
            if (u.Kind == Kind.Scorcher && u.Alive && u.Fired < 0.1f && spits.Length > 0 && time - spat > 1.6f) { spat = time; spit.Stream = Sfx.Any(spits); spit.Position = u.Pos; spit.PitchScale = 0.92f + GD.Randf() * 0.16f; spit.Play(); }
            if (u.Possessed || u.Alight <= 0 && !(u.Charred && u.DeadFor < 5)) continue;
            float left = u.Alive ? MathF.Min(1, u.Alight * 1.5f) : 1 - u.DeadFor / 5; int many = u.Kind == Kind.Brute ? 6 : 3; float size = u.Kind == Kind.Brute ? 1.6f : u.Kind == Kind.Nest ? 2.4f : 0.75f;
            for (int i = 0; i < many; i++) { float a = i * 2.1f + u.Variety * 6; Vector3 at = (u.Alive ? u.Middle : (u.Lies ?? u.Pos) + Vector3.Up * 0.35f) + new Vector3(MathF.Sin(a), (i % 3 - 1) * 0.55f, MathF.Cos(a)) * u.Radius * 0.7f; Tongue(at + Vector3.Up * size * 0.35f, Vector3.Up, size, size * 1.7f * left, 1 - left, u.Variety + i * 0.3f, 1, 1); }
            Heat(u.Middle, 0.35f * left);
        }
        foreach (var g in b.Gulps)
        {
            float age = g.Age / g.Life, size = g.Player ? g.Size * 1.35f + 0.08f : g.Size, id = g.Born; Tongue(g.Pos, g.Speed, size * 1.25f, size * 1.2f + 1.5f * (1 - age * 0.5f), age, id, 0, 1);
            if (g.Player && g.Age > 0.03f) Tongue(g.Pos - g.Speed * 0.028f, g.Speed, size * 1.15f, size * 1.2f + 1.5f * (1 - age * 0.5f), age, id + 0.41f, 0, 1.15f); // seen from this close, the jet needs more Heat(g.Pos, 0.25f);
        }
        tongues.VisibleInstanceCount = n;
        hot.Sort((p, q) => (q.Heat / (20 + q.At.DistanceTo(ear))).CompareTo(p.Heat / (20 + p.At.DistanceTo(ear))));
        for (int i = 0; i < lights.Length; i++) { var l = lights[i]; float want = i < hot.Count && i < lights.Length * Settings.Lights.Share ? MathF.Min(4.5f, 1f + hot[i].Heat) * (0.85f + 0.15f * MathF.Sin(time * 31 + i * 2)) : 0; if (i < hot.Count) l.Position = hot[i].At + Vector3.Up * 0.6f; l.LightEnergy = Mathf.Lerp(l.LightEnergy, want, 1 - MathF.Exp(-dt * 12)); l.Visible = l.LightEnergy > 0.03f; }
        for (int i = 0; i < roars.Length; i++) { var r = roars[i]; bool on = i < hot.Count && hot[i].Heat > 0.4f; if (on) r.Position = hot[i].At; r.VolumeDb = Mathf.MoveToward(r.VolumeDb, on ? Mathf.LinearToDb(Mathf.Clamp(hot[i].Heat / 4, 0.12f, 1)) - 5 : -60, dt * 160); if (on && !r.Playing) r.Play(GD.Randf() * 0.4f); else if (!on && r.VolumeDb < -50 && r.Playing) r.Stop(); }
    }

    /// <summary>A steady roar made from noise, for whoever has no sound files.</summary>
    public static AudioStreamWav Roar()
    {
        const int rate = 22050; var r = new Random(4); int count = rate * 2; var v = new float[count + 2000]; float low = 0, slow = 0; for (int i = 0; i < v.Length; i++) { float x = r.NextSingle() * 2 - 1; low += (x - low) * 0.16f; slow += (x - slow) * 0.012f; v[i] = low * 0.9f + slow * 3.2f; }
        var data = new byte[count * 2]; for (int i = 0; i < count; i++) { float x = i < 2000 ? Mathf.Lerp(v[count + i], v[i], i / 2000f) : v[i]; short s = (short)(MathF.Tanh(x) * 26000); data[i * 2] = (byte)s; data[i * 2 + 1] = (byte)(s >> 8); }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data, LoopMode = AudioStreamWav.LoopModeEnum.Forward, LoopEnd = count };
    }
}
