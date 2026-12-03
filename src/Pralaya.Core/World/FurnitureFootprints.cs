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
}
