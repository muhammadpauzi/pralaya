"""
Pembuat kerangka (rig) bersama berisi 19 tulang untuk Blender 4.x / 5.x (alur ekspor glTF 2.0 / .glb).
Standar ukuran: 1 satuan Blender = 1 meter, dengan titik pusat (0, 0, 0) tepat di tengah telapak kaki.

Kenapa dipisah ke modul `common/rig_19bones.py`?
- Agar skrip generator karakter Pria, Wanita, dan Zombie memakai 1 kerangka tulang yang persis sama.
- Dengan nama dan hierarki tulang yang identik (selaras dengan `Skeleton19` di `Pralaya.Core`), game cukup
  memiliki 1 set animasi jalan/lari/serang yang bisa dipakai ulang di semua tipe tubuh.
- Catatan sumbu: Blender memakai sumbu Z ke atas (Z-up), sedangkan MonoGame memakai Y ke atas (Y-up);
  eksporter glTF (.glb) otomatis mengonversi sumbu ini saat diekspor.

Konteks:
- Di-import oleh skrip generator karakter di `tools/blender/characters/` sebelum membungkus mesh karakter ke armature.

Contoh:
- `arm = create_shared_rig("Rig_Female", height_scale=0.95)` membuat rig setinggi ~1.66 m untuk karakter wanita.
"""

import bpy
from mathutils import Vector

# Daftar 19 tulang yang diurutkan dari induk (Pelvis) ke anak-anaknya.
# Urutan ini penting agar saat loop pembuatan tulang, tulang induknya sudah lebih dulu dibuat.
# Tulang `Socket_Hand_L` dan `Socket_Hand_R` bukan tulang otot, melainkan titik kait (bolt-on socket)
# agar C# bisa menempelkan senjata/alat ke tangan karakter lewat perkalian matriks tulang.
BONE_HIERARCHY = [
    # Format tiap baris: (nama_tulang, nama_tulang_induk, posisi_pangkal_xyz, posisi_ujung_xyz) dengan sumbu Z ke atas
    ("Pelvis",        None,          (0.00, 0.00, 0.92), (0.00, 0.00, 1.08)),
    ("Spine",         "Pelvis",      (0.00, 0.00, 1.08), (0.00, 0.00, 1.30)),
    ("Chest",         "Spine",       (0.00, 0.00, 1.30), (0.00, 0.00, 1.50)),
    ("Neck",          "Chest",       (0.00, 0.00, 1.50), (0.00, 0.00, 1.60)),
    ("Head",          "Neck",        (0.00, 0.00, 1.60), (0.00, 0.00, 1.75)),
    ("UpperArm_L",    "Chest",       (-0.19, 0.00, 1.46), (-0.19, 0.00, 1.18)),
    ("UpperArm_R",    "Chest",       (0.19, 0.00, 1.46), (0.19, 0.00, 1.18)),
    ("Forearm_L",     "UpperArm_L",  (-0.19, 0.00, 1.18), (-0.19, 0.00, 0.93)),
    ("Forearm_R",     "UpperArm_R",  (0.19, 0.00, 1.18), (0.19, 0.00, 0.93)),
    ("Hand_L",        "Forearm_L",   (-0.19, 0.00, 0.93), (-0.19, 0.00, 0.85)),
    ("Hand_R",        "Forearm_R",   (0.19, 0.00, 0.93), (0.19, 0.00, 0.85)),
    ("Socket_Hand_L", "Hand_L",      (-0.19, -0.04, 0.87), (-0.19, -0.10, 0.87)),
    ("Socket_Hand_R", "Hand_R",      (0.19, -0.04, 0.87), (0.19, -0.10, 0.87)),
    ("Thigh_L",       "Pelvis",      (-0.10, 0.00, 0.86), (-0.10, 0.00, 0.44)),
    ("Thigh_R",       "Pelvis",      (0.10, 0.00, 0.86), (0.10, 0.00, 0.44)),
    ("Calf_L",        "Thigh_L",     (-0.10, 0.00, 0.44), (-0.10, 0.00, 0.06)),
    ("Calf_R",        "Thigh_R",     (0.10, 0.00, 0.44), (0.10, 0.00, 0.06)),
    ("Foot_L",        "Calf_L",      (-0.10, 0.00, 0.06), (-0.10, -0.16, 0.00)),
    ("Foot_R",        "Calf_R",      (0.10, 0.00, 0.06), (0.10, -0.16, 0.00)),
]


def create_shared_rig(name: str = "Rig_Shared19", height_scale: float = 1.0):
    """
    Membuat objek Armature (kerangka) baru di scene Blender aktif.
    Parameter:
    - name: nama objek armature agar mudah dibedakan di Outliner atau saat binding mesh.
    - height_scale: pengali tinggi badan (misal 1.0 untuk pria ~1.75m, ~0.95 untuk wanita ~1.66m)
      yang dikirim dari skrip pemanggil agar proporsi tulang ikut menyesuaikan tinggi karakter.
    """
    # Buat data kerangka dan objek pembungkusnya, lalu tautkan ke scene agar bisa diedit.
    arm_data = bpy.data.armatures.new(name)
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj

    # Aturan Blender: penambahan dan pengaturan posisi edit_bones hanya diizinkan di EDIT mode.
    bpy.ops.object.mode_set(mode="EDIT")
    created = {}
    for bone_name, parent_name, head, tail in BONE_HIERARCHY:
        eb = arm_data.edit_bones.new(bone_name)
        eb.head = Vector(head) * height_scale
        eb.tail = Vector(tail) * height_scale
        if parent_name is not None:
            eb.parent = created[parent_name]
        created[bone_name] = eb

    # Kembalikan ke OBJECT mode agar skrip pemanggil bisa langsung memasang mesh atau mengekspor .glb.
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj
