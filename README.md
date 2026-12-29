# Lantern War (working title)

**[Read the devlog](https://badsadcode.github.io/SMG/)**: how the stream made this game in one evening, and [what happened on the second one](https://badsadcode.github.io/SMG/second-evening.html).

Made live on stream by Bad Ideas Works, from an idea by Mr. Kendachi. Troopers against lantern bugs: command the battle from above, then jump into any trooper and fight in first person. Destroy the three nests to win.

Every squad has rifles, a **gunner** (slow, tough, fires without end), a **marksman** (far, with a scope), a **grenadier** (throws at crowds), a **flamer** (short reach, burns whatever is in the way) and a **medic** (mends whoever stands near). Dead bugs and the crates among the ruins give **salvage**, which pays for trenches, sandbags, energy barriers, turrets and mortars. The ruins stop bullets and bugs, until something blows them up.

**The hive breathes.** A wave comes, then about 24 seconds of quiet, counted down top left. Hold during the wave, push during the quiet. A nest under fire hatches defenders. The bar above a nest shows what is left of it, and it burns more the worse it gets.

**Fire is for both sides.** Flamers set bugs and ground alight. So do the **Scorchers**, walking fuel tanks that breathe fire over sandbags and burst when they die: shoot them from far away. Nobody is burnt by their own side.

**They fly, too.** From the first wave on, **lantern moths** come over your sandbags and trenches. Nothing in the hive is faster. They hardly hurt anybody, but they circle, dive and **snatch a trooper**.

**They take prisoners.** A moth carries its trooper to a nest and wraps him in a cocoon. Shoot it down on the way, shoot the cocoon open or send somebody to cut it open, and he is back. After 45 seconds the nest has fed: it hatches a brood at once, and its young are bigger and tougher from then on, up to four times.

**Drop zones.** Three rings on the map, Alpha, Bravo and Charlie. Bring at least four troopers, keep the bugs out, and the zone is yours. Then call the dropship (C) and choose one thing: 20 fresh **troops**, **supplies** (salvage, and the wounded get mended) or **Overdrive** (45 seconds of faster fire and no fear for the whole army). It takes about 20 seconds to land, so hold the zone: it does not land among bugs. After a flight it needs a while before the next.

**Be there yourself.** Troopers near the one you play, and its whole squad, are inspired: they do not panic or back away, they shoot faster and hit more. A small chevron marks each of them.

**Guns need hands.** A mortar only fires with a trooper at it. A turret shoots alone, but with a trooper it reaches further and shoots much faster. Whoever stands guard near one takes it by itself.

**Troopers think a little.** You say where; there they take cover behind sandbags and in trenches close by, serve free guns, take a step back from what comes too close while still shooting, avoid falling globs, and stay near their place. **Your order always comes first**: they leave cover, guns and even a panic for it at once. They find their way round rocks and vault over sandbags. When very many friends die near them some panic for a moment, run a short way and return. Cover, *stand fast* (H) and a player close by keep them steady.

**Just want to play?** Download the Windows ZIP from [Releases](https://github.com/badsadcode/SMG/releases), unzip all of it, and run `LanternWar.exe`.

Godot 4.8 (.NET version), C#, .NET 10. Open this folder in Godot and press F5.

| From above | |
|---|---|
| Left click, drag | select (Shift adds, Ctrl+A takes everybody) |
| Right click | advance and fight on the way, or attack a bug |
| Hold right click and drag | the same, but you choose which way they face: the arrow shows it, the rings show who stands where |
| Shift + right click | run without stopping (drag works too) |
| H, X | stand fast (nobody leaves their spot), a mortar barrage at the cursor |
| C, or a zone's letter | call the dropship to a zone you hold, then 1-3 or click |
| B, or the buttons below | build: click for one piece, drag for a line, 1-5 choose, right click stops. A trooper has to be near |
| F1-F6, or the buttons top left | select everybody of one role |
| Double-click a trooper, or F | jump in |
| WASD, wheel, Q/E, middle drag | camera |
| 1-9 and 0, or the cards on the right | select a squad (Shift adds, twice goes there). A card shows who is left, their health and what is happening |
| Ctrl + number | make a squad of whoever is selected |
| Space | pause; orders still work |
| Esc | menu and options |

| As a trooper | |
|---|---|
| WASD, Shift, Space | move, sprint, jump (over sandbags too) |
| Left, right mouse | fire, aim |
| G, X, R | grenade, mortars at the crosshair, reload |
| V | orders for your squad: a tap sends it to the crosshair (or at the bug there). Hold it and move the mouse: **go there**, **cover that area**, **follow me**, **shoot that area** |
| C, then 1-3 | call the dropship to the nearest zone you hold |
| P | pause, without the menu |
| Tab | back to command |
| Esc | menu and options |

**Other keys?** Esc, Options, Controls: click one and press the key you want. If something else had it, the two change places.

**Too slow, or just not pretty enough?** Esc, then Options. Pick a quality from Very low to Ultra, or set everything yourself: resolution, shadows, fog, lights, particles, blood, rubble and more. The battle stays in sight and shows every change at once, with the frame rate and how busy the graphics card is. Resolution and shadows help the most.

**F9, for everybody who tests:** writes a text file into `reports` next to the game, with the graphics card, processor, settings, frame times and what was going on in the battle. No names, folders or dates, and the game never sends it anywhere. Read it, then share it if you like.

## Where things are

| File | What |
|---|---|
| `scripts/Battle.cs` | The fight itself in plain numbers. Draws nothing. **Balance is here** |
| `scripts/Keys.cs` | Which key does what |
| `scripts/Leading.cs` | What a player on foot can order |
| `scripts/Moths.cs`, `scripts/Cocoons.cs` | The bugs that fly, and the ones that take prisoners |
| `scripts/Guns.cs` | NoorArmory's guns in the hands of AvatarLab's soldiers; `tools/guns.mts` makes them |
| `scripts/Troops.cs` | The six roles and their numbers; draws AvatarLab's soldiers in crowds, with `assets/troop.gdshader` |
| `scripts/Works.cs`, `WorksView.cs` | Salvage and defences: the rules, and how they look |
| `scripts/Minds.cs` | What troopers decide by themselves: cover, distance, help, vaulting, morale |
| `scripts/Fire.cs`, `FireView.cs` | Flamethrowers and burning ground: the rules, and how they look (`assets/flame.gdshader`) |
| `scripts/Drops.cs`, `DropsView.cs` | Drop zones and the dropship: the rules, and how they look |
| `scripts/Paths.cs` | The way to a place, worked out once for a whole army |
| `scripts/Report.cs` | The F9 speed report |
| `scripts/Terrain.cs`, `RockShapes.cs` | Heights, ridges, rocks, trenches, craters and lines of sight |
| `scripts/Ruins.cs`, `Collapse.cs` | The old structures as a list of stones, and which of them still stand |
| `scripts/RuinView.cs`, `Voronoi.cs` | Draws the ruins, breaks stones into Voronoi pieces, lets Godot's physics throw them |
| `scripts/Blood.cs` | Blood: one big map of the battlefield that is painted on and never wiped, and a small one that fades: how much of the goo still glows |
| `scripts/FirstPerson.cs` | Arms and weapon as a player sees them |
| `scripts/BattleView.cs`, `Explosions.cs`, `World.cs`, `Plants.cs` | How it looks and sounds |
| `scripts/Sfx.cs` | Finds the sound files, or does without |
| `scripts/Models.cs`, `MeshKit.cs` | The bugs, built in code; `assets/unit.gdshader` makes them walk |
| `scripts/Squads.cs` | Numbered squads and what is happening to them |
| `scripts/Main.cs`, `Hud.cs` | Cameras, controls, both views, text on screen |
| `scripts/Ragdolls.cs` | Dying bugs that tumble, and how many may do that at once. The battle itself knows nothing about it |
| `scripts/HitTest.cs` | `Godot --path . -- --hits` photographs hits and ragdolls. `--hits --level=2` measures what a ragdoll option costs |
| `scripts/Settings.cs` | Everything a player can change, and what each quality preset sets. **A new option is one line here** |
| `scripts/Menu.cs` | Title screen, pause menu and options |
| `scripts/Bench.cs` | `Godot --path . --resolution 1920x1080 -- --bench` measures what each option costs. Add `--inside` for first person |
| `scripts/MenuTest.cs` | `Godot --path . -- --menus` goes through all menus with real clicks and keys |
| `scripts/SelfTest.cs` | `Godot --headless --path . -- --test` fights whole battles and checks the rules |
| `scripts/Demo.cs` | `Godot --path . -- --demo` plays 30 seconds by itself and saves pictures in `shots/`. Add `--tour`, `--fall`, `--hands`, `--minds`, `--fires`, `--drops`, `--crews` or `--controls` for places, collapsing ruins, first person, troopers on their own, flamethrowers, the dropship, crewed guns, or a check of mouse and keys |
| `tools/avatars.cjs`, `rocks.py` | Make the soldiers with AvatarLab and the rocks with BadRocks |

Soldiers come from **AvatarLab**, rocks from **BadRocks**, the turret, the mortar, the sandbags and the detailed guns from **NoorArmory** (Options, Trooper weapons), the dropship from **BadMotors**, sounds from **BadSFX**: all generators by Bad Ideas Works. The interface was drawn by Spark (`UI_ASSETS.md` says what each picture is for). Ruins, bugs, plants and effects are generated by this code.

Ideas from the stream: Mr. Kendachi (the game itself, mortars in first person, flamethrowers for both sides), Serena (bugs that shoot, ruins that collapse, morale, inspiring troopers in first person, drop zones), Mr. Dunstan (numbered squads, quiet between the waves, nests that show their damage, supply drops, crewed guns), Mr. Insomniac (troopers that keep their distance).

The sound effects are in the release but not in this repository, because their licence forbids sharing loose files. Without them the game still runs, with simple generated gunshots and booms.
