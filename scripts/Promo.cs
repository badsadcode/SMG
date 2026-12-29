using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>
/// `-- --promo NAME`: stages one shot of the promo video and films it with its own camera. The rules of the game stay as they are; only who
/// stands where is arranged. `-- --promo NAME --stills` saves a few pictures in shots/ instead, for checking the composition.
/// tools/promo.py records every shot and cuts them together; the shots themselves are in PromoShots.cs.
/// Two clocks: before 0 the scene gets ready, fast and unseen. From 0 on, `Film` counts seconds of video, whatever the slow motion does.
/// </summary>
public sealed partial class Promo : Node
{
    readonly record struct Key(float T, Vector3 At, Vector3 Look, float Fov, float Focus);
    readonly Main game; Battle War => game.Battle;
    readonly Camera3D eye = new() { Near = 0.05f, Far = 700 }; readonly CameraAttributesPractical lens = new() { DofBlurFarEnabled = false, DofBlurNearEnabled = false };
    readonly List<Key> path = new(); readonly List<(float T, float Speed)> tempo = new(); readonly List<(float At, Action Do)> script = new();
    readonly bool stills = OS.GetCmdlineUserArgs().Contains("--stills"); readonly string name; readonly FastNoiseLite sway = new() { Frequency = 0.35f };
    float film, length = 5, blur = 0.08f, hand = 0.25f, shake = 1; int next, still; bool rolling;
    /// <summary>The player's hands, while the shot is in first person. Aim is a point in the world that the eyes follow.</summary>
    public bool Firing, Scoped; public Vector2 Walk; Func<Vector3>? aim, track; Vector3 aimed; /* a camera that rides on something: where it is, where it looks */ Func<float, (Vector3 At, Vector3 Look)>? ride; bool inside; float turnSpeed = 7;

    public Promo() { game = null!; name = ""; }
    public Promo(Main g)
    {
        game = g; var args = OS.GetCmdlineUserArgs().ToList(); name = args[args.IndexOf("--promo") + 1]; eye.Attributes = lens; g.AddChild(eye); eye.Current = true; GD.Seed(11);
        g.Screen.Visible = false; g.Screen.Intro = 0; g.Screen.NoteFor = 0;
        // nobody waits for a frame here, so everything is drawn as well as it can be
        var view = g.GetViewport(); var w = g.GetWindow(); w.Borderless = true; w.Unfocusable = true; w.MousePassthrough = true; w.Size = new Vector2I(1920, 1080); w.Position = new Vector2I(0, 5000); // out of everybody's way view.Msaa3D = Viewport.Msaa.Msaa4X; view.Scaling3DScale = stills ? 1 : 1.5f; RenderingServer.DirectionalShadowAtlasSetSize(8192, false);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftHigh); RenderingServer.CameraAttributesSetDofBlurQuality(RenderingServer.DofBlurQuality.High, true); RenderingServer.CameraAttributesSetDofBlurBokehShape(RenderingServer.DofBokehShape.Circle); RenderingServer.EnvironmentSetVolumetricFogVolumeSize(160, 128);
        if (g.FindChildren("*", "WorldEnvironment", true, false).FirstOrDefault() is WorldEnvironment { Environment.Sky.SkyMaterial: ProceduralSkyMaterial sky }) { sky.GroundHorizonColor = sky.SkyHorizonColor; sky.GroundCurve = 0.3f; } // no hard edge where the land ends
        if (stills) DirAccess.MakeDirAbsolute(ProjectSettings.GlobalizePath("res://shots"));
        if (name == "view") Scout(args.Skip(args.IndexOf("view") + 1).Where(a => a.Contains(',')).ToList()); else Shoot(name);
        script.Sort((a, b) => a.At.CompareTo(b.At)); if (tempo.Count == 0) tempo.Add((0, 1)); if (film == 0) film = -2;
    }

    // ---- what a shot is made of ----

