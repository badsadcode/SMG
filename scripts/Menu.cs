using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Title screen, pause menu and options. It keeps working while the rest of the game stands still, and options show at once in the picture beside them.</summary>
public partial class Menu : CanvasLayer
{
    static readonly Color Ink = new(0.93f, 0.91f, 0.85f), Dim = new(0.93f, 0.91f, 0.85f, 0.62f), Cyan = new(0.35f, 0.9f, 1f), Amber = new(1f, 0.58f, 0.14f);
    readonly Main game = null!; readonly Control root = new() { MouseFilter = Control.MouseFilterEnum.Stop }; Action? back; string tab = Settings.Tabs[1];
    readonly List<Action> rows = new(); Label? speed; float wait, told; double gpu; int counted;
    public bool Open => root.Visible;

    public Menu() { }
    public Menu(Main g) { game = g; Layer = 2; ProcessMode = ProcessModeEnum.Always; }

    public override void _Ready() { AddChild(root); root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); root.Theme = Look(); root.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps; root.Visible = false; }

    // ---- how it looks ----

    /// <summary>The pictures are drawn at twice their size on the screen.</summary>
    static Texture2D Half(string name) { var i = GD.Load<Texture2D>($"res://assets/ui/{name}.png").GetImage(); if (i.IsCompressed()) i.Decompress(); i.ClearMipmaps(); i.Resize(i.GetWidth() / 2, i.GetHeight() / 2, Image.Interpolation.Lanczos); return ImageTexture.CreateFromImage(i); }
    static StyleBoxTexture Plate(string name, int corner, float inside) { var s = new StyleBoxTexture { Texture = Half(name) }; s.SetTextureMarginAll(corner); s.SetContentMarginAll(inside); return s; }
    static StyleBoxFlat Bar(Color c, int tall) => new() { BgColor = c, ContentMarginTop = tall / 2f, ContentMarginBottom = tall / 2f, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2, CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2 };

    static Theme Look()
    {
        var t = new Theme { DefaultFontSize = 17 };
        foreach (var (state, picture) in new[] { ("normal", "button_normal"), ("hover", "button_hover"), ("pressed", "button_pressed"), ("disabled", "button_disabled"), ("hover_pressed", "button_pressed") }) t.SetStylebox(state, "Button", Plate(picture, 16, 8));
        t.SetStylebox("focus", "Button", new StyleBoxFlat { DrawCenter = false, BorderColor = Cyan, BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6 });
        foreach (string c in new[] { "font_color", "font_focus_color" }) t.SetColor(c, "Button", Ink); foreach (string c in new[] { "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) t.SetColor(c, "Button", Cyan); t.SetColor("font_color", "Label", Ink);
        t.SetStylebox("panel", "PanelContainer", Plate("panel_frame", 32, 26));
        t.SetStylebox("slider", "HSlider", Bar(new Color(0, 0, 0, 0.6f), 8)); t.SetStylebox("grabber_area", "HSlider", Bar(new Color(Cyan, 0.75f), 8)); t.SetStylebox("grabber_area_highlight", "HSlider", Bar(Cyan, 8));
        foreach (string s in new[] { "grabber", "grabber_highlight" }) t.SetIcon(s, "HSlider", Knob(s == "grabber" ? new Color(0.8f, 0.75f, 0.65f) : Ink));
        t.SetStylebox("scroll", "VScrollBar", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.4f), ContentMarginLeft = 5, ContentMarginRight = 5 }); foreach (string s in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) t.SetStylebox(s, "VScrollBar", Bar(s == "grabber" ? new Color(0.5f, 0.47f, 0.4f) : Ink, 8));
        return t;
    }
    static ImageTexture Knob(Color c) { var i = Image.CreateEmpty(12, 24, false, Image.Format.Rgba8); i.Fill(new Color(0.08f, 0.09f, 0.1f)); i.FillRect(new Rect2I(2, 2, 8, 20), c); return ImageTexture.CreateFromImage(i); }

    // ---- pages ----

    void Page(Action? leave) { foreach (var c in root.GetChildren()) { root.RemoveChild(c); c.QueueFree(); } rows.Clear(); asked = null; speed = null; back = leave; root.Visible = true; }
    void Close() { root.Visible = false; back = null; }

    static Label Words(string text, int size, Color c) { var l = new Label { Text = text, LabelSettings = new LabelSettings { FontSize = size, FontColor = c, ShadowColor = new Color(0, 0, 0, 0.7f), ShadowOffset = new Vector2(1, 2) } }; return l; }
    static Button Push(string text, Action what, float wide = 300, float tall = 50, int size = 20) { var b = new Button { Text = text, CustomMinimumSize = new Vector2(wide, tall) }; b.AddThemeFontSizeOverride("font_size", size); b.Pressed += what; return b; }
    /// <summary>For what cannot be undone: the first press only asks.</summary>
    static Button Twice(string text, string ask, Action what) { Button b = null!; bool sure = false; b = Push(text, () => { if (sure) what(); else { sure = true; b.Text = ask; } }); b.FocusExited += () => { sure = false; b.Text = text; }; return b; }

    void Column(string? title, Action? leave, params Button[] buttons)
    {
        Page(leave); if (title != null) { var dark = new ColorRect { Color = new Color(0.04f, 0.05f, 0.06f, 0.5f), MouseFilter = Control.MouseFilterEnum.Ignore }; root.AddChild(dark); dark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); } var all = new VBoxContainer { Position = new Vector2(84, 0), Alignment = BoxContainer.AlignmentMode.Center }; all.AddThemeConstantOverride("separation", 12); all.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide); all.OffsetLeft = 84; all.OffsetRight = 624; root.AddChild(all);
        all.AddChild(new TextureRect { Texture = Half("logo"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspect, CustomMinimumSize = new Vector2(540, 203) });
        if (title != null) all.AddChild(Words(title, 24, Ink)); foreach (var b in buttons) { b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin; all.AddChild(b); } buttons[0].GrabFocus();
    }

    public void ShowTitle()
    {
        Column(null, null, Push("Play", () => { Close(); game.Begin(); }), Push("Options", () => ShowOptions(ShowTitle)), Push("Quit", () => GetTree().Quit()));
        var by = Words($"Version {ProjectSettings.GetSetting("application/config/version")}. Made live on stream by Bad Ideas Works, from an idea by Mr. Kendachi", 14, Dim); root.AddChild(by); by.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft); by.OffsetLeft = 84; by.OffsetTop = -44;
    }

    public void ShowPause()
    {
        game.Freeze(true); Column("Paused", Resume, Push("Back to the battle", Resume), Push("Options", () => ShowOptions(ShowPause)), Twice("New battle", "Sure? This one is lost", () => game.NewBattle()), Twice("Title screen", "Sure? This one is lost", () => game.NewBattle(true)), Twice("Quit", "Sure? This one is lost", () => GetTree().Quit()));
    }
    void Resume() { Close(); game.Freeze(false); }

    // ---- options ----

    /// <summary>On the left, so the battle stays in sight and shows what every change does.</summary>
    public void ShowOptions(Action leave)
    {
        Page(() => { Settings.Save(); leave(); }); var panel = new PanelContainer(); root.AddChild(panel); panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide); panel.OffsetLeft = 24; panel.OffsetTop = 24; panel.OffsetBottom = -24; panel.OffsetRight = 804;
        var all = new VBoxContainer(); all.AddThemeConstantOverride("separation", 12); panel.AddChild(all); var tabs = new HBoxContainer(); tabs.AddThemeConstantOverride("separation", 8); all.AddChild(tabs);
        Button? first = null; foreach (string name in Settings.Tabs) { var b = Push(name, () => { if (tab == name) return; tab = name; ShowOptions(leave); }, name.Length > 12 ? 172 : 128, 44, 16); if (name == tab) { b.AddThemeColorOverride("font_color", Cyan); b.AddThemeColorOverride("font_focus_color", Cyan); b.AddThemeStyleboxOverride("normal", root.Theme.GetStylebox("pressed", "Button")); first = b; } tabs.AddChild(b); }

        if (tab is "Graphics" or "Effects")
        {
            var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", 6); all.AddChild(line); var label = Words("Quality", 17, Ink); label.CustomMinimumSize = new Vector2(92, 0); line.AddChild(label);
            for (int i = 0; i < Settings.Presets.Length; i++) { int p = i; var b = Push(Settings.Presets[i], () => { Settings.Preset = p; Refresh(); }, 102, 38, 15); line.AddChild(b); rows.Add(() => b.AddThemeColorOverride("font_color", Settings.Preset == p ? Amber : Ink)); }
            var own = Words("Own mix", 15, Amber); line.AddChild(own); rows.Add(() => own.Modulate = new Color(1, 1, 1, Settings.Preset < 0 ? 1 : 0));
        }
        all.AddChild(new HSeparator()); var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }; all.AddChild(scroll); var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; list.AddThemeConstantOverride("separation", 6); scroll.AddChild(list);
        foreach (var o in Settings.All) if (o.Tab == tab) list.AddChild(Row(o));
        if (tab == Settings.C) foreach (var part in new[] { Keys.OnFoot, Keys.Above, Keys.Both }) { list.AddChild(Words(part, 19, Amber)); foreach (var k in Keys.All) if (k.Where == part) list.AddChild(Row(k)); }
        all.AddChild(new HSeparator()); var foot = new HBoxContainer(); foot.AddThemeConstantOverride("separation", 10); all.AddChild(foot); foot.AddChild(Push("Back", () => back?.Invoke(), 150, 44, 18)); foot.AddChild(Push("Reset this page", () => { Settings.Reset(tab); Refresh(); }, 180, 44, 16)); foot.AddChild(speed = Words("", 15, Dim)); speed.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; speed.HorizontalAlignment = HorizontalAlignment.Right; speed.VerticalAlignment = VerticalAlignment.Center; speed.SizeFlagsVertical = Control.SizeFlags.Fill;
        first?.GrabFocus(); Refresh();
    }

    Control Row(Option o)
    {
        var line = new HBoxContainer { CustomMinimumSize = new Vector2(0, 50), Name = o.Key }; line.AddThemeConstantOverride("separation", 10);
        var words = new VBoxContainer { CustomMinimumSize = new Vector2(372, 0), Alignment = BoxContainer.AlignmentMode.Center }; words.AddThemeConstantOverride("separation", -2); line.AddChild(words); words.AddChild(Words(o.Name, 17, Ink)); if (o.Hint != "") words.AddChild(Words(o.Hint, 13, Dim));
        var shown = Words("", 16, Cyan); shown.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        if (o.Words != null)
        {
            Button Step(string sign, int way) => Push(sign, () => { o.Value = (o.Index + way + o.Words.Length) % o.Words.Length; Refresh(); }, 44, 38, 18);
            var less = Step("<", -1); var more = Step(">", 1); less.SizeFlagsVertical = more.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; shown.CustomMinimumSize = new Vector2(196, 0); shown.HorizontalAlignment = HorizontalAlignment.Center; line.AddChild(less); line.AddChild(shown); line.AddChild(more); rows.Add(() => shown.Text = o.Shown);
        }
        else
        {
            var bar = new HSlider { MinValue = o.Min, MaxValue = o.Max, Step = o.Step, Value = o.Value, Scrollable = false, CustomMinimumSize = new Vector2(204, 30), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; shown.CustomMinimumSize = new Vector2(90, 0); shown.HorizontalAlignment = HorizontalAlignment.Right;
            bar.ValueChanged += v => { if (Mathf.IsEqualApprox((float)v, o.Value)) return; o.Value = (float)v; Refresh(); }; line.AddChild(bar); line.AddChild(shown); rows.Add(() => { bar.SetValueNoSignal(o.Value); shown.Text = o.Shown; });
        }
        return line;
    }
    // ---- keys ----
    Keys.Bind? asked; string? no;
    Control Row(Keys.Bind k)
    {
        var line = new HBoxContainer { CustomMinimumSize = new Vector2(0, 42), Name = "key_" + k.Act }; line.AddThemeConstantOverride("separation", 10); var name = Words(k.Name, 17, Ink); name.CustomMinimumSize = new Vector2(372, 0); name.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; line.AddChild(name);
        var b = Push("", () => { asked = k; no = null; Refresh(); }, 290, 38, 16); line.AddChild(b); rows.Add(() => { b.Text = asked == k ? no ?? "Press a key, Esc keeps it" : Keys.Name(k.Act); b.AddThemeColorOverride("font_color", asked == k ? Amber : k.Code != k.Usual ? Cyan : Ink); }); return line;
    }

    /// <summary>Before anybody else gets it: the next key or mouse button is the answer.</summary>
    public override void _Input(InputEvent e)
    {
        if (asked is not { } k || !Open) return; if (e is not (InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true })) return;
        GetViewport().SetInputAsHandled(); if (e is InputEventKey { Keycode: Key.Escape } || (no = Keys.Set(k.Act, e)) == null) asked = null; Refresh();
    }

    void Refresh() { foreach (var r in rows) r(); }

    // ---- while it runs ----

    public override void _Process(double delta)
    {
        // a slider being dragged changes many times a second: hand it on at most ten times
        wait -= (float)delta; if (Settings.Dirty && wait <= 0) { wait = 0.1f; game.Apply(); }
        if (speed == null || !Open) return;
        var id = GetViewport().GetViewportRid(); gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(id); counted++; if ((told += (float)delta) < 0.4f) return;
        speed.Text = FormattableString.Invariant($"{counted / told:0} fps   graphics card {gpu / counted:0.0} ms"); told = 0; gpu = 0; counted = 0;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Open) return; GetViewport().SetInputAsHandled(); if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) back?.Invoke();
    }
}
