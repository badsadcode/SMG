# Lantern War (working title)

Made live on stream by Bad Ideas Works, from an idea by Mr. Kendachi. Troopers against lantern bugs: command the battle from above, then jump into any trooper and fight in first person. Destroy the three nests to win.

Every squad has rifles, a **gunner** (slow, tough, fires without end), a **marksman** (far, with a scope), a **grenadier** (throws at crowds) and a **medic** (mends whoever stands near). Dead bugs and the crates among the ruins give **salvage**, which pays for trenches, sandbags, energy barriers and turrets. The ruins stop bullets and bugs, until something blows them up.

**The hive breathes.** A wave comes, then about 24 seconds of quiet, counted down top left. Hold during the wave, push during the quiet. A nest under fire hatches defenders.

**Troopers think a little.** You say where; there they take cover behind sandbags and in trenches, back away from what comes too close while still shooting, go to help neighbours, step away from falling globs, and come back to their place. They find their way round rocks and vault over sandbags. When too many friends die near them they panic, run a short way and return once they have calmed down. Cover, *stand fast* (H) and a player close by keep them steady.

**Just want to play?** Download the Windows ZIP from [Releases](https://github.com/badsadcode/SMG/releases), unzip all of it, and run `LanternWar.exe`.

Godot 4.8 (.NET version), C#, .NET 10. Open this folder in Godot and press F5.

| From above | |
|---|---|
| Left click, drag | select (Shift adds, Ctrl+A takes everybody) |
| Right click | advance and fight on the way, or attack a bug |
| Shift + right click | run without stopping |
| H, X | stand fast (nobody leaves their spot), mortars at the cursor |
| B, or the buttons below | build: click for one piece, drag for a line, 1-4 choose, right click stops. A trooper has to be near |
| F1-F5, or the buttons top left | select everybody of one role |
| Double-click a trooper, or F | jump in |
| WASD, wheel, Q/E, middle drag | camera |
| 1-9 and 0, or the cards on the right | select a squad (Shift adds, twice goes there). A card shows who is left, their health and what is happening |
| Ctrl + number | make a squad of whoever is selected |
| Space | pause; orders still work |

| As a trooper | |
|---|---|
| WASD, Shift, Space | move, sprint, jump (over sandbags too) |
| Left, right mouse | fire, aim |
| G, X, R | grenade, mortars at the crosshair, reload |
| Tab | back to command |

**F9, for everybody who tests:** writes a text file into `reports` next to the game, with the graphics card, processor, frame times and what was going on in the battle. No names, folders or dates, and the game never sends it anywhere. Read it, then share it if you like.

## Where things are

| File | What |
|---|---|
| `scripts/Battle.cs` | The fight itself in plain numbers. Draws nothing. **Balance is here** |
| `scripts/Troops.cs` | The five roles and their numbers; draws AvatarLab's soldiers in crowds, with `assets/troop.gdshader` |
| `scripts/Works.cs`, `WorksView.cs` | Salvage and defences: the rules, and how they look |
| `scripts/Minds.cs` | What troopers decide by themselves: cover, distance, help, vaulting, morale |
| `scripts/Paths.cs` | The way to a place, worked out once for a whole army |
| `scripts/Report.cs` | The F9 speed report |
| `scripts/Terrain.cs`, `RockShapes.cs` | Heights, ridges, rocks, trenches, craters and lines of sight |
| `scripts/Ruins.cs`, `Collapse.cs` | The old structures as a list of stones, and which of them still stand |
| `scripts/RuinView.cs`, `Voronoi.cs` | Draws the ruins, breaks stones into Voronoi pieces, lets Godot's physics throw them |
| `scripts/Blood.cs` | Blood: one big map of the battlefield that is painted on and never wiped |
| `scripts/FirstPerson.cs` | Arms and weapon as a player sees them |
| `scripts/BattleView.cs`, `Explosions.cs`, `World.cs`, `Plants.cs` | How it looks and sounds |
| `scripts/Sfx.cs` | Finds the sound files, or does without |
| `scripts/Models.cs`, `MeshKit.cs` | The bugs, built in code; `assets/unit.gdshader` makes them walk |
| `scripts/Squads.cs` | Numbered squads and what is happening to them |
| `scripts/Main.cs`, `Hud.cs` | Cameras, controls, both views, text on screen |
| `scripts/SelfTest.cs` | `Godot --headless --path . -- --test` fights whole battles and checks the rules |
| `scripts/Demo.cs` | `Godot --path . -- --demo` plays 30 seconds by itself and saves pictures in `shots/`. Add `--tour`, `--fall`, `--hands`, `--minds` or `--controls` for places, collapsing ruins, first person, troopers on their own, or a check of mouse and keys |
| `tools/avatars.cjs`, `rocks.py` | Make the soldiers with AvatarLab and the rocks with BadRocks |

Soldiers come from **AvatarLab**, rocks from **BadRocks**, the turret and the sandbags from **NoorArmory**, sounds from **BadSFX**: all generators by Bad Ideas Works. The interface was drawn by Spark (`UI_ASSETS.md` says what each picture is for). Ruins, bugs, plants and effects are generated by this code.

Ideas from the stream: Mr. Kendachi (the game itself, mortars in first person), Serena (bugs that shoot, ruins that collapse, morale), Mr. Dunstan (numbered squads, quiet between the waves), Mr. Insomniac (troopers that keep their distance).

The sound effects are in the release but not in this repository, because their licence forbids sharing loose files. Without them the game still runs, with simple generated gunshots and booms.
