using System.Numerics;

namespace Pralaya.Core.World;

/**
 * Tapak padat satu jenis furnitur di sel 1m, dalam ukuran model sebelum diputar (facing North):
 * HalfWidth = setengah lebar sepanjang sisi sel, HalfDepth = setengah tebal ke arah depan-belakang,
 * BackOffset = jarak pusat tapak dari pusat sel ke arah sisi belakang (sisi tempat model menempel), Height untuk garis F3.
 */
public readonly record struct FurnitureFootprint(float HalfWidth, float HalfDepth, float BackOffset, float Height);

/**
 * Ukuran collider furnitur per model, disamakan dengan generator tools/blender/props/generate_starter_props.py.
 *
 * Kenapa dipisah:
 * Ditulis di Core (bukan dibaca dari file .glb di Engine) karena tabrakan milik simulasi dan harus bisa
 * diuji tanpa GPU maupun aset 3D.
 *
 * Konteks:
 * Dipanggil oleh SimulationWorld.RebuildStaticColliders() saat membangun StaticCollider untuk setiap
 * furnitur di MapDefinition.Furniture. Model yang tidak terdaftar (seperti kabinet atas atau lampu dinding
 * yang menggantung di atas kepala) dianggap tidak padat sehingga pemain bisa lewat di bawahnya.
 *
 * Contoh:
 * TryGet("Props/table", out fp) menghasilkan true dengan tapak 0.90m x 0.90m di tengah sel dan tinggi 0.75m.
 */
public static class FurnitureFootprints
{
    // Muka depan dinding 0.15m: kabinet bawah sedalam 0.55m dari Y = 0.35 sampai -0.20 di sel Blender.
    private const float WallFaceOffset = 0.5f - TerrainConstants.WallThicknessMeters;
    private const float LowerCabinetDepth = 0.55f;

    private static readonly Dictionary<string, FurnitureFootprint> Footprints = new()
    {
        ["Props/table"] = new FurnitureFootprint(0.45f, 0.45f, 0f, 0.75f),
        ["Props/chair"] = new FurnitureFootprint(0.225f, 0.225f, 0f, 0.9f),
        ["Props/cabinet_lower"] = new FurnitureFootprint(0.45f, LowerCabinetDepth * 0.5f, WallFaceOffset - ( LowerCabinetDepth * 0.5f ), 0.85f),
    };

    public static bool TryGet(string model, out FurnitureFootprint footprint) => Footprints.TryGetValue(model, out footprint);

    /**
     * Titik cahaya lampu dinding (wall_lamp.glb) dalam ukuran model sebelum diputar: tepat di bawah kap lampu
     * (bola lampu di Z Blender 1.79 m, 17 cm di depan muka dinding), sedikit lebih ke depan agar kapnya tidak menutupi
     * cahayanya sendiri. Along = 0, BackOffset = muka dinding - 0.22 m.
     */
    public const string WallLampModel = "Props/wall_lamp";
    private const float WallLampHeight = 1.72f;
    private const float WallLampBackOffset = WallFaceOffset - 0.22f;

    // Posisi dunia titik cahaya lampu dinding dan arah hadapnya (menjauhi dinding, di bidang XZ).
    public static (Vector3 Position, Vector2 Forward) WallLampLight(FurniturePlacement lamp)
    {
        var point = CellOrientation.CellPoint(lamp.GridX, lamp.GridZ, lamp.Facing, 0f, WallLampBackOffset);
        var wallPoint = CellOrientation.CellPoint(lamp.GridX, lamp.GridZ, lamp.Facing, 0f, 1f);
        return (new Vector3(point.X, WallLampHeight, point.Y), Vector2.Normalize(point - wallPoint));
    }
}

/**
 * Putaran CardinalDirection pada sel grid, satu rumus untuk collider, cahaya lampu, dan model di Engine:
 * titik model "along" (sepanjang sisi belakang) dan "back" (ke arah sisi belakang) dari pusat sel menjadi (X, Z) dunia.
 * North = sisi -Z (along = +X), lalu berputar 90 derajat searah jarum jam dilihat dari atas.
 */
public static class CellOrientation
{
    public static Vector2 CellPoint(int gridX, int gridZ, CardinalDirection facing, float along, float back)
    {
        var centerX = gridX + ( TerrainConstants.ModularGridMeters * 0.5f );
        var centerZ = gridZ + ( TerrainConstants.ModularGridMeters * 0.5f );
        return facing switch
        {
            CardinalDirection.North => new Vector2(centerX + along, centerZ - back),
            CardinalDirection.East => new Vector2(centerX + back, centerZ + along),
            CardinalDirection.South => new Vector2(centerX - along, centerZ + back),
            _ => new Vector2(centerX - back, centerZ - along),
        };
    }

    /**
     * Kotak (bidang XZ) pita dinding setebal WallThicknessMeters di sisi belakang sel, dari alongStart sampai alongEnd meter
     * sepanjang dinding (-0.5 .. 0.5 = satu sel penuh). Dipakai potong dinding (WallCutaway) dan garis pandang (LineOfSight).
     */
    public static (Vector2 Min, Vector2 Max) WallStrip(int gridX, int gridZ, CardinalDirection facing, float alongStart, float alongEnd)
    {
        const float halfThickness = TerrainConstants.WallThicknessMeters * 0.5f;
        const float backOffset = ( TerrainConstants.ModularGridMeters * 0.5f ) - halfThickness;
        var center = CellPoint(gridX, gridZ, facing, ( alongStart + alongEnd ) * 0.5f, backOffset);
        var alongHalf = ( alongEnd - alongStart ) * 0.5f;
        // North/South: "along" sejajar X; East/West: "along" sejajar Z.
        var half = facing is CardinalDirection.North or CardinalDirection.South
            ? new Vector2(alongHalf, halfThickness)
            : new Vector2(halfThickness, alongHalf);
        return (center - half, center + half);
    }
}
