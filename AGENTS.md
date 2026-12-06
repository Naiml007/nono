# AGENTS.md

Guidance for AI coding agents and human contributors working in `nono`, a
2D top-down arcade space-survival game built with **Godot 4.7.2 (.NET/mono)**
and **C#**.

## What this game is

**NONO — Endless Space Survival.** A top-down arena arcade game: you pilot a
robot, dodge chaser drones, grab energy cores (coins), chain score combos,
collect power-ups, and survive wave after wave. Every cleared wave offers a
choice of 3 upgrade buffs. Wave 50 is a boss fight with its own camera,
health bar and a special achievement; current code then continues to wave 51+.

- Genre: 2D arena / wave survival
- View: top-down, single-screen arena (1280×720)
- Controls: 8-direction movement (Arrows always + WASD optional), dash
  (Space / Shift / mouse click), ESC to pause
- Runner: Godot 4.7.2 stable **mono/.NET build is required** — game scripts in
  `scripts/` and `tools/` are C# (`net8.0`; Android targets `net9.0` in
  `nono.csproj`). The Phantom Camera addon itself is GDScript.

## Quick start

| Task | How |
| --- | --- |
| Run the game | Open `scenes/main_menu.tscn` in the editor, press Play (F5) |
| Boot straight into gameplay | Run `scenes/game.tscn` |
| Run the remaining test | Run `tests/boss_flow_test.tscn` (C# `BossFlowTest`) |
| Regenerate committed music | Call `ChiptuneGenerator.GenerateAll()` from editor/tooling code (see Tools) |

The main scene (`project.godot`) is `res://scenes/main_menu.tscn`.
Window is 1280×720, renderer is `gl_compatibility`. Mobile: stretch aspect is
`expand` (the 1280×720 arena stays centered; the wider margins hold the touch
controls) and orientation is locked landscape (`sensor_landscape`).

## Project layout

```
res://
├── project.godot            Engine config + autoloads (input actions are runtime-built)
├── nono.csproj / nono.sln   .NET project (Godot.NET.Sdk 4.7.2)
├── default_bus_layout.tres  Audio buses (Master, Music, Sfx)
├── export_presets.cfg       Windows / macOS / Web / Android presets
├── scenes/                  .tscn files
│   ├── main_menu.tscn       Title screen + settings/achievements overlays
│   ├── game.tscn            The whole run: world, HUD, camera, overlays
│   ├── menu_space.tscn      Menu-only instance of the shared space backdrop
│   ├── space_backdrop.tscn  Shared space plate + two star planes (menu + game)
│   ├── touch_controls.tscn  On-screen joystick + DASH/PAUSE buttons (mobile)
│   ├── player.tscn          CharacterBody2D robot pilot
│   ├── enemy.tscn           Chaser drone (CharacterBody2D + Area2D hitbox)
│   ├── boss.tscn            Wave-50 boss (extends Enemy)
│   ├── boss_bolt.tscn       Boss projectile
│   ├── coin.tscn            Energy-core pickup
│   └── power_up.tscn        Magnet / Shield / Heart drop
├── scripts/                 C# game scripts (PascalCase, one principal class per file)
│   ├── Game.cs              Game controller: waves, scoring, upgrades, UI, camera bounds
│   ├── GameState.cs         Autoload: run state, best score, settings, runtime input actions
│   ├── TouchControls.cs     Virtual joystick (drives move_*) + touch DASH/PAUSE
│   ├── JoystickVisual.cs    Draws the joystick base ring + knob
│   ├── SpaceBackdrop.cs     Parallax space plate + star planes (menu + gameplay)
│   ├── GameUILayout.cs      Static responsive HUD placement pass
│   ├── Player.cs / Enemy.cs / Boss.cs / BossBolt.cs
│   ├── Coin.cs / PowerUp.cs / DebrisFieldSpawner.cs
│   ├── Sfx.cs / Music.cs / Fx.cs   Audio + "juice" autoloads
│   ├── Achievements.cs      Achievement autoload + toast UI
│   ├── MainMenu.cs / PauseMenu.cs / UpgradePanel.cs
│   └── Debug.cs             Developer toolbar autoload (debug builds only)
├── assets/
│   ├── generated/           Generated sprites/icons/backdrops used by scenes & C# loads
│   ├── audio/sfx/           One-shot wavs (coin, dash, explode, hurt, powerup, wave, gameover)
│   ├── audio/music/         Menu/battle/boss/gameover + battle_tier_2..10 wav loops
│   ├── sprites/             coin_gold.png, player_robot.png
│   ├── fonts/               Chakra Petch (OFL) UI font family
│   └── ui/                  Design system: nono_theme.tres, overlays_panel.tres, icons, README
├── shaders/                 menu_bg.gdshader (star plane) + menu_bg_material.tres; actor_outline.gdshader (actor sprites)
├── tests/                   BossFlowTest.cs + boss_flow_test.tscn (only remaining test suite)
├── tools/                   ChiptuneGenerator.cs (music synth; runtime tier fallback)
└── addons/                  phantom_camera (runtime camera), GDQuest formatter (editor), ziva_agent (editor tooling)
```

Convention: most scenes pair with a same-purpose C# script, named in PascalCase
(`scenes/player.tscn` → `scripts/Player.cs`); autoloads and helpers do not have
own scenes. Assets are referenced as absolute `res://assets/...` paths plus
`GD.Load<T>("res://...")` in C#. Do not edit `addons/` unless fixing a bug.

> Cleanup note (conservative scope): planning docs (`TASKS.md`, `todo.txt`,
> `CSharpConversionGuide.md`, `CSharpPortingAgentGuide.md`), `.ziva_art_backup/`,
> and some unreferenced/overridden art (e.g. `menu_bg_tile.png`,
> `space_bg_tile_backup.png`, `space_bg_tile_frame_0.png`,
> `menu_robot_mascot.png`, `assets/ui/overlays_panel.tres`) were intentionally
> **kept**. Their presence does not imply runtime use. The legacy GDScript tests
> and `tools/chiptune_generator.gd` were removed; see Testing.

## Global architecture

### Autoloads (registered in `project.godot`, in load order)

| Singleton | Script | Purpose |
| --- | --- | --- |
| `GameState` | `scripts/GameState.cs` | Run score/kills/wave, best-score persistence, settings, **defines all input actions at runtime** |
| `Sfx` | `scripts/Sfx.cs` | One-shot SFX; frequent sounds share polyphonic players |
| `Fx` | `scripts/Fx.cs` | "Juice": pooled particles/popups/rings/sprites/screen flashes, shake, hitstop/slowmo. `Fx.Instance.Setup(world, camera)` is called by `Game` |
| `Achievements` | `scripts/Achievements.cs` | Unlock tracking + toast banner (6 achievements, see below) |
| `PhantomCameraManager` | `addons/phantom_camera/.../phantom_camera_manager.gd` | Engine-level camera manager singleton |
| `Music` | `scripts/Music.cs` | Crossfading BGM loop player; tracks preloaded and looped |
| `Debug` | `scripts/Debug.cs` | Developer toolbar: F1 overlay, F2 boss jump, F3 skip wave, F4 kill enemies, F5 god mode, F6 reset run. **Inert unless `OS.IsDebugBuild()` and toggled on with F1** |

C# autoloads are accessed through their static singleton property
(`GameState.Instance.AddScore(...)`, `Sfx.Instance.Play("coin")`,
`Music.Instance.Play("battle")`), set in `_Ready()`. `Music` is the class name
itself — do not rename it. `Game` also caches `GameState.Instance`,
`Sfx.Instance`, `Fx.Instance`, `Music.Instance`, `Achievements.Instance`, and
`Debug.Instance` in private properties.

### Debug toolbar (developer only)

`Debug` is the only autoload allowed to no-op: entry points require
`Available` (`OS.IsDebugBuild()`, false in release exports) **and** `Active`
(the F1 toggle, default off). `Game._Ready()` calls `Debug.Instance.Register(this)`
and `Game._ExitTree()` calls `Unregister(this)`; wave jumps route through
`Game.DebugGotoWave/DebugSkipWave/DebugKillAllEnemies/DebugResetRun` via
`Call(...)`. Keys F1–F6 are the runtime actions `debug_toggle`, `debug_boss`,
`debug_skip`, `debug_clear`, `debug_god`, `debug_reset` (bound by `GameState`).
God mode sets `Player.DebugGod`, checked in `Player.IsInvulnerable()` and
`Player.CanDash()`.

### Input actions — defined in code, not the editor

`GameState.SetupInputActions()` builds the InputMap at startup; add new actions
there rather than in `project.godot` so runtime rebinding keeps working:

- `move_left/right/up/down` — arrow keys always; WASD bound only while
  `GameState.WasdControls` is on (persisted setting)
- `dash` — Space + Shift (always bound)
- `pause` — Escape
- `debug_toggle/boss/skip/clear/god/reset` — F1–F6

Mouse-click dash is handled in `Player._UnhandledInput` (gated by
`GameState.MouseDash`), not via an action, so clicks on UI do not dash. On
phones the virtual joystick feeds the same `move_*` actions via
`Input.ActionPress/Release`, so `Player` has zero touch code.

### Game flow (`scripts/Game.cs`, `public partial class Game : Node2D`)

1. `_Ready()` → `Engine.TimeScale = 1`, `GameState.ResetRun()`, resolve
   `%UniqueName` nodes, `_fx.Setup(this, _camera)`, wire signals,
   `Music.Play("battle")`, `StartWave(1)`.
2. Each wave: banner + wave SFX, clears leftover hearts/coins/power-ups
   (`ClearLeftoverHearts`, `ClearLeftoverCoins`, `ClearLeftoverPowerups`),
   scatters a fresh coin field (`ScatterCoins` → `DebrisFieldSpawner` with
   cell 140, jitter 44, density 0.5), spawns `min(2 + wave, 24)` enemies,
   staggered 0.35s apart from screen edges (`EdgeSpawnPos`).
3. Enemies (group `"enemies"`) home toward the player with a sine wobble.
   `Enemy.Die(scored: true)` awards +10 score and +1 kill; contact outcomes are
   decided by the player (below).
4. Coins (group `"coins"`) give `(1 + _coinValueBonus) * ComboMultiplier()`
   score; multiplier = `min(1 + combo / 4, 5)`, window 3s (extendable by buff),
   reset when the timer expires or the player takes a hit.
5. All enemies dead → 1s pause → `OfferUpgrades()` (tree pauses, up to 3 buff
   cards, waits for the `UpgradeChosen` signal) → next wave. The same flow runs
   after the wave-50 boss, continuing to wave 51+.
6. Enemy/boss drops (single roll): `< 0.12` magnet, `< 0.22` shield,
   `< 0.29` heart (i.e. 12% / 10% / 7%). Hearts are group `"heart_pickup"`;
   magnet/shield are group `"powerups"`. Leftovers are force-cleared at each
   wave start so node count stays flat.
7. Wave 50 → `StartBossWave()`: banner, boss music, coin scatter, boss spawns
   above the arena, `BossCam` priority raised to 40, boss health bar shown.
   On death: +500 score, up to 2 power-up rolls, battle tier music resumes,
   `let_me_solo_her` if a single source dealt all boss damage, cam priority reset.
8. Player death → hitstop/burst, game-over music, `GameState.SaveBest()`, then
   the game-over panel (score + best) pauses the tree. Retry resets
   `Engine.TimeScale`, unpauses, and reloads the scene; Menu unpauses and
   switches to `res://scenes/main_menu.tscn`.

### Player (`scripts/Player.cs`, `CharacterBody2D`, `MotionModeEnum.Floating`)

- Movement: `Input.GetVector(move_left, move_right, move_up, move_down)` ×
  `Speed` (250) × `SpeedMult`. Position clamped to the fixed 1280×720 `Arena`.
- Dash: 820 px/s for 0.14s, cooldown 1.0s × `DashCdMult`, i-frames during dash
  (+0.05s grace). Dash-through kills enemies; with `Shockwave` it also AoE-kills
  enemies within 95px and deals 3 damage to a nearby boss (sources: `SourceId()`).
- Health: 4 HP (`MaxHp`/`Hp`), signals `HealthChanged`, `ShieldChanged`,
  `MagnetChanged`, `TookHit`, `Died`; 1.4s invulnerability window with blink,
  red hurt-flash sprite modulate, low-HP vignette pulse via `Fx`.
- Contact (`OnEnemyContact`): invulnerable player kills the drone (scored only
  when dashing or god-mode); shield absorbs one hit with 0.8s grace and kills
  the drone scored; otherwise −1 HP and the drone dies scored. `ApplyBossDamage()`
  is the shield/HP path for the boss and boss bolts.
- Magnet pickup sets `MagnetLeft = 9.0f` seconds; `Game.TickMagnet` pulls tracked
  coins toward the player at 640px/s inside `EffectiveMagnetRadius()`.
- Buff state lives on the player: `SpeedMult`, `DashCdMult`, `DashSpeedMult`,
  `MagnetRadiusBonus`, `Shockwave`.
- `SourceId()` returns `(int)Multiplayer.GetUniqueId()` (single-player = 1),
  used for boss damage tracking.

### Touch controls (mobile)

- `scenes/touch_controls.tscn` (`TouchControls`, CanvasLayer 5, sits in
  `game.tscn` as `%TouchControls`) auto-shows on first touch and auto-hides on
  any real keyboard/mouse event.
- The joystick anchors where the thumb touches, only in the left 62% of the
  screen (`JoystickZoneX`); dead zone 0.18 is remapped to a smooth ramp. It
  drives `move_*` via `Input.ActionPress/Release`, re-asserted every frame.
- DASH emits `DashPressed` → `Player.TryDash()` (single dash implementation).
  PAUSE emits `PauseRequested` → `Game.OnTouchPauseRequested` → same pause
  overlay as ESC.
- Emulated touch mouse clicks are swallowed (`SetInputAsHandled`) **only** in
  the joystick zone and not on a touch button, so the HUD MENU button still works.
- `PROCESS_MODE_ALWAYS`; releases all `move_*` actions in `_ExitTree()` and
  scrubs them on `_Ready()` (global `Input` state survives scene reload).
- PAUSE is bottom-left mirroring DASH bottom-right (never top-left — that strip
  is the hearts readout). Buttons are 97px (`ButtonSize`), laid out from
  `DisplayServer.GetDisplaySafeArea()`. `Game` disables controls while paused,
  game-over, or the upgrade panel is open. Setting `GameState.TouchControls`
  (default on) persists and has a main-menu toggle.

### Enemies & boss

- `Enemy.cs`: homes to the player with sine wobble (`Speed` export 100, but
  `Game` sets 120 + wave×8 capped at 210), sprite rotates to velocity. Its
  `HitBox` Area2D detects group `"player_hurtbox"` and calls
  `Player.OnEnemyContact(this)`.
- `Boss.cs` (`: Enemy`, group `"boss"`): `MaxHp` export default **35**, chase
  speed 82, charge 560, telegraph 0.65s, 8-bolt burst at 190px/s, charge 0.42s.
  State machine `Chase → TelegraphCharge/TelegraphBurst → Charge`. Never dies on
  contact; dash-through proximity (<78px while `Player.IsDashing`, 0.35s hit
  cooldown) deals 1 damage via `TakeDamage(1, player.SourceId())`; body contact
  (<48px, not invulnerable) calls `Player.ApplyBossDamage()`. Tracks
  `_damageSources`; `SoloAttackerId()` returns the id only if exactly one
  source dealt damage. `HealthChanged` is emitted clamped at 0. Emits `BossDied`
  then frees itself.
- `BossBolt.cs`: straight-line projectile, 3s life, spins. On entering
  `"player_hurtbox"` it frees itself only if `ApplyBossDamage()` returns true —
  bolts pass through an invulnerable/dead player and are consumed on a landed
  hit or by shield.

### Upgrades (wave-clear buffs)

`Buffs` dictionary in `Game.cs`; entries carry `stack` (max picks), `one_off`
(once per run), or `repeat` (never exhausted — `overcharge`, `repair`,
`reserve`):

| id | effect | kind |
| --- | --- | --- |
| speed | `SpeedMult ×1.20` | stack 5 |
| dash | `DashCdMult ×0.75`, `DashSpeedMult ×1.35` | stack 4 |
| magnet | `MagnetRadiusBonus +110` | stack 4 |
| shield | gain shield | one_off |
| heal | `Heal(2)` | one_off |
| maxhp | `IncreaseMaxHp(1)` (+heal) | one_off |
| combo | combo window +2.0s | stack 4 |
| value | coin bonus +2 | stack 6 |
| shock | `Shockwave = true` | one_off |
| overcharge | +250 score, `SpeedMult ×1.03` (cap 2.6) | repeat |
| repair | heal 2, or +150 score if full HP | repeat |
| reserve | gain shield, or +250 score if shielded | repeat |

Choices are shuffled from the remaining pool, up to 3 code-built `Card` buttons
are shown (chips: `ChipStack`/`ChipOnce`/`ChipRepeat`), the tree pauses while
awaiting `UpgradeChosen`. The three `repeat` entries guarantee the pool never
empties. `_apply_buff` equivalent is `ApplyBuff`.

### Achievements

`Achievements.cs` tracks 6 ids in `user://nono_achievements.cfg`: `let_me_solo_her`
(solo wave-50 boss), `wave_10`, `wave_25`, `combo_x5`, `coins_100`,
`untouchable` (clear a wave ≥2 with no hit). Toasts use pooled slots on
CanvasLayer 200 with `FloatPanel`/`Toast*` variations.

### Camera (Phantom Camera addon)

- `Camera2D` (named `Camera`, limits 0,0,1280,720) has child
  `PhantomCameraHost` (process priority 300).
- `PlayerCam` (priority 10, follows Player) and `BossCam` (priority 0, zoom 1.2
  base). `Game` flips boss priority 0↔40 on boss spawn/death and resets it on
  player death so the game-over screen never renders zoomed.
- **Camera bounds:** `Game._ApplyCameraBounds()` (on `_Ready` and every
  viewport `SizeChanged`) derives a minimum zoom `max(viewport/1280, viewport/720, 1)`,
  sets it on both Phantom cameras (`BossCam` gets `BossZoom 1.2 ×` floor), and
  pins host + Phantom limits to the arena rect. `EnforceCameraFloor()` runs every
  frame with `ProcessPriority = CameraProcessPriority (400)` so a mid-tween zoom
  cannot dip below the floor.
- Camera limits alone cannot contain an expanded viewport (visible rect is
  viewport/zoom) — the zoom floor is what guarantees the 1280×720 arena. The
  old GDScript `camera_test` asserting this matrix was removed in the cleanup;
  re-port before relying on it (see Testing).

### Space backdrop (menu + gameplay)

- `scenes/space_backdrop.tscn` (`SpaceBackdrop`, CanvasLayer) is the one
  backdrop for both screens. In code it loads the authored plate
  `res://assets/generated/menu_nebula_backdrop.png` and two star materials
  duplicated from `res://shaders/menu_bg_material.tres` (`shaders/menu_bg.gdshader`
  draws only transparent star planes). `scenes/menu_space.tscn` instances it for
  the menu; `game.tscn` embeds it with `ParallaxTargetPath = ../Player`.
  (The scene file also references `menu_nebula_backdrop_2.png`, but
  `SpaceBackdrop._Ready` overrides the plate texture in code — keep both files.)
- Plate: `TextureRect`, `StretchMode.KeepAspectCovered`, nearest filter,
  `PlateOverscan 1.12`. `FitPlate()` re-fits on every `SizeChanged` and crops the
  star planes to the same rect via shader `horizontal_crop/expand/offset`.
- Gameplay parallax (`ApplyParallax`, smoothed at response 8/s): plate ≤24×18px,
  distant stars 8×6px + 0.025/0.018 UV, near stars 20×14px + 0.065/0.048 UV. This
  fakes depth without touching the fixed arena camera or gameplay positions.
- **Reduced motion:** `GameState.ReduceMotion` (persisted) zeroes the shader
  `motion_scale`, zeroes parallax, and stops processing. The backdrop listens to
  `GameState.SettingsChanged`, so the toggle applies live.

### Responsive HUD (`scripts/GameUILayout.cs`)

- `public static class GameUILayout` — `Apply(hudCanvas, viewportSize)` is a
  deterministic placement pass called by `Game` on `_Ready` and every
  `SizeChanged`. It addresses HUD controls by name under the HUD CanvasLayer.
- Tiers: **tiny** (width ≤600) stacks the score/wave readout under the hearts
  and centers the boss bar; **compact** (width ≤1024 or height ≤600) shrinks
  margins/icons; **standard** keeps the readout inline left of MENU and the boss
  bar between the health cluster and readout, falling back below the health
  panel when inline width <180px. Clusters keep 12px gaps; edge margins are
  8/12/16px by tier.

### Audio

- `Sfx.Instance.Play(name, pitchScale = 1, volumeDb = 0)` loads wavs from
  `res://assets/audio/sfx/` (`coin, dash, explode, hurt, powerup, wave, gameover`).
  Frequent sounds use shared `AudioStreamPolyphonic` players (coin 12, explode 8,
  powerup 6, dash 4, hurt 4 voices); `wave`/`gameover` spawn a short-lived player
  on the `Sfx` bus that frees on `Finished`.
- `Music.Instance.Play(key)` crossfades (1.2s) between two `AudioStreamPlayer`s
  on the `Music` bus; streams are preloaded `AudioStreamWav` with forward loop
  set in code. Playing the already-active key is a no-op (retry never cuts
  music), and any in-flight fade tween is killed first. Keys: `menu`, `battle`,
  `boss`, `gameover`.
- **Battle intensity tiers:** every 5 waves the tier rises (`Game`:
  `clamp(1 + (wave-1)/5, 1, 10)`, wave 50 = boss track). Tier 1 reuses
  `battle_theme.wav`; tiers 2–10 resolve through `ChiptuneGenerator.EnsureBattleTier()`
  — committed `battle_tier_<n>.wav` preferred, otherwise synthesized once into
  `user://nono_music/` and cached for the session. After the boss dies the
  battle tier resumes.
- Buses: `Master`, `Music`, `Sfx` (`default_bus_layout.tres`). Volumes are
  applied linearly (≤0 → −80dB) by `GameState.ApplyAudio()`.

### FX (juice, `scripts/Fx.cs`)

`Fx.Instance.Setup(world, camera)` binds VFX pools to the run world/camera and
resets transient state (including `Engine.TimeScale = 1`). Public effects:
`Burst`, `Popup`, `Shake`, `Hitstop`, `Ring`, `AimLine`, `Spark`, `Debris`,
`Afterimage`, `Flash`, `ScreenFlash`, `Vignette`, `Slowmo`, `ZoomPunch`.
Signatures mirror the old GDScript API in PascalCase.

All lifetimes run on `Fx`'s real-millisecond `PROCESS_MODE_ALWAYS` loop, so
effects expire through pause/hit-stop without per-effect Tweens/Timers. Pools
are capped: 24 `CpuParticles2D`, 32 popup Labels, 16 Line2D ring/aim slots,
48 sprites, 4 screen ColorRects (layer 4, below touch controls at layer 5).
Parked nodes are invisible/inert; effect positions are clamped inside the arena.
`Fx.Shake` is the sole writer of `Camera2D.Offset` (no Phantom noise);
`ZoomPunch` captures the camera's current zoom as its base.

## Persistence (`user://`)

| File | What | Written by |
| --- | --- | --- |
| `user://nono_save.cfg` | Best score (`meta/best`) | `GameState.SaveBest()` on death |
| `user://nono_settings.cfg` | `controls/wasd,mouse_dash,touch`, `visuals/reduce_motion`, `audio/master,music,sfx`, `display/fullscreen` | `GameState.SaveSettings()`; volume writes debounced 0.5s, flushed on exit |
| `user://nono_achievements.cfg` | Unlocked id list (`achievements/unlocked`) | `Achievements` |
| `user://nono_music/battle_tier_<n>.wav` | Synthesized tier fallback | `ChiptuneGenerator.EnsureBattleTier()` |

All are simple `ConfigFile`s (music fallback is a plain WAV). Settings values
are coerced defensively on load (bool/int/float/string parsing, clamped volumes).

## Testing — current state (post-cleanup)

Only **one** test remains runnable:

| Test | Verifies |
| --- | --- |
| `tests/boss_flow_test.tscn` → `tests/BossFlowTest.cs` | Game boots with player; polyphonic SFX creates no per-play nodes; heart + magnet/shield pickups despawn between waves; FX particle pooling reuses nodes; boss spawns at wave 50 with full HP, visible bar, `BossCam` priority 40; standing inside the boss damages the player; dash-through damages boss (−1 HP); solo attacker tracked; boss kill = +500; `let_me_solo_her` unlocked; bar hidden and cam priority back to 0 |

The legacy GDScript suite (`*_test.gd` + wrapper scenes, `perf_profiler`,
`full_run_bot`, `user_files_helper`) and `tools/chiptune_generator.gd` were
**deleted in the conservative cleanup** at the owner's request. Coverage that
no longer exists and needs C# re-ports when wanted: camera zoom-floor matrix,
backdrop parallax/reduced-motion, HUD non-overlap, music tiers/crossfade,
touch input + mobile UI, upgrade panel, persistence round-trips, retry,
vfx caps, audit fixes, coin positions, debug toolbar, smoke/full-run.
There is no `UserFilesHelper` anymore — note the boss test mutates real
`user://` state (it can permanently unlock `let_me_solo_her` locally).

CI (`.github/workflows/build.yml`) loops `tests/*_test.tscn`, so it currently
runs only `boss_flow_test.tscn` from that glob, then exports on main/tags/manual.
A test fails the build on a `PASS/FAIL` summary with `failures=N` ≠ 0, a `FAIL:`
line, a script error, or a non-zero exit. Gotcha: passing output contains
`failures=0`, so match `^FAIL:` / `failures=[1-9]`, not a bare `grep FAIL`.

## Tools

- `tools/ChiptuneGenerator.cs` (`public partial class ChiptuneGenerator : RefCounted`,
  static API): NES-style synth rendering the music WAVs into
  `res://assets/audio/music/`. `GenerateAll()` writes menu, battle tier 1
  (`battle_theme.wav`), tiers 2–10 (`battle_tier_<n>.wav`), boss, and game-over.
  `EnsureBattleTier(tier)` is the runtime fallback described under Audio.
  Committed WAVs are preferred — regenerate intentionally, not on every run.
- `addons/GDQuest_GDScript_formatter`: editor-only GDScript formatter plugin
  (excluded from exports); of little use now that game code is C#.
- `CSharpConversionGuide.md` / `CSharpPortingAgentGuide.md` document the finished
  GDScript→C# port rules; keep for reference when writing new C#.

## Conventions & code style (C#)

- C# for Godot 4.x: `public partial class X : Node`, PascalCase types/methods/
  properties, `_camelCase` private fields, typed everything.
- Signals: `[Signal] public delegate void FooEventHandler(...)`, emitted with
  `EmitSignal(SignalName.Foo, ...)` and consumed with `+=` / `Callable.From`.
- Node lookup: `GetNode<T>("%UniqueName")` (unique names set in scenes) or
  direct child paths; scenes load via `GD.Load<T>("res://...")` statics.
- Autoloads via `X.Instance` (see above). Internal state uses leading underscore.
- Group names are stringly-typed and important: `player`, `enemies`, `boss`,
  `coins`, `powerups`, `heart_pickup`, `player_hurtbox`, `enemy_hitbox`,
  `boss_bolts`. Keep them consistent between scenes and code.
- Key constants live at the top of their file (`Game.Arena/BossWave/ComboWindow`,
  `Player.Arena/Dash*`, `Fx.Max*Pool`, `TouchControls.ButtonSize`, …).
- Scene↔script pairing: `scenes/player.tscn` → `scripts/Player.cs`.

## UI design system (do not bypass)

All Control styling comes from ONE theme: `assets/ui/nono_theme.tres`, applied
project-wide via `gui/theme/custom` in `project.godot`. See
`assets/ui/README.md` for the full token/scale reference.

- In scenes, **never add `theme_override_font_size`, `theme_override_colors` or
  `theme_override_styles`** — use a `theme_type_variation` instead (`Display`,
  `Title`, `Heading`, `Body`, `Small`, `Readout`, `Gold`, `ChipStack/Once/Repeat`,
  `Section`, `Badge`, `BossTitle`, `Ach*`, `Toast*`, `FloatPopup`, `PopupSmall`,
  `DebugInfo`, `FloatPanel`, `DebugPanel`; panels: `MenuPanel`, `OverlaysPanel`,
  `HUDPanel`, `HUDReadoutPanel`; buttons: `Primary`, `Ghost`, `Danger`, `Hud`,
  `Touch`, `Card`).
- **Exactly 6 font sizes exist** (16/18/24/28/32/48). Never introduce a 7th;
  new text picks an existing scale step.
- One corner radius (6), one border width (1, 2 for emphasis). **Zero
  `shadow_offset_*`** anywhere. Text over the backdrop = outline only; text on a
  panel = no outline. Locked/dimmed UI dims with `modulate`, not per-label colours.
- The `*Hud` variants carry the single outline for text over the starfield.

## Git & GitHub

- Remote: `https://github.com/Naiml007/nono.git` (branch `main`).
- `.gitignore` excludes `.godot/`, `/android/`, `/builds/`, `.ziva/`, the large
  `ziva_agent` binaries, and local editor state (`.idea/`, `.vscode/`,
  `.impeccable/`). Do not commit `builds/`.
- Commit in small logical units; push with `git push origin main`.
- **CI**: `.github/workflows/build.yml` runs headless tests on every push/PR and
  exports Windows + Android artifacts on `main`, `v*` tags, and manual runs, all
  on the `barichello/godot-ci:mono-4.7.2` image (mono is required for the C# code;
  the workflow comments mentioning "pure GDScript" are stale). No secrets: the
  Android APK is debug-signed with the keystore inside the image.
- **CI gotcha**: `--install-android-build-template` only works in the **same
  invocation** as the export (`godot --headless --path .
  --install-android-build-template --export-debug "Android" …`).

## Exporting / Android

- `export_presets.cfg` has 4 presets: Windows Desktop, macOS, Web, Android.
  **Web is not usable**: this is the mono/.NET build and Godot dropped .NET Web
  export — no web templates ship in the mono template pack.
- Android preset: gradle build on, `min_sdk="24"`, `target_sdk="34"`, arm64-v8a
  only, output `builds/nono.apk`. All presets exclude `addons/ziva_agent/*`,
  `addons/GDQuest_GDScript_formatter/*`, and `.godot/*`.
- The gradle template lives at `res://android/build` (gitignored;
  `--install-android-build-template` installs it, in the same invocation as the
  export). Toolchain: full `4.7.2.stable.mono` export templates + Android SDK
  (platforms;android-34, build-tools;34.0.0) + a JDK the installed Gradle can
  run (Temurin 21 has been used locally; newer JDKs may exceed Gradle's class
  version limit — verify the local Gradle/JDK pairing before building).
- Phone test build (headless): `Godot_v4.7.2-stable_mono_win64.exe --headless
  --path . --export-debug "Android" builds/nono.apk`, then install with `adb`.
  Transient `~libziva_agent...dll` copy errors during headless export are benign.

## Known issues & gotchas

1. **Test coverage gap:** after the cleanup only the C# boss-flow test remains.
   Camera/backdrop/HUD/audio/touch/persistence behaviours above are described
   from source, not covered by automated tests — re-port tests to C# before
   trusting refactors there. CI still passes the remaining glob.
2. **Phantom Camera null-manager (fixed):** addon scripts guard against a
   missing `PhantomCameraManager` singleton (`Engine.has_singleton` /
   instance checks). **Do not regress these guards.** In degraded contexts the
   host prints "Could not find Phantom Camera Manager singleton" instead of crashing.
3. **Embedded runner ≠ real run:** embedded/headless runners may not register
   engine singletons the same way; camera errors there can be artifacts. Verify
   camera behaviour with a real run.
4. **Arena is fixed:** gameplay clamps to the 1280×720 box, not the viewport —
   the arena stays centered under `aspect = expand`. Headless viewport sizes
   are not the design size; force the window size before reading positions.
5. **Input actions are runtime-built** by `GameState.SetupInputActions()`
   (called in `_Ready`); adding an action in `project.godot` fights the
   WASD-toggle rebinding logic. Keep new actions in code.
6. `SpaceBackdrop` overrides the backdrop scene's plate texture with
   `menu_nebula_backdrop.png` in code, and `Game` reads Phantom camera
   `priority`/`zoom`/`limit_*` via `Set/Get` on `Node2D` fields — do not
   "fix" these without checking the runtime path.
7. Don't rename the project (`application/config/name`) — that moves Godot's
   `user://` folder and loses save data.
