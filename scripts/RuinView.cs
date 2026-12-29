using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>
/// Draws the ruins, a mesh for every slab: a box with worn corners and chipped edges. When one gives way it breaks into Voronoi pieces that
/// Godot's physics throws about. A slab that only lost its support falls whole and breaks where it lands. Pieces that lie still stop costing anything.
/// </summary>
public partial class RuinView : Node3D
{
    static readonly FastNoiseLite Chips = new() { Seed = 12, Frequency = 0.55f, FractalOctaves = 3 };
    static int MostMoving => (int)(220 * Settings.Rubble.Share); static int MostRubble => (int)(420 * Settings.Rubble.Share); const float Weight = 2.2f;
    sealed class Chunk { public RigidBody3D Body = null!; public int Slab = -1; public float Age; public Vector3 Speed; public bool Still; }
    readonly Terrain land = null!; readonly Ruins ruins = null!; readonly ShaderMaterial skin = null!; readonly MeshInstance3D[] slabs = null!; readonly StaticBody3D[] solid = null!;
    readonly List<Chunk> chunks = new(); readonly Dictionary<Vector2I, (StaticBody3D Body, HeightMapShape3D Map)> floors = new(); readonly Random r = new(5); readonly GpuParticles3D[] dust = new GpuParticles3D[10]; int nextDust;
    const int Tile = 40;

