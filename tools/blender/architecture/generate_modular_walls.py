"""
Generator dinding modular 1.0m untuk Pralaya (Blender 4.x / 5.x -> `.glb`).

Kenapa dipisah dari `generate_starter_props.py`:
- Dinding modular mengikuti standar arsitektur 1.0m x 2.8m dengan material plinth khusus (untuk wall-cutout nanti),
  sedangkan skrip prop menangani furnitur/objek interior. Helper sengaja ditulis mandiri di file ini agar skrip bisa
  langsung dijalankan di Blender Text Editor tanpa masalah `sys.path`.

Konteks:
- Menghasilkan model dinding yang direferensikan oleh peta (mis. `Content/Assets/Maps/test_map.json`) dan diputar
  otomatis oleh `ModularGrid.cs` sesuai `CardinalDirection`.

Output ke `Content/Assets/Models/Architecture/`:
- `wall_solid.glb`      : dinding polos 1.0m x 2.8m x 0.15m dengan plinth 0.25m.
- `wall_window.glb`     : dinding dengan lubang jendela persegi + kusen tipis + ambang (tanpa kaca).
- `wall_door_frame.glb` : dinding dengan lubang pintu + kusen dan list (casing), tanpa `Door_Leaf`.

Contoh koordinat:
- `add_wall_slab(bm, -0.5, 0.5, 0.0, 0.25, PLINTH_MATERIAL_INDEX)` membuat plinth selebar 1.0m pada pita belakang `Y = 0.35..0.5`.

Semua dinding menempel di sisi belakang sel (Y = 0.35..0.5) dan menghadap -Y, origin (0, 0, 0)
di tengah bawah sel, sehingga putaran `CardinalDirection` di `ModularGrid.cs` cukup memutar modelnya.
Plinth memakai material terpisah karena shader wall-cutout nanti tetap menampilkan bagian 0.25m ini.

File `.glb` yang sudah ada tidak pernah ditimpa: hasil baru diberi akhiran `_001`, `_002`, ...
Game tetap memuat nama tanpa akhiran, jadi ganti nama (atau hapus file lama) sendiri jika versi baru mau dipakai.
Objek lama di scene juga tidak dihapus; Blender memberi nama `.001` dan tiap run diletakkan di baris baru.

Cara menjalankan:
- Terminal : blender --background --python tools/blender/architecture/generate_modular_walls.py
- GUI      : tab Scripting -> Open file ini -> Run Script (▶)
"""

import math
import os
from collections.abc import Callable, Iterable

import bmesh
import bpy
from mathutils import Matrix, Vector


# ---------------------------------------------------------------------------
# Helper Blender (sengaja ditulis di file ini agar skrip berdiri sendiri, tanpa import dari folder lain).
#
# Konvensi sel grid:
# - 1 Blender Unit = 1 meter. Satu sel = X [-0.5, 0.5] x Y [-0.5, 0.5], origin (0, 0, 0) di tengah bawah sel.
# - Sisi BELAKANG sel ada di Y = +0.5; bagian depan aset menghadap -Y (arah tampilan Front di Blender).
# - Setelah ekspor `export_yup=True`, Blender -Y menjadi glTF +Z. Di game, aset tanpa putaran (CardinalDirection.North)
#   menempel di sisi -Z sel; tiap langkah arah memutar 90 derajat searah jarum jam dilihat dari atas,
#   jadi nilai `facing` di peta = sisi sel tempat aset menempel.
# ---------------------------------------------------------------------------

# Sisi belakang sel 1.0m tempat dinding dan prop dinding menempel.
CELL_BACK_EDGE_Y = 0.5
# Sudut di bawah 30 derajat dibuat halus (sisi silinder), di atasnya tetap tajam (sudut kotak).
SMOOTH_ANGLE_DEGREES = 30.0
# Jarak antar aset saat dijajarkan di viewport (meter), cukup lebar untuk meja 0.9m.
LAYOUT_SPACING_METERS = 1.5


def find_repository_root() -> str:
    """
    Mencari folder root proyek (yang berisi `Content/Assets`) ke atas dari lokasi skrip.
    Di Blender Text Editor `__file__` bisa berupa path virtual, jadi dicoba juga path teks yang terbuka,
    file `.blend` aktif, dan folder kerja terminal.
    """
    open_text = getattr(getattr(bpy.context, "space_data", None), "text", None)
    candidate_paths = [
        globals().get("__file__", ""),
        bpy.path.abspath(open_text.filepath) if open_text is not None and open_text.filepath else "",
        bpy.data.filepath,
        os.getcwd(),
    ]
    for candidate_path in filter(None, candidate_paths):
        current_directory = os.path.abspath(candidate_path)
        while True:
            if os.path.isdir(os.path.join(current_directory, "Content", "Assets")):
                return current_directory
            parent_directory = os.path.dirname(current_directory)
            if parent_directory == current_directory:
                break
            current_directory = parent_directory

    raise RuntimeError("Folder root proyek Pralaya (Content/Assets) tidak ditemukan. Buka skrip dari folder proyek.")


