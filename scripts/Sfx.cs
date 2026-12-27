using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>
/// Sounds from BadSFX, by name: rifle_1.ogg, rifle_2.ogg... They are not in the public repository (the licence forbids loose files),
/// so every caller brings something to fall back on.
/// </summary>
public static class Sfx
{
    public static AudioStream[] Load(string name, params AudioStream[] otherwise)
    {
        var found = new List<AudioStream>();
        for (int i = 1; i < 10 && ResourceLoader.Exists($"res://assets/sfx/{name}_{i}.ogg"); i++) found.Add(GD.Load<AudioStream>($"res://assets/sfx/{name}_{i}.ogg"));
        return found.Count > 0 ? found.ToArray() : otherwise;
    }

    public static AudioStream? One(string name) => ResourceLoader.Exists($"res://assets/sfx/{name}.ogg") ? GD.Load<AudioStream>($"res://assets/sfx/{name}.ogg") : null;
    public static AudioStream? Any(AudioStream[] some) => some.Length == 0 ? null : some[(int)(GD.Randi() % (uint)some.Length)];
}
