# Repository Guidelines

Project: **Pralaya** — Isometric 3D Survival Game built with **MonoGame 3.8.6** (.NET 10), **Vulkan (`DesktopVK`)**, **HLSL Shader Model 6.0 (DXC)**, and **Blender 4.x/5.x `.glb` automation**.

Trust order when sources disagree: **code > `AGENTS.md` > `README.md` > `docs/notes/` > `docs/`**.

---

## 1. Architecture & Dependency Direction

Strict one-way dependency graph:

```text
Pralaya.Core  <──  Pralaya.Engine  <──  Platforms/DesktopVK
    ▲
Pralaya.Core.Tests
```

- **`src/Pralaya.Core`** (Pure `.NET 10` class library): Simulation, `SpatialHashGrid`, 19-bone skeleton math (`Skeleton19`), locomotion speed sync (`LocomotionAnimator`), `TerrainChunkData`, `ModularGrid`, and pure UI state (`SplashScreenState`, `MainMenuState`, `PauseMenuState`, `RectI`). **Zero** MonoGame/GPU dependencies.
- **`src/Pralaya.Engine`** (`mglib` / `MonoGame.Framework.Native`): Shared game loop (`SurvivalGame`), `IsometricCamera`, `InputRouter`, GPU meshes (`TerrainChunkMesh`), `ItemThumbnailRenderer`, and screen renderers (`SplashScreen`, `MainMenuScreen`, `PauseMenuScreen`, `HudRenderer`).
- **`Platforms/DesktopVK`** (`mgdesktopvk`): Thin PC launcher (`Program.cs` only). Strict **Vulkan + DirectX (SM 6.0)** target — **OpenGL (`DesktopGL`) is intentionally excluded**.
- **`Content/`**: MonoGame 3.8.6 C# Content Builder (`Content/Builder/Builder.cs`) compiling `.spritefont` (FreeType) and `.fx` shaders (DXC SM 6.0 -> SPIR-V) natively on Linux/Windows.
- **`tools/blender/`**: Automated `bpy` / `bmesh` Python scripts generating `.glb` assets (`1 Blender Unit = 1 Meter`, origin `(0, 0, 0)`).

---

## 2. Language & Comment Policy

- **Code & Identifiers**: All namespaces, classes, methods, properties, shader uniforms, and test names are in **English**. Follow the **Zero-Abbreviation & Vertical Density** standard in [`docs/specs/code-craftsmanship.md`](docs/specs/code-craftsmanship.md) (no cryptic short names like `sb`, `dt`, `idx`, `pos`, `dir`, `cfg`, `curr`, `prev`; always use braces `{ }`).
- **Educational Comments**: Concise, clear **Indonesian comments** (`// ...`) explaining *why* a MonoGame/architecture pattern is used are encouraged across `Pralaya.Core`, `Pralaya.Engine`, and shaders so the codebase doubles as a learning reference.
- **Documentation (`docs/notes/`)**: Written in clear, concise **Bahasa Indonesia**.
- **Etiquette**: Never commit unless explicitly asked; don't add scope beyond the request; scratch scripts/temp outputs go in `./temp/` (gitignored), never `/tmp`; delete obsolete code instead of leaving backward-compatibility shims during pre-release development.

---

## 3. Core Engineering Invariants

1. **Zero Allocations in Hot Loops (`Update` / `Draw`)**:
   - Never allocate `List<>`, `StringBuilder`, arrays, or concatenated strings inside `Update()` or `Draw()`.
   - Pre-allocate instance buffers at construction/`LoadContent` and `.Clear()` on reuse (see `SpatialHashGrid`, `HudRenderer._hudBuffer`).
2. **Simulation Decoupled from Rendering**:
   - `SimulationWorld.Update(dt, moveInput, isPaused)` must never touch `GraphicsDevice`, `SpriteBatch`, or input polling directly, and must halt cleanly when `isPaused` (`PauseMenuScreen.IsVisible`) is `true`.
3. **Shader Standard (HLSL SM 6.0 / DXC)**:
   - Write clean HLSL targeting `vs_6_0` / `ps_6_0` with `SamplerState`, `.Sample(...)`, and `SV_TARGET` (uniform across Vulkan DXC and DirectX). Do not add `#if OPENGL` or `vs_3_0`/`tex2D` legacy fallbacks.
   - Always bind explicit `: register(t#)` and `: register(s#)` on every `Texture2D` and `SamplerState` (MonoGame 3.8.6 `DesktopVK` shifts explicit registers by `+32`; omitting them leaves slot `-31` and throws `IndexOutOfRangeException` at `TextureCollection.set_Item`).
   - Never assign default initializers to external shader globals that trigger DXC `$Globals` warnings if avoidable; pass defaults or guard safely in pixel shaders.