def unique_output_path(output_directory: str, file_stem: str) -> str:
    """
    Path `.glb` yang belum dipakai: `nama.glb`, atau `nama_001.glb`, `nama_002.glb`, ... jika sudah ada,
    supaya hasil ekspor sebelumnya (yang mungkin sudah diedit manual) tidak pernah tertimpa.
    """
    output_path = os.path.join(output_directory, f"{file_stem}.glb")
    iteration = 1
    while os.path.exists(output_path):
        output_path = os.path.join(output_directory, f"{file_stem}_{iteration:03d}.glb")
        iteration += 1
    return output_path


def prepare_scene() -> None:
    """Memastikan Object Mode dan unit Metric/Meters tanpa menghapus isi file `.blend` yang sedang dibuka."""
    if bpy.context.object is not None and bpy.context.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    unit_settings = bpy.context.scene.unit_settings
    unit_settings.system = "METRIC"
    unit_settings.scale_length = 1.0
    unit_settings.length_unit = "METERS"


def create_solid_material(
    material_name: str,
    base_color: tuple[float, float, float],
    roughness: float = 0.8,
    metallic: float = 0.0,
    emission_strength: float = 0.0,
) -> bpy.types.Material:
    """
    Membuat (atau memperbarui jika sudah ada) material Principled BSDF warna solid tanpa tekstur.
    Dipakai ulang berdasarkan nama agar menjalankan skrip berkali-kali tidak menumpuk `Mat.001`, `Mat.002`.
    """
    material = bpy.data.materials.get(material_name) or bpy.data.materials.new(name=material_name)
    # Blender 5.x selalu memakai node; Blender 4.x perlu dinyalakan manual.
    if not getattr(material, "use_nodes", True):
        material.use_nodes = True

    color_with_alpha = (*base_color, 1.0)
    material.diffuse_color = color_with_alpha

    principled_bsdf = next((node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED"), None)
    if principled_bsdf is None:
        principled_bsdf = material.node_tree.nodes.new("ShaderNodeBsdfPrincipled")

    principled_bsdf.inputs["Base Color"].default_value = color_with_alpha
    principled_bsdf.inputs["Roughness"].default_value = roughness
    principled_bsdf.inputs["Metallic"].default_value = metallic

    if emission_strength > 0.0:
        # Nama input "Emission Color" sejak Blender 4.0; "Emission" untuk versi lama.
        emission_input = principled_bsdf.inputs.get("Emission Color") or principled_bsdf.inputs.get("Emission")
        emission_input.default_value = color_with_alpha
        principled_bsdf.inputs["Emission Strength"].default_value = emission_strength

    return material


def assign_material(vertices: Iterable[bmesh.types.BMVert], material_index: int) -> None:
    """Memberi nomor slot material ke semua face yang menempel pada vertex hasil operator bmesh barusan."""
    for face in {face for vertex in vertices for face in vertex.link_faces}:
        face.material_index = material_index


def add_box(
    mesh_builder: bmesh.types.BMesh,
    minimum_corner: tuple[float, float, float],
    maximum_corner: tuple[float, float, float],
    material_index: int = 0,
) -> None:
    """
    Menambah balok sejajar sumbu dari titik minimum ke maksimum (meter) ke dalam bmesh.
    Vertex hasil `create_cube` langsung dipakai lalu dilepas, tidak disimpan melewati operasi destruktif.
    """
    minimum = Vector(minimum_corner)
    maximum = Vector(maximum_corner)
    size = maximum - minimum
    center = (minimum + maximum) * 0.5

    box_vertices = bmesh.ops.create_cube(mesh_builder, size=1.0)["verts"]
    placement = Matrix.Translation(center) @ Matrix.Diagonal((size.x, size.y, size.z, 1.0))
    bmesh.ops.transform(mesh_builder, matrix=placement, verts=box_vertices)
    assign_material(box_vertices, material_index)


def apply_smooth_by_angle(mesh_data: bpy.types.Mesh) -> None:
    """Shade Smooth by Angle tanpa operator UI: Blender 4.1+/5.x lewat atribut sharp edge, 4.0 lewat Auto Smooth."""
    angle_radians = math.radians(SMOOTH_ANGLE_DEGREES)
    if hasattr(mesh_data, "set_sharp_from_angle"):
        mesh_data.set_sharp_from_angle(angle=angle_radians)
        return

    mesh_data.use_auto_smooth = True
    mesh_data.auto_smooth_angle = angle_radians


def export_object_as_glb(target_object: bpy.types.Object, output_path: str) -> None:
    """Mengekspor satu objek saja ke glTF 2.0 Binary dengan sumbu +Y ke atas dan transform/modifier dibakar."""
    for scene_object in bpy.context.scene.objects:
        scene_object.select_set(False)

    target_object.select_set(True)
    bpy.context.view_layer.objects.active = target_object
    bpy.ops.export_scene.gltf(
        filepath=output_path,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=True,
    )


def get_category_collection(category_folder: str) -> bpy.types.Collection:
    """
    Collection bernama sama dengan folder kategori (misal `Architecture`, `Props`) di bawah scene,
    sehingga hasil generator juga bisa diekspor ulang lewat `common/batch_export_glb.py`.
    """
    collection = bpy.data.collections.get(category_folder)
    if collection is None:
        collection = bpy.data.collections.new(category_folder)
    if collection.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(collection)
    return collection


def build_and_export_asset(
    object_name: str,
    category_folder: str,
    file_stem: str,
    build_geometry: Callable[[bmesh.types.BMesh], None],
    materials: list[bpy.types.Material],
    layout_index: int = 0,
    layout_row: int = 0,
) -> str:
    """
    Membangun satu aset dari fungsi geometri bmesh, mengekspornya ke `Content/Assets/Models/<category_folder>/`
    dengan nama yang belum dipakai, lalu menyimpannya di Collection kategori. Objek lama tidak dihapus:
    Blender otomatis memberi nama `Table.001` dst. Di viewport aset dijajarkan di X (`layout_index`)
    dan tiap run baru di baris Y berikutnya (`layout_row`) agar tidak menumpuk dengan hasil run sebelumnya.
    Urutan `materials` = nomor `material_index` yang dipakai `build_geometry`.
    """
    mesh_data = bpy.data.meshes.new(object_name)
    mesh_builder = bmesh.new()
    try:
        build_geometry(mesh_builder)
        bmesh.ops.recalc_face_normals(mesh_builder, faces=mesh_builder.faces)
        # Semua face halus dulu; apply_smooth_by_angle lalu menandai sudut tajam di atas 30 derajat.
        for face in mesh_builder.faces:
            face.smooth = True
        mesh_builder.to_mesh(mesh_data)
    finally:
        mesh_builder.free()

    for material in materials:
        mesh_data.materials.append(material)
    apply_smooth_by_angle(mesh_data)

    # Ekspor saat objek masih di (0, 0, 0) tanpa rotasi/skala: semua ukuran sudah ditulis langsung ke vertex.
    asset_object = bpy.data.objects.new(object_name, mesh_data)
    get_category_collection(category_folder).objects.link(asset_object)

    output_directory = os.path.join(find_repository_root(), "Content", "Assets", "Models", category_folder)
    os.makedirs(output_directory, exist_ok=True)
    output_path = unique_output_path(output_directory, file_stem)
    export_object_as_glb(asset_object, output_path)

    # Baru setelah ekspor objek digeser untuk tampilan viewport; file .glb tetap ber-origin (0, 0, 0).
    asset_object.location.x = layout_index * LAYOUT_SPACING_METERS
    asset_object.location.y = -layout_row * LAYOUT_SPACING_METERS * 2.0
    print(f"[Pralaya] Ekspor '{asset_object.name}' -> {output_path}")
    return output_path


def next_layout_row(category_folder: str, assets_per_run: int) -> int:
    """Nomor baris viewport untuk run ini = jumlah run sebelumnya di Collection kategori."""
    collection = bpy.data.collections.get(category_folder)
    return 0 if collection is None else len(collection.objects) // assets_per_run


WALL_WIDTH_METERS = 1.0
WALL_HEIGHT_METERS = 2.8
WALL_THICKNESS_METERS = 0.15
WALL_PLINTH_HEIGHT_METERS = 0.25

# Dinding mengisi pita belakang sel: muka belakang tepat di tepi sel, muka depan 0.15m ke arah -Y.
WALL_BACK_Y = CELL_BACK_EDGE_Y
WALL_FRONT_Y = WALL_BACK_Y - WALL_THICKNESS_METERS
WALL_HALF_WIDTH = WALL_WIDTH_METERS * 0.5

# Lebar papan kusen di bidang dinding dan tebal list/ambang yang menonjol dari muka dinding.
FRAME_WIDTH_METERS = 0.04
CASING_WIDTH_METERS = 0.06
CASING_DEPTH_METERS = 0.015
SILL_DEPTH_METERS = 0.05

# Lubang jendela 0.7m x 1.1m, ambang bawah setinggi 0.95m (setinggi pinggang).
WINDOW_HALF_WIDTH = 0.35
WINDOW_BOTTOM_Z = 0.95
WINDOW_TOP_Z = 2.05

# Lubang pintu 0.84m x 2.1m; setelah dikurangi kusen tersisa ruang lewat 0.74m x 2.05m.
DOOR_HALF_WIDTH = 0.42
DOOR_TOP_Z = 2.1

PLASTER_MATERIAL_INDEX = 0
PLINTH_MATERIAL_INDEX = 1
FRAME_MATERIAL_INDEX = 2


def add_wall_slab(mesh_builder, left_x: float, right_x: float, bottom_z: float, top_z: float, material_index: int) -> None:
    """Menambah potongan dinding setebal penuh (Y = depan..belakang) pada rentang X dan Z tertentu."""
    add_box(
        mesh_builder,
        (left_x, WALL_FRONT_Y, bottom_z),
        (right_x, WALL_BACK_Y, top_z),
        material_index,
    )


def add_wall_around_opening(mesh_builder, opening_half_width: float, opening_bottom_z: float, opening_top_z: float) -> None:
    """
    Menyusun dinding plester di atas plinth dari potongan yang tidak saling tumpuk di sekitar lubang
    (kiri, kanan, atas, dan bawah jika lubangnya tidak sampai lantai), agar muka dinding bersih tanpa z-fighting.
    """
    add_wall_slab(mesh_builder, -WALL_HALF_WIDTH, -opening_half_width, WALL_PLINTH_HEIGHT_METERS, WALL_HEIGHT_METERS, PLASTER_MATERIAL_INDEX)
    add_wall_slab(mesh_builder, opening_half_width, WALL_HALF_WIDTH, WALL_PLINTH_HEIGHT_METERS, WALL_HEIGHT_METERS, PLASTER_MATERIAL_INDEX)
    add_wall_slab(mesh_builder, -opening_half_width, opening_half_width, opening_top_z, WALL_HEIGHT_METERS, PLASTER_MATERIAL_INDEX)
    if opening_bottom_z > WALL_PLINTH_HEIGHT_METERS:
        add_wall_slab(mesh_builder, -opening_half_width, opening_half_width, WALL_PLINTH_HEIGHT_METERS, opening_bottom_z, PLASTER_MATERIAL_INDEX)


def add_opening_lining(mesh_builder, opening_half_width: float, lining_bottom_z: float, opening_top_z: float) -> None:
    """Melapisi sisi kiri, kanan, dan atas lubang dengan papan kusen setebal dinding."""
    inner_half_width = opening_half_width - FRAME_WIDTH_METERS
    add_wall_slab(mesh_builder, -opening_half_width, -inner_half_width, lining_bottom_z, opening_top_z, FRAME_MATERIAL_INDEX)
    add_wall_slab(mesh_builder, inner_half_width, opening_half_width, lining_bottom_z, opening_top_z, FRAME_MATERIAL_INDEX)
    add_wall_slab(mesh_builder, -inner_half_width, inner_half_width, opening_top_z - FRAME_WIDTH_METERS, opening_top_z, FRAME_MATERIAL_INDEX)


def build_wall_solid(mesh_builder) -> None:
    """Dinding polos: plinth 0.25m + plester sampai 2.8m."""
    add_wall_slab(mesh_builder, -WALL_HALF_WIDTH, WALL_HALF_WIDTH, 0.0, WALL_PLINTH_HEIGHT_METERS, PLINTH_MATERIAL_INDEX)
    add_wall_slab(mesh_builder, -WALL_HALF_WIDTH, WALL_HALF_WIDTH, WALL_PLINTH_HEIGHT_METERS, WALL_HEIGHT_METERS, PLASTER_MATERIAL_INDEX)


def build_wall_window(mesh_builder) -> None:
    """Dinding jendela: plinth utuh, plester di sekitar lubang, kusen kiri/kanan/atas, dan ambang di sisi depan."""
    add_wall_slab(mesh_builder, -WALL_HALF_WIDTH, WALL_HALF_WIDTH, 0.0, WALL_PLINTH_HEIGHT_METERS, PLINTH_MATERIAL_INDEX)
    add_wall_around_opening(mesh_builder, WINDOW_HALF_WIDTH, WINDOW_BOTTOM_Z, WINDOW_TOP_Z)

    # Ambang mengisi dasar lubang dan menonjol ke depan (-Y); kusen samping berdiri di atasnya.
    sill_top_z = WINDOW_BOTTOM_Z + FRAME_WIDTH_METERS
    add_box(
        mesh_builder,
        (-WINDOW_HALF_WIDTH, WALL_FRONT_Y - SILL_DEPTH_METERS, WINDOW_BOTTOM_Z),
        (WINDOW_HALF_WIDTH, WALL_BACK_Y, sill_top_z),
        FRAME_MATERIAL_INDEX,
    )
    add_opening_lining(mesh_builder, WINDOW_HALF_WIDTH, sill_top_z, WINDOW_TOP_Z)


def add_door_casing(mesh_builder, face_y: float, outward_sign: float) -> None:
    """
    List (casing) pintu berbentuk U terbalik di satu muka dinding. `outward_sign` = -1 untuk muka depan,
    +1 untuk muka belakang; casing belakang menonjol 1.5cm melewati tepi sel, sengaja agar pintu rapi dari dua sisi.
    """
    casing_near_y = face_y
    casing_far_y = face_y + outward_sign * CASING_DEPTH_METERS
    minimum_y = min(casing_near_y, casing_far_y)
    maximum_y = max(casing_near_y, casing_far_y)
    inner_half_width = DOOR_HALF_WIDTH - FRAME_WIDTH_METERS
    outer_half_width = DOOR_HALF_WIDTH + CASING_WIDTH_METERS
    casing_top_z = DOOR_TOP_Z + CASING_WIDTH_METERS

    # Tiang kiri dan kanan berhenti di bawah balok atas agar tidak ada balok yang saling tumpuk.
    add_box(mesh_builder, (-outer_half_width, minimum_y, 0.0), (-inner_half_width, maximum_y, DOOR_TOP_Z), FRAME_MATERIAL_INDEX)
    add_box(mesh_builder, (inner_half_width, minimum_y, 0.0), (outer_half_width, maximum_y, DOOR_TOP_Z), FRAME_MATERIAL_INDEX)
    add_box(mesh_builder, (-outer_half_width, minimum_y, DOOR_TOP_Z), (outer_half_width, maximum_y, casing_top_z), FRAME_MATERIAL_INDEX)


def build_wall_door_frame(mesh_builder) -> None:
    """Dinding pintu: plinth terpotong lubang pintu, plester di sekitar lubang, kusen, dan casing di dua muka."""
    add_wall_slab(mesh_builder, -WALL_HALF_WIDTH, -DOOR_HALF_WIDTH, 0.0, WALL_PLINTH_HEIGHT_METERS, PLINTH_MATERIAL_INDEX)
    add_wall_slab(mesh_builder, DOOR_HALF_WIDTH, WALL_HALF_WIDTH, 0.0, WALL_PLINTH_HEIGHT_METERS, PLINTH_MATERIAL_INDEX)
    add_wall_around_opening(mesh_builder, DOOR_HALF_WIDTH, 0.0, DOOR_TOP_Z)
    add_opening_lining(mesh_builder, DOOR_HALF_WIDTH, 0.0, DOOR_TOP_Z)
    add_door_casing(mesh_builder, WALL_FRONT_Y, -1.0)
    add_door_casing(mesh_builder, WALL_BACK_Y, 1.0)


def main() -> None:
    prepare_scene()
    wall_materials = [
        create_solid_material("Pralaya_WallPlaster", (0.78, 0.76, 0.72), roughness=0.9),
        create_solid_material("Pralaya_WallPlinth", (0.26, 0.25, 0.24), roughness=0.85),
        create_solid_material("Pralaya_WoodFrame", (0.42, 0.28, 0.17), roughness=0.7),
    ]

    wall_assets = [
        ("Wall_Solid", "wall_solid", build_wall_solid),
        ("Wall_Window", "wall_window", build_wall_window),
        ("Wall_Door_Frame", "wall_door_frame", build_wall_door_frame),
    ]
    layout_row = next_layout_row("Architecture", len(wall_assets))
    for layout_index, (object_name, file_stem, build_geometry) in enumerate(wall_assets):
        build_and_export_asset(object_name, "Architecture", file_stem, build_geometry, wall_materials, layout_index, layout_row)


if __name__ == "__main__":
    main()
