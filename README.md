# Matek — Isometric 3D Survival Game

Isometric 3D tactical survival game built with **MonoGame 3.8.6 (.NET 10)**, targeting **Vulkan (`DesktopVK`)** with **HLSL Shader Model 6.0 (DXC)**, **ASCII Terminal UI**, and automated **Blender `.glb`** asset pipelines.

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Core Simulation** | .NET 10 (`Matek.Core`), zero GPU dependencies, `SpatialHashGrid`, deterministic Companion Priority FSM, 19-bone skeleton math |
| **Game Engine** | MonoGame 3.8.6 (`Matek.Engine`, `MonoGame.Framework.Native`), `SpriteBatch`, `RenderTarget2D`, unified Keyboard/Mouse/GamePad input |
| **Graphics & Shaders** | Vulkan (`Platforms/DesktopVK`), HLSL Shader Model 6.0 compiled natively via `MonoGame.Tool.Dxc` (`TerrainSplat.fx`, `AsciiCrt.fx`, `PauseButton.fx`) |
| **Content Pipeline** | MonoGame 3.8.6 C# Content Builder (`Content/Builder/Builder.cs`) with FreeType font baking (`Exo 2`, `Barlow Semi Condensed`, `DejaVu Sans Mono`) |
| **3D Asset Pipeline** | Blender 4.x/5.x Python (`bpy` / `bmesh`) exporting glTF 2.0 (`.glb`), `1 BU = 1m`, 19-bone shared rig + Livery Texture Swap |
| **Testing** | xUnit (`tests/Matek.Core.Tests`) for fast headless verification of AI, spatial queries, terrain, and UI state |

---

## Repository Structure

```text
├── src/
│   ├── Matek.Core/          # Pure .NET 10 simulation (AI, Entities, Spatial, World, UI state)
│   └── Matek.Engine/        # Shared MonoGame library (SurvivalGame, Camera, Input, Rendering, UI)
├── Platforms/
│   └── DesktopVK/           # Thin Vulkan PC launcher (Linux / Windows / macOS)
├── Content/
│   ├── Builder/Builder.cs   # MonoGame 3.8.6 C# Content Builder rules
│   └── Assets/              # Fonts (.ttf + .spritefont), Shaders (.fx), Models (.glb), Textures
├── tests/
│   └── Matek.Core.Tests/    # Headless xUnit tests for Matek.Core
├── tools/
│   └── blender/             # Blender 4.x/5.x automation scripts (19-bone rig, base meshes, modular kit)
├── docs/
│   └── notes/               # Architecture notes hub (read docs/notes/README.md)
├── .agent/rules/            # Testing and coding standards
├── AGENTS.md                # Authoritative repository & agent guidelines
└── Matek.sln                # Solution file
```

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- Vulkan-capable GPU / driver (Linux, Windows, or macOS)
- [Blender 4.x/5.x](https://www.blender.org/) *(optional, for regenerating `.glb` assets)*

### Build, Test & Run

```bash
# Build full solution (builds Core, Engine, Tests, Fonts, and DXC SPIR-V Shaders)
dotnet build Matek.sln

# Run headless Core unit tests
dotnet test tests/Matek.Core.Tests/Matek.Core.Tests.csproj

# Launch the Vulkan PC client
dotnet run --project Platforms/DesktopVK/Matek.DesktopVK.csproj
```

---

## Current Controls

- **Splash Screen:** `Enter` / `Space` / `Esc` / Left Click / GamePad `A` to skip
- **Main Menu:** `W`/`S` or Arrow keys / Mouse hover & click / GamePad D-Pad + `A`
- **Gameplay:** `WASD` or Arrow keys / Left Stick to move, `Esc` or `Start` to toggle Pause Menu

---

## Documentation

- **Agent & Repo Rules:** [AGENTS.md](AGENTS.md) and [.agent/rules/test-architecture.md](.agent/rules/test-architecture.md)
- **Technical Notes Hub:** [docs/notes/README.md](docs/notes/README.md)
- **Architecture Overview:** [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
