# AetherBlade — Action Combat & Technical Art Showcase (Unity 6 URP)

> A vertical-slice third-person action combat prototype built in **Unity 6 (`6000.6.4f1` URP)** and **Blender**, featuring an original character (**Aeron**), Always-Hover aerial locomotion, a 3-hit melee combo system with auto-lock magnetism, custom URP HLSL calligraphic slash VFX, a 6-layer global hitstop feel system, and an event-driven combat audio pipeline.

<!-- Replace the placeholder below with your 30-45s gameplay GIF or YouTube/MP4 showcase link -->
<!-- ![AetherBlade Combat Showcase](Docs/Media/aetherblade_combat_demo.gif) -->

---

## Key Highlights

- **Always-Hover Aerial Locomotion**
  - Deterministic, unit-tested horizontal locomotion solver (`LocomotionSolver`) with 8-way directional hover glide (`WASD`), high-speed aerial sprint (`Left Shift`), banking lean, and interruptible `SprintToBrake` transitions.
  - Zero vertical drift — character levitates smoothly at a calibrated ground clearance (`16–20 cm`) driven by a nested 1D (`SpeedTier`) -> 2D (`MoveX`, `MoveZ`) Animator BlendTree.
- **3-Hit Melee Combat & Auto-Lock Magnetism**
  - Pure C# combo state machine (`CombatComboSolver`) with input buffering, move-cancel windows, phase speed-ramping (`Windup` / `Active` / `Recovery`), and `ScriptableObject`-driven moves (`AttackMoveSO`).
  - Soft auto-lock target scoring (`CombatTargetSelector`) with distance-clamped anti-overshoot lunge so Aeron tracks and closes the gap cleanly without ever sliding through enemies.
- **6-Layer AAA Heavy Hit Feel**
  1. **True Global Micro-Hitstop** (`HitstopController` — unscaled real-time `Time.timeScale = 0.035` freeze for `75 / 92 / 135 ms` with guaranteed restoration).
  2. **Phase Speed-Ramping** (deliberate windup -> explosive `1.55–1.68x` snap cleave).
  3. **Directional Camera Hit-Kick, Trauma Shake & Dynamic FOV Punch** (`AeronFollowCamera`, Elden Ring style tight third-person with free-look during auto-lock attacks).
  4. **Physical Target Knockback & Recoil Stagger** (`CombatTrainingDummy` via `IDamageable`).
  5. **Blinding Emissive Impact Flash & Calligraphic Hit Sparks** (zero-GC `MaterialPropertyBlock`).
  6. **Event-Driven Combat SFX** (`AeronCombatAudioController` — crisp katana slices & unscaled hit-confirm bass drops that ring cleanly through hitstop freeze frames).
- **Custom URP HLSL Shaders & Blender -> Unity Pipeline**
  - Custom URP Unlit HLSL shaders (`AeronSlashArc.shader`, `AeronStylizedSmoke.shader`) featuring procedural UV sweep erosion, dual-layer Void-Crimson / blinding white HDR core blending, and zero per-frame allocations via `MaterialPropertyBlock`.
  - Real-time dynamic ribbon mesh (`AeronSwordBladeTrail`) anchored directly to `Hand_R_WeaponSocket` and `SwordTip_Socket`.
  - Automated Unity Editor builders (`AeronMovementSetupBuilder`, `AeronCombatVfxPrefabBuilder`, `AeronPreviewSceneBuilder`) with FBX `UnitScaleFactor` & `Armature` scale-integrity auditing.

---

## System Architecture

Cleanly separated across Assembly Definitions (`AetherBlade.Aeron`, `AetherBlade.Runtime`, `AetherBlade.Editor`, `AetherBlade.Tests.EditMode`) with pure C# solvers decoupled from Unity `MonoBehaviour` lifecycles:

