using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;

namespace SMG;

/// <summary>One thing a player can change. Everything is a number: a slider, or the index of one of its words.</summary>
public sealed class Option
{
    public readonly string Key, Tab, Name, Hint, Unit; public readonly float Min, Max, Step; public readonly string[]? Words;
    /// <summary>What it is in each quality preset, or null when presets leave it alone.</summary>
    public readonly float[]? Levels; public readonly float Usual;
    float now;
    public float Value { get => now; set { float v = Mathf.Clamp(Mathf.Snapped(value - Min, Step) + Min, Min, Max); if (Mathf.IsEqualApprox(v, now)) return; now = v; Settings.Dirty = true; } }
    public int Index => (int)MathF.Round(now); public bool On => now > 0.5f; public float Share => now / 100f;

    Option(string tab, string key, string name, string hint, float min, float max, float step, string unit, string[]? words, float usual, float[]? levels)
    {
        (Tab, Key, Name, Hint, Min, Max, Step, Unit, Words, Levels) = (tab, key, name, hint, min, max, step, unit, words, levels); Usual = now = levels?[Settings.High] ?? usual; Settings.All.Add(this);
    }
    public static Option Slider(string tab, string key, string name, string hint, float min, float max, float step, string unit, float usual, params float[] levels) => new(tab, key, name, hint, min, max, step, unit, null, usual, levels.Length > 0 ? levels : null);
    public static Option Choice(string tab, string key, string name, string hint, string[] words, float usual, params float[] levels) => new(tab, key, name, hint, 0, words.Length - 1, 1, "", words, usual, levels.Length > 0 ? levels : null);
    static readonly string[] OffOn = { "Off", "On" };
    public static Option Switch(string tab, string key, string name, string hint, bool usual, params float[] levels) => Choice(tab, key, name, hint, OffOn, usual ? 1 : 0, levels);

    public string Shown => Words != null ? Words[Index] : this == Settings.FpsLimit && now >= Max ? "No limit" : $"{now:0}{Unit}";
}

/// <summary>
/// What players can change, kept in user://settings.cfg. High is how the game was made to look; the other presets are cheaper or finer.
/// Whoever draws something reads its option here, and Main.Apply tells everybody when something changed.
/// </summary>
public static class Settings
{
    public const int High = 3; public static readonly string[] Presets = { "Very low", "Low", "Medium", "High", "Ultra" };
    public static readonly List<Option> All = new(); public static bool Dirty;
    const string D = "Display", G = "Graphics", E = "Effects", S = "Sound and mouse"; public const string C = "Controls";
    /// <summary>The menu test uses its own file, so it never touches a player's options.</summary>
    public static string File = "user://settings.cfg";

    public static readonly Option
        Window = Option.Choice(D, "window", "Window", "Borderless is easiest for streaming", new[] { "Windowed", "Borderless", "Fullscreen" }, 0),
        VSync = Option.Choice(D, "vsync", "V-Sync", "On stops tearing, Off shows the real speed", new[] { "Off", "On", "Adaptive" }, 1),
        FpsLimit = Option.Slider(D, "fps_limit", "Frame rate limit", "Lower is cooler and leaves room for streaming", 30, 250, 10, " fps", 250),
        ShowFps = Option.Switch(D, "show_fps", "Show frame rate", "Next to the kills, top left", true),
        Brightness = Option.Slider(D, "brightness", "Brightness", "", 60, 160, 5, " %", 100),
        Fov = Option.Slider(D, "fov", "First person field of view", "Wider shows more at the sides", 60, 100, 1, "°", 78),
        Recoil = Option.Slider(D, "recoil", "Weapon recoil", "How much your gun and the view jump when you shoot", 0, 200, 10, " %", 100),
        Shake = Option.Slider(D, "shake", "Camera shake", "How hard explosions rattle the view", 0, 100, 5, " %", 100),

        Resolution = Option.Slider(G, "resolution", "Render resolution", "Helps the most. Text always stays sharp", 40, 100, 5, " %", 100, 50, 70, 85, 100, 100),
        Upscale = Option.Choice(G, "upscale", "Upscaling", "How a lower resolution is stretched to the screen", new[] { "Soft", "Sharp (FSR)" }, 1, 1, 1, 1, 1, 1),
        AntiAlias = Option.Choice(G, "antialias", "Smooth edges", "FXAA is cheapest, MSAA 4x is cleanest", new[] { "Off", "FXAA", "SMAA", "MSAA 2x", "MSAA 4x" }, 3, 0, 1, 2, 3, 4),
        Shadows = Option.Choice(G, "shadows", "Sun shadows", "Lower helps a lot", new[] { "Off", "Low", "Medium", "High", "Ultra" }, 3, 0, 1, 2, 3, 4),
        ShadowReach = Option.Slider(G, "shadow_reach", "Shadow distance", "How far away things still have shadows", 40, 250, 10, " m", 190, 60, 90, 130, 190, 220),
        CrowdShadows = Option.Switch(G, "crowd_shadows", "Shadows of troopers and bugs", "Off helps a lot. Rocks and ruins keep theirs", true, 0, 1, 1, 1, 1),
        Fog = Option.Choice(G, "fog", "Fog and light shafts", "Off keeps only a plain haze far away", new[] { "Off", "Low", "Normal", "High" }, 2, 0, 0, 1, 2, 3),
        Occlusion = Option.Choice(G, "occlusion", "Contact shading", "Soft darkness in corners and under things", new[] { "Off", "Low", "Normal", "High" }, 2, 0, 0, 1, 2, 3),
        Bounce = Option.Switch(G, "bounce", "Bounced light", "Bright things tint what stands next to them", true, 0, 0, 0, 1, 1),
        Glow = Option.Slider(G, "glow", "Glow", "The shine around fire, lamps and goo", 0, 150, 10, " %", 100, 0, 100, 100, 100, 100),
        NearDetail = Option.Slider(G, "near_detail", "Detailed troopers up to", "Further away they use a simpler model", 0, 60, 2, " m", 26, 0, 10, 18, 26, 40),
        Weapons = Option.Choice(G, "weapons", "Trooper weapons", "Detailed ones come from NoorArmory", new[] { "Simple", "Detailed" }, 1, 0, 0, 0, 1, 1),
        Plants = Option.Slider(G, "plants", "Alien plants", "", 0, 100, 10, " %", 100, 30, 60, 100, 100, 100),

