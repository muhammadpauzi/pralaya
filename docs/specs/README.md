# Spesifikasi Teknis & Desain Pralaya (`docs/specs/`)

Koleksi spesifikasi inti untuk game survival isometrik **Pralaya** (MonoGame 3.8.6, Vulkan `DesktopVK`, HLSL SM 6.0, Blender `.glb`).

| Dokumen | Deskripsi |
| :--- | :--- |
| [game-design-spec.md](game-design-spec.md) | Spesifikasi penuh 6 pilar: Tech Stack, Sistem Karakter Livery + 19 Bone, Terrain/Modular Kit, Companion AI FSM, UI Terminal ASCII + 3D, dan Konvensi. |
| [code-craftsmanship.md](code-craftsmanship.md) | Standar kualitas kode C# (.NET 10), aturan zero-allocation di `Update`/`Draw`, HLSL SM 6.0, dan Blender 4.x/5.x `bmesh`. |
| [blender-glb-pipeline.md](blender-glb-pipeline.md) | Panduan penyimpanan, standar ukuran/origin Blender, spesifikasi dummy awal, dan cara menjalankan skrip ekspor `.glb` ke `Content/Assets/Models/`. |
