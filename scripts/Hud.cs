using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Everything drawn flat on the screen, in both views. The pictures in assets/ui were drawn at twice the size they are shown.</summary>
public partial class Hud : Control
{
    public Main Game = null!;
    public Rect2? Box;
    public string Note = ""; public float NoteFor, Intro = 5f;
    public const int Mortars = 5;
    static readonly Color Ink = new(0.93f, 0.91f, 0.85f), Dim = new(0.93f, 0.91f, 0.85f, 0.65f), Cyan = new(0.35f, 0.9f, 1f), Amber = new(1f, 0.58f, 0.14f), Ivory = new(0.8f, 0.75f, 0.65f);
    static readonly string[] Tools = { "trench", "sandbags", "barrier", "turret", "tube", "mortar" }, Roles = { "rifle", "gunner", "marksman", "grenadier", "medic", "flamer" };
    readonly Dictionary<string, Texture2D> art = new(); readonly Dictionary<string, StyleBoxTexture> frames = new(); readonly int[] men = new int[6];

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Input.SetCustomMouseCursor(Small("cursor"), Input.CursorShape.Arrow, Vector2.Zero);
    }
    static ImageTexture Small(string name) { var i = GD.Load<Texture2D>($"res://assets/ui/{name}.png").GetImage(); if (i.IsCompressed()) i.Decompress(); i.ClearMipmaps(); i.Resize(32, 32, Image.Interpolation.Lanczos); return ImageTexture.CreateFromImage(i); }
    public override void _Process(double delta) { NoteFor -= (float)delta; Intro -= (float)delta; QueueRedraw(); }
    public void Say(string text, float seconds = 3f) { Note = text; NoteFor = seconds; }

    Texture2D Art(string name) => art.TryGetValue(name, out var t) ? t : art[name] = GD.Load<Texture2D>($"res://assets/ui/{name}.png");
    void Icon(string name, Vector2 at, float size, Color c) => DrawTextureRect(Art("icon_" + name), new Rect2(at, Vector2.One * size), false, c);
    void Frame(string name, int margin, Rect2 r, float scale = 0.5f)
    {
        if (!frames.TryGetValue(name, out var s)) { s = new StyleBoxTexture { Texture = Art(name) }; s.SetTextureMarginAll(margin); frames[name] = s; }
        DrawSetTransform(r.Position, 0, Vector2.One * scale); DrawStyleBox(s, new Rect2(Vector2.Zero, r.Size / scale)); DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
    void Text(Vector2 at, string s, int size, Color c, HorizontalAlignment how = HorizontalAlignment.Left, float width = -1)
    {
        var f = ThemeDB.FallbackFont; DrawString(f, at + new Vector2(1, 2), s, how, width, size, new Color(0, 0, 0, 0.7f)); DrawString(f, at, s, how, width, size, c);
    }

    // ---- what can be clicked ----
    const float Slot = 64, Gap = 8;
    Rect2 ToolAt(int i) { Vector2 z = GetViewportRect().Size; float w = 6 * Slot + 5 * Gap; return new Rect2((z.X - w) / 2 + i * (Slot + Gap), z.Y - 142, Slot, Slot); }
    static Rect2 RoleAt(int i) => new(21 + i * 45, 118 + 14, 41, 41);
    public int Tool(Vector2 m) { for (int i = 0; i < 6; i++) if (ToolAt(i).HasPoint(m)) return i; return -1; }
    public int RoleUnder(Vector2 m) { for (int i = 0; i < 6; i++) if (RoleAt(i).HasPoint(m)) return i; return -1; }

    // ---- squads ----
    readonly List<int> shown = new(10);
    Rect2 CardAt(int row) => new(GetViewportRect().Size.X - 236, 8 + row * 54, 228, 50);
    public int SquadUnder(Vector2 m) { for (int i = 0; i < shown.Count; i++) if (CardAt(i).HasPoint(m)) return shown[i]; return -1; }

    void SquadCards(Vector2 mouse)
    {
        shown.Clear(); for (int i = 1; i <= 10; i++) if (Game.Squads.All[i % 10].Formed > 0) shown.Add(i % 10);
        bool blink = Time.GetTicksMsec() / 250 % 2 == 0; int over = SquadUnder(mouse);
        for (int i = 0; i < shown.Count; i++)
        {
            int number = shown[i]; var s = Game.Squads.All[number]; var r = CardAt(i); bool gone = s.Left == 0;
            if (Game.Tag(s) is { } at) { Color ring = s.Picked ? Cyan : s.Alarm && blink ? Amber : Ivory; DrawCircle(at, 14, new Color(0.08f, 0.09f, 0.1f, 0.8f)); DrawArc(at, 14, 0, Mathf.Tau, 28, ring, 2, true); Text(at + new Vector2(-14, 6), $"{number}", 16, ring, HorizontalAlignment.Center, 28); }
            Frame(gone ? "button_disabled" : s.Picked ? "button_pressed" : number == over ? "button_hover" : "button_normal", 32, r, 0.4f); if (s.Picked) DrawRect(r.Grow(-3), Cyan, false, 1.5f);
            Color ink = gone ? Dim : s.Alarm && blink ? Amber : Ink; Text(r.Position + new Vector2(14, 34), $"{number}", 26, s.Picked ? Cyan : ink); Text(r.Position + new Vector2(44, 21), s.Doing, 14, ink); Text(r.Position + new Vector2(150, 21), $"{s.Left}/{s.Formed}", 14, ink, HorizontalAlignment.Right, 62);
            // black: dead, red: wounds, the rest: health left
            float w = 168, alive = (float)s.Left / Math.Max(1, s.Formed); var bar = r.Position + new Vector2(44, 30); DrawRect(new Rect2(bar, w, 7), new Color(0, 0, 0, 0.6f)); DrawRect(new Rect2(bar, w * alive, 7), new Color(0.55f, 0.12f, 0.06f)); DrawRect(new Rect2(bar, w * alive * s.Health, 7), Cyan.Lerp(Amber, Mathf.Clamp(1.5f - alive * s.Health * 2, 0, 1)));
        }
    }

    public override void _Draw()
    {
        var b = Game.Battle; Vector2 z = GetViewportRect().Size; bool inside = Game.Player != null;
        Frame("panel_frame", 64, new Rect2(8, 8, 292, inside ? 116 : 218));
        Text(new(28, 46), $"{b.Troopers}", 24, Cyan); Text(new(78, 45), "troopers", 15, Dim); Icon("salvage", new(178, 24), 28, Amber); Text(new(212, 46), $"{b.Works.Salvage}", 24, Amber);
        Text(new(28, 74), $"Bugs {b.Bugs}     Nests {b.Nests}", 16, Ink); Text(new(200, 74), b.Quiet > 0 ? $"Quiet {MathF.Ceiling(b.Quiet):0} s" : $"Wave {b.Wave}", 16, b.Quiet > 0 ? Cyan : Amber); Text(new(28, 98), Game.Filming || !Settings.ShowFps.On ? $"Kills {b.Kills}" : $"Kills {b.Kills}     {Engine.GetFramesPerSecond():0} fps", 14, Dim);
        Nests(b); Taken(b, inside); Zones(b, z, inside);
        if (inside) Inside(b, z, Game.Player!); else Above(b, z);
        if (Intro > 0) { float a = Mathf.Clamp(Intro, 0, 1); DrawTextureRect(Art("logo"), new Rect2(z.X / 2 - 320, z.Y * 0.2f, 640, 240), false, new Color(1, 1, 1, a)); }
        if (b.Won || b.Lost) { Frame("panel_frame", 64, new Rect2(z.X / 2 - 300, z.Y * 0.4f - 80, 600, 150)); Text(new(0, z.Y * 0.4f), b.Won ? "All nests destroyed" : "No troopers left", 48, b.Won ? Cyan : Amber, HorizontalAlignment.Center, z.X); Text(new(0, z.Y * 0.4f + 40), "Press Enter for a new battle", 20, Ink, HorizontalAlignment.Center, z.X); }
        else if (NoteFor > 0) Text(new(0, Intro > 0 ? z.Y * 0.2f + 280 : z.Y * 0.26f), Note, 26, new Color(Ink, Math.Min(1, NoteFor)), HorizontalAlignment.Center, z.X);
    }

    /// <summary>How much of each nest is left. From above always, from inside once somebody shoots at it or it is near.</summary>
    void Nests(Battle b)
    {
        foreach (var u in b.Units)
        {
            if (u.Kind != Kind.Nest || !u.Alive || Game.See(u.Pos + Vector3.Up * 11) is not { } at || at.Y < 34) continue;
            if (Game.Player is { } p && u.Hurt <= 0 && p.Pos.DistanceTo(u.Pos) > 60) continue;
            float full = u.Hp / u.MaxHp; const float w = 120; var bar = new Rect2(at - new Vector2(w / 2, 0), w, 9); bool hit = u.Hurt > 0.05f; DrawRect(bar.Grow(3), new Color(0.08f, 0.09f, 0.1f, 0.85f)); DrawRect(bar.Grow(3), hit ? Ink : Ivory * new Color(1, 1, 1, 0.7f), false, 1.5f);
            DrawRect(bar with { Size = new Vector2(w * full, 9) }, hit ? Amber.Lerp(Ink, u.Hurt * 0.4f) : Amber); Text(at + new Vector2(-w / 2, -8), $"Nest {MathF.Ceiling(full * 100):0} %", 14, Ink, HorizontalAlignment.Center, w);
        }
    }

    /// <summary>Whom the bugs have got, and how long there is left to get him out.</summary>
    void Taken(Battle b, bool inside)
    {
        bool blink = Time.GetTicksMsec() / 250 % 2 == 0; Color red = new(1f, 0.3f, 0.15f);
        foreach (var c in b.Captives)
        {
            if (Game.See(c.Who.Pos + Vector3.Up * (c.Wrapped ? 3.1f : 3.2f + c.Who.High)) is not { } at || at.Y < 34) continue;
            Color ink = c.Cut > 0 ? Cyan : (c.Wrapped ? c.Left < 12 : true) && blink ? red : Amber; DrawCircle(at, 13, new Color(0.08f, 0.09f, 0.1f, 0.85f)); DrawArc(at, 13, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * (c.Cut > 0 ? c.Cut : c.Wrapped ? c.Left / Battle.Digest : 1), 28, ink, 3, true); Icon("medic", at - Vector2.One * 8, 16, ink);
            string what = c.Cut > 0 ? "Cutting him out" : c.Wrapped ? $"Cocoon  {MathF.Ceiling(c.Left):0} s" : c.Hauler != null ? "Carried off" : "Falling"; if (inside && Game.Player is { } p) what += $"  {p.Pos.DistanceTo(c.Who.Pos):0} m"; Text(at + new Vector2(-90, 28), what, 13, ink, HorizontalAlignment.Center, 180);
        }
    }

    // ---- drop zones ----
    static readonly string[] CallIcons = { "rifle", "salvage", "overdrive" };
    Rect2 CallAt(int i) { Vector2 z = GetViewportRect().Size; return new Rect2(z.X / 2 - 150 + i * 110, z.Y * 0.62f, 80, 80); }
    public int CallUnder(Vector2 m) { if (Game.Calling != null) for (int i = 0; i < 3; i++) if (CallAt(i).HasPoint(m)) return i; return -1; }
    public Zone? ZoneUnder(Vector2 m) => Game.Battle.Drops.Zones.Find(z => Game.See(z.Pos + Vector3.Up * 5) is { } at && at.DistanceTo(m) < 20);

    void Zones(Battle b, Vector2 z, bool inside)
    {
        var d = b.Drops; bool blink = Time.GetTicksMsec() / 250 % 2 == 0;
        foreach (var q in d.Zones)
        {
            if (Game.See(q.Pos + Vector3.Up * 5) is not { } at) continue;
            bool alarm = q.Bugs > 0 && (q.Ours || q.Men > 0); Color c = alarm && blink ? new Color(1f, 0.3f, 0.15f) : q.Ours ? Cyan : Amber; DrawCircle(at, 17, new Color(0.08f, 0.09f, 0.1f, 0.85f)); DrawArc(at, 17, 0, Mathf.Tau, 32, new Color(c, 0.35f), 3, true); DrawArc(at, 17, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * q.Hold, 32, c, 3, true); Text(at + new Vector2(-17, 7), q.Name[..1], 19, c, HorizontalAlignment.Center, 34);
            string what = d.Ship?.To == q ? d.Ship.Now switch { Dropship.Leg.Called or Dropship.Leg.Coming => "Dropship coming", Dropship.Leg.Hover => "Too hot to land", Dropship.Leg.Down => "Landing", Dropship.Leg.Landed => "Unloading", _ => "Leaving" } : q.Contested ? "Contested" : q.Ours ? alarm ? "Under attack" : "Secured" : q.Hold > 0 ? "Securing" : "Drop zone"; if (inside && Game.Player is { } p) what += $"  {p.Pos.DistanceTo(q.Pos):0} m"; Text(at + new Vector2(-80, 34), what, 13, c, HorizontalAlignment.Center, 160);
        }
        foreach (var w in b.Works.Sites) if (w is { Done: true, Kind: Work.Mortar or Work.Turret } && !w.Manned && !inside && Game.See(w.Pos + Vector3.Up * 2.6f) is { } over_) Text(over_ - new Vector2(60, 0), w.Kind == Work.Mortar ? "Needs a crew" : "Automatic", 13, w.Kind == Work.Mortar ? Amber : Dim, HorizontalAlignment.Center, 120);
        string line = d.Ship is { } s ? $"Dropship: {Drops.Calls[(int)s.Load].Name.ToLower()} for {s.To.Name}" : d.Ready > 0 ? $"Dropship back in {MathF.Ceiling(d.Ready):0} s" : d.Zones.Exists(q => q.Ours) ? $"Dropship ready: {K(Act.Dropship)}" : "Secure a drop zone to call the dropship"; float y = inside ? 148 : 250; Text(new(24, y), line, 15, d.Ship == null && d.Ready <= 0 && d.Zones.Exists(q => q.Ours) ? Cyan : Ink);
        if (b.Boost > 0) Text(new(24, y + 22), $"Overdrive {MathF.Ceiling(b.Boost):0} s", 17, blink || b.Boost > 6 ? Amber : Ink);
        if (Game.Calling is not { } zone) return;
        var first = CallAt(0); Frame("panel_frame", 64, new Rect2(first.Position - new Vector2(60, 58), new Vector2(420, 196))); Text(first.Position + new Vector2(-60, -22), $"Call to {zone.Name}", 19, Cyan, HorizontalAlignment.Center, 420); Vector2 m = GetViewport().GetMousePosition(); int over = inside ? -1 : CallUnder(m);
        for (int i = 0; i < 3; i++) { var r = CallAt(i); bool can = d.Problem(zone, (Call)i) == null; Frame(i == over ? "slot_hover" : "slot_normal", 24, r); Icon(CallIcons[i], r.Position + Vector2.One * 20, 40, can ? Ink : Dim); Text(r.Position + new Vector2(-15, 98), $"{i + 1}  {Drops.Calls[i].Name}", 14, can ? Amber : Dim, HorizontalAlignment.Center, 110); }
        Text(first.Position + new Vector2(-60, 124), over >= 0 ? Drops.Calls[over].What : d.Problem(zone, SMG.Call.Supplies) ?? "One flight, one choice", 13, Ink, HorizontalAlignment.Center, 420);
    }

    void Inside(Battle b, Vector2 z, Unit p)
    {
        Vector2 c = z / 2; bool scope = Game.Scope > 0.85f; Orders(c); if (Game.Paused) Text(new(0, 60), $"Paused: {K(Act.Hush)} goes on. Squad orders still work", 26, Ink, HorizontalAlignment.Center, z.X);
        if (scope)
        {
            float r = z.Y * 0.44f; DrawArc(c, r + 1000, 0, Mathf.Tau, 96, Colors.Black, 2000); DrawArc(c, r, 0, Mathf.Tau, 96, Ivory * 0.4f, 5); foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right }) { DrawLine(c + d * r, c + d * r * 0.35f, Colors.Black, 4); DrawLine(c + d * r * 0.35f, c + d * 7, new Color(0, 0, 0, 0.8f), 1.5f); } DrawCircle(c, 2, Cyan);
        }
        else { float s = 32 + Game.Kick * 520f; DrawTextureRect(Art("crosshair"), new Rect2(c - Vector2.One * s / 2, Vector2.One * s), false); }
        if (Game.KillMark > 0) { float s = 9 + Game.KillMark * 22; foreach (var d in new[] { new Vector2(1, 1), new(1, -1), new(-1, 1), new(-1, -1) }) DrawLine(c + d * s, c + d * (s + 11), new Color(1f, 0.22f, 0.14f, MathF.Min(1, Game.KillMark * 5)), 4f, true); }
        else if (Game.HitMark > 0) foreach (var d in new[] { new Vector2(1, 1), new(1, -1), new(-1, 1), new(-1, -1) }) DrawLine(c + d * 7, c + d * 14, Amber, 2.5f);
        // who fights better because the player is here: a small chevron over each head, and how many
        int led = 0; foreach (var u in b.Units) if (!u.Bug && u.Alive && u.Inspired) { led++; if (scope || u.Pos.DistanceTo(p.Pos) is var far && (far > 45 || far < 1.5f) || Game.See(u.Pos + Vector3.Up * 2.35f) is not { } at) continue; float k = Mathf.Clamp(9 - far * 0.13f, 3.5f, 9); DrawPolyline(new[] { at + new Vector2(-k, k * 0.6f), at, at + new Vector2(k, k * 0.6f) }, new Color(Cyan, 0.85f), 2.2f, true); }
        if (led > 0) { Text(new(72, z.Y - 104), $"Inspiring {led} troopers", 17, Cyan); Text(new(72, z.Y - 86), "They stand their ground, shoot faster and hit more", 13, Dim); }
        else Text(new(72, z.Y - 90), "Fight beside your troopers to inspire them", 14, Dim);
        float red = Math.Max(p.Hurt * 0.35f, (1 - p.Hp / p.MaxHp) * 0.3f);
        for (int i = 0; i < 12; i++) DrawRect(new Rect2(Vector2.One * i * 9, z - Vector2.One * i * 18), new Color(0.6f, 0.03f, 0.02f, red * (1 - i / 12f)), false, 9);
        Icon(Roles[(int)p.Role], new(24, z.Y - 78), 40, Ivory); Text(new(72, z.Y - 52), Gear.Of(p.Role).Name + (p.Trenched || p.Kneel ? "   In cover" : ""), 18, Ink);
        // the fill is cut, not squeezed, so its ends stay in shape
        float full = p.Hp / p.MaxHp; var bar = new Rect2(72, z.Y - 44, 256, 24); DrawTextureRectRegion(Art("bar_fill"), new Rect2(bar.Position, new Vector2(256 * full, 24)), new Rect2(0, 0, 512 * full, 48), Cyan.Lerp(Amber, Mathf.Clamp(1.4f - full * 2, 0, 1))); DrawTextureRect(Art("bar_frame"), bar, false);
        Text(new(z.X - 224, z.Y - 36), Game.Reload > 0 ? "Reloading" : $"{Game.Rounds} / {Game.Gear.Magazine}", 28, Ink, HorizontalAlignment.Right, 200);
        Icon("grenade", new(z.X - 88, z.Y - 106), 32, Amber); Text(new(z.X - 54, z.Y - 82), $"{Game.Grenades}", 22, Amber); Icon("mortar", new(z.X - 178, z.Y - 106), 32, b.Barrage > 0 ? Dim : Amber); Text(new(z.X - 142, z.Y - 82), b.Barrage > 0 ? $"{b.Barrage:0}" : K(Act.Mortars), 22, b.Barrage > 0 ? Dim : Amber);
        Text(new(0, z.Y - 14), $"{K(Act.Forward)}{K(Act.Left)}{K(Act.Back)}{K(Act.Right)} move   {K(Act.Sprint)} sprint   {K(Act.Jump)} jump   {K(Act.Aim)} aim   {K(Act.Orders)} squad orders   {K(Act.Grenade)} grenade   {K(Act.Mortars)} mortars at the crosshair   {K(Act.Dropship)} dropship   {K(Act.Reload)} reload   {K(Act.Hush)} pause   {K(Act.Command)} back to command   Esc menu", 14, Dim, HorizontalAlignment.Center, z.X + 90);
    }

    static string K(Act a) => Keys.Name(a);
    static readonly string[] ShoutIcons = { "rifle", "sandbags", "overdrive", "gunner" };
    /// <summary>The wheel for orders on foot, and a marker where the last one goes.</summary>
    void Orders(Vector2 c)
    {
        if (Game.ToldFor > 0 && Game.Told is { } t && Game.See(t.At + Vector3.Up * 0.4f) is { } spot)
        {
            Color ink = new(t.What == Shout.Shoot ? Amber : Cyan, Mathf.Min(1, Game.ToldFor)); float s = 14 + 10 * MathF.Max(0, Game.ToldFor - 3.6f) / 0.4f; DrawArc(spot, s, 0, Mathf.Tau, 28, ink, 2.5f, true); DrawCircle(spot, 3, ink); Text(spot + new Vector2(-80, 36), Main.Shouts[(int)t.What], 13, ink, HorizontalAlignment.Center, 160);
        }
        if (!Game.WheelOpen) return;
        DrawCircle(c, 150, new Color(0.06f, 0.07f, 0.08f, 0.55f)); DrawArc(c, 150, 0, Mathf.Tau, 64, new Color(Ivory, 0.6f), 2, true); int chosen = Game.Chosen;
        for (int i = 0; i < 4; i++)
        {
            float a = -Mathf.Pi / 2 + i * Mathf.Pi / 2; if (i == chosen) DrawArc(c, 101, a - Mathf.Pi / 4 + 0.03f, a + Mathf.Pi / 4 - 0.03f, 24, new Color(Cyan, 0.3f), 96, true);
            DrawLine(c + Vector2.Right.Rotated(a + Mathf.Pi / 4) * 50, c + Vector2.Right.Rotated(a + Mathf.Pi / 4) * 148, new Color(Ivory, 0.35f), 1.5f, true); Vector2 at = c + Vector2.Right.Rotated(a) * 100; Color ink = i == chosen ? Cyan : Ink; Icon(ShoutIcons[i], at - new Vector2(14, 24), 28, ink); Text(at + new Vector2(-60, 20), Main.Shouts[i], 14, ink, HorizontalAlignment.Center, 120);
        }
        DrawCircle(c, 48, new Color(0.06f, 0.07f, 0.08f, 0.6f)); DrawArc(c, 48, 0, Mathf.Tau, 40, new Color(Ivory, 0.5f), 1.5f, true); DrawCircle(c + Game.Wheel * 0.45f, 5, Cyan);
    }

    void Above(Battle b, Vector2 z)
    {
        if (Box is { } r) { DrawRect(r, new Color(Cyan, 0.12f)); DrawRect(r, Cyan, false, 1.5f); }
        Vector2 m = GetViewport().GetMousePosition(); int over = Tool(m), role = RoleUnder(m); Array.Clear(men); foreach (var u in b.Units) if (!u.Bug && u.Alive) men[(int)u.Role]++;
        for (int i = 0; i < 6; i++) { var s = RoleAt(i); Frame(i == role ? "slot_hover" : "slot_normal", 24, s, 0.4f); Icon(Roles[i], s.Position + Vector2.One * 7.5f, 26, men[i] > 0 ? Ink : Dim); Text(s.Position + new Vector2(0, 58), $"{men[i]}", 13, men[i] > 0 ? Ink : Dim, HorizontalAlignment.Center, 41); }
        for (int i = 0; i < 6; i++)
        {
            var s = ToolAt(i); bool can = i == Mortars ? b.Barrage <= 0 : b.Works.Salvage >= Plan.All[i].Cost; Frame(Game.Tool == i ? "slot_selected" : i == over ? "slot_hover" : "slot_normal", 24, s); Icon(Tools[i], s.Position + Vector2.One * 14, 36, can ? Ink : Dim * new Color(1, 1, 1, 0.6f));
            Text(s.Position + new Vector2(0, 80), i == Mortars ? b.Barrage > 0 ? $"{b.Barrage:0} s" : "Ready" : $"{Plan.All[i].Cost}", 14, can ? Amber : Dim, HorizontalAlignment.Center, Slot);
        }
        SquadCards(m); int about = over >= 0 ? over : Game.Tool;
        if (about >= 0 || role >= 0)
        {
            string name = role >= 0 ? $"{Gear.Of((Role)role).Name} (F{role + 1})" : about == Mortars ? $"Barrage ({K(Act.Mortars)})" : $"{Plan.All[about].Name} ({K(Act.Build)}, then {about + 1})", what = role >= 0 ? "Click selects all of them, Shift adds" : about == Mortars ? "Nine shells on one spot, then 22 seconds to reload" : Plan.All[about].What;
            float w = Math.Max(300, ThemeDB.FallbackFont.GetStringSize(what, HorizontalAlignment.Left, -1, 14).X + 40); var at = role >= 0 ? new Vector2(24, 262) : new Vector2((z.X - w) / 2, z.Y - 214); Frame("tooltip_frame", 32, new Rect2(at, new(w, 62))); Text(at + new Vector2(20, 27), name, 16, Cyan); Text(at + new Vector2(20, 47), what, 14, Ink);
        }
        string hint = Game.Tool >= 0 ? Game.Tool == Mortars ? "Left click to fire   Right click to cancel" : "Click to build, or drag for a whole line   1 to 5 choose   Right click to stop" : Game.Picked.Count == 0 ? "Drag to select troopers, or Ctrl+A for all" : $"{Game.Picked.Count} selected";
        Text(new(0, z.Y - 36), hint, 18, Ink, HorizontalAlignment.Center, z.X);
        Text(new(0, z.Y - 14), $"Right click go or attack, drag it to choose where they face   Shift+right click run   {K(Act.StandFast)} stand fast   {K(Act.Build)} build   {K(Act.Dropship)} dropship   Double-click or {K(Act.JumpIn)} jump in   {K(Act.North)}{K(Act.West)}{K(Act.South)}{K(Act.East)}, wheel, {K(Act.TurnLeft)}/{K(Act.TurnRight)} camera   1-9 squads   Ctrl+1-9 form one   {K(Act.Pause)} pause   Esc menu", 14, Dim, HorizontalAlignment.Center, z.X);
        if (Game.Paused) Text(new(0, 60), "Paused: orders still work", 26, Ink, HorizontalAlignment.Center, z.X);
    }
}
