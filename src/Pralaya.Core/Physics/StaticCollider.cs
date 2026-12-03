using System.Numerics;

namespace Pralaya.Core.Physics;

// Bentuk penghalang diam: kotak tegak lurus sumbu (AABB) atau tabung tegak (cylinder).
public enum ColliderShape : byte
{
    Box = 0,
    Cylinder = 1
}

/**
 * Penghalang diam di dunia (peti, dinding, furnitur padat, tiang).
 *
 * Kenapa dipisah:
 * Berbagai sistem (dinding ModularGrid, furnitur MapDefinition, peti WorldContainer) menghasilkan penghalang diam.
 * Menyimpan semuanya dalam satu bentuk data StaticCollider memisahkan sistem fisika dari asal objeknya.
 *
 * Konteks:
 * Dibangun oleh SimulationWorld.RebuildStaticColliders(), lalu dibaca oleh CollisionResolver.PushOutOfStatic()
 * setiap frame untuk mencegah entitas menembus benda, serta oleh renderer garis DevTools (F3) di Engine.
 * Tabrakan dihitung di bidang tanah XZ saja (2D), karena semua entitas berdiri di lantai; Height hanya dipakai
 * untuk menggambar garis collider 3D di DevTools.
 * Center = titik tengah di bidang XZ (X dunia, Z dunia). Box memakai HalfExtents, Cylinder memakai Radius.
 * "readonly record struct" = data kecil tanpa memori heap, disalin utuh saat dibaca.
 *
 * Contoh:
 * Peti selebar 0.8m di kotak (14, 12) dibuat dengan StaticCollider.Box(14.5f, 12.5f, 0.4f, 0.4f, 0.8f).
 */
public readonly record struct StaticCollider(ColliderShape Shape, Vector2 Center, Vector2 HalfExtents, float Radius, float Height)
{
    // Membuat collider kotak dengan pusat (centerX, centerZ) serta setengah lebar di X (halfWidthX)
    // dan setengah panjang di Z (halfDepthZ).
    public static StaticCollider Box(float centerX, float centerZ, float halfWidthX, float halfDepthZ, float height) =>
        new(ColliderShape.Box, new Vector2(centerX, centerZ), new Vector2(halfWidthX, halfDepthZ), 0f, height);

    // Membuat collider tabung tegak dengan pusat (centerX, centerZ) dan jari-jari radius.
    public static StaticCollider Cylinder(float centerX, float centerZ, float radius, float height) =>
        new(ColliderShape.Cylinder, new Vector2(centerX, centerZ), Vector2.Zero, radius, height);
}
