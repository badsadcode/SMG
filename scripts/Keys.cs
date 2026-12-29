using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>Everything a player can put on another key.</summary>
public enum Act { Forward, Back, Left, Right, Sprint, Jump, Fire, Aim, Reload, Grenade, Orders, Hush, Command, North, South, West, East, TurnLeft, TurnRight, Pause, Build, StandFast, JumpIn, Mortars, Dropship }

/// <summary>
/// Which key does what, kept in the same file as the options. Keys go by their place on the keyboard, so WASD is the same four keys on every layout.
/// The same key may do one thing on foot and another from above, but never two things at once.
/// </summary>
public static class Keys
{
    public const string OnFoot = "On foot", Above = "From above", Both = "Everywhere";
    /// <summary>Code: a key, or below zero a mouse button.</summary>
    public sealed record Bind(Act Act, string Where, string Name, long Usual) { public long Code = Usual; }
    static Bind B(Act a, string where, string name, Key k) => new(a, where, name, (long)k);
    static Bind B(Act a, string where, string name, MouseButton m) => new(a, where, name, -(long)m);

    /// <summary>In the order of Act.</summary>
    public static readonly Bind[] All =
    {
        B(Act.Forward, OnFoot, "Forward", Key.W), B(Act.Back, OnFoot, "Back", Key.S), B(Act.Left, OnFoot, "Left", Key.A), B(Act.Right, OnFoot, "Right", Key.D), B(Act.Sprint, OnFoot, "Sprint", Key.Shift), B(Act.Jump, OnFoot, "Jump, vault", Key.Space),
        B(Act.Fire, OnFoot, "Fire", MouseButton.Left), B(Act.Aim, OnFoot, "Aim", MouseButton.Right), B(Act.Reload, OnFoot, "Reload", Key.R), B(Act.Grenade, OnFoot, "Grenade", Key.G), B(Act.Orders, OnFoot, "Squad orders (tap or hold)", Key.V), B(Act.Hush, OnFoot, "Pause", Key.P), B(Act.Command, OnFoot, "Back to command", Key.Tab),
        B(Act.North, Above, "Camera forward", Key.W), B(Act.South, Above, "Camera back", Key.S), B(Act.West, Above, "Camera left", Key.A), B(Act.East, Above, "Camera right", Key.D), B(Act.TurnLeft, Above, "Turn camera left", Key.Q), B(Act.TurnRight, Above, "Turn camera right", Key.E),
        B(Act.Pause, Above, "Pause", Key.Space), B(Act.Build, Above, "Build", Key.B), B(Act.StandFast, Above, "Stand fast", Key.H), B(Act.JumpIn, Above, "Jump into a trooper", Key.F),
        B(Act.Mortars, Both, "Mortar barrage", Key.X), B(Act.Dropship, Both, "Call the dropship", Key.C),
    };
    public static Bind Of(Act a) => All[(int)a];

    static long Code(InputEvent e) => e switch { InputEventKey k => (long)(k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode), InputEventMouseButton m => -(long)m.ButtonIndex, _ => 0 };
    public static bool Is(InputEvent e, Act a) => Code(e) is var c && c != 0 && c == Of(a).Code;
    public static bool Down(Act a) => Of(a).Code is var c && c < 0 ? Input.IsMouseButtonPressed((MouseButton)(-c)) : Input.IsPhysicalKeyPressed((Key)c);

    public static string Name(Act a)
    {
        long c = Of(a).Code; if (c < 0) return (MouseButton)(-c) switch { MouseButton.Left => "Left mouse", MouseButton.Right => "Right mouse", MouseButton.Middle => "Middle mouse", MouseButton.Xbutton1 => "Mouse 4", _ => "Mouse 5" };
        string text = DisplayServer.GetName() == "headless" ? "" : OS.GetKeycodeString(DisplayServer.KeyboardGetLabelFromPhysical((Key)c)); return text != "" ? text : OS.GetKeycodeString((Key)c);
    }

    /// <summary>Puts what was pressed on this action. Whatever had it before gets the old key, so nothing is ever left without one. Returns why not, or null.</summary>
    public static string? Set(Act a, InputEvent e)
    {
        long c = Code(e); var b = Of(a); if (!Allowed(c)) return "That one is taken for good"; if (c is < 0 and >= -3 && b.Where != OnFoot) return "Mouse buttons only on foot";
        foreach (var o in All) if (o != b && o.Code == c && (o.Where == b.Where || o.Where == Both || b.Where == Both))
        {
            if (b.Code < 0 && b.Code >= -3 && o.Where != OnFoot) return $"{o.Name} needs that key"; o.Code = b.Code;
        }
        // an action for everywhere can push two others off, and its old key can meet something new: those go back to what is free
        b.Code = c; Untangle(b); return null;
    }

    /// <summary>Esc, Enter, F1 to F9 and the numbers always do the same.</summary>
    static bool Allowed(long c) => c < 0 ? c is >= -3 or -8 or -9 : c > 0 && (Key)c is not (Key.Escape or Key.Enter or Key.KpEnter or Key.Ctrl or >= Key.F1 and <= Key.F9 or >= Key.Key0 and <= Key.Key9);
    static bool Clash(Bind x, Bind y) => x != y && x.Code == y.Code && (x.Where == y.Where || x.Where == Both || y.Where == Both);
    static void Untangle(Bind keep)
    {
        foreach (var b in All) if (b != keep && All.Any(o => Clash(b, o)))
        {
            foreach (long c in All.Select(o => o.Usual).Where(u => u > 0).Concat(Enumerable.Range((int)Key.A, 26).Select(i => (long)i))) { b.Code = c; if (!All.Any(o => Clash(b, o))) break; }
        }
    }

    public static void Reset() { foreach (var b in All) b.Code = b.Usual; }
    public static void Load(ConfigFile file)
    {
        Reset(); foreach (var b in All) { var v = file.GetValue("keys", b.Act.ToString(), b.Usual); if (v.VariantType == Variant.Type.Int && Allowed(v.AsInt64())) b.Code = v.AsInt64(); }
        if (All.Any(b => All.Any(o => Clash(b, o)))) Reset(); // somebody edited the file by hand
    }
    public static void Save(ConfigFile file) { foreach (var b in All) if (b.Code != b.Usual) file.SetValue("keys", b.Act.ToString(), b.Code); }
}
