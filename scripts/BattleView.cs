using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Draws the battle: one MultiMesh per kind of unit, plus tracers, flashes, dust and gunfire.</summary>
public partial class BattleView : Node3D
{
    readonly Battle battle = null!; public readonly Ragdolls Dolls = null!;
    readonly Dictionary<Kind, MultiMesh> crowd = new();
    readonly Soldier[] soldiers = new Soldier[Soldier.Looks.Length]; readonly MultiMesh[] close = new MultiMesh[Soldier.Looks.Length], distant = new MultiMesh[Soldier.Looks.Length], shade = new MultiMesh[Soldier.Looks.Length]; public readonly Blood Blood = new();
    float Close => Settings.NearDetail.Value; readonly List<MultiMeshInstance3D> casters = new(), shades = new();
    readonly MultiMesh cocoons = null!; MultiMesh rings = null!, tracers = null!;
    readonly List<(Vector3 From, Vector3 Dir, float Length, float Age)> flying = new();
    readonly OmniLight3D[] flashes = new OmniLight3D[14];
    readonly AudioStreamPlayer3D[] guns = new AudioStreamPlayer3D[14];
    readonly AudioStream[] whistles = Sfx.Load("whistle"); readonly AudioStreamPlayer3D[] whistlers = new AudioStreamPlayer3D[4]; int falls;
    MultiMesh globs = null!; readonly GpuParticles3D[] splashes = new GpuParticles3D[12]; readonly AudioStreamPlayer3D[] voices = new AudioStreamPlayer3D[10];
    AudioStream[] shots = null!; readonly AudioStream[] screeches = Sfx.Load("screech"), deaths = Sfx.Load("death"), screams = Sfx.Load("scream"); int nextSplash, nextVoice; float screechIn = 2f, cryGap, deathGap, screamGap;
    MultiMesh shells = null!; Explosions bangs = null!; readonly FireView fire = new(); readonly Dictionary<Unit, OmniLight3D> lamps = new();
    /// <summary>A player is in a trooper: no rings on the ground.</summary>
    public bool Inside;
    /// <summary>An order being drawn: the places, and the arrow that shows where they will look.</summary>
    public readonly List<Vector3> Plan = new(); public (Vector3 At, Vector3 Way)? Arrow;
    MeshInstance3D arrow = null!; ImageTexture? levels;
    public float Trauma => bangs.Trauma;
    int nextFlash, nextGun; float gunGap;
    const float TracerSpeed = 260f;