```mermaid
flowchart TD
    Input["MovementInputReader (Unity Input System)"] --> MoveCtrl["AeronMovementController"]
    Input --> CombatCtrl["AeronCombatController"]

    MoveCtrl --> MoveSolver["LocomotionSolver (Pure C# + Unit Tested)"]
    CombatCtrl --> ComboSolver["CombatComboSolver (Pure C# + Unit Tested)"]
    CombatCtrl --> TargetSel["CombatTargetSelector (Pure C# + Unit Tested)"]
    CombatCtrl --> Hitstop["HitstopController (Global TimeScale Guard)"]

    CombatCtrl -- "C# Events" --> VfxBridge["AeronCombatVfxBridge"]
    CombatCtrl -- "C# Events" --> AudioCtrl["AeronCombatAudioController (Combat SFX)"]
    VfxBridge --> VfxInst["AeronCombatVfxInstance (Zero-GC MPB)"]
    VfxBridge --> BladeTrail["AeronSwordBladeTrail (Dynamic Socket Ribbon)"]

    CombatCtrl --> Camera["AeronFollowCamera (Free-Look + Trauma/Kick/FOV)"]
```

---

## Controls (`Aeron_MovementSandbox.unity`)

| Input | Action |
| :--- | :--- |
| `W / A / S / D` | Always-Hover directional glide |
| `Left Shift` | High-speed aerial sprint (triggers `SprintToBrake` on sudden stop) |
| `Mouse Move` | Free-look third-person camera orbit (stays free-look during auto-lock attacks) |
| `Left Mouse Button` | 3-Hit Light Combo (`Slash_01` -> `Slash_02` -> `Slash_03_Finisher`) with input buffering |
| `Middle Mouse / Q` | Toggle hard camera Lock-On to nearest target |
| `ESC / P` | Open / close Hollow Knight-style Pause Menu (WebGL Pointer-Lock safe) |
| `F3` | Toggle developer telemetry HUD |

---

## Event-Driven Combat Audio Architecture

`AeronCombatAudioController` is a zero-`Update`, purely event-driven stereo audio module decoupled from combat gameplay via C# events (`OnSlashVfxTriggered` & `OnHitConfirmed`):

- **Layered Swing + Blaze SFX** — Real katana slices (`slice 1.mp3`, `slice 2.mp3`, pitch-shifted to `0.80x` on Finisher) layered simultaneously with 3 trimmed fiery whoosh bursts (`SFX_Blaze_01/02/03_Finisher.wav`) for crimson energy weight.
- **Dynamic Sword Ground-Scrape Loop** — Seamless infinite metallic blade-scrape loop (`SFX_Aeron_SwordDrag_Loop.wav`, processed from ZapSplat steel-scrape foley) whose volume and pitch dynamically track `AeronSwordGroundSparkController.ScrapeIntensity` whenever sparks fly along the courtyard floor.
- **Hitstop-Resilient Impact SFX** — Layered hit impacts (`SFX_Aeron_Hit_Light/Heavy/Finisher.wav`) combining *Swing, Fire, Hit, Boom, Growl, and Embers* so heavy bass-drops ring cleanly through global `Time.timeScale = 0.035` hitstop freeze frames.
- **Zero-Latency Playback** — Automated `AudioImporter` pipeline enforces `DecompressOnLoad`, `PCM`, and `PreloadAudioData = true` across `.wav` and `.mp3` combat assets.
- **2-Layer Living Courtyard Ambience** — `EnvironmentAmbienceController` layers a 14-second seamless stereo courtyard wind bed (`AMB_Courtyard_Wind_Loop.wav`, `Vorbis / CompressedInMemory`) with non-repeating randomized stereo wind gusts & distant monolith aeolian resonance on unscaled real time.

---

## Project Structure

