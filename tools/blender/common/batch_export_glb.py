"""
Skrip Batch Auto-Export `.glb` untuk Blender 4.x / 5.x (workflow objek berjajar dalam 1 file `.blend`).

Kenapa dipisah ke `common/batch_export_glb.py`:
- Dipisah dari skrip generator prosedural agar artist bisa mengekspor banyak aset buatan tangan
  dari satu file `.blend` mana pun secara seragam tanpa menulis ulang logika pemindahan origin & penamaan snake_case.

Konteks:
- Dijalankan manual oleh artist dari Blender GUI atau CLI setelah menyusun aset berjajar dalam satu file `.blend`.

Cara kerja:
1. Membaca seluruh Collection tingkat atas di Outliner sebagai nama folder kategori
   (contoh: `Characters`, `Props`, `Architecture`, `Weapons`).
   Collection yang diawali garis bawah (`_Reference`, `_Lights`, dll.) akan dilewati.
2. Untuk setiap objek utama (root object bertipe MESH/ARMATURE) di dalam Collection tersebut:
   - Menyimpan lokasi aslinya (misalnya berjajar di X = 0, X = 2, X = 4).
   - Memindahkan objek sementara ke titik (0, 0, 0).
   - Mengekspor objek (+ seluruh child-nya jika ada) ke:
     `Content/Assets/Models/<Kategori>/<nama_objek_snake_case>.glb`
   - Mengembalikan objek ke lokasi semula sehingga layout `.blend` tetap rapi berjajar.
3. Jika ada sub-collection di dalam folder kategori, seluruh isi sub-collection itu
   diekspor bersama menjadi 1 file `.glb` sesuai nama sub-collection tersebut.

Contoh:
- Collection `Props` berisi objek `WoodenCrate` di posisi X = 2.0 -> diekspor sementara dari `(0, 0, 0)`
  ke `Content/Assets/Models/Props/wooden_crate.glb`, lalu dikembalikan ke X = 2.0.

Cara menjalankan:
- Dari Blender GUI: buka file `.blend` Anda -> tab `Scripting` -> `Open` skrip ini -> `Run Script` (▶).
- Dari Terminal:
    blender --background path/ke/file.blend --python tools/blender/common/batch_export_glb.py
"""

import os
import re
import bpy
from mathutils import Vector


EXPORTABLE_OBJECT_TYPES = {"MESH", "ARMATURE"}


def to_snake_case(raw_name: str) -> str:
    """Mengubah nama Blender (`Dummy_Person`, `WallDoorFrame`) menjadi `snake_case` bersih."""
    cleaned = re.sub(r"[\s\-]+", "_", raw_name.strip())
    cleaned = re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", cleaned)
    cleaned = re.sub(r"_+", "_", cleaned)
    return cleaned.strip("_").lower()


def find_repository_root(start_path: str) -> str | None:
    """Mencari folder root repositori ke atas berdasarkan penanda `Pralaya.sln` atau `Content/Assets`."""
    current = os.path.abspath(start_path)
    if os.path.isfile(current):
        current = os.path.dirname(current)

    while True:
        has_solution = os.path.exists(os.path.join(current, "Pralaya.sln"))
        has_content = os.path.isdir(os.path.join(current, "Content", "Assets"))
        if has_solution or has_content:
            return current

        parent = os.path.dirname(current)
        if parent == current:
            return None
        current = parent


def resolve_models_root_directory() -> str:
    """
    Menentukan path `Content/Assets/Models` baik saat dijalankan lewat CLI maupun
    lewat Blender Text Editor (di mana `__file__` hanya berupa path virtual `/nama_file.py`).
    """
    candidate_paths: list[str] = []

    if "__file__" in globals() and os.path.exists(__file__):
        candidate_paths.append(__file__)

    text_name = os.path.basename(__file__) if "__file__" in globals() else "batch_export_glb.py"
    text_block = bpy.data.texts.get(text_name)
    if text_block is not None and text_block.filepath:
        candidate_paths.append(bpy.path.abspath(text_block.filepath))

    if bpy.data.filepath:
        candidate_paths.append(bpy.path.abspath(bpy.data.filepath))

    candidate_paths.append(os.getcwd())

    for candidate in candidate_paths:
        repo_root = find_repository_root(candidate)
        if repo_root is not None:
            return os.path.join(repo_root, "Content", "Assets", "Models")

    raise RuntimeError(
        "Folder root proyek Pralaya tidak ditemukan. Buka skrip dari disk atau jalankan Blender dari folder proyek."
    )


def resolve_category_directory(models_root: str, collection_name: str) -> str:
    """Menentukan subfolder kategori berdasarkan nama Collection tingkat atas."""
    if collection_name.lower() == "collection":
        return models_root

    safe_folder_name = re.sub(r"[^A-Za-z0-9_\-]", "_", collection_name.strip())
    return os.path.join(models_root, safe_folder_name)


