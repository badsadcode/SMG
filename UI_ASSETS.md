# Interface assets for Lantern War

Put the files in `assets/ui/` with exactly these names. Anything missing gets a simple stand-in, so they can arrive in any order.

## Rules for every file

- PNG with a transparent background, RGBA, sRGB. The sizes below are twice the size on a 1080p screen, so they stay sharp on larger ones.
- No text or numbers in the picture. The game writes those itself.
- No drop shadow or glow that is cut off at the edge of the picture.
- **Frames and buttons get stretched:** corners stay as they are, edges and middle stretch. Keep details (bolts, scratches, lights) inside the corner size given, and the edges and the middle plain.

## Style

Worn ivory armour plates, dark gaps between them, rust-orange accents, small cyan lights. It should look like the troopers' armour.

| Use | Colour |
|---|---|
| Armour plate | `#CBBFA6` |
| Rust accent | `#B8502A` |
| Dark metal, panel background | `#23272C`, about 85 % opaque |
| Light, selected, our side | `#59E4FF` |
| Bugs, warnings | `#FF9424` |

Keep acid green (`#B8FF33`) out of it: in the game that means danger from Slingers.

## 1. Needed first

| File | Size | Corner | What it is for |
|---|---|---|---|
| `panel_frame.png` | 512 x 512 | 64 | Every window and panel. Dark see-through middle |
| `button_normal.png` | 384 x 96 | 32 | Button at rest |
| `button_hover.png` | 384 x 96 | 32 | Mouse over it: same shape, brighter light |
| `button_pressed.png` | 384 x 96 | 32 | Held down: same shape, pushed in |
| `button_disabled.png` | 384 x 96 | 32 | Not available: grey, no light |
| `slot_normal.png` | 128 x 128 | 24 | Square in the build menu. An icon goes on top, so keep the middle 88 x 88 dark and calm |
| `slot_hover.png` | 128 x 128 | 24 | Mouse over it |
| `slot_selected.png` | 128 x 128 | 24 | Chosen: clear cyan edge |

The four buttons need the same outline, and so do the three slots, or they will jump when they change.

### Build menu icons

128 x 128, plain white shape on transparent, about 12 px empty at each edge. The game colours them. They are shown as small as 32 px, so go for a bold silhouette without thin lines.

| File | Shows |
|---|---|
| `icon_salvage.png` | The resource for building: a hex nut or a piece of scrap plating |
| `icon_trench.png` | A trench: a notch cut into the ground |
| `icon_sandbags.png` | Three stacked sandbags |
| `icon_barrier.png` | Energy barrier: two posts with a field between them |
| `icon_turret.png` | Automatic gun turret |

## 2. Nice to have next

| File | Size | Corner | What it is for |
|---|---|---|---|
| `tooltip_frame.png` | 256 x 256 | 32 | Small box with an explanation. Simpler than the panel |
| `bar_frame.png` | 512 x 48 | 20 | Frame of the health bar, middle empty |
| `bar_fill.png` | 512 x 48 | 20 | What fills it: white or light grey, same outline as the inside of the frame |

Icons, same rules as above:

| File | Shows |
|---|---|
| `icon_mortar.png` | Mortar shell coming down |
| `icon_grenade.png` | Hand grenade |
| `icon_rifle.png` | Rifle trooper |
| `icon_gunner.png` | Heavy gunner: machine gun |
| `icon_marksman.png` | Marksman: scope or long rifle |
| `icon_grenadier.png` | Grenadier: launcher or a grenade in an arc |
| `icon_medic.png` | Medic: a heartbeat line or a syringe. No red cross, that sign is legally protected |

## 3. Extras

| File | Size | What it is for |
|---|---|---|
| `logo.png` | about 1600 x 600 | Title screen. The one picture with text: LANTERN WAR (still a working title) |
| `crosshair.png` | 64 x 64 | First person. White, middle exactly at 32, 32 |
| `cursor.png` | 64 x 64 | Mouse pointer. The tip in the top left corner |
