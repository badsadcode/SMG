using System;
using Godot;

namespace SMG;

/// <summary>Everything drawn flat on the screen, in both views.</summary>
public partial class Hud : Control
{
    public Main Game = null!;
    public Rect2? Box;
    public string Note = ""; public float NoteFor;
    static readonly Color Ink = new(0.93f, 0.91f, 0.85f), Dim = new(0.93f, 0.91f, 0.85f, 0.65f), Cyan = new(0.35f, 0.95f, 1f), Amber = new(1f, 0.62f, 0.2f);

    public override void _Ready() { SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta) { NoteFor -= (float)delta; QueueRedraw(); }
    public void Say(string text, float seconds = 3f) { Note = text; NoteFor = seconds; }

    void Text(Vector2 at, string s, int size, Color c, HorizontalAlignment how = HorizontalAlignment.Left, float width = -1)
    {
        var f = ThemeDB.FallbackFont; DrawString(f, at + new Vector2(1, 2), s, how, width, size, new Color(0, 0, 0, 0.7f)); DrawString(f, at, s, how, width, size, c);
    }

    public override void _Draw()
    {
        var b = Game.Battle; Vector2 z = GetViewportRect().Size;
        Text(new(24, 40), $"Troopers {b.Troopers}", 24, Cyan); Text(new(24, 68), $"Bugs {b.Bugs}     Nests {b.Nests}", 20, Amber); Text(new(24, 92), $"Wave {b.Wave}     Kills {b.Kills}     {Engine.GetFramesPerSecond():0} fps", 15, Dim);
        if (Game.Player is { } p)
        {
            Vector2 c = z / 2; float gap = 7 + Game.Kick * 260f;
            foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right }) DrawLine(c + d * gap, c + d * (gap + 9), Ink, 2);
            if (Game.HitMark > 0) foreach (var d in new[] { new Vector2(1, 1), new(1, -1), new(-1, 1), new(-1, -1) }) DrawLine(c + d * 6, c + d * 13, Amber, 2.5f);
            float red = Math.Max(p.Hurt * 0.35f, (1 - p.Hp / p.MaxHp) * 0.3f);
            for (int i = 0; i < 12; i++) DrawRect(new Rect2(Vector2.One * i * 9, z - Vector2.One * i * 18), new Color(0.8f, 0.12f, 0.05f, red * (1 - i / 12f)), false, 9);
            DrawRect(new(24, z.Y - 48, 240, 12), new Color(0, 0, 0, 0.5f)); DrawRect(new(24, z.Y - 48, 240 * p.Hp / p.MaxHp, 12), Cyan);
            Text(new(z.X - 224, z.Y - 68), $"Grenades {Game.Grenades}", 18, Amber, HorizontalAlignment.Right, 200);
            Text(new(z.X - 224, z.Y - 36), Game.Reload > 0 ? "Reloading" : $"{Game.Rounds} / {Main.Magazine}", 28, Ink, HorizontalAlignment.Right, 200);
            Text(new(0, z.Y - 20), "WASD move   Shift sprint   Space jump   Right mouse aim   G grenade   R reload   Tab back to command", 15, Dim, HorizontalAlignment.Center, z.X);
        }
        else
        {
            if (Box is { } r) { DrawRect(r, new Color(Cyan, 0.12f)); DrawRect(r, Cyan, false, 1.5f); }
            Text(new(0, z.Y - 44), Game.Picked.Count == 0 ? "Drag to select troopers, or Ctrl+A for all" : $"{Game.Picked.Count} selected", 20, Ink, HorizontalAlignment.Center, z.X);
            Text(new(0, z.Y - 20), "Right click advance or attack   Shift+right click run   H hold   Double-click a trooper or F to jump in   WASD, wheel, Q/E camera   Ctrl+1-9 groups   Space pause", 14, Dim, HorizontalAlignment.Center, z.X);
            Text(new(z.X - 324, 40), b.Barrage > 0 ? $"Mortars in {b.Barrage:0} s" : "Mortars ready: X at the cursor", 18, b.Barrage > 0 ? Dim : Amber, HorizontalAlignment.Right, 300);
            if (Game.Paused) Text(new(0, 80), "Paused: orders still work", 26, Ink, HorizontalAlignment.Center, z.X);
        }
        if (b.Won || b.Lost) { Text(new(0, z.Y * 0.4f), b.Won ? "All nests destroyed" : "No troopers left", 52, b.Won ? Cyan : Amber, HorizontalAlignment.Center, z.X); Text(new(0, z.Y * 0.4f + 40), "Press Enter for a new battle", 22, Ink, HorizontalAlignment.Center, z.X); }
        else if (NoteFor > 0) Text(new(0, z.Y * 0.26f), Note, 26, new Color(Ink, Math.Min(1, NoteFor)), HorizontalAlignment.Center, z.X);
    }
}
