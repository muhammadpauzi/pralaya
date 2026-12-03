using System.Numerics;
using Pralaya.Core.Entities;

namespace Pralaya.Core.Physics;

/**
 * Pemisah tabrakan sederhana di bidang tanah XZ: setiap entitas dianggap lingkaran berjari-jari SimEntity.Radius.
 *
 * Kenapa dipisah:
 * Logika matematika dorongan tabrakan dipisah dari SimulationWorld agar bersih, tidak menyimpan state dunia,
 * dan mudah diuji terpisah untuk kasus lingkaran-lingkaran maupun lingkaran-kotak.
 *
 * Konteks:
 * Dipanggil oleh SimulationWorld.ResolveCollisions() setiap langkah simulasi setelah posisi semua entitas
 * diperbarui dan SpatialHashGrid menemukan pasangan tetangga terdekat.
 * Cara kerjanya "dorong keluar" (position correction), bukan fisika gaya/impuls: entitas yang tumpang tindih
 * langsung digeser sejauh tumpang tindihnya. Hanya Position yang diubah; Velocity dibiarkan agar animasi langkah
 * tetap mengikuti input pemain.
 *
 * Contoh:
 * Dua entitas berjari-jari 0.25m berada pada jarak 0.30m (tumpang tindih 0.20m) -> SeparateEntities()
 * mendorong masing-masing 0.10m ke arah berlawanan sehingga jaraknya menjadi tepat 0.50m.
 */
public static class CollisionResolver
{
    // Jarak di bawah ini dianggap berhimpit tepat (arah dorong tidak bisa dihitung), jadi dipakai arah +X yang tetap.
    private const float CoincidentDistance = 1e-5f;

    /**
     * Memisahkan dua entitas (first dan second) yang tumpang tindih; masing-masing didorong setengah jarak
     * tumpang tindih ke arah berlawanan (dua entitas dianggap sama berat). Mengembalikan true jika bertabrakan.
     */
    public static bool SeparateEntities(SimEntity first, SimEntity second)
    {
        var offset = PlanarOf(second.Position) - PlanarOf(first.Position);
        var minimumDistance = first.Radius + second.Radius;
        var distanceSquared = offset.LengthSquared();
        if ( distanceSquared >= minimumDistance * minimumDistance )
        {
            return false;
        }

        var distance = MathF.Sqrt(distanceSquared);
        var direction = distance > CoincidentDistance ? offset / distance : Vector2.UnitX;
        var halfPush = direction * ( ( minimumDistance - distance ) * 0.5f );
        Move(first, -halfPush);
        Move(second, halfPush);
        return true;
    }

    /**
     * Mendorong entitas keluar dari penghalang diam (hanya entity yang bergeser, collider tetap diam).
     * Mengembalikan true jika terjadi tabrakan.
     * Contoh: pemain menabrak kotak peti di (14.5, 12.5) -> posisi pemain digeser keluar ke tepi kotak terdekat.
     */
    public static bool PushOutOfStatic(SimEntity entity, in StaticCollider collider)
    {
        var push = collider.Shape == ColliderShape.Box
            ? PushOutOfBox(PlanarOf(entity.Position), entity.Radius, collider)
            : PushOutOfCircle(PlanarOf(entity.Position), entity.Radius, collider.Center, collider.Radius);
        if ( push == Vector2.Zero )
        {
            return false;
        }

        Move(entity, push);
        return true;
    }

    /**
     * Lingkaran vs kotak: cari titik kotak terdekat ke pusat lingkaran. Jika lebih dekat dari jari-jari, dorong menjauh dari titik itu.
     * Jika pusat lingkaran sudah masuk ke dalam kotak (mis. bergerak sangat cepat), titik terdekat = pusat itu sendiri,
     * jadi dorong lewat sisi kotak yang paling dekat.
     */
    private static Vector2 PushOutOfBox(Vector2 center, float radius, in StaticCollider box)
    {
        var minimum = box.Center - box.HalfExtents;
        var maximum = box.Center + box.HalfExtents;
        var closest = Vector2.Clamp(center, minimum, maximum);
        var offset = center - closest;
        var distanceSquared = offset.LengthSquared();
        if ( distanceSquared > CoincidentDistance * CoincidentDistance )
        {
            if ( distanceSquared >= radius * radius )
            {
                return Vector2.Zero;
            }

            var distance = MathF.Sqrt(distanceSquared);
            return offset / distance * ( radius - distance );
        }

        var toLeft = center.X - minimum.X;
        var toRight = maximum.X - center.X;
        var toBack = center.Y - minimum.Y;
        var toFront = maximum.Y - center.Y;
        var nearest = MathF.Min(MathF.Min(toLeft, toRight), MathF.Min(toBack, toFront));
        if ( nearest == toLeft )
        {
            return new Vector2(-( toLeft + radius ), 0f);
        }

        if ( nearest == toRight )
        {
            return new Vector2(toRight + radius, 0f);
        }

        return nearest == toBack ? new Vector2(0f, -( toBack + radius )) : new Vector2(0f, toFront + radius);
    }

    // Lingkaran vs lingkaran diam: dorong sejauh tumpang tindih menjauh dari pusat penghalang.
    private static Vector2 PushOutOfCircle(Vector2 center, float radius, Vector2 obstacleCenter, float obstacleRadius)
    {
        var offset = center - obstacleCenter;
        var minimumDistance = radius + obstacleRadius;
        var distanceSquared = offset.LengthSquared();
        if ( distanceSquared >= minimumDistance * minimumDistance )
        {
            return Vector2.Zero;
        }

        var distance = MathF.Sqrt(distanceSquared);
        var direction = distance > CoincidentDistance ? offset / distance : Vector2.UnitX;
        return direction * ( minimumDistance - distance );
    }

    // Posisi 3D -> titik 2D di bidang tanah (X dunia, Z dunia).
    private static Vector2 PlanarOf(Vector3 position) => new(position.X, position.Z);

    private static void Move(SimEntity entity, Vector2 planarOffset) =>
        entity.Position += new Vector3(planarOffset.X, 0f, planarOffset.Y);
}