    /// <summary>A point given as x, metres above the ground, z.</summary>
    Vector3 G(float x, float up, float z) => new(x, War.Ground.Height(x, z) + up, z);
    void At(float t, Action a) => script.Add((t, a));
    /// <summary>The camera passes `at` at this moment, looking at `look`. Focus: how far away things are sharp, 0 for everything.</summary>
    void Cam(float t, Vector3 at, Vector3 look, float fov = 40, float focus = 0) => path.Add(new Key(t, at, look, fov, focus));
    void Speed(float t, float speed) => tempo.Add((t, speed));
    void Clear() => War.Units.RemoveAll(u => u.Bug && u.Kind != Kind.Nest);
    List<Unit> Swarm(int n, Vector3 middle, float wide, float deep, bool roused = true, Kind? only = null)
    {
        var r = new Random(n + (int)middle.X); var some = new List<Unit>(); for (int i = 0; i < n; i++) { var u = War.Spawn(only ?? (i % 23 == 7 ? Kind.Brute : i % 17 == 5 ? Kind.Slinger : Kind.Skitter), middle + new Vector3((r.NextSingle() - 0.5f) * wide, 0, (r.NextSingle() - 0.5f) * deep)); u.Roused = roused; some.Add(u); }
        return some;
    }
    /// <summary>Puts troopers in rows of `across`, looking at the nests.</summary>
    void Line(IEnumerable<Unit> men, float x, float z, int across, float gap = 2.2f, float back = 2.4f)
    {
        int k = 0; foreach (var u in men.ToList()) { u.Leave(); u.Order = Order.Guard; u.Facing = Mathf.Pi; u.Yaw = Mathf.Pi; u.Pos = u.Goal = u.Post = u.Last = War.Ground.Snap(new Vector3(x + (k % across - (across - 1) / 2f) * gap + (k * 37 % 10 - 5) * 0.05f, 0, z + k / across * back + (k * 53 % 10 - 5) * 0.06f)); k++; }
    }
    IEnumerable<Unit> Men => War.Units.Where(u => !u.Bug && u.Alive);
    /// <summary>Defences that stand from the start.</summary>
    void Build(Work w, Vector3 from, Vector3 to) { War.Works.Salvage = 9000; int old = War.Works.Sites.Count; foreach (var (at, yaw) in War.Works.Line(w, from, to)) War.Works.Build(w, at, yaw); foreach (var s in War.Works.Sites.Skip(old)) s.Built = 0.99f; War.Works.Salvage = 180; }

    // ---- a low sun and a lens that shows it. Only for the video ----

    Flare? flare; float hidden;
    /// <summary>Turns the light towards evening: the sun this high (degrees), in this direction (0 = from +Z, 90 = from +X).</summary>
    void Sunset(float high, float from)
    {
        var sun = (DirectionalLight3D)game.FindChildren("*", "DirectionalLight3D", true, false)[0]; sun.RotationDegrees = new Vector3(-high, from, 0); sun.LightColor = new Color(1f, 0.6f, 0.32f); sun.LightEnergy = 2.4f; sun.LightVolumetricFogEnergy = 0.45f;
        var air = ((WorldEnvironment)game.FindChildren("*", "WorldEnvironment", true, false)[0]).Environment; var sky = (ProceduralSkyMaterial)air.Sky.SkyMaterial; sky.SkyTopColor = new Color(0.1f, 0.12f, 0.27f); sky.SkyHorizonColor = sky.GroundHorizonColor = new Color(0.6f, 0.3f, 0.19f); sky.SunAngleMax = 9; air.TonemapExposure = 0.95f; air.FogLightColor = new Color(0.26f, 0.16f, 0.14f); air.FogSunScatter = 0.12f; air.VolumetricFogAlbedo = new Color(0.9f, 0.68f, 0.52f);
        var layer = new CanvasLayer(); game.AddChild(layer); layer.AddChild(flare = new Flare());
    }

    /// <summary>The flare fades while the ship is in front of the sun.</summary>
    void Shine()
    {
        if (flare == null) return; Vector3 sun = ((Node3D)game.FindChildren("*", "DirectionalLight3D", true, false)[0]).GlobalBasis.Z; float cover = 0;
        if (War.Drops.Ship is { } s) { Vector3 to = s.Pos + Vector3.Up * 1.5f - eye.Position; float off = to.Normalized().AngleTo(sun), half = MathF.Atan2(3.6f, to.Length()); cover = Mathf.SmoothStep(half * 1.3f, half * 0.6f, off); }
        if (War.Ground.Cast(eye.Position, sun, 250) < 250) cover = 1; hidden = Mathf.Lerp(hidden, cover, 0.25f); Vector3 p = eye.Position + sun * 100; flare.Seen = !eye.IsPositionBehind(p); flare.At = flare.Seen ? eye.UnprojectPosition(p) : Vector2.Zero; flare.Power = (1 - hidden * 0.92f) * (0.95f + 0.05f * sway.GetNoise2D(film * 40, 7)); flare.QueueRedraw();
    }