4. **3D & Character Pipeline**:
   - **Shared 19-Bone Skeleton (`Skeleton19`)** drives Male (~1.75m), Female (~1.66m), and Zombie entities with 1 animation set.
   - **Livery + Bolt-On**: Outfits/injuries swap `256x256`/`512x512` textures (`CharacterAppearance`); rigid gear/weapons attach via matrix multiplication to bone transforms (`Head`, `Chest`, `Socket_Hand_L/R`).
   - **Blender Scripts**: Target Blender 4.x/5.x (`Principled BSDF`, `bmesh` custom data layers instead of cached `BMVert` references).
5. **UI Standard (Simple White on Dark)**:
   - Text is uppercase bold: active/hover = `UITheme.TextActive` (white), inactive = `UITheme.TextMuted` (white at low opacity). No filled/gold buttons; gold is only for the background dust (`UIParticleField`).
   - Sofia Sans Condensed only: `UIFont` (Bold 15), `UIMenuFont` (Bold 17, Main/Pause menu buttons), `UISmallFont` (Bold 12), `SplashTitleFont` (Bold 48). No ASCII art, glitch, or CRT effects. Sofia Sans Condensed has no arrow/PlayStation glyphs, so key hints use words (`UP`, `DOWN`, `CROSS`).
   - Shared palette in `Pralaya.Engine/UI/Theme/UITheme.cs`; component sizes via `UISize` (Small/Medium/Large) in `Theme/UISize.cs`. Folders: `Components/`, `Layout/` (UILayout), `Theme/` (UITheme, UITextures, UISize), `Screens/`, `Hud/`. UI types are prefixed `UI` (not `Ui`). Reuse components instead of hardcoding per screen: `UIButton`, `MenuButtonList`, `UITabBar` (text tabs, sliding underline), `UIScrollView` (scissor clip), `UISettingRow`, `UIToggle`, `UISlider`, `UIOptionSelector`, `UIKeyCap`, `ControlHintBar`, `UIHoverAnimator`, `UIParticleField`, `UIScreenFade`.
   - Settings: data + rules in `Pralaya.Core/Settings` (`GameSettings`, `SettingsCatalog`, `GameSettingsStore` -> `ApplicationData/Pralaya/settings.json`); applied to MonoGame by `Pralaya.Engine/Settings/GameSettingsApplier`.
   - Zero external PNGs for frames, buttons, or bars.
   - All interactive screens must support **Mouse**, **Keyboard (`WASD`/Arrows + `Enter`/`Esc`)**, and **GamePad**.

---

## 4. Codebase Knowledge Graph (`codebase-memory-mcp`)

When `codebase-memory-mcp` is available, prefer MCP graph tools over raw grep/glob for code discovery:
1. `search_graph` — find classes, functions, systems by pattern
2. `trace_path` — trace inbound/outbound call chains
3. `get_code_snippet` — inspect specific symbols without loading full files
4. `query_graph` — Cypher queries for structural patterns
5. `get_architecture` — high-level project summary

Fall back to `rg`/grep for HLSL `.fx`, `.spritefont`, `.csproj`, or markdown docs.

---

## 5. Auto Post-Task Documentation Protocol (`docs/notes/`) — [PAUSED]

<!--
STATUS SEMENTARA: NONAKTIF / JANGAN DILAKUKAN SEKARANG.
Agent TIDAK BOLEH membuat atau memperbarui file di `docs/notes/` secara otomatis setelah task selesai sampai blok catatan/komentar ini dihapus oleh user.
Jika user secara eksplisit meminta dokumentasi, tetap ikuti aturan di bawah.
-->

- **Entry Hub**: [`docs/notes/README.md`](docs/notes/README.md) (index untuk domain `engine/`, `gameplay/`, `art-pipeline/`, `ui/`).
- **Specs & Standards**: Baca [`docs/specs/README.md`](docs/specs/README.md), [`docs/specs/game-design-spec.md`](docs/specs/game-design-spec.md), and [`docs/specs/code-craftsmanship.md`](docs/specs/code-craftsmanship.md).
- **Formatting & Roslyn**: Patuhi [`.editorconfig`](.editorconfig) dan [`.vscode/settings.json`](.vscode/settings.json) (`dotnet.server.useOmnisharp = false`, `IDE0005` unused usings warning).
  - **Hand-formatting enforced**: Jangan jalankan bare `dotnet format` (bisa merusak pemecahan argumen multi-baris). Gunakan hanya sweep terarah untuk unused usings:
    `dotnet format Pralaya.sln style --verify-no-changes --diagnostics IDE0005` lalu `dotnet format Pralaya.sln style --diagnostics IDE0005`.

---

## 6. Build & Test Commands

```bash
# Build entire solution (including Content Builder & SM 6.0 shaders)
dotnet build Pralaya.sln

# Run headless simulation & UI state unit tests
dotnet test tests/Pralaya.Core.Tests/Pralaya.Core.Tests.csproj

# Watch Core tests during simulation/AI development
dotnet watch test --project tests/Pralaya.Core.Tests/Pralaya.Core.Tests.csproj

# Run PC Vulkan client
dotnet run --project Platforms/DesktopVK/Pralaya.DesktopVK.csproj
```
