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
    public const int Mortars = 4;
    static readonly Color Ink = new(0.93f, 0.91f, 0.85f), Dim = new(0.93f, 0.91f, 0.85f, 0.65f), Cyan = new(0.35f, 0.9f, 1f), Amber = new(1f, 0.58f, 0.14f), Ivory = new(0.8f, 0.75f, 0.65f);
    static readonly string[] Tools = { "trench", "sandbags", "barrier", "turret", "mortar" }, Roles = { "rifle", "gunner", "marksman", "grenadier", "medic" };
    readonly Dictionary<string, Texture2D> art = new(); readonly Dictionary<string, StyleBoxTexture> frames = new(); readonly int[] men = new int[5];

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
    Rect2 ToolAt(int i) { Vector2 z = GetViewportRect().Size; float w = 5 * Slot + 4 * Gap; return new Rect2((z.X - w) / 2 + i * (Slot + Gap), z.Y - 142, Slot, Slot); }
    static Rect2 RoleAt(int i) => new(24 + i * 54, 118 + 14, 48, 48);
    public int Tool(Vector2 m) { for (int i = 0; i < 5; i++) if (ToolAt(i).HasPoint(m)) return i; return -1; }
    public int RoleUnder(Vector2 m) { for (int i = 0; i < 5; i++) if (RoleAt(i).HasPoint(m)) return i; return -1; }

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
        Text(new(28, 74), $"Bugs {b.Bugs}     Nests {b.Nests}", 16, Ink); Text(new(200, 74), b.Quiet > 0 ? $"Quiet {MathF.Ceiling(b.Quiet):0} s" : $"Wave {b.Wave}", 16, b.Quiet > 0 ? Cyan : Amber); Text(new(28, 98), $"Kills {b.Kills}     {Engine.GetFramesPerSecond():0} fps", 14, Dim);
        if (inside) Inside(b, z, Game.Player!); else Above(b, z);
        if (Intro > 0) { float a = Mathf.Clamp(Intro, 0, 1); DrawTextureRect(Art("logo"), new Rect2(z.X / 2 - 320, z.Y * 0.2f, 640, 240), false, new Color(1, 1, 1, a)); }
        if (b.Won || b.Lost) { Frame("panel_frame", 64, new Rect2(z.X / 2 - 300, z.Y * 0.4f - 80, 600, 150)); Text(new(0, z.Y * 0.4f), b.Won ? "All nests destroyed" : "No troopers left", 48, b.Won ? Cyan : Amber, HorizontalAlignment.Center, z.X); Text(new(0, z.Y * 0.4f + 40), "Press Enter for a new battle", 20, Ink, HorizontalAlignment.Center, z.X); }
        else if (NoteFor > 0) Text(new(0, Intro > 0 ? z.Y * 0.2f + 280 : z.Y * 0.26f), Note, 26, new Color(Ink, Math.Min(1, NoteFor)), HorizontalAlignment.Center, z.X);
    }

    void Inside(Battle b, Vector2 z, Unit p)
    {
        Vector2 c = z / 2; bool scope = Game.Scope > 0.85f;
        if (scope)
        {
            float r = z.Y * 0.44f; DrawArc(c, r + 1000, 0, Mathf.Tau, 96, Colors.Black, 2000); DrawArc(c, r, 0, Mathf.Tau, 96, Ivory * 0.4f, 5); foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right }) { DrawLine(c + d * r, c + d * r * 0.35f, Colors.Black, 4); DrawLine(c + d * r * 0.35f, c + d * 7, new Color(0, 0, 0, 0.8f), 1.5f); } DrawCircle(c, 2, Cyan);
        }
        else { float s = 32 + Game.Kick * 520f; DrawTextureRect(Art("crosshair"), new Rect2(c - Vector2.One * s / 2, Vector2.One * s), false); }
        if (Game.HitMark > 0) foreach (var d in new[] { new Vector2(1, 1), new(1, -1), new(-1, 1), new(-1, -1) }) DrawLine(c + d * 7, c + d * 14, Amber, 2.5f);
        float red = Math.Max(p.Hurt * 0.35f, (1 - p.Hp / p.MaxHp) * 0.3f);
        for (int i = 0; i < 12; i++) DrawRect(new Rect2(Vector2.One * i * 9, z - Vector2.One * i * 18), new Color(0.6f, 0.03f, 0.02f, red * (1 - i / 12f)), false, 9);
        Icon(Roles[(int)p.Role], new(24, z.Y - 78), 40, Ivory); Text(new(72, z.Y - 52), Gear.Of(p.Role).Name + (p.Trenched || p.Kneel ? "   In cover" : ""), 18, Ink);
        // the fill is cut, not squeezed, so its ends stay in shape
        float full = p.Hp / p.MaxHp; var bar = new Rect2(72, z.Y - 44, 256, 24); DrawTextureRectRegion(Art("bar_fill"), new Rect2(bar.Position, new Vector2(256 * full, 24)), new Rect2(0, 0, 512 * full, 48), Cyan.Lerp(Amber, Mathf.Clamp(1.4f - full * 2, 0, 1))); DrawTextureRect(Art("bar_frame"), bar, false);
        Text(new(z.X - 224, z.Y - 36), Game.Reload > 0 ? "Reloading" : $"{Game.Rounds} / {Game.Gear.Magazine}", 28, Ink, HorizontalAlignment.Right, 200);
        Icon("grenade", new(z.X - 88, z.Y - 106), 32, Amber); Text(new(z.X - 54, z.Y - 82), $"{Game.Grenades}", 22, Amber); Icon("mortar", new(z.X - 178, z.Y - 106), 32, b.Barrage > 0 ? Dim : Amber); Text(new(z.X - 142, z.Y - 82), b.Barrage > 0 ? $"{b.Barrage:0}" : "X", 22, b.Barrage > 0 ? Dim : Amber);
        Text(new(0, z.Y - 14), "WASD move   Shift sprint   Space jump   Right mouse aim   G grenade   X mortars at the crosshair   R reload   Tab back to command", 14, Dim, HorizontalAlignment.Center, z.X);
    }

    void Above(Battle b, Vector2 z)
    {
        if (Box is { } r) { DrawRect(r, new Color(Cyan, 0.12f)); DrawRect(r, Cyan, false, 1.5f); }
        Vector2 m = GetViewport().GetMousePosition(); int over = Tool(m), role = RoleUnder(m); Array.Clear(men); foreach (var u in b.Units) if (!u.Bug && u.Alive) men[(int)u.Role]++;
        for (int i = 0; i < 5; i++) { var s = RoleAt(i); Frame(i == role ? "slot_hover" : "slot_normal", 24, s, 0.4f); Icon(Roles[i], s.Position + Vector2.One * 10, 28, men[i] > 0 ? Ink : Dim); Text(s.Position + new Vector2(0, 62), $"{men[i]}", 13, men[i] > 0 ? Ink : Dim, HorizontalAlignment.Center, 48); }
        for (int i = 0; i < 5; i++)
        {
            var s = ToolAt(i); bool can = i == Mortars ? b.Barrage <= 0 : b.Works.Salvage >= Plan.All[i].Cost; Frame(Game.Tool == i ? "slot_selected" : i == over ? "slot_hover" : "slot_normal", 24, s); Icon(Tools[i], s.Position + Vector2.One * 14, 36, can ? Ink : Dim * new Color(1, 1, 1, 0.6f));
            Text(s.Position + new Vector2(0, 80), i == Mortars ? b.Barrage > 0 ? $"{b.Barrage:0} s" : "Ready" : $"{Plan.All[i].Cost}", 14, can ? Amber : Dim, HorizontalAlignment.Center, Slot);
        }
        SquadCards(m); int about = over >= 0 ? over : Game.Tool;
        if (about >= 0 || role >= 0)
        {
            string name = role >= 0 ? $"{Gear.Of((Role)role).Name} (F{role + 1})" : about == Mortars ? "Mortars (X)" : $"{Plan.All[about].Name} (B, then {about + 1})", what = role >= 0 ? "Click selects all of them, Shift adds" : about == Mortars ? "Nine shells on one spot, then 22 seconds to reload" : Plan.All[about].What;
            float w = Math.Max(300, ThemeDB.FallbackFont.GetStringSize(what, HorizontalAlignment.Left, -1, 14).X + 40); var at = role >= 0 ? new Vector2(24, 236) : new Vector2((z.X - w) / 2, z.Y - 214); Frame("tooltip_frame", 32, new Rect2(at, new(w, 62))); Text(at + new Vector2(20, 27), name, 16, Cyan); Text(at + new Vector2(20, 47), what, 14, Ink);
        }
        string hint = Game.Tool >= 0 ? Game.Tool == Mortars ? "Left click to fire   Right click to cancel" : "Click to build, or drag for a whole line   1 to 4 choose   Right click to stop" : Game.Picked.Count == 0 ? "Drag to select troopers, or Ctrl+A for all" : $"{Game.Picked.Count} selected";
        Text(new(0, z.Y - 36), hint, 18, Ink, HorizontalAlignment.Center, z.X);
        Text(new(0, z.Y - 14), "Right click advance or attack   Shift+right click run   H stand fast   B build   Double-click or F jump in   WASD, wheel, Q/E camera   1-9 squads, twice to go there   Ctrl+1-9 form a squad   Space pause   F9 speed report", 14, Dim, HorizontalAlignment.Center, z.X);
        if (Game.Paused) Text(new(0, 60), "Paused: orders still work", 26, Ink, HorizontalAlignment.Center, z.X);
    }
}
