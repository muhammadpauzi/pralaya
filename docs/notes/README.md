# Index & Peta Navigasi Catatan Arsitektur (`docs/notes/`)

Dokumen ini adalah **pintu gerbang utama (*entry point*)** untuk seluruh keputusan arsitektur, spesifikasi teknis, shader pipeline, AI, dan alur 3D asset di project **Pralaya**.

---

## 1. Struktur Folder Dokumentasi

```text
docs/notes/
├── README.md                  # ◄ Dokumen ini (Pintu Utama)
├── engine/                    # Arsitektur MonoGame, Vulkan DesktopVK, Shader SM 6.0
├── gameplay/                  # Simulasi Core, Companion FSM, SpatialHashGrid, Terrain
├── art-pipeline/              # Script Blender 4.x/5.x, Rig 19-bone, Livery Texture
└── ui/                        # Splash, Main Menu, Pause Menu, ASCII Terminal & CRT
```

---

## 2. Indeks Catatan Teknis

### A. Engine & Rendering (`docs/notes/engine/`)
1. [001-arsitektur-core-dan-vulkan.md](engine/001-arsitektur-core-dan-vulkan.md)
   - Pemisahan `Pralaya.Core` vs `Pralaya.Engine` vs `Platforms/DesktopVK`.
   - Keputusan strict **Vulkan (`DesktopVK`) + DirectX (SM 6.0 / DXC)** tanpa OpenGL legacy.
   - Integrasi Content Builder C# 3.8.6 dan solusi path `$DEV` di Linux.

---

## 3. Prinsip Menulis Catatan Baru
1. Gunakan prefix 3 digit + nama topik *kebab-case* (contoh: `002-pipeline-glb-dan-livery.md`).
2. Tulis dalam **Bahasa Indonesia** yang ringkas, teknis, dan padat (*high-signal*).
3. Sertakan link file/simbol yang bisa diklik langsung di VS Code (`[NamaFile.cs](file:///...)`).
4. Daftarkan setiap catatan baru ke indeks di `README.md` ini.
