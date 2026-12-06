# C# Porting Agent Guide — NONO Game

**Mission:** Convert every `.gd` script in this project to `.cs` **without changing any gameplay behavior**. The game must play identically after conversion. All tests must pass.

**Golden rule:** If a test fails after conversion, the conversion is wrong — not the test.

---

## 0. Pre-Flight

Before writing any code:

1. Read `res://CSharpConversionGuide.md` fully — it contains all syntax mapping rules.
2. Read `res://AGENTS.md` fully — it contains all game behavior, architecture, and conventions.
3. Open `res://scenes/game.tscn` and `res://scenes/main_menu.tscn` in the editor to understand node structure.
4. Run the existing test suite once to establish a baseline (all should pass):
   - `tests/smoke_test.tscn`
   - `tests/camera_test.tscn`
   - `tests/boss_flow_test.tscn`
   - `tests/upgrade_panel_test.tscn`
   - `tests/touch_input_test.tscn`
   - `tests/music_test.tscn`
   - `tests/mobile_ui_test.tscn`
   - `tests/retry_test.tscn`
   - `tests/audit_fix_test.tscn`
   - `tests/vfx_test.tscn`
   - `tests/coin_pos_test.tscn`
   - `tests/debug_mode_test.tscn`
   - `tests/progress_persistence_test.tscn`
   - `tests/menu_layout_test.tscn`
   - `tests/backdrop_parallax_test.tscn`

---

## 1. Porting Order (Strict)

Port in this exact order. Each layer must be complete and tested before moving on.

### Phase 1: Leaf Entities (no dependencies on other game scripts)

| # | File | Notes |
|---|------|-------|
| 1 | `scripts/coin.gd` → `scripts/Coin.cs` | Simplest. Area2D, signal, group. |
| 2 | `scripts/power_up.gd` → `scripts/PowerUp.cs` | Enum, texture preload, group. |
| 3 | `scripts/boss_bolt.gd` → `scripts/BossBolt.cs` | Area2D, launch method. |
| 4 | `scripts/joystick_visual.gd` → `scripts/JoystickVisual.cs` | Drawing only. |

### Phase 2: Core Entities

| # | File | Notes |
|---|------|-------|
| 5 | `scripts/enemy.gd` → `scripts/Enemy.cs` | Base class for Boss. Signal `died`. |
| 6 | `scripts/boss.gd` → `scripts/Boss.cs` | Extends Enemy. State machine. Enum. |
| 7 | `scripts/player.gd` → `scripts/Player.cs` | Most complex entity. Signals, physics, dash. |
| 8 | `scripts/DebrisFieldSpawner.gd` → `scripts/DebrisFieldSpawner.cs` | Grid scatterer. |

### Phase 3: Autoloads

| # | File | Notes |
|---|------|-------|
| 9 | `scripts/game_state.gd` → `scripts/GameState.cs` | Input actions, settings, persistence. |
| 10 | `scripts/sfx.gd` → `scripts/Sfx.cs` | Audio polyphony. |
| 11 | `scripts/music.gd` → `scripts/Music.cs` | Crossfade tweening. NO class_name. |
| 12 | `scripts/achievements.gd` → `scripts/Achievements.cs` | Toast UI, persistence. |
| 13 | `scripts/fx.gd` → `scripts/Fx.cs` | VFX pooling. Largest autoload. |
| 14 | `scripts/debug.gd` → `scripts/Debug.cs` | Developer toolbar. |

### Phase 4: UI & Layout

| # | File | Notes |
|---|------|-------|
| 15 | `scripts/game_ui_layout.gd` → `scripts/GameUILayout.cs` | Static RefCounted → static class. |
| 16 | `scripts/pause_menu.gd` → `scripts/PauseMenu.cs` | Simple overlay. |
| 17 | `scripts/upgrade_panel.gd` → `scripts/UpgradePanel.cs` | If exists separately. |
| 18 | `scripts/touch_controls.gd` → `scripts/TouchControls.cs` | Touch input emulation. |
| 19 | `scripts/space_backdrop.gd` → `scripts/SpaceBackdrop.cs` | Parallax, shader params. |
| 20 | `scripts/main_menu.gd` → `scripts/MainMenu.cs` | Settings UI, achievements panel. |