    public RuinView() { }
    public RuinView(Terrain t, Texture2D noise, Texture2D bumps)
    {
        land = t; ruins = t.Ruins; skin = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/ruin.gdshader") }; skin.SetShaderParameter("noise", noise); skin.SetShaderParameter("bumps", bumps);
        slabs = new MeshInstance3D[ruins.Slabs.Count]; solid = new StaticBody3D[slabs.Length];
        for (int i = 0; i < slabs.Length; i++)
        {
            var s = ruins.Slabs[i]; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); Stone(st, s, 0); st.GenerateNormals(); var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, skin); AddChild(slabs[i] = new MeshInstance3D { Mesh = mesh });
            if (s.Lit) continue;
            AddChild(solid[i] = new StaticBody3D { Transform = new Transform3D(s.Turn, s.At) }); solid[i].AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = s.Size * new Vector3(0.9f * (1 + s.Taper) / 2, 0.92f, 0.9f * (1 + s.Taper) / 2) } });
        }
        var soft = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = Vector2.One * 0.5f, FillTo = new Vector2(1, 0.5f), Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } } };
        var how = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 1.2f, Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 0.8f, InitialVelocityMax = 3.5f, DampingMin = 1.5f, DampingMax = 3, Gravity = new Vector3(0.4f, -0.25f, 0), ScaleMin = 0.7f, ScaleMax = 1.8f, AngleMax = 360, Color = new Color(0.55f, 0.48f, 0.4f, 0.42f), ColorRamp = new GradientTexture1D { Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 0.4f, 1f } } } };
        for (int i = 0; i < dust.Length; i++) AddChild(dust[i] = new GpuParticles3D { Amount = 26, Lifetime = 3.2f, OneShot = true, Explosiveness = 0.9f, Emitting = false, ProcessMaterial = how, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityAabb = new Aabb(-12, -8, -12, 24, 24, 24), DrawPass1 = new QuadMesh { Size = Vector2.One * 2.4f, Material = new StandardMaterial3D { AlbedoTexture = soft, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, ProximityFadeEnabled = true, ProximityFadeDistance = 1f } } });
    }

    readonly AudioStream[] falls = Sfx.Load("collapse"), thuds = Sfx.Load("stone"); readonly AudioStreamPlayer3D[] voices = new AudioStreamPlayer3D[6]; int nextVoice; ulong lastFall, lastThud;
    void Sound(AudioStream[] what, Vector3 at, float pitch, float volume, ref ulong last, ulong gap)
    {
        ulong now = Time.GetTicksMsec(); if (what.Length == 0 || now - last < gap) return;
        last = now; int i = nextVoice++ % voices.Length; if (voices[i] == null) AddChild(voices[i] = new AudioStreamPlayer3D { Bus = "Battle", UnitSize = 18, MaxDistance = 300 }); var v = voices[i]; v.Stream = Sfx.Any(what); v.Position = at; v.PitchScale = pitch * (0.9f + GD.Randf() * 0.2f); v.VolumeDb = volume; v.Play();
    }

    void Dust(Vector3 at, float size) { var d = dust[nextDust++ % dust.Length]; d.Position = at; d.Scale = Vector3.One * size; d.Restart(); }

    /// <summary>Call before the craters are marked as drawn.</summary>
    public void Tick(float dt)
    {
        foreach (var (at, reach) in land.Fresh)
        {
            foreach (var (tile, floor) in floors) if (MathF.Abs(at.X - tile.X * Tile) < Tile / 2 + reach + 2 && MathF.Abs(at.Z - tile.Y * Tile) < Tile / 2 + reach + 2) Shape(tile, floor.Map);
            foreach (var c in chunks) if (c.Still && c.Body.Position.DistanceTo(at) is var d && d < reach * 1.2f) { Wake(c); c.Body.LinearVelocity = Away(c.Body.Position, at) * 9f * (1 - d / (reach * 1.3f)); }
        }
        foreach (var f in land.Ruins.Collapse.Falls)
        {
            var s = ruins.Slabs[f.Slab]; slabs[f.Slab].Visible = false; solid[f.Slab]?.QueueFree();
            if (s.Lit) continue;
            Sound(falls, s.At, 1, -1, ref lastFall, 700);
            if (f.Shattered) { Dust(s.At, Mathf.Clamp(s.Size.Length() * 0.3f, 0.7f, 2f)); Shatter(s, Transform3D.Identity, f.From, f.Size, Vector3.Zero); }
            else { Transform3D at = new(Basis.Identity, s.At); var c = Body(slabs[f.Slab].Mesh, new BoxShape3D { Size = s.Size * 0.9f }, s.At, s.At, s.Size.X * s.Size.Y * s.Size.Z, s.Turn, -s.At); c.Slab = f.Slab; c.Body.AngularVelocity = new Vector3(r.NextSingle() - 0.5f, r.NextSingle() - 0.5f, r.NextSingle() - 0.5f) * 0.9f; c.Body.LinearVelocity = Away(s.At, f.From) with { Y = 0 } * 1.2f; }
        }
        land.Ruins.Collapse.Falls.Clear();

        int moving = 0;
        for (int i = chunks.Count - 1; i >= 0; i--)
        {
            var c = chunks[i]; if (c.Still) continue;
            c.Age += dt; moving++; Vector3 now = c.Body.LinearVelocity;
            if (c.Slab >= 0 && c.Age > 0.15f && (now - c.Speed).Length() > 3.2f)
            {
                var s = ruins.Slabs[c.Slab]; chunks.RemoveAt(i); Vector3 low = c.Body.Position + Vector3.Down; Dust(c.Body.Position, 1.2f); Sound(thuds, c.Body.Position, 1, -2, ref lastThud, 90); Shatter(s, c.Body.Transform * new Transform3D(Basis.Identity, -s.At), low, 0, c.Speed * 0.45f); c.Body.QueueFree(); continue;
            }
            c.Speed = now; if (c.Body.Sleeping || c.Age > 14 || c.Body.Position.Y < land.Height(c.Body.Position.X, c.Body.Position.Z) - 4) { c.Still = true; c.Body.Freeze = true; }
        }
        // too much rubble: the oldest goes, and with too many pieces in the air the oldest stop where they lie
        while (chunks.Count > MostRubble) { chunks[0].Body.QueueFree(); chunks.RemoveAt(0); }
        for (int i = 0; i < chunks.Count && moving > MostMoving; i++) if (!chunks[i].Still && chunks[i].Age > 2.5f) { chunks[i].Still = true; chunks[i].Body.Freeze = true; moving--; }
    }

    static void Wake(Chunk c) { c.Still = false; c.Age = 0; c.Body.Freeze = false; c.Body.Sleeping = false; }
    static Vector3 Away(Vector3 p, Vector3 from) { Vector3 v = p - from; return v.LengthSquared() < 0.01f ? Vector3.Up : (v.Normalized() + Vector3.Up * 0.5f).Normalized(); }

    /// <summary>Breaks a slab that stands (or lies) at `moved` from its old place.</summary>
    void Shatter(Slab s, Transform3D moved, Vector3 blow, float force, Vector3 speed)
    {
        float volume = s.Size.X * s.Size.Y * s.Size.Z; int pieces = Math.Max(4, (int)(Math.Clamp((int)(5 + volume * 0.9f), 6, 16) * (0.4f + 0.6f * Settings.Rubble.Share))); Vector3 then = moved.AffineInverse() * blow;
        foreach (var cell in Voronoi.Break(s, then, pieces, r))
        {
            Vector3 mid = Vector3.Zero; int n = 0; foreach (var f in cell) foreach (var p in f.Points) { mid += p; n++; } mid /= n; float v = Voronoi.Volume(cell, mid); if (v < 0.004f) continue;
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(uint.MaxValue); float shade = Shade(s); var points = new List<Vector3>();
            foreach (var f in cell)
            {
                foreach (var p in f.Points) points.Add((p - mid) * 0.95f);
                for (int i = 2; i < f.Points.Count; i++)
                {
                    Vector3 a = f.Points[0], b = f.Points[i - 1], c = f.Points[i]; if ((b - a).Cross(c - a).Dot(f.Normal) > 0) (b, c) = (c, b);
                    foreach (var p in new[] { a, b, c }) { st.SetNormal(f.Normal); st.SetColor(new Color(0, shade, f.Fresh ? 1 : 0)); st.AddVertex(p - mid); }
                }
            }
            var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, skin); Vector3 at = moved * mid; var chunk = Body(mesh, new ConvexPolygonShape3D { Points = points.ToArray() }, at, mid, v, Basis.Identity, Vector3.Zero); chunk.Body.Basis = moved.Basis;
            float near = force > 0 ? Mathf.Clamp(1 - at.DistanceTo(blow) / (force * 1.6f), 0.08f, 1) : 0; chunk.Body.LinearVelocity = speed + Away(at, blow) * near * (4 + force * 0.9f) * (0.6f + r.NextSingle() * 0.8f) * MathF.Min(1.5f, MathF.Pow(1 / MathF.Max(v, 0.1f), 0.25f)); chunk.Body.AngularVelocity = new Vector3(r.NextSingle() - 0.5f, r.NextSingle() - 0.5f, r.NextSingle() - 0.5f) * (2 + near * 9);
        }
    }

    Chunk Body(Mesh mesh, Shape3D shape, Vector3 at, Vector3 home, float volume, Basis shapeTurn, Vector3 meshAt)
    {
        Floor(at); var b = new RigidBody3D { Position = at, Mass = MathF.Max(0.05f, volume * Weight), PhysicsMaterialOverride = rough, ContinuousCd = volume < 0.1f, AngularDamp = 0.6f }; b.AddChild(new CollisionShape3D { Shape = shape, Basis = shapeTurn }); var m = new MeshInstance3D { Mesh = mesh, Position = meshAt }; b.AddChild(m); AddChild(b);
        m.SetInstanceShaderParameter("home", home + meshAt); var c = new Chunk { Body = b }; chunks.Add(c); return c;
    }
    readonly PhysicsMaterial rough = new() { Friction = 0.9f, Bounce = 0.08f };

    /// <summary>The ground is solid only in tiles where something has fallen, and only as it is now.</summary>
    public void Floor(Vector3 at)
    {
        int ci = (int)MathF.Round(at.X / Tile), cj = (int)MathF.Round(at.Z / Tile);
        for (int j = cj - 1; j <= cj + 1; j++) for (int i = ci - 1; i <= ci + 1; i++)
        {
            var tile = new Vector2I(i, j); if (floors.ContainsKey(tile) || MathF.Abs(at.X - i * Tile) > Tile / 2 + 9 || MathF.Abs(at.Z - j * Tile) > Tile / 2 + 9) continue;
            var map = new HeightMapShape3D { MapWidth = Tile + 1, MapDepth = Tile + 1 }; Shape(tile, map); var body = new StaticBody3D { Position = new Vector3(i * Tile, 0, j * Tile), PhysicsMaterialOverride = rough }; body.AddChild(new CollisionShape3D { Shape = map }); floors[tile] = (body, map);
            foreach (var s in land.Stones) if (s is { Slab: < 0, Owner: null } && MathF.Abs(s.Pos.X - i * Tile) <= Tile / 2 && MathF.Abs(s.Pos.Z - j * Tile) <= Tile / 2) { float tall = MathF.Max(0.3f, s.Top - s.Pos.Y) + 1; body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = s.Radius * 0.85f, Height = tall }, Position = s.Pos - body.Position + Vector3.Up * (tall / 2 - 1) }); }
            AddChild(body);
        }
    }
    void Shape(Vector2I tile, HeightMapShape3D map)
    {
        var h = new float[(Tile + 1) * (Tile + 1)]; int x = tile.X * Tile - Tile / 2 + (int)Terrain.Half, z = tile.Y * Tile - Tile / 2 + (int)Terrain.Half;
        for (int j = 0; j <= Tile; j++) for (int i = 0; i <= Tile; i++) h[j * (Tile + 1) + i] = land.Heights[Math.Clamp(z + j, 0, Terrain.Size - 1) * Terrain.Size + Math.Clamp(x + i, 0, Terrain.Size - 1)];
        map.MapData = h;
    }
    public int Moving { get { int n = 0; foreach (var c in chunks) if (!c.Still) n++; return n; } }
    public int Rubble => chunks.Count;

    static float Shade(Slab s) { float q = (s.At.X * 0.37f + s.At.Z * 0.71f + s.At.Y * 0.9f) % 1f; return q < 0 ? q + 1 : q; }

    static int Stone(SurfaceTool st, Slab s, int first)
    {
        Vector3 h = s.Size / 2; float round = s.Lit ? 0 : MathF.Min(0.13f, MathF.Min(h.X, MathF.Min(h.Y, h.Z)) * 0.4f);
        foreach (var n in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            Vector3 u = MathF.Abs(n.Y) > 0.5f ? Vector3.Right : Vector3.Up, v = n.Cross(u); float hu = MathF.Abs(h.Dot(u)), hv = MathF.Abs(h.Dot(v)), hn = MathF.Abs(h.Dot(n)); int a = s.Lit ? 1 : Steps(hu), b = s.Lit ? 1 : Steps(hv);
            for (int j = 0; j <= b; j++) for (int i = 0; i <= a; i++)
            {
                Vector3 p = n * hn + u * Along(i, a, hu, round) + v * Along(j, b, hv, round), core = p.Clamp(-(h - Vector3.One * round), h - Vector3.One * round);
                if (round > 0) p = core + (p - core).Normalized() * round;
                float edge = MathF.Min(1, (p - core).Length() > 0 ? (p - core).Normalized().Abs()[(int)((p - core).Abs().MaxAxisIndex())] < 0.97f ? 1 : 0.35f : 0.35f), narrow = Mathf.Lerp(1, s.Taper, (p.Y + h.Y) / s.Size.Y); p.X *= narrow; p.Z *= narrow;
                Vector3 w = s.At + s.Turn * p; if (round > 0) w -= s.Turn * p.Normalized() * MathF.Max(0, Chips.GetNoise3Dv(w) + 0.12f) * 0.42f * edge;
                st.SetColor(new Color(s.Lit ? 1 : 0, Shade(s), 0)); st.SetSmoothGroup(uint.MaxValue); st.AddVertex(w);
            }
            for (int j = 0; j < b; j++) for (int i = 0; i < a; i++) { int k = first + j * (a + 1) + i; foreach (int x in new[] { k, k + a + 1, k + 1, k + 1, k + a + 1, k + a + 2 }) st.AddIndex(x); }
            first += (a + 1) * (b + 1);
        }
        return first;
    }

    /// <summary>One narrow strip at each edge for the rounding, the rest in pieces of about 0.6 m.</summary>
    static int Steps(float half) => 2 + Math.Clamp((int)(half * 2 / 0.6f), 1, 12);
    static float Along(int i, int n, float half, float round) => i == 0 ? -half : i == n ? half : n == 1 ? 0 : Mathf.Lerp(-half + round, half - round, (i - 1) / (float)(n - 2));
}
