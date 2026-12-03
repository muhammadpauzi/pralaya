using Pralaya.Core.Physics;

namespace Pralaya.Core.World;

/**
 * Ambient occlusion tanah yang dipanggang (baked) sekali: tanah di dekat kaki dinding, furnitur, dan peti dibuat lebih gelap,
 * seperti sudut ruangan yang kurang terkena cahaya langit. Ini versi murah dari SSAO/HBAO: SSAO/HBAO menghitung ulang tiap
 * frame dari depth buffer layar (butuh beberapa pass tambahan dan blur, dan sering berbintik), sedangkan benda di sini diam,
 * jadi cukup dihitung sekali di CPU menjadi tekstur kecil yang dibaca shader tanah (TerrainSplat.fx).
 *
 * Caranya: untuk tiap titik kisi (TexelsPerMeter per meter) dihitung jarak ke tepi collider terdekat; gelapnya
 * (1 - jarak / FalloffMeters)^2, jadi paling gelap tepat di kaki benda dan hilang halus ~0.8 m darinya. Memakai jarak
 * (bukan blur dari tapak) supaya dinding tipis 15 cm tetap memberi gelap penuh. Hasil 0..255 (255 = paling tertutup).
 */
public static class GroundOcclusion
{
    public const int TexelsPerMeter = 4;
    // Collider rendah (mis. garis air dalam 0.1 m) bukan benda yang menutupi langit.
    private const float MinimumCasterHeight = 0.3f;
    private const float FalloffMeters = 0.8f;

    public static byte[] Bake(IReadOnlyList<StaticCollider> colliders, float minX, float minZ, int widthMeters, int depthMeters)
    {
        var width = widthMeters * TexelsPerMeter;
        var depth = depthMeters * TexelsPerMeter;
        var result = new byte[width * depth];
        foreach ( var collider in colliders )
        {
            if ( collider.Height >= MinimumCasterHeight )
            {
                Accumulate(collider, result, width, depth, minX, minZ);
            }
        }

        return result;
    }

    // Hanya titik di dalam tapak collider + FalloffMeters yang dihitung; tiap titik menyimpan nilai paling gelap.
    private static void Accumulate(StaticCollider collider, byte[] result, int width, int depth, float minX, float minZ)
    {
        var isBox = collider.Shape == ColliderShape.Box;
        var halfX = isBox ? collider.HalfExtents.X : collider.Radius;
        var halfZ = isBox ? collider.HalfExtents.Y : collider.Radius;
        var firstX = Math.Max(0, ( int )MathF.Floor(( collider.Center.X - halfX - FalloffMeters - minX ) * TexelsPerMeter));
        var lastX = Math.Min(width - 1, ( int )MathF.Ceiling(( collider.Center.X + halfX + FalloffMeters - minX ) * TexelsPerMeter));
        var firstZ = Math.Max(0, ( int )MathF.Floor(( collider.Center.Y - halfZ - FalloffMeters - minZ ) * TexelsPerMeter));
        var lastZ = Math.Min(depth - 1, ( int )MathF.Ceiling(( collider.Center.Y + halfZ + FalloffMeters - minZ ) * TexelsPerMeter));
        for ( var texelZ = firstZ; texelZ <= lastZ; texelZ++ )
        {
            for ( var texelX = firstX; texelX <= lastX; texelX++ )
            {
                var offsetX = MathF.Abs(minX + ( ( texelX + 0.5f ) / TexelsPerMeter ) - collider.Center.X);
                var offsetZ = MathF.Abs(minZ + ( ( texelZ + 0.5f ) / TexelsPerMeter ) - collider.Center.Y);
                // Jarak ke tepi kotak (0 di dalam) atau ke tepi lingkaran.
                var distance = isBox
                    ? MathF.Sqrt(( MathF.Max(0f, offsetX - halfX) * MathF.Max(0f, offsetX - halfX) ) + ( MathF.Max(0f, offsetZ - halfZ) * MathF.Max(0f, offsetZ - halfZ) ))
                    : MathF.Max(0f, MathF.Sqrt(( offsetX * offsetX ) + ( offsetZ * offsetZ )) - collider.Radius);
                var closeness = MathF.Max(0f, 1f - ( distance / FalloffMeters ));
                var value = ( byte )MathF.Round(closeness * closeness * 255f);
                var texelIndex = ( texelZ * width ) + texelX;
                if ( value > result[texelIndex] )
                {
                    result[texelIndex] = value;
                }
            }
        }
    }
}