### Phase 5: Game Controller (LAST — depends on everything)

| # | File | Notes |
|---|------|-------|
| 21 | `scripts/game.gd` → `scripts/Game.cs` | Largest file. Waves, scoring, upgrades, camera. |

### Phase 6: Tools & Tests

| # | File | Notes |
|---|------|-------|
| 22 | `tools/chiptune_generator.gd` → `tools/ChiptuneGenerator.cs` | Music synth. |
| 23 | `tests/*_test.gd` → `tests/*_test.cs` | All test scripts. |

---

## 2. Per-File Conversion Checklist

For EVERY file, follow these steps:

1. **Read the original `.gd` file completely** — understand every line
2. **Create the `.cs` file** with the exact same logic
3. **Update the `.tscn` file** to reference `.cs` instead of `.gd`
4. **Verify compilation** — open the script in Godot editor, check for errors
5. **Run relevant tests** — at minimum the smoke test
6. **Delete the old `.gd` file** only after the `.cs` version works

---

## 3. Critical Preservation Rules

These MUST NOT change during conversion:

### 3.1 Game Values (do not alter)

- Player HP: 4, speed: 250, dash: 820/0.14s/1.0s cooldown
- Enemy speed: 120 + wave*8, capped 210
- Wave enemy count: min(2+wave, 24)
- Boss HP: 35 (in boss.gd `max_hp`), but game.tscn may override
- Coin score: (1 + value_bonus) * combo_multiplier
- Combo step: 4 coins, cap x5
- Combo window: 3.0s (upgradable)
- Boss wave: 50
- Arena: Vector2(1280, 720)
- Dash i-frames: dash_time + 0.05
- Invuln time: 1.4s
- Shield grace: 0.8s
- Magnet duration: 7s (power-up), 9s (buff)
- Power-up drop rates: 12% magnet, 10% shield, 7% heart

### 3.2 Signal Names (must match exactly for scene connections)

These signal names are referenced in `.tscn` files and must be preserved:

| GDScript Signal | C# Signal Delegate |
|----------------|-------------------|
| `health_changed(current, max_hp)` | `HealthChangedEventHandler(int current, int maxHp)` |
| `shield_changed(active)` | `ShieldChangedEventHandler(bool active)` |
| `magnet_changed(active)` | `MagnetChangedEventHandler(bool active)` |
| `died` | `DiedEventHandler()` |
| `took_hit` | `TookHitEventHandler()` |
| `collected(coin)` | `CollectedEventHandler(Coin coin)` |
| `collected(power)` | `CollectedEventHandler(PowerUp power)` |
| `died(enemy)` | `DiedEventHandler(Enemy enemy)` |
| `boss_died(boss)` | `BossDiedEventHandler(Boss boss)` |
| `upgrade_chosen(id)` | `UpgradeChosenEventHandler(string id)` |
| `dash_pressed` | `DashPressedEventHandler()` |
| `pause_requested` | `PauseRequestedEventHandler()` |
| `achievement_unlocked(id)` | `AchievementUnlockedEventHandler(string id)` |
| `score_changed(new_score)` | `ScoreChangedEventHandler(int newScore)` |
| `best_changed(new_best)` | `BestChangedEventHandler(int newBest)` |
| `settings_changed` | `SettingsChangedEventHandler()` |
| `resume_requested` | `ResumeRequestedEventHandler()` |
| `choice_requested(idx)` | `ChoiceRequestedEventHandler(int idx)` |

### 3.3 Group Names (must match exactly)

`"player"`, `"enemies"`, `"boss"`, `"coins"`, `"heart_pickup"`, `"player_hurtbox"`, `"powerups"`

### 3.4 Node Names in Scenes (must match for `%UniqueName`)

All `%UniqueName` references must resolve. Do not rename any node in scene files.

### 3.5 Input Action Names