def collect_hierarchy(root_object: bpy.types.Object) -> list[bpy.types.Object]:
    """Mengumpulkan objek induk beserta seluruh child-nya secara rekursif."""
    collected = [root_object]
    for child in root_object.children:
        collected.extend(collect_hierarchy(child))
    return collected


def deselect_all_objects() -> None:
    """Menghapus semua seleksi objek di scene aktif."""
    for scene_object in bpy.context.scene.objects:
        scene_object.select_set(False)


def export_single_root_object(root_object: bpy.types.Object, output_directory: str) -> None:
    """Memindahkan sementara 1 objek (beserta child) ke (0,0,0), ekspor `.glb`, lalu kembalikan posisinya."""
    if root_object.hide_viewport or root_object.hide_get():
        print(f"[Lewati] '{root_object.name}' sedang disembunyikan (hidden).")
        return

    os.makedirs(output_directory, exist_ok=True)
    output_filename = f"{to_snake_case(root_object.name)}.glb"
    output_filepath = os.path.join(output_directory, output_filename)

    saved_location = root_object.location.copy()
    hierarchy_objects = collect_hierarchy(root_object)

    try:
        # Pindahkan sementara ke pusat dunia (0, 0, 0) tanpa mengubah layout permanen file `.blend`
        root_object.location = Vector((0.0, 0.0, 0.0))
        bpy.context.view_layer.update()

        deselect_all_objects()
        for target_object in hierarchy_objects:
            if not target_object.hide_viewport and not target_object.hide_get():
                target_object.select_set(True)

        bpy.context.view_layer.objects.active = root_object
        bpy.ops.export_scene.gltf(
            filepath=output_filepath,
            export_format="GLB",
            use_selection=True,
            export_yup=True,
            export_apply=True,
        )
        print(f"[OK] Ekspor '{root_object.name}' -> {output_filepath}")
    finally:
        root_object.location = saved_location
        bpy.context.view_layer.update()


def export_sub_collection(sub_collection: bpy.types.Collection, output_directory: str) -> None:
    """Mengekspor seluruh objek dalam 1 sub-collection sebagai 1 file `.glb` gabungan."""
    root_objects = [
        scene_object
        for scene_object in sub_collection.objects
        if scene_object.parent is None
        and scene_object.type in EXPORTABLE_OBJECT_TYPES
        and not scene_object.hide_viewport
        and not scene_object.hide_get()
    ]
    if not root_objects:
        return

    os.makedirs(output_directory, exist_ok=True)
    output_filename = f"{to_snake_case(sub_collection.name)}.glb"
    output_filepath = os.path.join(output_directory, output_filename)

    saved_locations = {obj: obj.location.copy() for obj in root_objects}
    # Gunakan rata-rata X/Y agar grup yang diletakkan berjajar ikut bergeser ke tengah (0, 0)
    anchor_offset = Vector((
        sum(obj.location.x for obj in root_objects) / len(root_objects),
        sum(obj.location.y for obj in root_objects) / len(root_objects),
        0.0,
    ))

    try:
        for obj in root_objects:
            obj.location = obj.location - anchor_offset
        bpy.context.view_layer.update()

        deselect_all_objects()
        for obj in root_objects:
            for member in collect_hierarchy(obj):
                if not member.hide_viewport and not member.hide_get():
                    member.select_set(True)

        bpy.context.view_layer.objects.active = root_objects[0]
        bpy.ops.export_scene.gltf(
            filepath=output_filepath,
            export_format="GLB",
            use_selection=True,
            export_yup=True,
            export_apply=True,
        )
        print(f"[OK] Ekspor grup '{sub_collection.name}' -> {output_filepath}")
    finally:
        for obj, original_location in saved_locations.items():
            obj.location = original_location
        bpy.context.view_layer.update()


def batch_export_scene() -> None:
    """Menelusuri seluruh Collection di scene aktif dan mengekspornya ke `Content/Assets/Models/`."""
    if bpy.context.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    models_root = resolve_models_root_directory()
    exported_count = 0

    for category_collection in bpy.context.scene.collection.children:
        if category_collection.name.startswith("_") or category_collection.hide_viewport:
            continue

        category_directory = resolve_category_directory(models_root, category_collection.name)

        # 1. Ekspor tiap sub-collection sebagai 1 aset gabungan
        for sub_collection in category_collection.children:
            if sub_collection.name.startswith("_") or sub_collection.hide_viewport:
                continue
            export_sub_collection(sub_collection, category_directory)
            exported_count += 1

        # 2. Ekspor tiap objek root yang berada langsung di dalam collection kategori
        for scene_object in category_collection.objects:
            if scene_object.parent is not None:
                continue
            if scene_object.type not in EXPORTABLE_OBJECT_TYPES:
                continue
            export_single_root_object(scene_object, category_directory)
            exported_count += 1

    deselect_all_objects()
    print(f"[Pralaya] Batch export selesai. Total item diproses: {exported_count}")


if __name__ == "__main__":
    batch_export_scene()
