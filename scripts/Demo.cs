using System.Linq;
using Godot;

namespace SMG;

/// <summary>`-- --demo`: plays the first minute by itself and leaves pictures in shots/. For checking looks.</summary>
public sealed class Demo
{
    readonly Main game; float time; int stage; public bool Firing;
    double worst; int frames; float counted;
    public Demo(Main g) { game = g; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); DirAccess.MakeDirAbsolute(ProjectSettings.GlobalizePath("res://shots")); }

    public void Tick(float dt)
    {
        time += dt; if (time > 4) { frames++; counted += dt; worst = Mathf.Max(worst, dt); }
        var b = game.Battle;
        if (Firing && game.Player != null)
        {
            var near = b.Units.Where(u => u.Bug && u.Alive).OrderBy(u => u.Pos.DistanceSquaredTo(game.Player.Pos)).FirstOrDefault(); if (near != null) game.AimAt(near.Middle);
        }
        bool Next(int s, float at) { if (stage != s || time < at) return false; stage++; return true; }
        if (Next(0, 3)) { game.Select(b.Units.Where(u => !u.Bug), false); Snap("1_command"); }
        if (Next(1, 3.5f)) b.Command(game.Picked, Order.Advance, new Vector3(0, 0, 10));
        if (Next(2, 14)) { Vector3 fight = Crowd(b); b.Bombard(fight); game.Watch(fight, 34); }
        if (Next(3, 16.45f)) Snap("2_mortars");
        if (Next(4, 17.2f)) Snap("3_mortars_later");
        if (Next(5, 19.6f)) Snap("3b_craters");
        if (Next(6, 20)) { Vector3 fight = Crowd(b); game.Enter(b.Units.Where(u => !u.Bug && u.Alive).OrderBy(u => u.Pos.DistanceSquaredTo(fight)).First()); Firing = true; }
        if (Next(7, 22)) Snap("4_trooper");
        if (Next(8, 22.1f)) game.Lob();
        if (Next(9, 24.12f)) Snap("5_grenade");
        if (Next(10, 24.6f)) Snap("6_grenade_later");
        if (Next(11, 27)) { Firing = false; game.Leave(); }
        if (Next(12, 29)) Snap("7_back_in_command");
        if (Next(13, 30)) { GD.Print($"demo: {frames / counted:0} fps on average, slowest frame {worst * 1000:0} ms, {b.Units.Count} units, {b.Kills} kills, {b.Troopers} troopers"); game.GetTree().Quit(); }
    }

    /// <summary>A bug near our lines, with company.</summary>
    static Vector3 Crowd(Battle b) { var men = b.Units.Where(u => !u.Bug && u.Alive).ToList(); return b.Units.Where(u => u.Bug && u.Alive && u.Kind != Kind.Nest).OrderBy(u => men.Min(m => m.Pos.DistanceSquaredTo(u.Pos))).Skip(12).First().Pos; }

    void Snap(string name) => game.GetViewport().GetTexture().GetImage().SavePng($"res://shots/{name}.png");
}
