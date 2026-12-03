"""
Generator dummy karakter manusia berbentuk silinder untuk prototipe awal Pralaya.
Target: Blender 4.x / 5.x -> ekspor glTF 2.0 Binary (.glb).

Kenapa dipisah dari `rig_19bones.py`:
- Skrip ini khusus membuat model silinder statis tanpa kerangka tulang (armature) untuk uji kamera,
  skala 1.75m, dan pergerakan dasar sebelum model karakter ber-rig 19 tulang selesai dibuat.

Konteks:
- Dijalankan manual saat perlu membuat ulang aset prototipe `Content/Assets/Models/Characters/dummy_person.glb`.

Spesifikasi aset:
- Tinggi: 1.75 m, Radius: 0.25 m (diameter 0.50 m), 16 segmen.
- Origin tepat di tengah bawah (0, 0, 0) agar kaki menapak pas di lantai game.
- Material Principled BSDF warna solid (tanpa tekstur) untuk uji kamera & pergerakan.

Contoh:
    blender --background --python tools/blender/characters/generate_dummy_cylinder.py
    # Menghasilkan: Content/Assets/Models/Characters/dummy_person.glb (tinggi Z = 0..1.75 m)
"""

import os
import bmesh
import bpy
from mathutils import Matrix


DUMMY_RADIUS_METERS = 0.25
DUMMY_HEIGHT_METERS = 1.75
DUMMY_SEGMENTS = 16
DUMMY_BASE_COLOR = (0.28, 0.52, 0.78, 1.0)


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


def resolve_output_glb_path() -> str:
    """
    Menentukan path output `.glb` baik saat dijalankan lewat CLI maupun
    lewat Blender Text Editor (di mana `__file__` hanya berupa path virtual `/nama_file.py`).
    """
    candidate_paths: list[str] = []

    if "__file__" in globals() and os.path.exists(__file__):
        candidate_paths.append(__file__)

    text_name = os.path.basename(__file__) if "__file__" in globals() else "generate_dummy_cylinder.py"
    text_block = bpy.data.texts.get(text_name)
    if text_block is not None and text_block.filepath:
        candidate_paths.append(bpy.path.abspath(text_block.filepath))

    candidate_paths.append(os.getcwd())

    for candidate in candidate_paths:
        repository_root = find_repository_root(candidate)
        if repository_root is not None:
            output_directory = os.path.join(repository_root, "Content", "Assets", "Models", "Characters")
            os.makedirs(output_directory, exist_ok=True)
            return os.path.join(output_directory, "dummy_person.glb")

    raise RuntimeError(
        "Folder root proyek Pralaya tidak ditemukan. Buka skrip dari disk atau jalankan Blender dari folder proyek."
    )


def reset_scene_to_meters() -> None:
    """Membersihkan scene aktif dan memastikan unit Blender memakai Metric (Meters)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = "METERS"


def create_dummy_cylinder_object(object_name: str = "Dummy_Person") -> bpy.types.Object:
    """
    Membuat mesh silinder lewat `bmesh` dengan origin langsung di tengah bawah (0, 0, 0).
    Menggeser vertex di `bmesh` lebih bersih daripada menggeser objek lalu Apply Transform.
    """
    mesh_data = bpy.data.meshes.new(object_name)
    mesh_builder = bmesh.new()

    bmesh.ops.create_cone(
        mesh_builder,
        cap_ends=True,
        cap_tris=False,
        segments=DUMMY_SEGMENTS,
        radius1=DUMMY_RADIUS_METERS,
        radius2=DUMMY_RADIUS_METERS,
        depth=DUMMY_HEIGHT_METERS,
    )

    # Naikkan seluruh vertex setengah tinggi agar dasar silinder berada pas di Z = 0
    half_height_offset = Matrix.Translation((0.0, 0.0, DUMMY_HEIGHT_METERS * 0.5))
    bmesh.ops.transform(mesh_builder, matrix=half_height_offset, verts=mesh_builder.verts)

    mesh_builder.to_mesh(mesh_data)
    mesh_builder.free()

    cylinder_object = bpy.data.objects.new(object_name, mesh_data)
    bpy.context.collection.objects.link(cylinder_object)
    bpy.context.view_layer.objects.active = cylinder_object
    cylinder_object.select_set(True)

    return cylinder_object


def apply_auto_smooth(target_object: bpy.types.Object) -> None:
    """
    Menerapkan shading halus pada sisi silinder sambil menjaga tutup atas/bawah tetap rata.
    Mendukung Blender 4.1+/5.x (`shade_auto_smooth`) maupun fallback versi sebelumnya.
    """
    bpy.context.view_layer.objects.active = target_object
    if hasattr(bpy.ops.object, "shade_auto_smooth"):
        bpy.ops.object.shade_auto_smooth()
        return

    bpy.ops.object.shade_smooth()


def assign_solid_material(target_object: bpy.types.Object) -> None:
    """Memasang material Principled BSDF warna solid agar model terlihat jelas tanpa tekstur."""
    material = bpy.data.materials.new(name="Mat_DummyPerson")
    material.use_nodes = True

    principled_bsdf = material.node_tree.nodes.get("Principled BSDF")
    if principled_bsdf is not None:
        principled_bsdf.inputs["Base Color"].default_value = DUMMY_BASE_COLOR
        principled_bsdf.inputs["Roughness"].default_value = 0.75

    target_object.data.materials.append(material)


def export_selected_as_glb(output_path: str) -> None:
    """Mengekspor objek terpilih ke format glTF 2.0 Binary (.glb) dengan sumbu +Y ke atas."""
    bpy.ops.export_scene.gltf(
        filepath=output_path,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=True,
    )


def main() -> None:
    reset_scene_to_meters()
    dummy_object = create_dummy_cylinder_object()
    apply_auto_smooth(dummy_object)
    assign_solid_material(dummy_object)

    output_glb_path = resolve_output_glb_path()
    export_selected_as_glb(output_glb_path)
    print(f"[Pralaya] Berhasil ekspor dummy silinder ke: {output_glb_path}")


if __name__ == "__main__":
    main()