```text
Assets/
├── _Project/
│   ├── Audio/
│   │   ├── SFX/                    # Custom katana slices (slice 1/2), trimmed blaze bursts & hit impacts
│   │   └── Ambience/               # 14s seamless courtyard wind loop + directional gusts & monolith shimmer
│   ├── Materials/                  # Sandbox grid floor, pillars, dummy, blade trail
│   ├── Prefabs/                    # PF_Aeron_Player + 4 Void-Crimson Slash VFX prefabs
│   ├── ScriptableObjects/          # DefaultLocomotionConfig + ATK_Slash_01/02/03_Finisher
│   ├── Scripts/
│   │   ├── Runtime/
│   │   │   ├── Core/               # TransformHierarchyUtility
│   │   │   ├── Audio/              # EnvironmentAmbienceController (2-layer courtyard soundscape)
│   │   │   ├── Movement/           # AeronMovementController, LocomotionSolver, LocomotionConfigSO
│   │   │   ├── Combat/             # AeronCombatController, CombatComboSolver, CombatTargetSelector,
│   │   │   │                       # HitstopController, AeronCombatAudioController, VFX Bridge & Trail
│   │   │   ├── Camera/             # AeronFollowCamera
│   │   │   └── UI/                 # MovementDebugHud
│   │   ├── Editor/                 # AeronMovementSetupBuilder, AeronFbxImporterConfigurator,
│   │   │                           # AeronSandboxEnvironmentBuilder, AeronCombatVfxPrefabBuilder
│   │   └── Tests/EditMode/         # LocomotionSolverTests, CombatComboSolverTests, CombatTargetSelectorTests
│   └── VFX/                        # Custom URP HLSL shaders + Blender static slash meshes
├── Characters/Aeron/               # Aeron rig, PBR textures, Hover & Combat FBXs, AnimPreview studio
├── Weapons/AeronSword/             # Aeron's Void-Steel katana mesh & PBR texture maps
└── Scenes/
    ├── Aeron_MainMenu.unity        # Live 3D Noir Abyss Main Menu & Options (Build Index 0)
    ├── Aeron_MovementSandbox.unity # Playable combat & locomotion sandbox + Pause Menu (Build Index 1)
    └── Aeron_AnimPreview.unity     # Standalone Noir studio lookdev scene (portfolio showcase, excluded from WebGL build)
```

---

## Getting Started & Verification

### Requirements
- **Unity `6000.6.4f1`** (Unity 6, Universal Render Pipeline)

### Running & Building for WebGL (itch.io / GitHub Pages)
1. Open the project in Unity `6000.6.4f1` (ensure **WebGL Build Support** is installed via Unity Hub → Installs → Add Modules).
2. Open `Assets/Scenes/Aeron_MainMenu.unity` (**Scene Index 0**) and press **Play** to experience the full flow (`Main Menu` ↔ `Combat Sandbox` + Pause Menu).
3. Use **`Tools -> AetherBlade -> Configure WebGL Settings`** and **`Tools -> AetherBlade -> Build WebGL (Portfolio Release)`** to build directly to `Builds/WebGL` (`Gzip` + `DecompressionFallback=true`, Wasm, Minimal template) ready for itch.io or GitHub Pages.

### Running EditMode Unit Tests
- Open **Window -> General -> Test Runner -> EditMode** and click **Run All**:
  - `LocomotionSolverTests` — hover/sprint speeds, banking angles, deceleration, and brake triggers.
  - `CombatComboSolverTests` — 3-hit combo progression, input buffering, hitbox/VFX windows, and anti-overshoot lunge clamp.
  - `CombatTargetSelectorTests` — auto-lock distance + angle scoring, out-of-range culling, invalid/dead target filtering, and lunge math edge cases.

---

## Tech Stack

- **Engine**: Unity 6 (`6000.6.4f1`), Universal Render Pipeline (URP), Unity Input System, NUnit Test Framework
- **3D & Lookdev**: Blender (Rigging, Retargeting, PBR Lookdev, Static Mesh VFX Authoring)
- **Shaders & Audio**: Custom URP HLSL (`AeronSlashArc`, `AeronStylizedSmoke`), Procedural DSP Multi-Layer SFX & Ambience Synthesis

---

## Credits & Attribution

- **Audio**: Sword metallic ground-scrape sound effect obtained from [ZapSplat](https://www.zapsplat.com) (`zapsplat_warfare_sword_short_length_scrape_against_metal_long_002_101751`, edited into a seamless infinite loop).
- **Typography**: `Cinzel` serif font family licensed under the [SIL Open Font License 1.1](Assets/_Project/UI/Fonts/OFL.txt).
