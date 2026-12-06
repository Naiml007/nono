# Nono Game — GDScript to C# Conversion Guide

This document is the single source of truth for converting this project's GDScript
codebase to C#. Every script, scene, and pattern must follow these rules.

---

## 1. Project Context

- **Engine:** Godot 4.7.2 (mono build), pure GDScript → C# conversion
- **Game:** 2D top-down arena arcade space-survival ("NONO — Endless Space Survival")
- **Renderer:** GL Compatibility
- **Resolution:** 1280×720 arena, stretch aspect = expand
- **Autoloads:** GameState, Sfx, Fx, Achievements, PhantomCameraManager, Music, Debug
- **Scenes:** 15 .tscn files in `scenes/` — each pairs with a script in `scripts/`

---

## 2. Architecture Overview

### Autoloads (Singletons)

Registered in `project.godot` under `[autoload]`. In C# these are accessed
via `GetNode()` from the scene tree or as static references initialized in `_Ready()`.

| Singleton | Script | Purpose |
|-----------|--------|---------|
| GameState | game_state.cs | Run state, best score, settings, input actions |
| Sfx | sfx.cs | One-shot SFX |
| Fx | fx.cs | "Juice": particles, popups, camera shake |
| Achievements | achievements.cs | Unlock tracking + toast UI |
| PhantomCameraManager | addon script | Camera manager (do NOT modify) |
| Music | music.cs | Crossfading BGM loop player |
| Debug | debug.cs | Developer toolbar (inert unless debug build) |

### Scene ↔ Script Pairing

Every `scenes/X.tscn` has a matching `scripts/X.cs`. Keep this 1:1 mapping.

### Groups (Stringly-typed, must stay consistent)

- `"player"` — the Player node
- `"enemies"` — all active enemies
- `"boss"` — the Wave 50 boss
- `"coins"` — all energy-core pickups
- `"heart_pickup"` — heart power-ups (cleared each wave)
- `"player_hurtbox"` — Area2D on the player that enemies detect

---

## 3. C# Conversion Rules

### 3.1 Naming Conventions

