"""
Generator prop awal untuk Pralaya (Blender 4.x / 5.x -> `.glb`), sesuai model di `Content/Assets/Maps/test_map.json`.

Kenapa dipisah dari `generate_modular_walls.py`:
- Prop interior/furnitur memiliki dimensi, detail (gagang, toe-kick, bola lampu emissive), dan 6 slot material yang berbeda
  dari modul dinding arsitektur. Helper sengaja ditulis mandiri di file ini agar skrip bisa dijalankan langsung di Blender
  Text Editor tanpa bergantung pada import lintas folder.

Konteks:
- Menghasilkan aset furnitur awal yang dimuat oleh game saat membaca peta `test_map.json`.

Output ke `Content/Assets/Models/Props/`:
- `cabinet_lower.glb` : kabinet lantai 0.9 x 0.55 x 0.85m, belakangnya rapat ke muka depan dinding.
- `cabinet_upper.glb` : kabinet gantung 0.9 x 0.35 x 0.65m di Z = 1.55..2.20m, origin tetap (0, 0, 0).
- `wall_lamp.glb`     : lampu dinding (sconce) dengan pusat kap di Z = 1.85m, origin tetap (0, 0, 0).
- `table.glb`         : meja kayu 0.9 x 0.9 x 0.75m di tengah sel.
- `chair.glb`         : kursi 0.45 x 0.45 x 0.9m di tengah sel, sandaran di sisi belakang (+Y).

Contoh penempatan:
- `cabinet_lower` menempati `Y = -0.20..0.35` sehingga tepat menempel di muka depan dinding (`Y = 0.35`) dalam satu sel yang sama.

Prop dinding menempel ke muka depan dinding (Y = 0.35, karena dinding setebal 0.15m mengisi Y = 0.35..0.5)
dan menghadap -Y, sama seperti dinding, jadi satu sel bisa berisi dinding + kabinet bawah + kabinet atas.
Prop gantung tetap ber-origin di lantai agar penempatan di grid cukup memakai (x, z) sel tanpa offset tinggi.

File `.glb` yang sudah ada tidak pernah ditimpa: hasil baru diberi akhiran `_001`, `_002`, ...
Game tetap memuat nama tanpa akhiran, jadi ganti nama (atau hapus file lama) sendiri jika versi baru mau dipakai.
Objek lama di scene juga tidak dihapus; Blender memberi nama `.001` dan tiap run diletakkan di baris baru.

Cara menjalankan:
- Terminal : blender --background --python tools/blender/props/generate_starter_props.py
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


# Muka depan dinding 0.15m: prop dinding mulai di sini supaya tidak menembus dinding.
WALL_FACE_Y = CELL_BACK_EDGE_Y - 0.15
# Tebal panel pintu kabinet dan gagang yang menonjol dari badan kabinet.
DOOR_PANEL_DEPTH_METERS = 0.02
HANDLE_DEPTH_METERS = 0.02
# Celah tengah antar dua pintu kabinet.
DOOR_GAP_HALF_METERS = 0.005

WOOD_MATERIAL_INDEX = 0
PAINTED_MATERIAL_INDEX = 1
COUNTERTOP_MATERIAL_INDEX = 2
METAL_MATERIAL_INDEX = 3
LAMP_SHADE_MATERIAL_INDEX = 4
LAMP_BULB_MATERIAL_INDEX = 5


def add_cabinet_doors(mesh_builder, half_width: float, front_y: float, bottom_z: float, top_z: float, handle_bottom_z: float, handle_top_z: float) -> None:
    """Dua pintu kabinet di muka depan badan (Y = front_y) beserta gagang vertikal di dekat celah tengah."""
    panel_front_y = front_y - DOOR_PANEL_DEPTH_METERS
    handle_front_y = panel_front_y - HANDLE_DEPTH_METERS
    for side_sign in (-1.0, 1.0):
        inner_x = side_sign * DOOR_GAP_HALF_METERS
        outer_x = side_sign * half_width
        add_box(
            mesh_builder,
            (min(inner_x, outer_x), panel_front_y, bottom_z),
            (max(inner_x, outer_x), front_y, top_z),
            PAINTED_MATERIAL_INDEX,
        )
        handle_inner_x = side_sign * 0.035
        handle_outer_x = side_sign * 0.05
        add_box(
            mesh_builder,
            (min(handle_inner_x, handle_outer_x), handle_front_y, handle_bottom_z),
            (max(handle_inner_x, handle_outer_x), panel_front_y, handle_top_z),
            METAL_MATERIAL_INDEX,
        )


def build_cabinet_lower(mesh_builder) -> None:
    """Kabinet lantai: toe-kick masuk ke dalam, badan, dua pintu, dan meja dapur (countertop) di atas."""
    back_y = WALL_FACE_Y
    countertop_front_y = back_y - 0.55
    body_front_y = countertop_front_y + 0.03 + DOOR_PANEL_DEPTH_METERS

    # Toe-kick lebih kecil dari badan agar ada ruang ujung kaki saat berdiri di depan kabinet.
    add_box(mesh_builder, (-0.43, body_front_y + 0.03, 0.0), (0.43, back_y, 0.10), METAL_MATERIAL_INDEX)
    add_box(mesh_builder, (-0.45, body_front_y, 0.10), (0.45, back_y, 0.81), PAINTED_MATERIAL_INDEX)
    add_box(mesh_builder, (-0.45, countertop_front_y, 0.81), (0.45, back_y, 0.85), COUNTERTOP_MATERIAL_INDEX)
    add_cabinet_doors(mesh_builder, 0.44, body_front_y, 0.12, 0.79, 0.62, 0.76)


def build_cabinet_upper(mesh_builder) -> None:
    """Kabinet gantung Z = 1.55..2.20m: badan + dua pintu; gagang di bawah agar mudah diraih."""
    back_y = WALL_FACE_Y
    body_front_y = back_y - 0.35 + DOOR_PANEL_DEPTH_METERS
    add_box(mesh_builder, (-0.45, body_front_y, 1.55), (0.45, back_y, 2.20), PAINTED_MATERIAL_INDEX)
    add_cabinet_doors(mesh_builder, 0.44, body_front_y, 1.57, 2.18, 1.60, 1.72)


def build_wall_lamp(mesh_builder) -> None:
    """Sconce: pelat dinding, lengan, kap kerucut terpotong (pusatnya Z = 1.85m), dan bola lampu menyala di bawah kap."""
    lamp_center_z = 1.85
    shade_height = 0.12
    shade_center_y = WALL_FACE_Y - 0.17
    shade_bottom_z = lamp_center_z - shade_height * 0.5

    add_box(mesh_builder, (-0.06, WALL_FACE_Y - 0.02, lamp_center_z - 0.10), (0.06, WALL_FACE_Y, lamp_center_z + 0.10), METAL_MATERIAL_INDEX)
    add_box(mesh_builder, (-0.015, shade_center_y, lamp_center_z - 0.015), (0.015, WALL_FACE_Y - 0.02, lamp_center_z + 0.015), METAL_MATERIAL_INDEX)

    # create_cone memusatkan kerucut di titik matriks, jadi kap digeser ke pusat lampu.
    shade_vertices = bmesh.ops.create_cone(
        mesh_builder,
        cap_ends=True,
        cap_tris=False,
        segments=24,
        radius1=0.09,
        radius2=0.06,
        depth=shade_height,
        matrix=Matrix.Translation((0.0, shade_center_y, lamp_center_z)),
    )["verts"]
    assign_material(shade_vertices, LAMP_SHADE_MATERIAL_INDEX)

    bulb_vertices = bmesh.ops.create_uvsphere(
        mesh_builder,
        u_segments=16,
        v_segments=8,
        radius=0.035,
        matrix=Matrix.Translation((0.0, shade_center_y, shade_bottom_z)),
    )["verts"]
    assign_material(bulb_vertices, LAMP_BULB_MATERIAL_INDEX)


def build_table(mesh_builder) -> None:
    """Meja 0.9 x 0.9 x 0.75m: daun meja, empat kaki di pojok, dan rangka (apron) di bawah daun meja."""
    half_size = 0.45
    top_bottom_z = 0.71
    leg_outer = half_size - 0.04
    leg_inner = leg_outer - 0.06
    apron_outer = leg_outer - 0.02
    apron_inner = apron_outer - 0.02

    add_box(mesh_builder, (-half_size, -half_size, top_bottom_z), (half_size, half_size, 0.75), WOOD_MATERIAL_INDEX)
    for x_sign in (-1.0, 1.0):
        for y_sign in (-1.0, 1.0):
            add_box(
                mesh_builder,
                (min(x_sign * leg_inner, x_sign * leg_outer), min(y_sign * leg_inner, y_sign * leg_outer), 0.0),
                (max(x_sign * leg_inner, x_sign * leg_outer), max(y_sign * leg_inner, y_sign * leg_outer), top_bottom_z),
                WOOD_MATERIAL_INDEX,
            )

    # Apron depan/belakang dan kiri/kanan dipasang di antara kaki, bukan menembus kaki.
    for side_sign in (-1.0, 1.0):
        apron_near = side_sign * apron_inner
        apron_far = side_sign * apron_outer
        add_box(mesh_builder, (-leg_inner, min(apron_near, apron_far), 0.62), (leg_inner, max(apron_near, apron_far), top_bottom_z), WOOD_MATERIAL_INDEX)
        add_box(mesh_builder, (min(apron_near, apron_far), -leg_inner, 0.62), (max(apron_near, apron_far), leg_inner, top_bottom_z), WOOD_MATERIAL_INDEX)


def build_chair(mesh_builder) -> None:
    """Kursi 0.45 x 0.45 x 0.9m: dudukan Z 0.43..0.47m, empat kaki, tiang sandaran, dan dua bilah sandaran di +Y."""
    half_size = 0.225
    leg_size = 0.04
    leg_inner = half_size - leg_size
    seat_bottom_z = 0.43
    seat_top_z = 0.47
    chair_height = 0.9

    add_box(mesh_builder, (-half_size, -half_size, seat_bottom_z), (half_size, half_size, seat_top_z), WOOD_MATERIAL_INDEX)
    for x_sign in (-1.0, 1.0):
        for y_sign in (-1.0, 1.0):
            minimum_x = min(x_sign * leg_inner, x_sign * half_size)
            maximum_x = max(x_sign * leg_inner, x_sign * half_size)
            minimum_y = min(y_sign * leg_inner, y_sign * half_size)
            maximum_y = max(y_sign * leg_inner, y_sign * half_size)
            add_box(mesh_builder, (minimum_x, minimum_y, 0.0), (maximum_x, maximum_y, seat_bottom_z), WOOD_MATERIAL_INDEX)
            # Kaki belakang diteruskan di atas dudukan menjadi tiang sandaran.
            if y_sign > 0.0:
                add_box(mesh_builder, (minimum_x, minimum_y, seat_top_z), (maximum_x, maximum_y, chair_height), WOOD_MATERIAL_INDEX)

    for rail_bottom_z, rail_top_z in ((0.60, 0.68), (0.82, chair_height)):
        add_box(mesh_builder, (-leg_inner, leg_inner + 0.005, rail_bottom_z), (leg_inner, half_size - 0.005, rail_top_z), WOOD_MATERIAL_INDEX)


def main() -> None:
    prepare_scene()
    prop_materials = [
        create_solid_material("Pralaya_Wood", (0.45, 0.30, 0.18), roughness=0.7),
        create_solid_material("Pralaya_PaintedCabinet", (0.84, 0.83, 0.78), roughness=0.6),
        create_solid_material("Pralaya_Countertop", (0.32, 0.31, 0.30), roughness=0.4),
        create_solid_material("Pralaya_Metal", (0.22, 0.22, 0.24), roughness=0.4, metallic=0.8),
        create_solid_material("Pralaya_LampShade", (0.92, 0.89, 0.82), roughness=0.8),
        create_solid_material("Pralaya_LampBulb", (1.0, 0.85, 0.6), roughness=0.3, emission_strength=3.0),
    ]

    prop_assets = [
        ("Cabinet_Lower", "cabinet_lower", build_cabinet_lower),
        ("Cabinet_Upper", "cabinet_upper", build_cabinet_upper),
        ("Wall_Lamp", "wall_lamp", build_wall_lamp),
        ("Table", "table", build_table),
        ("Chair", "chair", build_chair),
    ]
    layout_row = next_layout_row("Props", len(prop_assets))
    for layout_index, (object_name, file_stem, build_geometry) in enumerate(prop_assets):
        build_and_export_asset(object_name, "Props", file_stem, build_geometry, prop_materials, layout_index, layout_row)


if __name__ == "__main__":
    main()