    public BattleView() { }
    public BattleView(Battle b)
    {
        battle = b; var shader = GD.Load<Shader>("res://assets/unit.gdshader");
        ShaderMaterial Skin(float stride, float lift, float shine, float wound = 0.6f, float dent = 0, float flap = 0) { var m = new ShaderMaterial { Shader = shader }; m.SetShaderParameter("stride", stride); m.SetShaderParameter("lift", lift); m.SetShaderParameter("shine", shine); m.SetShaderParameter("wound", wound); m.SetShaderParameter("dent", dent); m.SetShaderParameter("flap", flap); return m; }
        AddChild(Dolls = new Ragdolls(b.Ground));
        void Bug(Kind kind, MeshKit kit, float stride, float lift, int most, float weight, float wound, float dent, float flap = 0)
        {
            crowd[kind] = Crowd(kit.Build(Skin(stride, lift, 1, wound, dent, flap)), most);
            Dolls.Add(kind, kit.Pieces(home => { var m = Skin(0, 0, 1); m.SetShaderParameter("home", home); return m; }), weight, most / 2, Crowd);
        }
        Bug(Kind.Skitter, Models.Skitter(), 0.3f, 0.22f, 1400, 8, 0.6f, 0.04f); Bug(Kind.Brute, Models.Brute(), 0.6f, 0.45f, 200, 90, 0.75f, 0.26f); Bug(Kind.Slinger, Models.Slinger(), 0.42f, 0.3f, 300, 14, 0.45f, 0.1f); Bug(Kind.Scorcher, Models.Scorcher(), 0.36f, 0.24f, 300, 25, 0.55f, 0.16f); Bug(Kind.Moth, Models.Moth(), 0, 0, 300, 5, 0.6f, 0.05f, 0.75f);
        crowd[Kind.Nest] = Crowd(Models.Nest().Build(Skin(0, 0, 0, 1.7f, 0.5f)), 8);

        cocoons = Crowd(Models.Cocoon().Build(Skin(0, 0, 0, 0.7f, 0.12f)), Battle.MostCaptives);

        StandardMaterial3D Light(Color c, float e) => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c * e, VertexColorUseAsAlbedo = true };
        rings = Colored(new PlaneMesh { Size = Vector2.One * 1.9f, SubdivideWidth = 7, SubdivideDepth = 7, Material = Lying(0) }, 420);
        AddChild(arrow = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One, SubdivideWidth = 11, SubdivideDepth = 47, Material = Lying(1) }, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-1, -60, -1, 2, 120, 2) });
        shells = Colored(new CapsuleMesh { Radius = 0.11f, Height = 0.6f, RadialSegments = 8, Rings = 3, Material = Light(new Color(1f, 0.6f, 0.25f), 6f) }, 64);
        AddChild(bangs = new Explosions()); AddChild(Blood); AddChild(fire);
        tracers = Colored(new BoxMesh { Size = new Vector3(0.035f, 0.035f, 1), Material = Light(new Color(1f, 0.72f, 0.35f), 5f) }, 700);
        globs = Colored(new SphereMesh { Radius = 0.3f, Height = 0.6f, RadialSegments = 12, Rings = 7, Material = Light(Models.Glob, 2.6f) }, 200);
        for (int i = 0; i < splashes.Length; i++) AddChild(splashes[i] = new GpuParticles3D { Amount = 26, Lifetime = 0.8f, OneShot = true, Explosiveness = 1f, Emitting = false, DrawPass1 = new SphereMesh { Radius = 0.07f, Height = 0.14f, RadialSegments = 6, Rings = 3, Material = Light(Models.Glob, 1.7f) }, ProcessMaterial = new ParticleProcessMaterial { Direction = Vector3.Up, Spread = 65f, InitialVelocityMin = 2.5f, InitialVelocityMax = 7.5f, Gravity = new Vector3(0, -13, 0), ScaleMin = 0.4f, ScaleMax = 1.6f } });
        for (int i = 0; i < voices.Length; i++) AddChild(voices[i] = new AudioStreamPlayer3D { UnitSize = 11f, MaxDistance = 160f });
        for (int i = 0; i < whistlers.Length; i++) AddChild(whistlers[i] = new AudioStreamPlayer3D { UnitSize = 22f, MaxDistance = 400f, VolumeDb = -4f });
        var bang = Gunshot(); shots = Sfx.Load("rifle", bang);
        for (int i = 0; i < flashes.Length; i++) AddChild(flashes[i] = new OmniLight3D { LightColor = new Color(1f, 0.7f, 0.35f), OmniRange = 9f, LightEnergy = 0 });
        for (int i = 0; i < guns.Length; i++) AddChild(guns[i] = new AudioStreamPlayer3D { Stream = bang, UnitSize = 14f, MaxDistance = 260f, VolumeDb = -9f });
        // ash drifting over the field
        var ash = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(130, 12, 130), Direction = new Vector3(1, 0.1f, 0.3f), Spread = 20f, InitialVelocityMin = 0.6f, InitialVelocityMax = 2f, Gravity = Vector3.Zero, ScaleMin = 0.4f, ScaleMax = 1.4f };
        AddChild(new GpuParticles3D { Amount = 2600, Lifetime = 16f, Preprocess = 16f, Position = Vector3.Up * 10f, ProcessMaterial = ash, VisibilityAabb = new Aabb(-170, -30, -170, 340, 60, 340), DrawPass1 = new QuadMesh { Size = Vector2.One * 0.035f, Material = new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha, DistanceFadeMinDistance = 1.5f, DistanceFadeMaxDistance = 7f, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.9f, 0.7f, 0.52f) } } });
        foreach (var u in battle.Units) if (u.Kind == Kind.Nest) AddChild(lamps[u] = new OmniLight3D { Position = u.Pos + Vector3.Up * 6f, LightColor = new Color(1f, 0.55f, 0.18f), LightEnergy = 7f, OmniRange = 26f, LightVolumetricFogEnergy = 2.5f });
    }

    public override void _Ready()
    {
        for (int i = 0; i < soldiers.Length; i++)
        {
            soldiers[i] = Soldier.Load(Soldier.Looks[i], this); MultiMesh Men(Mesh m) => Show(new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = true, Mesh = m, InstanceCount = 200, VisibleInstanceCount = 0 }, false);
            close[i] = Men(soldiers[i].Near); distant[i] = Men(soldiers[i].Far); shade[i] = Men(soldiers[i].Far); shades.Add(GetChild<MultiMeshInstance3D>(-1)); shades[^1].CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly; // the light model throws everybody's shadow
        }
    }

    ImageTexture Levels() { var i = Image.CreateFromData(Terrain.Size, Terrain.Size, false, Image.Format.Rf, System.Runtime.InteropServices.MemoryMarshal.AsBytes(battle.Ground.Heights.AsSpan()).ToArray()); if (levels == null) levels = ImageTexture.CreateFromImage(i); else levels.Update(i); return levels; }
    public ShaderMaterial Lying(int shape) { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/ring.gdshader") }; m.SetShaderParameter("heights", levels ?? Levels()); m.SetShaderParameter("half_size", Terrain.Half); m.SetShaderParameter("shape", shape); if (shape == 1) m.SetShaderParameter("tint", new Color(1f, 0.62f, 0.18f)); return m; }

    MultiMesh Crowd(Mesh mesh, int max) => Show(new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = max, VisibleInstanceCount = 0 }, true);
    MultiMesh Colored(Mesh mesh, int max) => Show(new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = max, VisibleInstanceCount = 0 }, false);
    MultiMesh Show(MultiMesh mm, bool shadow)
    {
        var m = new MultiMeshInstance3D { Multimesh = mm, CustomAabb = new Aabb(-190, -40, -190, 380, 120, 380), CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }; if (shadow) casters.Add(m);
        AddChild(m); return mm;
    }

    /// <summary>Takes over what the player chose in the options.</summary>
    public void Apply()
    {
        bool dark = Settings.CrowdShadows.On && Settings.Shadows.Index > 0; foreach (var m in casters) m.CastShadow = dark ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off; foreach (var m in shades) m.Visible = dark;
        for (int i = 0; i < soldiers.Length; i++) { bool fine = Settings.Weapons.On; var s = soldiers[i]; if (close[i].Mesh != (fine ? s.NearFine : s.Near)) { close[i].Mesh = fine ? s.NearFine : s.Near; distant[i].Mesh = fine ? s.FarFine : s.Far; shade[i].Mesh = fine ? s.FarFine : s.Far; } }
        foreach (var lamp in lamps.Values) lamp.Visible = Settings.Lights.Value > 0; bangs.Apply();
    }

    /// <summary>A hit knocks a bug over a little, away from the shot. This is only for the eye: the bug itself is not moved or slowed down.</summary>
    static void Knock(Bleed b)
    {
        if (!b.Who.Bug) return;
        Vector3 way = Battle.Flat(b.Way); way = way.LengthSquared() > 0.001f ? way.Normalized() : Vector3.Zero; if (b.Last) { b.Who.Blow = way * (0.4f + b.Much * 0.6f); return; }
        var u = b.Who; Vector3 off = b.At - u.Middle; if (b.Player || !u.Mine) u.Struck = (b.At - u.Pos - Vector3.Up * (u.High + u.Air)) * new Basis(Vector3.Up, u.Yaw);
        // whoever plays has to feel every bullet; what the others shoot at only trembles
        float light = u.Kind switch { Kind.Skitter or Kind.Moth => b.Player ? 1.4f : 1f, Kind.Slinger => b.Player ? 1.1f : 0.7f, Kind.Scorcher => b.Player ? 0.85f : 0.6f, _ => b.Player ? 0.42f : 0.3f };
        u.JoltGo = (u.JoltGo + way * light * (4 + 7 * b.Much)).LimitLength(11 * light); if (off.LengthSquared() < 0.01f) return;
        u.TurnGo = (u.TurnGo + (off / u.Radius).Cross(way) * (b.Player ? 2.4f : 0.7f) * (0.5f + b.Much)).LimitLength(4); // a hit on the side turns it
    }

    /// <summary>It swings back like something on a spring.</summary>
    static void Reel(Unit u, float dt, ref Basis basis, ref Vector3 at)
    {
        if (u.Hurt <= 0) u.Mine = false;
        if (u.Jolt == Vector3.Zero && u.JoltGo == Vector3.Zero && u.TurnGo == Vector3.Zero) return;
        u.TurnGo -= (u.Turn * 150 + u.TurnGo * 12) * dt; u.Turn += u.TurnGo * dt; float round = u.Turn.Length(); if (round > 0.001f) basis = new Basis(u.Turn / round, round) * basis;
        u.JoltGo -= (u.Jolt * 170 + u.JoltGo * 13) * dt; u.Jolt += u.JoltGo * dt; float far = u.Jolt.Length();
        if (far < 0.003f && u.JoltGo.LengthSquared() < 0.01f && round < 0.003f && u.TurnGo.LengthSquared() < 0.01f) { u.Jolt = u.JoltGo = u.Turn = u.TurnGo = Vector3.Zero; return; }
        if (far > 0.001f) basis = new Basis(Vector3.Up.Cross(u.Jolt / far), far) * basis; at += u.Jolt * 0.6f + Vector3.Down * far * 0.15f;
    }

    /// <summary>unit.gdshader dents and lights up the place that was hit. It gets the place as one number, 0 to 255 for each axis, below zero so that it cannot be mistaken for a dead one.</summary>
    static float Wound(Vector3 p) { static float N(float v) => MathF.Round(Math.Clamp((v + 8) / 16, 0, 1) * 255); return -(N(p.X) + N(p.Y) * 256 + N(p.Z) * 65536 + 1); }

    public void Draw(float dt)
    {
        Span<int> n = stackalloc int[7]; Span<int> men = stackalloc int[Soldier.Looks.Length * 2]; int ring = 0; men.Clear(); Span<int> all = stackalloc int[Soldier.Looks.Length]; all.Clear(); Vector3 ear = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
        cryGap -= dt; foreach (var b in battle.Bleeds) { Knock(b); if (b.Player && !b.Last && b.Who.Radius > 0.85f && b.Who.Kind != Kind.Nest && cryGap <= 0) { cryGap = 0.55f; Voice(Sfx.Any(screeches), b.At, b.Who.Kind switch { Kind.Brute => 0.75f, Kind.Scorcher => 0.95f, _ => 1.15f }, -8f); } }
        foreach (var u in battle.Fallen) if (u.Bug) Dolls.Drop(u);
        Dolls.Tick(battle, dt, ear);
        foreach (var u in battle.Units)
        {
            if (u.Lies != null || u.Taken is { Wrapped: true }) continue; // a ragdoll, or in a cocoon
            int k = (int)u.Kind; bool man = u.Kind == Kind.Trooper, by = man && u.Pos.DistanceSquaredTo(ear) < Close * Close; int slot = man ? u.Look * 2 + (by ? 0 : 1) : 0;
            var mm = man ? by ? close[u.Look] : distant[u.Look] : crowd[u.Kind]; int here = man ? men[slot] : n[k];
            if (u.Possessed || here >= mm.InstanceCount) continue;
            var basis = new Basis(Vector3.Up, u.Yaw); Vector3 at = u.Pos;
            if (u.Bug && u.Alive && u.Kind != Kind.Nest) Reel(u, dt, ref basis, ref at);
            if (!u.Alive)
            {
                float fall = Mathf.SmoothStep(0, 0.45f, u.DeadFor), sink = Math.Max(0, u.DeadFor - 34f) * 0.35f;
                if (man) { }
                else if (u.Kind == Kind.Slinger) { basis *= new Basis(Vector3.Back, fall * 1.45f); at.Y += fall * 0.35f; }
                else if (u.Kind == Kind.Skitter) { basis *= new Basis(Vector3.Back, fall * 2.7f); at.Y += fall * 0.62f; }
                else at.Y -= fall * (u.Kind is Kind.Brute or Kind.Scorcher ? u.Kind == Kind.Brute ? 0.75f : 0.45f : 2.8f);
                at.Y -= sink;
            }
            if (u.Might > 0 && u.Bug && u.Kind != Kind.Nest) basis = basis.Scaled(Vector3.One * (1 + u.Might * 0.06f)); // the well-fed are bigger
            at.Y += u.Air + u.High; if (u.Kind == Kind.Moth && u.Alive) basis *= new Basis(Vector3.Right, u.Cooldown > 0 ? -0.1f : 0.25f); if (u.Air > 0.05f) basis = new Basis(Vector3.Up.Cross(Battle.Flat(u.Fling) + Vector3.Right * 0.01f).Normalized(), u.Air * 1.6f) * basis;
            if (u.Taken != null) { float swing = battle.Time * 3 + u.Variety * 6; basis *= new Basis(Vector3.Right, -Math.Min(1.1f, u.High * 0.45f) + MathF.Sin(swing) * 0.12f) * new Basis(Vector3.Back, MathF.Cos(swing * 0.7f) * 0.15f); at -= basis.Z * 0.95f; } // held by the feet, head down
            if (man)
            {
                float size = 0.965f + u.Variety * 0.07f, tone = (0.84f + u.Variety * 7f % 1f * 0.26f) * (u.Charred ? 0.16f : 1), worn = u.Charred ? 0 : u.Alive ? 1 - u.Hp / u.MaxHp : 1;
                var stand = new Transform3D(basis.Scaled(Vector3.One * size), at); var pose = soldiers[u.Look].Pose(u, dt); shade[u.Look].SetInstanceTransform(all[u.Look], stand); shade[u.Look].SetInstanceCustomData(all[u.Look]++, pose);
                mm.SetInstanceTransform(here, stand); mm.SetInstanceCustomData(here, pose); mm.SetInstanceColor(here, new Color(tone, tone * (0.97f + u.Variety * 0.05f), tone * (0.93f + u.Variety * 0.09f), 1 - worn * 0.75f)); men[slot]++;
            }
            else { mm.SetInstanceTransform(here, new Transform3D(basis, at)); mm.SetInstanceCustomData(here, new Color(u.Phase, u.Alive ? u.Moving : 0, u.Hurt * u.Hurt * (u.Mine ? 1 : 0.3f), u.Alive ? u.Hurt > 0 ? Wound(u.Struck) : 0 : u.Charred ? 2 : 1)); n[k]++; }
            if (u.Selected && u.Alive && !Inside && ring < rings.InstanceCount)
            {
                rings.SetInstanceTransform(ring, new Transform3D(Basis.Identity, u.Pos + Vector3.Up * 0.12f));
                rings.SetInstanceColor(ring++, new Color(1f, 0.25f, 0.1f).Lerp(new Color(0.25f, 0.95f, 1f), u.Hp / u.MaxHp));
            }
        }
        int wrapped = 0; foreach (var c in battle.Captives) if (c.Wrapped)
        {
            // he struggles in there, less and less
            float now = battle.Time + c.Who.Variety * 9, kick = MathF.Pow(MathF.Max(0, MathF.Sin(now * 2.3f)), 6) * (0.03f + 0.1f * c.Left / Battle.Digest) + c.Hurt * 0.06f;
            cocoons.SetInstanceTransform(wrapped, new Transform3D(new Basis(Vector3.Up, c.Who.Yaw) * new Basis(Vector3.Right, MathF.Sin(now * 17) * kick) * Basis.FromScale(new Vector3(1 + kick, 1, 1 + kick)), c.Who.Pos)); cocoons.SetInstanceCustomData(wrapped++, new Color(0, 0, c.Hurt, 0));
        }
        cocoons.VisibleInstanceCount = wrapped;
        foreach (var (kind, mm) in crowd) mm.VisibleInstanceCount = n[(int)kind];
        for (int i = 0; i < soldiers.Length; i++) { close[i].VisibleInstanceCount = men[i * 2]; distant[i].VisibleInstanceCount = men[i * 2 + 1]; shade[i].VisibleInstanceCount = all[i]; }
        foreach (var place in Plan) if (ring < rings.InstanceCount) { rings.SetInstanceTransform(ring, new Transform3D(Basis.Identity, battle.Ground.Snap(place))); rings.SetInstanceColor(ring++, new Color(1f, 0.62f, 0.18f, 0.75f)); }
        rings.VisibleInstanceCount = ring; if (battle.Ground.Fresh.Count > 0) Levels(); arrow.Visible = Arrow != null;
        if (Arrow is { } a) { Vector3 way = a.Way.Normalized(); float length = Mathf.Clamp(a.Way.Length(), 7, 40), wide = Mathf.Clamp(length * 0.3f, 2.6f, 5); arrow.Transform = new Transform3D(new Basis(Vector3.Up.Cross(way) * wide, Vector3.Up, way * length), battle.Ground.Snap(a.At + way * (length / 2 + 1.4f))); }
        foreach (var b in battle.Bleeds) Blood.Spill(b, b.At.DistanceSquaredTo(ear) < 90f * 90f);
        battle.Bleeds.Clear(); Blood.Tick(dt);
        foreach (var b in battle.Blasts) bangs.Burst(b.At, b.Size, ear);
        battle.Blasts.Clear(); bangs.Tick(dt); foreach (var f in battle.Lit) bangs.Scorch(f.Pos, f.Size * 1.9f, 0.5f); battle.Lit.Clear(); fire.Draw(battle, dt, ear);
        foreach (var (u, lamp) in lamps) lamp.LightEnergy = 7f * (u.Hp / u.MaxHp) * (u.Hurt > 0.1f && GD.Randf() < 0.3f ? 0.3f : 1);
        int falling = 0, lobbed = 0;
        foreach (var s in battle.Shells)
        {
            if (s.Glob) { if (lobbed < globs.InstanceCount) { globs.SetInstanceTransform(lobbed, new Transform3D(Basis.Identity, s.Pos)); globs.SetInstanceColor(lobbed++, Colors.White); } continue; }
            if (!s.Whistled && !s.Bounces && s.Wait <= 0.15f && s.Speed.Y < -1f) { s.Whistled = true; Whistle(s.Pos + s.Speed * 1.4f); }
            if (s.Wait > 0 || falling >= shells.InstanceCount || s.Speed.LengthSquared() < 0.01f) continue;
            Vector3 along = s.Speed.Normalized(), x = along.Cross(MathF.Abs(along.Y) > 0.98f ? Vector3.Right : Vector3.Up).Normalized(); float stretch = s.Bounces ? 0.5f : s.Size < 7 ? 1f : 5f;
            shells.SetInstanceTransform(falling, new Transform3D(x, along * stretch, x.Cross(along), s.Pos)); shells.SetInstanceColor(falling++, Colors.White);
        }
        shells.VisibleInstanceCount = falling; globs.VisibleInstanceCount = lobbed;
        foreach (var at in battle.Splats) { var p = splashes[nextSplash++ % splashes.Length]; p.Position = at + Vector3.Up * 0.1f; p.Restart(); }
        battle.Splats.Clear(); deathGap -= dt; screamGap -= dt;
        if ((screechIn -= dt) <= 0)
        {
            screechIn = 0.7f + GD.Randf() * 1.6f; Unit? loud = null; float close = 70f;
            foreach (var u in battle.Units) if (u.Bug && u.Alive && u.Roused && u.Kind != Kind.Nest && u.Pos.DistanceTo(ear) * (0.6f + GD.Randf()) is var d && d < close) { close = d; loud = u; }
            if (loud != null) Voice(Sfx.Any(screeches), loud.Middle, loud.Kind switch { Kind.Brute => 0.6f, Kind.Slinger => 0.82f, Kind.Scorcher => 0.72f, Kind.Moth => 1.4f, _ => 1.05f }, -5f);
        }
        gunGap -= dt;
        foreach (var s in battle.Shots)
        {
            Vector3 to = s.To - s.From; float d = to.Length(); if (d < 0.1f) continue;
            flying.Add((s.From, to / d, d, 0));
            if (s.Player || ear.DistanceTo(s.From) < 120f && GD.Randf() < 0.3f) { var f = flashes[nextFlash++ % flashes.Length]; f.Position = s.From; f.LightEnergy = 4f; }
            if (!s.Player && gunGap > 0) continue;
            if (!s.Player) gunGap = 0.045f;
            var g = guns[nextGun++ % guns.Length]; g.Position = s.From; g.PitchScale = 0.86f + GD.Randf() * 0.3f; g.VolumeDb = s.Player ? -6f : -14f; g.Stream = Sfx.Any(shots); g.Play();
        }
        battle.Shots.Clear();
        for (int i = 0; i < flashes.Length; i++) { var f = flashes[i]; f.LightEnergy = Mathf.MoveToward(f.LightEnergy, 0, dt * 60f); f.Visible = f.LightEnergy > 0 && i < flashes.Length * Settings.Lights.Share; }
        foreach (var u in battle.Fallen) { if (!u.Bug) { if (screamGap <= 0) { screamGap = 0.35f; Voice(Sfx.Any(screams), u.Middle, 0.92f + u.Variety * 0.18f, -6f); } continue; } if (deathGap <= 0) { deathGap = 0.09f; Voice(Sfx.Any(deaths), u.Middle, u.Kind == Kind.Brute ? 0.6f : 1f, -7f); } }
        battle.Fallen.Clear();

        int live = 0;
        for (int i = flying.Count - 1; i >= 0; i--)
        {
            var t = flying[i]; t.Age += dt; flying[i] = t;
            float head = t.Age * TracerSpeed, tail = Math.Max(0, head - 7f); head = Math.Min(head, t.Length);
            if (tail >= t.Length) { flying[i] = flying[^1]; flying.RemoveAt(flying.Count - 1); continue; }
            if (live >= tracers.InstanceCount) continue;
            Basis along = Basis.LookingAt(t.Dir, MathF.Abs(t.Dir.Y) > 0.98f ? Vector3.Right : Vector3.Up);
            Vector3 mid = t.From + t.Dir * ((head + tail) / 2); float wide = Math.Clamp(ear.DistanceTo(mid) * 0.035f, 0.22f, 1.5f); // thin up close, still visible from above
            along.X *= wide; along.Y *= wide; along.Z *= head - tail;
            tracers.SetInstanceTransform(live, new Transform3D(along, mid)); tracers.SetInstanceColor(live++, Colors.White);
        }
        tracers.VisibleInstanceCount = live;
    }

    /// <summary>Every third shell of a salvo whistles: nine at once is just noise.</summary>
    void Whistle(Vector3 at)
    {
        if (whistles.Length == 0 || falls++ % 3 != 0) return;
        var w = whistlers[falls / 3 % whistlers.Length]; w.Stream = Sfx.Any(whistles); w.Position = at; w.PitchScale = 0.94f + GD.Randf() * 0.14f; w.Play();
    }

    void Voice(AudioStream? what, Vector3 at, float pitch, float volume)
    {
        if (what == null) return;
        var v = voices[nextVoice++ % voices.Length]; v.Stream = what; v.Position = at; v.PitchScale = pitch * (0.88f + GD.Randf() * 0.24f); v.VolumeDb = volume; v.Play();
    }

    /// <summary>Lets the graphics card meet every effect before the first real one.</summary>
    public void WarmUp(Vector3 at) => bangs.Burst(at, 0.05f, at, true);

    /// <summary>A short crack over a low thump, made from noise.</summary>
    static AudioStreamWav Gunshot()
    {
        const int rate = 22050; var r = new Random(1); var data = new byte[rate / 3 * 2]; float low = 0;
        for (int i = 0; i < data.Length / 2; i++)
        {
            float t = i / (float)rate, noise = r.NextSingle() * 2 - 1; low += (noise - low) * 0.18f;
            float v = noise * MathF.Exp(-t * 60f) * 0.5f + low * MathF.Exp(-t * 17f) * 0.9f + MathF.Sin(Mathf.Tau * (95f - t * 120f) * t) * MathF.Exp(-t * 22f) * 0.5f;
            short s = (short)(Math.Clamp(v, -1, 1) * 30000); data[i * 2] = (byte)s; data[i * 2 + 1] = (byte)(s >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }
}
