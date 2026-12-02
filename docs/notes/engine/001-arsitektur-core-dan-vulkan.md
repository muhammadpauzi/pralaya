# 001 — Arsitektur Core, Engine & Pipeline Vulkan (`DesktopVK`)

## 1. Pemisahan Layer

| Layer | Project | Tanggung Jawab |
| :--- | :--- | :--- |
| **Core** | [Matek.Core.csproj](file:///mnt/C25C3CB75C3CA7D5/$DEV/Matek/src/Matek.Core/Matek.Core.csproj) | Simulasi murni (.NET 10), `SpatialHashGrid`, `CompanionFsm`, `Skeleton19`, `TerrainChunkData`, state UI. |
| **Engine** | [Matek.Engine.csproj](file:///mnt/C25C3CB75C3CA7D5/$DEV/Matek/src/Matek.Engine/Matek.Engine.csproj) | MonoGame Game Library (`SurvivalGame`, kamera, input router, renderer 3D & UI). |
| **Platform** | [Matek.DesktopVK.csproj](file:///mnt/C25C3CB75C3CA7D5/$DEV/Matek/Platforms/DesktopVK/Matek.DesktopVK.csproj) | Launcher PC tipis memakai Vulkan (`MonoGamePlatform = DesktopVK`). |
| **Tests** | [Matek.Core.Tests.csproj](file:///mnt/C25C3CB75C3CA7D5/$DEV/Matek/tests/Matek.Core.Tests/Matek.Core.Tests.csproj) | Unit test headless xUnit tanpa membuka window GPU. |

---

## 2. Keputusan Backend: Vulkan (`DesktopVK`) + HLSL SM 6.0

- **OpenGL (`DesktopGL`) dilepas** agar tidak perlu kompilasi FXC+Wine di Linux dan tidak perlu percabangan `#if OPENGL` (`vs_3_0` / `tex2D`).
- Seluruh shader ([TerrainSplat.fx](file:///mnt/C25C3CB75C3CA7D5/$DEV/Matek/Content/Assets/Shaders/TerrainSplat.fx), [AsciiCrt.fx](file:///mnt/C25C3CB75C3CA7D5/$DEV/Matek/Content/Assets/Shaders/AsciiCrt.fx), [PauseButton.fx](file:///mnt/C25C3CB75C3CA7D5/$DEV/Matek/Content/Assets/Shaders/PauseButton.fx)) dikompilasi secara native di Linux memakai **`MonoGame.Tool.Dxc`** ke SPIR-V dengan profil **`vs_6_0` / `ps_6_0`**.
- [BuildContent.targets](file:///mnt/C25C3CB75C3CA7D5/$DEV/Matek/Content/BuildContent.targets) memakai single-quote (`'`) di Linux agar segmen path `$DEV` tidak diekspansi oleh `/bin/sh`.
