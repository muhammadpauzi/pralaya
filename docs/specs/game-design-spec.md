# Spesifikasi Desain Proyek: Isometric 3D Survival Game (`Pralaya`)

## 1. Core Tech Stack & Architecture
- **Engine:** MonoGame 3.8.6 (.NET 10), arsitektur *code-first* tanpa framework UI berat (tanpa Gum UI).
- **Target GPU:** Strict **Vulkan (`DesktopVK`)** + **DirectX (HLSL SM 6.0 / DXC)** — OpenGL (`DesktopGL`) sengaja tidak didukung.
- **3D Pipeline:** Blender 4.x/5.x (`bpy` / `bmesh`) ekspor ke **glTF 2.0 (`.glb`)**, hanya peta PBR yang terhubung ke `Principled BSDF`.
- **Scale Standard:** `1 Blender Unit = 1 Meter`, origin di bawah-tengah `(0, 0, 0)`.

## 2. Character & Modular System ("Racing Game Livery" Approach)
- **Base Models:** 2 mesh organik kontinu (`Male` ~1.75m, `Female` ~1.66m) dengan `Shade Smooth` / `Smooth by Angle`, mitten hands, ~950–5,000 tris.
- **Shared Skeleton (19 Bones):** `Pelvis`, `Spine`, `Chest`, `Neck`, `Head`, `UpperArm_L/R`, `Forearm_L/R`, `Hand_L/R`, `Socket_Hand_L/R`, `Thigh_L/R`, `Calf_L/R`, `Foot_L/R`.
- **Livery Swap:** Pakaian, wajah, luka, dan darah diganti lewat tekstur `256×256` / `512×512`.
- **Bolt-On Gear:** Topi, helm, ransel, senjata adalah `.glb` rigid yang ditempel via perkalian matriks ke `Head`, `Chest`, `Socket_Hand_L/R`.
- **Animation Sync:** `Animator.PlaybackSpeed = currentMoveSpeed / baseWalkSpeed` untuk menghilangkan *foot sliding*.

## 3. Environment & Terrain Pipeline
- **Terrain (`Y = 0`):** Chunk `32m × 32m` (`1m` spacing), 1 draw call per chunk, `TerrainSplat.fx` memakai `VertexColor` (`R=Grass`, `G=Dirt`, `B=Sand`, `A=Asphalt`) + world-space UV + noise prosedural.
- **Water:** Dasar cekung `Y = -0.15m`, bidang air transparan di `Y = -0.04m` dengan animasi UV.
- **Modular Kit (`1.0m` Grid):** Dinding `1.0m × 2.8m` dengan plinth `0.25m` untuk shader wall-cutout; pintu dipecah menjadi `Wall_Door_Frame` statis + `Door_Leaf` berengsel kiri.

## 4. Companion Bot AI (Priority FSM)
- **Evaluasi:** `0.15s` staggered decision tick + `SpatialHashGrid`.
- **States:** `IdleWatch`, `FollowPlayer`, `EngageEnemy`, `Retreating`.
- **Anti-Jitter:** Hysteresis (masuk `EngageEnemy` `6.0m`, keluar `7.5m`) + minimum lock timer `0.4s` + hook `OnEnterState` / `OnExitState`.
- **Taktis:** `FollowPlayer` ke offset bahu `-Forward * 2.0m + Right * 1.2m`; `IdleWatch` menjaga belakang (*covering six*); *friendly-fire check* sebelum menembak.

## 5. UI & HUD Architecture (ASCII Terminal + Hybrid 3D)
- **Tema:** ASCII Tactical Terminal via `SpriteBatch` + font monospace (Box-Drawing `╔═╗║╚╝` & Block `█░`), judul native rasterized (`Barlow Semi Condensed` / `Exo 2`), dan shader `AsciiCrt.fx` + `PauseButton.fx`.
- **3D Preview:** Thumbnail `.glb` dirender ke `RenderTarget2D` pada load time / pass UI.
- **Navigasi:** Terpusat terhadap `GraphicsDevice.Viewport`, mendukung Mouse, Keyboard (`WASD`/Arrows + `Enter`/`Esc`), dan GamePad.
