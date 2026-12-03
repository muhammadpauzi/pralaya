# Pralaya — Architecture Overview

## Project Separation

```
Pralaya/
├── Pralaya.sln
├── Directory.Build.props          # Shared C# (.NET 10, Nullable, ImplicitUsings)
├── Directory.Packages.props
├── src/
│   ├── Pralaya.Core/                # Pure .NET 10 simulation (zero GPU/MonoGame dependency)
│   │   ├── AI/                    # Companion Priority FSM, Hysteresis, FF LOS check
│   │   ├── Entities/              # 19-bone skeleton, Livery appearance, Locomotion sync
│   │   ├── Simulation/            # SimulationWorld (decoupled, pauses cleanly)
│   │   ├── Spatial/               # Allocation-free SpatialHashGrid
│   │   ├── UI/                    # Viewport-centered TerminalLayout & PauseMenuState
│   │   └── World/                 # 32x32m TerrainChunkData & 1.0m ModularGrid
│   └── Pralaya.Engine/              # MonoGame Game Library (mglib / MonoGame.Framework.Native)
│       ├── Assets/                # Future .glb & livery Texture2D registries
│       ├── Camera/                # IsometricCamera
│       ├── Input/                 # Unified Mouse + Keyboard + GamePad InputRouter
│       ├── Rendering/             # TerrainChunkMesh, ItemThumbnailRenderer
│       ├── UI/                    # AsciiHudRenderer, PauseMenuScreen
│       └── SurvivalGame.cs        # Shared MonoGame Game class
├── Platforms/
│   └── DesktopVK/                 # Official mgdesktopvk Vulkan PC launcher (Linux/Windows/macOS)
├── Content/                       # Official MonoGame 3.8.6 C# Content Builder
│   ├── Builder/Builder.cs
│   └── Assets/
│       ├── Fonts/
│       ├── Shaders/               # TerrainSplat.fx, AsciiCrt.fx
│       ├── Models/
│       └── Textures/
├── tests/
│   └── Pralaya.Core.Tests/          # Fast headless xUnit tests for Pralaya.Core
└── tools/
    └── blender/                   # Blender 4.x/5.x bpy/bmesh .glb automation scripts
```

## Build & Run Commands

```bash
# Build entire solution (including Content Builder & HLSL shaders)
dotnet build Pralaya.sln

# Run headless Core unit tests
dotnet test tests/Pralaya.Core.Tests/Pralaya.Core.Tests.csproj

# Launch PC DesktopVK (Vulkan) client
dotnet run --project Platforms/DesktopVK/Pralaya.DesktopVK.csproj
```