| GDScript | C# |
|----------|-----|
| `var player: Player` | `private Player _player;` (private fields) |
| `@export var speed: float` | `[Export] public float Speed { get; set; } = 250.0f;` |
| `@onready var sprite` | `private Sprite2D _sprite;` assigned in `_Ready()` |
| `class_name Player` | `public partial class Player : CharacterBody2D` |
| `snake_case` methods | `PascalCase` methods (C# convention) |
| `snake_case` variables | `_camelCase` private, `PascalCase` public |

### 3.2 Class Declaration

GDScript:
```gdscript
class_name Player
extends CharacterBody2D
```

C#:
```csharp
public partial class Player : CharacterBody2D
{
    // All Godot C# node classes MUST be partial
}
```

### 3.3 Node References

GDScript:
```gdscript
@onready var player: Player = %Player
```

C#:
```csharp
private Player _player;

public override void _Ready()
{
    _player = GetNode<Player>("%Player");
}
```

### 3.4 Signals

GDScript:
```gdscript
signal health_changed(current: int, max_hp: int)
health_changed.emit(hp, max_hp)
```

C#:
```csharp
[Signal] public delegate void HealthChangedEventHandler(int current, int maxHp);
EmitSignal(SignalName.HealthChanged, hp, maxHp);
```

### 3.5 Input Actions

GDScript (runtime-defined in GameState):
```gdscript
Input.get_vector("move_left", "move_right", "move_up", "move_down")
```

C# (same InputMap calls, but strongly typed):
```csharp
Input.GetVector("move_left", "move_right", "move_up", "move_down")
```

### 3.6 Enums

GDScript:
```gdscript
enum State { CHASE, TELEGRAPH_CHARGE, TELEGRAPH_BURST, CHARGE }
```

C#:
```csharp
public enum State { Chase, TelegraphCharge, TelegraphBurst, Charge }
```

### 3.7 Dictionaries & Arrays

GDScript:
```gdscript
var _coins: Array[Coin] = []
var _stack_counts: Dictionary = {}
```

C#:
```csharp
private List<Coin> _coins = new();
private Dictionary<string, int> _stackCounts = new();
```

### 3.8 Coroutines / Await

GDScript:
```gdscript
await get_tree().create_timer(1.0).timeout
await upgrade_chosen
```

C#:
```csharp
await ToSignal(GetTree().CreateTimer(1.0f), SceneTreeTimer.SignalName.Timeout);
await ToSignal(this, "upgrade_chosen");
```

### 3.9 Tweening

GDScript:
```gdscript
var tw := banner.create_tween()
tw.tween_property(banner, "modulate:a", 1.0, 0.15)
```

C#:
```csharp
var tw = banner.CreateTween();
tw.TweenProperty(banner, "modulate:a", 1.0f, 0.15f);
```

### 3.10 Resource Loading

GDScript:
```gdscript
const COIN_SCENE := preload("res://scenes/coin.tscn")
```

C#:
```csharp
private static readonly PackedScene CoinScene = GD.Load<PackedScene>("res://scenes/coin.tscn");
```

### 3.11 String Formatting

GDScript:
```gdscript
"Wave %d" % n
"%d%%" % roundi(value * 100)
```

C#:
```csharp
$"Wave {n}"
$"{Mathf.RoundToInt(value * 100)}%"
```

### 3.12 Math Functions

GDScript uses global math functions. C# uses `Mathf`:

| GDScript | C# |
|----------|-----|
| `maxf(a, b)` | `Mathf.Max(a, b)` |
| `minf(a, b)` | `Mathf.Min(a, b)` |
| `clampf(v, min, max)` | `Mathf.Clamp(v, min, max)` |
| `clampi(v, min, max)` | `Mathf.Clamp(v, min, max)` |
| `lerpf(a, b, t)` | `Mathf.Lerp(a, b, t)` |
| `randf()` | `GD.Randf()` |
| `randf_range(a, b)` | `GD.RandRange(a, b)` |
| `randi_range(a, b)` | `GD.RandRange(a, b)` |
| `floori(x)` | `Mathf.FloorToInt(x)` |
| `floor(x)` | `Mathf.Floor(x)` |
| `ceil(x)` | `Mathf.Ceil(x)` |
| `roundi(x)` | `Mathf.RoundToInt(x)` |
| `abs(x)` | `Mathf.Abs(x)` |
| `pow(a, b)` | `Mathf.Pow(a, b)` |
| `sin(x)` | `Mathf.Sin(x)` |
| `cos(x)` | `Mathf.Cos(x)` |
| `TAU` | `Mathf.Tau` |
| `PI` | `Mathf.Pi` |
| `INF` | `float.PositiveInfinity` |
| `is_equal_approx(a, b)` | `Mathf.IsEqualApprox(a, b)` |
| `snapped(x, step)` | `Mathf.Snapped(x, step)` |
| `move_toward(from, to, delta)` | `from.MoveToward(to, delta)` |
| `lerp(a, b, t)` | `a.Lerp(b, t)` or `Mathf.Lerp` |

### 3.13 Node Casting

GDScript:
```gdscript
var e := node as Enemy
if e != null:
```

C#:
```csharp
if (node is Enemy e)
{
    // use e
}
```

### 3.14 Group Membership

GDScript:
```gdscript
if node.is_in_group("player"):
```

C#:
```csharp
if (node.IsInGroup("player"))
```

### 3.15 Scene Tree Queries

GDScript:
```gdscript
get_tree().get_nodes_in_group("enemies")
get_tree().get_first_node_in_group("player")
```

C#:
```csharp
GetTree().GetNodesInGroup("enemies")
GetTree().GetFirstNodeInGroup("player")
```

### 3.16 Input Emulation (Touch Controls)

GDScript:
```gdscript
Input.action_press("move_left", strength)
Input.action_release("move_left")
```

C#:
```csharp
Input.ActionPress("move_left", strength);
Input.ActionRelease("move_left");
```

---

## 4. Do / Don't

### DO

- **Use `partial` keyword** on every node class — required for Godot C# source generators
- **Use `[Export]` attributes** for editor-exposed properties (not fields)
- **Use `[Signal]` delegates** for signals — delegate name must end in `EventHandler`
- **Use `SignalName.X`** when calling `EmitSignal` or `Connect`
- **Use `GetNode<T>()`** with `%UniqueName` for node references
- **Use `Mathf`** for all math (not `System.Math`)
- **Use `GD.Load<T>()`** for runtime resource loading
- **Use `ToSignal()`** for awaiting signals/timers
- **Use `GD.Print()`** instead of `print()`
- **Use `GD.RandRange()`** instead of `randf()` / `randi_range()`
- **Type all variables** — no `var` without type in C#
- **Use `is` pattern matching** for node casting (`if (node is Enemy e)`)
- **Use `List<T>` and `Dictionary<TKey, TValue>`** instead of Godot arrays/dictionaries where possible
- **Keep autoload access** via `GetNode<>()` or cached static references
- **Preserve all group names** exactly as string literals
- **Preserve all signal names** exactly (they're used in scene file connections)
- **Preserve all input action names** exactly (they're bound at runtime)

### DON'T

- **Don't use `class_name`** — C# classes don't need it; the class name IS the identifier
- **Don't use `extends`** — use `:` inheritance syntax
- **Don't use `@onready`** — assign in `_Ready()` method
- **Don't use `@export`** without the `[Export]` attribute
- **Don't use `preload()`** — use `GD.Load<T>()` or `ResourceLoader.Load<T>()`
- **Don't use `is_instance_valid()`** — use `IsInstanceValid()` or null checks (Godot C# objects implement `IDisposable`)
- **Don't use `queue_free()`** — use `QueueFree()`
- **Don't use `get_tree()`** — use `GetTree()`
- **Don't use `get_node()`** — use `GetNode<T>()`
- **Don't use snake_case** for methods/properties — C# uses PascalCase
- **Don't use `var` without type** — always specify the type
- **Don't modify addon files** in `addons/` — they're GDScript, leave them
- **Don't rename the project** — moves `user://` folder
- **Don't add theme overrides** — use theme type variations (see AGENTS.md)
- **Don't use `Engine.time_scale`** directly without considering hit-stop restoration

---

## 5. Autoload Pattern in C#

In GDScript, autoloads are accessed by bare name. In C#, you must get them from the scene tree:

```csharp
// In _Ready() of any node:
var gameState = GetNode<GameState>("/root/GameState");
var sfx = GetNode<Sfx>("/root/Sfx");
var fx = GetNode<Fx>("/root/Fx");
var achievements = GetNode<Achievements>("/root/Achievements");
var music = GetNode<Music>("/root/Music");
var debug = GetNode<Debug>("/root/Debug");
```

**Best practice:** Cache these in a static class or service locator to avoid repeated `GetNode` calls:

```csharp
public static class Services
{
	public static GameState GameState { get; set; }
	public static Sfx Sfx { get; set; }
	public static Fx Fx { get; set; }
	// ... initialize in each autoload's _Ready()
}
```

---

## 6. Signal Connection Pattern

GDScript:
```gdscript
player.health_changed.connect(_on_health_changed)
```

C#:
```csharp
player.HealthChanged += OnHealthChanged;
// or
player.Connect(Player.SignalName.HealthChanged, Callable.From(OnHealthChanged));
```

**Best practice:** Use C# events (`+=`) when possible; use `Connect` for cross-language compatibility.

---

## 7. Process Mode

GDScript:
```gdscript
process_mode = Node.PROCESS_MODE_ALWAYS
```

C#:
```csharp
ProcessMode = ProcessModeEnum.Always;
```

---

## 8. Common Pitfalls

### 8.1 Null Reference on Freed Nodes

GDScript's `is_instance_valid()` has no direct C# equivalent. In C#, Godot objects that are freed become invalid. Always check:

```csharp
if (IsInstanceValid(node) && node != null)
```

### 8.2 Signal Disconnection

When a node is freed, its C# events may still hold references. Disconnect in `_ExitTree()`:

```csharp
public override void _ExitTree()
{
	player.HealthChanged -= OnHealthChanged;
}
```

### 8.3 Dictionary Key Types

GDScript dictionaries are untyped. In C#, use explicit key/value types:

```csharp
// GDScript: var _stack_counts: Dictionary = {}
// C#:
private Dictionary<string, int> _stackCounts = new();
```

### 8.4 Array Iteration with Modification

GDScript allows modifying arrays during iteration. C# does not. Iterate backwards or use a copy:

```csharp
for (int i = _coins.Count - 1; i >= 0; i--)
{
	// safe to remove
}
```

### 8.5 StringName vs String

GDScript uses `StringName` for performance. In C#, use `StringName` for node names, groups, and signal names:

```csharp
var groupName = new StringName("enemies");
```

### 8.6 Physics Process vs Process

GDScript `_physics_process` → C# `_PhysicsProcess`
GDScript `_process` → C# `_Process`
GDScript `_ready` → C# `_Ready`
GDScript `_exit_tree` → C# `_ExitTree`
GDScript `_unhandled_input` → C# `_UnhandledInput`
GDScript `_input` → C# `_Input`

---

## 9. File Structure After Conversion

```
res://
├── project.godot
├── scripts/           (all .cs files)
│   ├── Game.cs
│   ├── Player.cs
│   ├── Enemy.cs
│   ├── Boss.cs
│   ├── BossBolt.cs
│   ├── Coin.cs
│   ├── PowerUp.cs
│   ├── GameState.cs
│   ├── Sfx.cs
│   ├── Fx.cs
│   ├── Achievements.cs
│   ├── Music.cs
│   ├── Debug.cs
│   ├── MainMenu.cs
│   ├── PauseMenu.cs
│   ├── UpgradePanel.cs
│   ├── TouchControls.cs
│   ├── JoystickVisual.cs
│   ├── SpaceBackdrop.cs
│   ├── GameUILayout.cs
│   ├── DebrisFieldSpawner.cs
│   └── ChiptuneGenerator.cs
├── scenes/            (unchanged .tscn files, script paths updated)
├── tests/             (converted .cs test scripts)
└── ...
```

---

## 10. Scene File Updates

When converting, update `.tscn` files to reference `.cs` scripts:

```ini
# Before:
ext_resource type="Script" uid="..." path="res://scripts/player.gd" id="1_player"

# After:
ext_resource type="Script" uid="..." path="res://scripts/Player.cs" id="1_player"
```

---

## 11. Testing

- Convert all `tests/*_test.gd` to `tests/*_test.cs`
- Tests instantiate `game.tscn` directly and need autoloads present
- Use `run_tests` in Ziva or run scenes headlessly
- CI loops over `tests/*_test.tscn`

---

## 12. Build Configuration

The project already uses the Mono build (`Godot_v4.7.2-stable_mono_win64.exe`).
C# projects require:

1. A `.csproj` file (Godot creates this automatically when first `.cs` file is added)
2. Export templates for Mono (already installed)
3. `dotnet` SDK on PATH

---

## 13. Performance Notes

- C# is faster than GDScript for CPU-bound logic
- Use `Span<T>` and `stackalloc` for hot paths if needed
- Avoid LINQ in `_Process` / `_PhysicsProcess` — use manual loops
- Pool objects the same way (Fx.cs already does this)
- Use `Godot.Collections.Array` / `Godot.Collections.Dictionary` only when
  interfacing with Godot APIs that require them; prefer C# collections internally

---

## 14. Key Gotchas

1. **Phantom Camera addon** is GDScript — leave it as-is, don't convert
2. **Input actions** are defined at runtime in GameState — preserve this pattern
3. **Theme system** uses `theme_type_variation` — no changes needed for C#
4. **Save data** paths (`user://`) — identical in C#
5. **Physics layers** — configure in scenes, not code
6. **`multiplayer.get_unique_id()`** → `Multiplayer.GetUniqueId()` in C#

---

## 15. Migration Checklist

- [ ] Create `.csproj` by adding first `.cs` file
- [ ] Convert scripts one at a time (start with leaf nodes: Coin, PowerUp, BossBolt)
- [ ] Update `.tscn` files to reference `.cs` scripts
- [ ] Convert autoloads (GameState, Sfx, Fx, Music, Achievements, Debug)
- [ ] Convert main game logic (Game.cs, Player.cs, Enemy.cs, Boss.cs)
- [ ] Convert UI scripts (MainMenu, PauseMenu, UpgradePanel, TouchControls)
- [ ] Convert utility scripts (SpaceBackdrop, GameUILayout, DebrisFieldSpawner)
- [ ] Convert tests
- [ ] Run full test suite
- [ ] Verify no GDScript references remain in scenes

---

*Generated for the nono project — Godot 4.7.2 Mono build*