`"move_left"`, `"move_right"`, `"move_up"`, `"move_down"`, `"dash"`, `"pause"`, `"debug_toggle"`, `"debug_boss"`, `"debug_skip"`, `"debug_clear"`, `"debug_god"`, `"debug_reset"`

### 3.6 Autoload Names

`GameState`, `Sfx`, `Fx`, `Achievements`, `PhantomCameraManager`, `Music`, `Debug`

### 3.7 File Paths (must not change)

All `res://` paths for assets, scenes, and resources must remain identical.

---

## 4. Behavior Preservation Checklist

After converting each file, verify these behaviors:

### Player
- [ ] 8-direction movement with arrow keys (+ WASD when enabled)
- [ ] Dash: 820px/s for 0.14s, i-frames, cooldown
- [ ] Mouse-click dash when `mouse_dash` setting is on
- [ ] Touch dash button calls `try_dash()`
- [ ] Health: 4 HP, damage reduces by 1
- [ ] Shield absorbs one hit with 0.8s grace
- [ ] Magnet pulls coins for 7s (power-up) / permanent bonus (buff)
- [ ] Invulnerability: 1.4s after hit, during dash
- [ ] Death: freezes world, shows game-over panel
- [ ] Position clamped to 1280×720 arena
- [ ] Sprite hurt-flash red modulate
- [ ] Low HP pulse (color + scale)

### Enemies
- [ ] Home toward player with sine wobble
- [ ] Die on contact with dashing/invulnerable player
- [ ] Award +10 score when player-caused
- [ ] Despawn when off-screen (handled by spawner)

### Boss
- [ ] 35 HP, state machine CHASE→TELEGRAPH→CHARGE
- [ ] Charge dash attack (telegraph 0.65s, charge 0.42s)
- [ ] 8-way radial bolt burst
- [ ] Only damaged by dash-through (proximity check)
- [ ] Contact damage every frame (not just area_entered)
- [ ] Tracks damage sources per source_id
- [ ] Solo achievement if single attacker
- [ ] Never dies on contact

### Game Flow
- [ ] Wave 1 starts on _ready
- [ ] 2+wave enemies spawn staggered
- [ ] Coins scatter via DebrisFieldSpawner
- [ ] Combo multiplier: 1 + floor(combo/4), cap 5
- [ ] Combo resets 3s after last pickup
- [ ] All enemies dead → 1s pause → upgrade panel → next wave
- [ ] Power-up drops: 12% magnet, 10% shield, 7% heart
- [ ] Hearts and uncollected coins cleared each wave
- [ ] Wave 50 → boss wave, boss cam priority 40
- [ ] Player death → game-over panel, save best, freeze world
- [ ] Retry reloads scene, unpauses

### Camera
- [ ] Minimum zoom from arena aspect ratio
- [ ] Host camera limits pinned to arena
- [ ] Boss cam zoom 1.2x
- [ ] Camera floor enforced every frame (process_priority 400)

### Music
- [ ] 4 tracks load and loop
- [ ] Crossfade on track change
- [ ] Battle tiers intensify every 5 waves
- [ ] No-op if same track already playing
- [ ] Boss music on wave 50, battle resumes after

### Touch Controls
- [ ] Virtual joystick drives move_* actions
- [ ] DASH button calls player.try_dash()
- [ ] PAUSE button opens pause overlay
- [ ] Auto-show on touch, auto-hide on keyboard/mouse
- [ ] Emulated mouse swallowed only in joystick zone
- [ ] PROCESS_MODE_ALWAYS
- [ ] Releases all move_* on _exit_tree

### Upgrades
- [ ] 3 random cards from pool
- [ ] Pause tree during selection
- [ ] 1/2/3 hotkeys select
- [ ] Buff applied once on selection
- [ ] Pool never empties (repeat buffs)
- [ ] Stack/one-off/repeat tracking

---

## 5. Testing Protocol

After converting each phase, run these tests:

### After Phase 1 (Leaf Entities)
- `tests/coin_pos_test.tscn` — coin spawning

