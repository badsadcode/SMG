using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>`-- --menus`: goes through every menu with real clicks and keys, and says what worked. Leaves pictures in shots/.</summary>
public sealed partial class MenuTest : Node
{
    readonly Queue<(float Wait, Action Do)> script = new(); float wait; int failed; float before; Main Game => (Main)GetTree().CurrentScene;
    public MenuTest() { Name = "MenuTest"; ProcessMode = ProcessModeEnum.Always; }

    void Then(float after, Action a) => script.Enqueue((after, a));
    void Say(string what, bool ok) { if (!ok) failed++; GD.Print((ok ? "ok      " : "FAILED  ") + what); }
    void Snap(string name) { if (!OS.HasFeature("editor")) return; GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://shots/{name}.png")); }
    static void Mouse(Vector2 p, bool? down = null) { Input.WarpMouse(p); Input.ParseInputEvent(down is { } d ? new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = d, ButtonMask = d ? MouseButtonMask.Left : 0 } : new InputEventMouseMotion { Position = p, GlobalPosition = p, ButtonMask = MouseButtonMask.Left }); }
    static void Press(Key k) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down }); }
    Button? Find(string text) => GetTree().Root.FindChildren("*", "Button", true, false).Cast<Button>().FirstOrDefault(b => b.Text == text && b.IsVisibleInTree());
    static Vector2 On(Control c) => c.GetViewport().GetScreenTransform() * (c.GetGlobalTransformWithCanvas() * (c.Size / 2));
    void Click(string text) { if (Find(text) is not { } b) { Say($"there is a button \"{text}\"", false); return; } var p = On(b); Mouse(p, true); Mouse(p, false); }
    Control Line(string key) => (Control)GetTree().Root.FindChild(key, true, false);
    void Step(string key, int button) { var b = Line(key).FindChildren("*", "Button", true, false).Cast<Button>().ElementAt(button); var p = On(b); Mouse(p, true); Mouse(p, false); }

    public override void _Ready()
    {
        if (OS.GetCmdlineUserArgs().Contains("--rounds")) { for (int i = 0; i < 12; i++) { int n = i + 1; Then(1.2f, () => { Say($"battle {n} is there: {Game.Battle.Troopers} troopers", Game.Battle.Units.Count(u => !u.Bug) > 100); Game.NewBattle(n % 3 == 0); }); } Then(1.5f, () => GetTree().Quit(failed)); return; }
        GD.Print($"options start as {(Settings.Preset < 0 ? "own mix" : Settings.Presets[Settings.Preset])}, resolution {Settings.Resolution.Shown}"); bool again = OS.GetCmdlineUserArgs().Contains("--again");
        if (again) { Then(1, () => { Say($"options survive a restart of the game (resolution {Settings.Resolution.Shown}, fog {Settings.Fog.Shown}, volume {Settings.Volume.Shown})", Settings.Resolution.Value == 70 && Settings.Fog.Index == 2 && Settings.Preset == -1); GetTree().Quit(failed); }); return; }
        Then(2, () => { Say("starts on the title screen", Game.Title && Find("Play") != null); before = Game.Battle.Units[0].Pos.X; Snap("m1_title"); });
        Then(1, () => { Say("nobody fights behind the title", Game.Battle.Kills == 0 && Game.Battle.Wave == 0 && Mathf.IsEqualApprox(before, Game.Battle.Units[0].Pos.X)); Click("Options"); });
        Then(0.8f, () => { Say("options open", Find("Back") != null && Find("Ultra") != null); Snap("m2_graphics"); Click("Low"); });
        Then(0.6f, () => { Say($"Low is picked: {GetViewport().Scaling3DScale:0.00} of the resolution", Settings.Preset == 1 && Mathf.IsEqualApprox(GetViewport().Scaling3DScale, 0.7f)); Snap("m3_low"); Step("fog", 1); });
        Then(0.4f, () => { Step("fog", 1); }); Then(0.5f, () => { Say($"the arrows change the fog ({Settings.Fog.Shown}), and that is an own mix", Settings.Fog.Index == 2 && Settings.Preset == -1); Click("Effects"); });
        Then(0.7f, () => { Snap("m4_effects"); var bar = Line("lights").FindChildren("*", "HSlider", true, false).Cast<HSlider>().First(); var p = On(bar); Mouse(p, true); Mouse(p + new Vector2(60, 0)); Mouse(p + new Vector2(60, 0), false); });
        Then(0.5f, () => { Say($"a slider can be dragged ({Settings.Lights.Shown})", Settings.Lights.Value is > 60 and < 100); Click("Display"); }); Then(0.6f, () => { Snap("m5_display"); Click("Sound and controls"); }); Then(0.6f, () => { Snap("m6_sound"); Settings.Volume.Value = 0; });
        Then(0.4f, () => { Say("volume 0 is silent", AudioServer.IsBusMute(0)); Click("Reset this page"); }); Then(0.4f, () => { Say("a page can be reset, the others stay", Settings.Volume.Value == 100 && Settings.Fog.Index == 2 && !AudioServer.IsBusMute(0)); Press(Key.Escape); });
        Then(0.5f, () => { Say("Esc goes back to the title", Find("Play") != null); Click("Play"); }); Then(2, () => { Say("Play starts the battle", !Game.Title && Find("Play") == null && Game.Battle.Time() > 1); Press(Key.B); });
        Then(0.3f, () => { Say("B picks a tool", Game.Tool >= 0); Press(Key.Escape); }); Then(0.3f, () => { Say("Esc first puts the tool away", Game.Tool < 0 && !GetTree().Paused); Press(Key.Escape); });
        Then(0.5f, () => { Say("then Esc opens the menu", GetTree().Paused && Find("Back to the battle") != null); before = Game.Battle.Time(); Snap("m7_pause"); }); Then(1, () => { Say("the battle waits", Game.Battle.Time() == before); Press(Key.Escape); }); Then(0.5f, () => { Say("Esc closes it", !GetTree().Paused && Game.Battle.Time() > before); Game.Enter(Game.Battle.Units.First(u => !u.Bug && u.Alive)); });
        Then(1.2f, () => { Say("inside a trooper the mouse is caught", Input.MouseMode == Input.MouseModeEnum.Captured); Press(Key.Escape); }); Then(0.5f, () => { Say("Esc frees it and keeps the trooper", Input.MouseMode == Input.MouseModeEnum.Visible && Game.Player != null && GetTree().Paused); Click("Options"); });
        Then(0.8f, () => { Snap("m8_inside"); Click("Back"); }); Then(0.5f, () => Click("Back to the battle")); Then(0.5f, () => { Say("and back in it is caught again", Input.MouseMode == Input.MouseModeEnum.Captured && Game.Player != null); Press(Key.Escape); });
        Then(0.5f, () => Click("New battle")); Then(0.4f, () => { Say("a new battle asks first", Find("Sure? This one is lost") != null && GetTree().Paused); Click("Sure? This one is lost"); }); Then(3, () => { Say("then starts without the title", !Game.Title && Game.Player == null && !GetTree().Paused && Game.Battle.Time() is > 0.5f and < 6); Press(Key.Escape); });
        Then(0.5f, () => Click("Title screen")); Then(0.4f, () => Click("Sure? This one is lost")); Then(3, () => { Say("the title screen comes back", Game.Title && Find("Play") != null); Say("options are saved", FileAccess.FileExists(Settings.File)); Settings.Window.Value = 1; });
        Then(1.5f, () => { Say("borderless fills the screen", DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen && DisplayServer.WindowGetSize() >= DisplayServer.ScreenGetSize()); Snap("m9_full"); Settings.Window.Value = 0; });
        Then(1.5f, () => { Say("and a window again", DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed); GD.Print(failed == 0 ? "everything ok" : $"{failed} FAILED"); GetTree().Quit(failed); });
    }

    public override void _Process(double delta) { if (script.Count == 0 || (wait += (float)delta) < script.Peek().Wait) return; wait = 0; script.Dequeue().Do(); }
}

static class BattleTime { public static float Time(this Battle b) => b.Units.Count == 0 ? 0 : b.Units.Where(u => u.Kind == Kind.Nest).Max(u => u.Age); }
