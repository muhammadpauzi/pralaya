# Spesifikasi Pipeline Aset Blender `.glb` ke MonoGame (`Pralaya`)

Dokumen ini menjadi panduan baku dari pembuatan objek 3D di Blender hingga masuk ke build MonoGame.

---

## 1. Lokasi Penyimpanan File

| Jenis File | Lokasi Simpan | Keterangan |
| :--- | :--- | :--- |
| **Model `.glb` (siap pakai game)** | `Content/Assets/Models/<Kategori>/<nama>.glb` | Otomatis disalin saat build oleh [`Content/Builder/Builder.cs`](../../Content/Builder/Builder.cs) lewat aturan `Models/**/*.glb`. |
| **Skrip Generator Blender (`.py`)** | `tools/blender/<kategori>/<nama_skrip>.py` | Skrip otomasi `bpy` / `bmesh` (misal: `characters/`, `architecture/`, `common/`). |
| **File Kerja `.blend` (opsional)** | Di luar `Content/Assets/` (misal `assets_source/`) | Jangan taruh `.blend` di dalam `Content/Assets/Models/` agar proyek tetap bersih. |

Contoh untuk karakter dummy awal:
* Skrip generator contoh: `tools/blender/characters/generate_dummy_cylinder.py`
* Skrip batch auto-export: `tools/blender/common/batch_export_glb.py`
* Output `.glb`: `Content/Assets/Models/Characters/dummy_person.glb`

---

## 2. Standar Pemodelan Blender

1. **Unit & Skala:**
   * `Unit System`: `Metric`
   * `Unit Scale`: `1.000`
   * `Length`: `Meters` (`1 Blender Unit = 1 Meter`)
2. **Titik Origin:**
   * Selalu berada di **tengah bawah `(0, 0, 0)`** (telapak kaki/dasar objek menyentuh lantai `Z = 0`).
3. **Transformasi Bersih:**
   * Sebelum ekspor, wajib menjalankan `Ctrl + A` → `All Transforms` (`Location = 0,0,0`, `Rotation = 0,0,0`, `Scale = 1,1,1`).
4. **Shading Permukaan:**
   * Gunakan **Shade Auto Smooth** (atau *Smooth by Angle* di Blender 4.1+/5.x) agar sisi lengkung halus sementara sudut tutup atas/bawah tetap rata.
5. **Fisika / Collision:**
   * **Tidak** memasang *Rigid Body* Blender untuk kebutuhan game. Data *Rigid Body* Blender tidak diekspor ke `.glb`; *collider* diatur di kode C# game sesuai ukuran aset.
6. **Material:**
   * Gunakan `Principled BSDF` (bisa warna solid tanpa tekstur untuk prototipe, atau tekstur PBR untuk aset final).

---

## 3. Spesifikasi Dummy Manusia Awal (Cylinder)

Untuk prototipe awal pergerakan dan kamera sebelum memakai mesh karakter final ber-19 tulang:

* **Bentuk:** Cylinder
* **Vertices (Segmen):** `16`
* **Radius:** `0.25 m` (diameter badan `0.50 m`)
* **Depth (Tinggi):** `1.75 m`
* **Origin:** Tengah bawah `(0, 0, 0)` (mesh digeser naik `+0.875 m` pada sumbu `Z` di *Edit Mode* / `bmesh`)
* **Output:** `Content/Assets/Models/Characters/dummy_person.glb`

---

## 4. Cara Menjalankan Skrip Python Blender

### A. Batch Auto-Export dari File `.blend` (Workflow Objek Berjajar)
Gunakan [`tools/blender/common/batch_export_glb.py`](../../tools/blender/common/batch_export_glb.py) agar Anda bisa meletakkan banyak objek berjajar di satu file `.blend` tanpa menumpuk di `(0, 0, 0)`:
1. Buat **Collection** sesuai kategori folder, misal `Characters`, `Props`, `Architecture`, `Weapons` (Collection berawalan `_` seperti `_Reference` dilewati).
2. Taruh objek berjajar rapi di lantai `Z = 0`, beri nama jelas (misal `Dummy_Person`, `Chair`, `Wall_Straight`).
3. Jalankan skrip:
   * **Di Blender GUI:** tab **`Scripting`** → **`Open`** → pilih `tools/blender/common/batch_export_glb.py` → **`Run Script`** (▶).
   * **Via Terminal:**
     ```bash
     blender --background path/ke/file.blend --python tools/blender/common/batch_export_glb.py
     ```
Skrip otomatis memindahkan tiap objek sementara ke `(0, 0, 0)`, mengekspor ke `Content/Assets/Models/<Kategori>/<nama_snake_case>.glb`, lalu mengembalikannya ke posisi semula.

### B. Generator Dummy Silinder
**Via Terminal (Headless / Otomatis):**
```bash
blender --background --python tools/blender/characters/generate_dummy_cylinder.py
```

**Via Blender GUI:**
1. Buka Blender → masuk ke tab **`Scripting`** di bar menu atas.
2. Klik **`Open`** → pilih `tools/blender/characters/generate_dummy_cylinder.py`.
3. Klik tombol **`Run Script`** (ikon Play ▶). File `.glb` otomatis terbentuk di `Content/Assets/Models/Characters/dummy_person.glb`.