### After Phase 2 (Core Entities)
- `tests/boss_flow_test.tscn` — boss mechanics
- `tests/audit_fix_test.tscn` — damage/invuln edge cases

### After Phase 3 (Autoloads)
- `tests/music_test.tscn` — audio
- `tests/progress_persistence_test.tscn` — settings/save
- `tests/vfx_test.tscn` — VFX pooling

### After Phase 4 (UI)
- `tests/touch_input_test.tscn` — touch controls
- `tests/mobile_ui_test.tscn` — mobile UI
- `tests/menu_layout_test.tscn` — HUD layout
- `tests/backdrop_parallax_test.tscn` — backdrop

### After Phase 5 (Game Controller)
- `tests/smoke_test.tscn` — full flow
- `tests/camera_test.tscn` — camera bounds
- `tests/upgrade_panel_test.tscn` — upgrades
- `tests/retry_test.tscn` — retry flow
- `tests/debug_mode_test.tscn` — debug toolbar

### Final Verification
- Run ALL tests in sequence
- Run `tests/full_run_bot.gd` (if converted) for full run sanity check
- Manually play: menu → game → wave 1-5 → death → retry → menu

---

## 6. Common Conversion Mistakes to Avoid

1. **Forgetting `partial`** — every Godot C# class must be `partial`
2. **Wrong signal delegate naming** — must end in `EventHandler`
3. **Using `System.Math` instead of `Mathf`** — Godot's Mathf has game-specific helpers
4. **Not casting with `is`** — use pattern matching, not `as` alone
5. **Missing null checks on freed nodes** — C# doesn't auto-handle freed Godot objects
6. **Wrong await syntax** — use `ToSignal()`, not `await` on raw signals
7. **Forgetting to disconnect signals** in `_ExitTree()` — causes memory leaks
8. **Using Godot collections internally** — prefer `List<T>` and `Dictionary<K,V>`
9. **Not updating `.tscn` files** — scene files still reference `.gd`
10. **Leaving old `.gd` files** — can cause conflicts; remove after verification
11. **Changing property names** — C# uses PascalCase but scene file property names stay snake_case in Godot's serialization
12. **Not preserving `process_mode`** — many nodes need `PROCESS_MODE_ALWAYS`

---

## 7. File-by-File Notes

### GameState.cs
- Must define all input actions in `_Ready()` (not in project.godot)
- WASD binding toggled at runtime
- Debug keys bound here
- Settings persisted to `user://nono_settings.cfg`
- Debounced save for volume changes

### Fx.cs
- `setup()` must be called by Game on ready
- All pools must be cleared on world change
- Real-time ticking (uses `Time.GetTicksMsec()`, not delta)
- Process mode ALWAYS

### Music.cs
- NO `class_name` equivalent — just `public partial class Music : Node`
- Crossfade uses two AudioStreamPlayer nodes
- Battle tier synthesis via ChiptuneGenerator
- No-op if same track active

### Debug.cs
- `available` = `OS.IsDebugBuild()`
- All methods no-op unless `available && active`
- Game calls `register()` / `unregister()`

### TouchControls.cs
- PROCESS_MODE_ALWAYS (critical for pause handling)
- Releases all move_* actions on _exit_tree
- Emulated mouse swallow gated on joystick zone

### Game.cs
- Largest file — convert last
- Camera bounds: process_priority = 400
- All `_clear_leftover_*` methods
- Upgrade panel pause/unpause flow
- Boss cam priority switching

---

## 8. Verification Commands

```bash
# Run a single test
godot --headless --path . res://tests/smoke_test.tscn

# Run all tests (CI style)
for f in tests/*_test.tscn; do
    godot --headless --path . "$f"
done

# Check for remaining .gd references in scenes
grep -r "\.gd" scenes/ --include="*.tscn"
```

---

## 9. Rollback Plan

If conversion breaks the game:
1. Git stash the C# changes
2. Revert to last working GDScript commit
3. Re-run tests to confirm baseline
4. Re-attempt conversion with smaller steps

---

*This guide ensures zero gameplay changes during C# porting.*