        Fireballs = Option.Slider(E, "fireballs", "Fireball detail", "How finely fire and smoke of explosions are drawn", 20, 150, 10, " %", 100, 30, 50, 70, 100, 130),
        Shockwaves = Option.Switch(E, "shockwaves", "Shockwaves", "Explosions bend the view for a moment", true, 0, 0, 1, 1, 1),
        Particles = Option.Slider(E, "particles", "Particles", "Sparks, dust, flying dirt, spray and ash", 0, 100, 5, " %", 100, 20, 45, 75, 100, 100),
        Lights = Option.Slider(E, "lights", "Lights from shots and fire", "How many of them light up the ground", 0, 100, 10, " %", 100, 0, 40, 70, 100, 100),
        BlastShadows = Option.Switch(E, "blast_shadows", "Shadows from explosions", "The flash of a blast throws shadows", true, 0, 0, 0, 1, 1),
        Gore = Option.Choice(E, "gore", "Blood and goo", "Simple is flat, Full is wet and glows", new[] { "Off", "Simple", "Full" }, 2, 1, 1, 2, 2, 2),
        Scorches = Option.Slider(E, "scorches", "Burnt marks", "How many stay on the ground", 0, 110, 10, "", 110, 20, 50, 80, 110, 110),
        Rubble = Option.Slider(E, "rubble", "Rubble", "Helps the processor when ruins fall", 10, 100, 10, " %", 100, 30, 50, 70, 100, 100),

        Ragdolls = Option.Choice(E, "ragdolls", "Alien ragdolls", "Dying aliens tumble. Fewer helps the processor", new[] { "Off", "Few", "Normal", "Many" }, 2, 0, 1, 2, 2, 3),

        Volume = Option.Slider(S, "volume", "Volume", "", 0, 100, 5, " %", 100),
        BattleVolume = Option.Slider(S, "battle_volume", "Battle sounds", "Guns, explosions, bugs and troopers", 0, 100, 5, " %", 100),
        WindVolume = Option.Slider(S, "wind_volume", "Wind", "", 0, 100, 5, " %", 100),
        MouseSpeed = Option.Slider(S, "mouse_speed", "Mouse speed in first person", "", 20, 300, 5, " %", 100),
        MouseInvert = Option.Switch(S, "mouse_invert", "Invert mouse up and down", "", false);

    public static string[] Tabs => new[] { D, G, E, S, C };

    /// <summary>The preset everything matches right now, or -1 if somebody made their own mix.</summary>
    public static int Preset
    {
        get { for (int p = 0; p < Presets.Length; p++) if (All.TrueForAll(o => o.Levels == null || Mathf.IsEqualApprox(o.Levels[p], o.Value))) return p; return -1; }
        set { foreach (var o in All) if (o.Levels != null) o.Value = o.Levels[value]; }
    }

    public static void Reset(string? tab = null) { foreach (var o in All) if (tab == null || o.Tab == tab) o.Value = o.Usual; if (tab is null or C) Keys.Reset(); }

    public static void Load()
    {
        Reset(); var file = new ConfigFile();
        if (file.Load(File) != Error.Ok) { if (RenderingServer.GetVideoAdapterType() is RenderingDevice.DeviceType.IntegratedGpu or RenderingDevice.DeviceType.Cpu) Preset = 1; return; } // laptops without a real graphics card start on Low
        Keys.Load(file); var unknown = All.FindAll(o => o.Levels != null && !file.HasSectionKey("settings", o.Key)); foreach (var o in All) { var v = file.GetValue("settings", o.Key, o.Value); if (v.VariantType is Variant.Type.Float or Variant.Type.Int && float.IsFinite(v.AsSingle())) o.Value = v.AsSingle(); }
        // options that came with an update follow the quality somebody had picked before
        for (int p = 0; p < Presets.Length && unknown.Count > 0; p++) if (All.TrueForAll(o => o.Levels == null || unknown.Contains(o) || Mathf.IsEqualApprox(o.Levels[p], o.Value))) { foreach (var o in unknown) o.Value = o.Levels![p]; break; }
    }

    public static void Save() { var file = new ConfigFile(); foreach (var o in All) file.SetValue("settings", o.Key, o.Value); Keys.Save(file); file.Save(File); }

    /// <summary>For the F9 report.</summary>
    public static string Text()
    {
        var t = new StringBuilder(); t.AppendLine(CultureInfo.InvariantCulture, $"{"Quality",-22}{(Preset is >= 0 and var p ? Presets[p] : "Own mix")}");
        foreach (var o in All) if (o.Tab is D or G or E) t.AppendLine(CultureInfo.InvariantCulture, $"{(o.Name.Length > 21 ? o.Name[..21] : o.Name),-22}{o.Shown}"); return t.ToString();
    }
}