    sealed partial class Flare : Control
    {
        public Vector2 At; public bool Seen; public float Power = 1; readonly GradientTexture2D soft = new() { Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = Vector2.One * 0.5f, FillTo = new Vector2(1, 0.5f), Gradient = new Gradient { Offsets = new[] { 0f, 0.25f, 0.6f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0.42f), new Color(1, 1, 1, 0.09f), new Color(1, 1, 1, 0) } } };
        public override void _Ready() { SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }; }
        public override void _Draw()
        {
            Vector2 z = GetViewportRect().Size, c = z / 2, away = c - At; float edge = MathF.Max(MathF.Abs(away.X) / c.X, MathF.Abs(away.Y) / c.Y), power = Power * Mathf.SmoothStep(1.35f, 0.9f, edge); if (!Seen || power <= 0.01f) return;
            void Spot(Vector2 at, float wide, float high, Color ink) => DrawTextureRect(soft, new Rect2(at - new Vector2(wide, high) / 2, new Vector2(wide, high)), false, new Color(ink, ink.A * power));
            Spot(At, z.X * 0.75f, z.X * 0.75f, new Color(1f, 0.55f, 0.25f, 0.13f)); Spot(At, z.X * 0.1f, z.X * 0.1f, new Color(1f, 0.8f, 0.55f, 0.55f)); Spot(At, z.X * 1.9f, z.Y * 0.012f, new Color(1f, 0.6f, 0.35f, 0.6f)); Spot(At, z.X * 1.2f, z.Y * 0.04f, new Color(1f, 0.42f, 0.2f, 0.16f));
            foreach (var (k, size, ink) in new[] { (0.55f, 0.05f, new Color(1f, 0.55f, 0.25f, 0.22f)), (0.8f, 0.025f, new Color(0.5f, 0.95f, 1f, 0.25f)), (1.3f, 0.09f, new Color(0.35f, 0.8f, 0.8f, 0.13f)), (1.65f, 0.045f, new Color(1f, 0.5f, 0.3f, 0.2f)), (2.05f, 0.16f, new Color(0.9f, 0.45f, 0.25f, 0.1f)) }) Spot(At + away * k, z.X * size, z.X * size, ink);
        }
    }

    void Scout(List<string> spots)
    {
        length = spots.Count; hand = 0; War.Calm = true; film = -3; var views = spots.Select(s => s.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray()).ToList();
        for (int i = 0; i < views.Count; i++) { var v = views[i]; int n = i; At(i + 0.6f, () => Snap($"{n:00}")); foreach (float t in new[] { i + 0.01f, i + 0.99f }) Cam(t, G(v[0], v[1], v[2]), G(v[3], v[4], v[5]), v[6]); }
    }

    // ---- filming ----

    public override void _Process(double delta)
    {
        float dt = (float)delta, real = 1 / 60f; if (film >= 0) film += real; else if ((film += dt) >= 0) film = 0;
        while (next < script.Count && script[next].At <= film) script[next++].Do();
        float speed = film < 0 ? 3 : Tempo(film); Engine.TimeScale = speed; AudioServer.PlaybackSpeedScale = film < 0 ? 1 : Mathf.Clamp(MathF.Pow(speed, 0.4f), 0.5f, 1);
        if (film >= 0 && !rolling) { rolling = true; GD.Print($"PROMO start {Engine.GetProcessFrames()}"); }
        if (inside) Look(dt); else Film(MathF.Max(0, film)); Shine();
        if (stills && name != "view" && film >= still * length / 6f + 0.05f) Snap($"{still++}");
        if (film >= length) { GD.Print($"PROMO end {Engine.GetProcessFrames()} troopers {War.Troopers} bugs {War.Bugs} nests {War.Nests}"); Engine.TimeScale = 1; game.GetTree().Quit(); }
    }

    float Tempo(float t)
    {
        if (t <= tempo[0].T) return tempo[0].Speed;
        for (int i = 1; i < tempo.Count; i++) if (t < tempo[i].T) return Mathf.Lerp(tempo[i - 1].Speed, tempo[i].Speed, Mathf.SmoothStep(tempo[i - 1].T, tempo[i].T, t));
        return tempo[^1].Speed;
    }

    /// <summary>A smooth curve through the keys, a hand that is never quite still, and a kick from every explosion.</summary>
    void Film(float t)
    {
        if (path.Count == 0) return;
        int i = 0; while (i < path.Count - 2 && t > path[i + 1].T) i++;
        Key a = path[i], b = path[Math.Min(i + 1, path.Count - 1)], p = path[Math.Max(i - 1, 0)], q = path[Math.Min(i + 2, path.Count - 1)]; float span = MathF.Max(0.001f, b.T - a.T), k = name == "view" ? 0 : Mathf.Clamp((t - a.T) / span, 0, 1);
        Vector3 Curve(Func<Key, Vector3> of)
        {
            Vector3 Way(Key x, Key y) => y.T - x.T < 0.001f ? Vector3.Zero : (of(y) - of(x)) / (y.T - x.T); Vector3 m = i == 0 ? Way(a, b) : Way(p, b), n = i + 2 >= path.Count ? Way(a, b) : Way(a, q); float k2 = k * k, k3 = k2 * k;
            return of(a) * (2 * k3 - 3 * k2 + 1) + m * span * (k3 - 2 * k2 + k) + of(b) * (-2 * k3 + 3 * k2) + n * span * (k3 - k2);
        }
        float kick = game.Trauma * game.Trauma * shake; float N(int n, float rate) => sway.GetNoise2D(t * rate, n * 50); float K(int n) => sway.GetNoise2D(t * 60, n * 50 + 900) * kick;
        var on = ride?.Invoke(t); eye.Position = (on?.At ?? Curve(x => x.At)) + new Vector3(N(1, 2), N(2, 2), N(3, 2)) * 0.12f * hand; eye.Position = eye.Position with { Y = MathF.Max(eye.Position.Y, War.Ground.Height(eye.Position.X, eye.Position.Z) + 0.25f) }; Vector3 look = on?.Look ?? track?.Invoke() ?? Curve(x => x.Look); if (look.DistanceTo(eye.Position) < 0.01f) return;
        eye.LookAt(look); eye.Basis *= Basis.FromEuler(new Vector3(N(4, 3) * 0.012f * hand + K(1) * 0.05f, N(5, 3) * 0.012f * hand + K(2) * 0.05f, N(6, 2) * 0.012f * hand + K(3) * 0.08f)); eye.Fov = Mathf.Lerp(a.Fov, b.Fov, Mathf.SmoothStep(0, 1, k));
        bool sharp = a.Focus <= 0 || b.Focus <= 0; lens.DofBlurFarEnabled = lens.DofBlurNearEnabled = !sharp; if (sharp) return;
        float f = Mathf.Lerp(a.Focus, b.Focus, Mathf.SmoothStep(0, 1, k)); lens.DofBlurAmount = blur; lens.DofBlurFarDistance = f * 1.25f; lens.DofBlurFarTransition = f * 1.6f; lens.DofBlurNearDistance = f * 0.75f; lens.DofBlurNearTransition = f * 0.45f;
    }

    /// <summary>From here on the game's own camera films: first person, or the commander's view.</summary>
    void Hand(bool jump, Unit? who = null)
    {
        if (jump && who != null) { if (!inside) game.Eyes.GlobalTransform = eye.GlobalTransform; game.Enter(who); aimed = who.Pos + new Vector3(0, 1.4f, -20); }
        inside = true; game.Eyes.Current = true;
    }

    void Look(float dt)
    {
        if (game.Player is not { } me) return;
        if (aim != null) aimed = aimed.Lerp(aim(), 1 - MathF.Exp(-dt * turnSpeed)); Vector3 d = aimed - (me.Pos + Vector3.Up * 1.66f); game.Face(MathF.Atan2(d.X, d.Z), MathF.Atan2(d.Y, Battle.Flat(d).Length()));
    }

    void Snap(string what) => game.GetViewport().GetTexture().GetImage().SavePng($"res://shots/promo_{name}_{what}.png");
}
