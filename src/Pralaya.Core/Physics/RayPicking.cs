using System.Numerics;

namespace Pralaya.Core.Physics;

/**
 * Uji sinar (ray) untuk klik mouse di dunia 3D tanpa ketergantungan GPU.
 *
 * Kenapa dipisah:
 * Matematika perpotongan sinar (ray-cylinder, ray-AABB, ray-plane) dipisah dari SimulationWorld dan Engine
 * agar bisa dipakai ulang dan diuji secara headless tanpa kamera MonoGame.
 *
 * Konteks:
 * Saat pemain mengklik kanan di layar, Engine mengubah posisi kursor menjadi sinar kamera (origin, direction),
 * lalu SimulationWorld.TryPickContextTarget() memanggil method di kelas ini untuk mencari benda pertama yang terkena.
 * direction tidak harus panjang 1; jarak yang dikembalikan adalah kelipatan direction (titik kena = origin + direction * distance),
 * jadi nilai distance tetap valid dibandingkan antar benda untuk satu sinar yang sama.
 *
 * Contoh:
 * Sinar dari kamera di (10, 10, 10) mengarah ke bawah (0, -1, 0) memanggil HitsGround(..., groundY: 0f, out point)
 * -> menghasilkan true dengan distance = 10 dan point = (10, 0, 10).
 */
public static class RayPicking
{
    private const float ParallelEpsilon = 1e-6f;

    /**
     * Sinar vs tabung tegak (karakter): menguji sisi tabung (persamaan kuadrat di bidang XZ) dan tutup atasnya
     * (kamera isometrik melihat dari atas, jadi klik di kepala sering mengenai tutup). Mengembalikan kena terdekat.
     * Parameter center = pusat (X, Z) karakter, radius = SimEntity.Radius, bottomY..topY = rentang tinggi karakter.
     */
    public static bool HitsCylinder(Vector3 origin, Vector3 direction, Vector2 center, float radius, float bottomY, float topY, out float distance)
    {
        distance = float.MaxValue;
        var offsetX = origin.X - center.X;
        var offsetZ = origin.Z - center.Y;
        var quadraticA = ( direction.X * direction.X ) + ( direction.Z * direction.Z );
        if ( quadraticA > ParallelEpsilon )
        {
            var quadraticB = 2f * ( ( offsetX * direction.X ) + ( offsetZ * direction.Z ) );
            var quadraticC = ( offsetX * offsetX ) + ( offsetZ * offsetZ ) - ( radius * radius );
            var discriminant = ( quadraticB * quadraticB ) - ( 4f * quadraticA * quadraticC );
            if ( discriminant >= 0f )
            {
                var sideDistance = ( -quadraticB - MathF.Sqrt(discriminant) ) / ( 2f * quadraticA );
                var sideY = origin.Y + ( direction.Y * sideDistance );
                if ( sideDistance >= 0f && sideY >= bottomY && sideY <= topY )
                {
                    distance = sideDistance;
                }
            }
        }

        if ( MathF.Abs(direction.Y) > ParallelEpsilon )
        {
            var capDistance = ( topY - origin.Y ) / direction.Y;
            var capX = offsetX + ( direction.X * capDistance );
            var capZ = offsetZ + ( direction.Z * capDistance );
            if ( capDistance >= 0f && capDistance < distance && ( capX * capX ) + ( capZ * capZ ) <= radius * radius )
            {
                distance = capDistance;
            }
        }

        return distance < float.MaxValue;
    }

    // Sinar vs kotak sejajar sumbu (peti), metode "slab": irisan rentang jarak masuk-keluar di tiap sumbu.
    public static bool HitsBox(Vector3 origin, Vector3 direction, Vector3 minimum, Vector3 maximum, out float distance)
    {
        var enter = 0f;
        var exit = float.MaxValue;
        for ( var axis = 0; axis < 3; axis++ )
        {
            var start = origin[axis];
            var step = direction[axis];
            if ( MathF.Abs(step) < ParallelEpsilon )
            {
                if ( start < minimum[axis] || start > maximum[axis] )
                {
                    distance = 0f;
                    return false;
                }

                continue;
            }

            var first = ( minimum[axis] - start ) / step;
            var second = ( maximum[axis] - start ) / step;
            enter = MathF.Max(enter, MathF.Min(first, second));
            exit = MathF.Min(exit, MathF.Max(first, second));
        }

        distance = enter;
        return enter <= exit;
    }

    // Titik sinar menyentuh lantai datar setinggi groundY (false jika sinar sejajar atau menjauh dari lantai).
    public static bool HitsGround(Vector3 origin, Vector3 direction, float groundY, out Vector3 point)
    {
        point = Vector3.Zero;
        if ( MathF.Abs(direction.Y) < ParallelEpsilon )
        {
            return false;
        }

        var distance = ( groundY - origin.Y ) / direction.Y;
        if ( distance < 0f )
        {
            return false;
        }

        point = origin + ( direction * distance );
        return true;
    }
}
